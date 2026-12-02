import Foundation
import CommonCrypto
import SvaramModels

public enum LocalModelStoreError: LocalizedError, Sendable {
    case missingDownloadURL(String)
    case httpError(Int)
    case sha256Mismatch(expected: String, actual: String)
    case invalidGgufFile(String)
    case unsupportedSourceFile

    public var errorDescription: String? {
        switch self {
        case .missingDownloadURL(let name):
            return "No download URL is available for \(name)."
        case .httpError(let status):
            return "Model download returned server status \(status)."
        case .sha256Mismatch(let expected, let actual):
            return "Downloaded file checksum mismatch (expected \(expected.prefix(12)), got \(actual.prefix(12)))."
        case .invalidGgufFile(let reason):
            return "Invalid GGUF model file: \(reason)"
        case .unsupportedSourceFile:
            return "Please choose a local .gguf model file."
        }
    }
}

/// Validates GGUF headers (magic bytes `GGUF` + version) before importing or loading weights.
public enum GgufHeaderValidator {
    public struct Inspection: Sendable, Equatable {
        public let version: UInt32
        public let architecture: String?
    }

    public static func inspect(fileURL: URL) throws -> Inspection {
        guard let handle = try? FileHandle(forReadingFrom: fileURL) else {
            throw LocalModelStoreError.invalidGgufFile("could not open file")
        }
        defer { try? handle.close() }
        let headerData = try handle.read(upToCount: 65_536) ?? Data()
        return try inspect(headerData: headerData)
    }

    public static func inspect(headerData: Data) throws -> Inspection {
        guard headerData.count >= 8 else {
            throw LocalModelStoreError.invalidGgufFile("file is smaller than 8 bytes")
        }
        let magic = String(decoding: headerData.prefix(4), as: UTF8.self)
        guard magic == "GGUF" else {
            throw LocalModelStoreError.invalidGgufFile("missing GGUF magic header")
        }
        let version = headerData.withUnsafeBytes { raw -> UInt32 in
            let b0 = UInt32(raw[4])
            let b1 = UInt32(raw[5]) << 8
            let b2 = UInt32(raw[6]) << 16
            let b3 = UInt32(raw[7]) << 24
            return b0 | b1 | b2 | b3
        }
        guard (1...10).contains(version) else {
            throw LocalModelStoreError.invalidGgufFile("unsupported GGUF version \(version)")
        }

        let arch = extractArchitectureHint(from: headerData)
        return Inspection(version: version, architecture: arch)
    }

    private static func extractArchitectureHint(from data: Data) -> String? {
        guard let marker = Data("general.architecture".utf8).range(of: Data("general.architecture".utf8)) else {
            return nil
        }
        _ = marker
        guard let keyRange = data.range(of: Data("general.architecture".utf8)) else {
            return nil
        }
        // GGUF string metadata key is followed by value type (UInt32 = 8 for string), UInt64 length, then UTF-8 value.
        let valueStart = keyRange.upperBound
        guard valueStart + 12 <= data.count else { return nil }
        let rawType = readUInt32LE(data, at: valueStart)
        guard rawType == 8 else { return nil }
        let len = Int(readUInt64LE(data, at: valueStart + 4))
        guard len > 0, len <= 64, valueStart + 12 + len <= data.count else { return nil }
        let strData = data.subdata(in: (valueStart + 12)..<(valueStart + 12 + len))
        return String(data: strData, encoding: .utf8)
    }

    private static func readUInt32LE(_ data: Data, at offset: Int) -> UInt32 {
        UInt32(data[offset])
            | (UInt32(data[offset + 1]) << 8)
            | (UInt32(data[offset + 2]) << 16)
            | (UInt32(data[offset + 3]) << 24)
    }

    private static func readUInt64LE(_ data: Data, at offset: Int) -> UInt64 {
        var val: UInt64 = 0
        for shift in 0..<8 {
            val |= UInt64(data[offset + shift]) << (UInt64(shift) * 8)
        }
        return val
    }
}

/// Manages local GGUF model downloads, Hugging Face cache discovery, SHA-256 verification, and custom `.gguf` imports.
public final class LocalModelStore: @unchecked Sendable {
    public let modelsDirectory: URL
    private let customManifestURL: URL
    private let discoverHuggingFaceCache: Bool
    private let session: URLSession
    private let fileManager = FileManager.default
    private let lock = NSLock()

    public init(
        storageDirectory: URL,
        discoverHuggingFaceCache: Bool = true,
        session: URLSession = LocalModelStore.defaultDownloadSession()
    ) {
        self.modelsDirectory = storageDirectory.appendingPathComponent("models", isDirectory: true)
        self.customManifestURL = storageDirectory.appendingPathComponent("custom-models.json")
        self.discoverHuggingFaceCache = discoverHuggingFaceCache
        self.session = session
        try? fileManager.createDirectory(at: modelsDirectory, withIntermediateDirectories: true)
    }

    public static func defaultDownloadSession() -> URLSession {
        let config = URLSessionConfiguration.ephemeral
        config.timeoutIntervalForRequest = 60
        config.timeoutIntervalForResource = 60 * 60
        return URLSession(configuration: config)
    }

    public func loadEntries(showAll: Bool) -> [LocalModelEntry] {
        var items = OpenSourceModelCatalog.defaultCatalog(showAll: showAll)
        let custom = loadCustomManifest()
        for c in custom where !items.contains(where: { $0.id == c.id }) {
            items.append(c)
        }

        if discoverHuggingFaceCache {
            importMatchingFilesFromHuggingFaceCache(for: items)
        }

        return items.map { entry in
            var updated = entry
            let destURL = localFileURL(for: entry)
            if fileManager.fileExists(atPath: destURL.path) {
                updated.isDownloaded = true
                updated.localPath = destURL.path
            } else {
                updated.isDownloaded = false
                updated.localPath = nil
            }
            return updated
        }
    }

    public func localFileURL(for entry: LocalModelEntry) -> URL {
        if let customPath = entry.localPath, entry.isCustom {
            return URL(fileURLWithPath: customPath)
        }
        return modelsDirectory.appendingPathComponent(entry.filename)
    }

    public func downloadedPath(forModelId id: String) -> String? {
        let all = loadEntries(showAll: true)
        return all.first(where: { $0.id == id && $0.isDownloaded })?.localPath
    }

    public func importCustomModel(from sourceURL: URL, role: LocalModelRole) throws -> LocalModelEntry {
        guard sourceURL.pathExtension.lowercased() == "gguf" else {
            throw LocalModelStoreError.unsupportedSourceFile
        }
        let inspection = try GgufHeaderValidator.inspect(fileURL: sourceURL)
        try fileManager.createDirectory(at: modelsDirectory, withIntermediateDirectories: true)

        let rawName = sourceURL.deletingPathExtension().lastPathComponent
        let sanitizedSlug = rawName
            .lowercased()
            .replacingOccurrences(of: #"[^a-z0-9._-]+"#, with: "-", options: .regularExpression)
            .trimmingCharacters(in: CharacterSet(charactersIn: "-"))
        let filename = sourceURL.lastPathComponent
        let destination = modelsDirectory.appendingPathComponent(filename)
        if sourceURL.standardizedFileURL != destination.standardizedFileURL {
            if fileManager.fileExists(atPath: destination.path) {
                try fileManager.removeItem(at: destination)
            }
            try fileManager.copyItem(at: sourceURL, to: destination)
        }

        let attrs = try? fileManager.attributesOfItem(atPath: destination.path)
        let fileSize = (attrs?[.size] as? NSNumber)?.int64Value ?? 0
        let sha = (try? Self.sha256Hex(fileURL: destination)) ?? ""
        let arch = inspection.architecture ?? role.rawValue
        let id = "custom-\(role.rawValue)-\(sanitizedSlug.isEmpty ? UUID().uuidString.prefix(8) : Substring(sanitizedSlug))"

        var custom = loadCustomManifest()
        custom.removeAll(where: { $0.id == id || $0.localPath == destination.path })
        let entry = LocalModelEntry(
            id: id,
            name: rawName,
            description: "Imported local GGUF model (\(arch)).",
            repository: "",
            revision: "",
            filename: filename,
            sizeBytes: fileSize,
            sha256: sha,
            role: role,
            family: arch,
            parameters: "Custom",
            quantization: "GGUF",
            languages: ["multilingual"],
            curated: true,
            supportsStreaming: false,
            isDownloaded: true,
            isCustom: true,
            localPath: destination.path
        )
        custom.append(entry)
        saveCustomManifest(custom)
        return entry
    }

    public func deleteModel(_ entry: LocalModelEntry) throws {
        let targetURL = localFileURL(for: entry)
        if fileManager.fileExists(atPath: targetURL.path) {
            try fileManager.removeItem(at: targetURL)
        }
        let partURL = modelsDirectory.appendingPathComponent("\(entry.filename).part")
        if fileManager.fileExists(atPath: partURL.path) {
            try? fileManager.removeItem(at: partURL)
        }
        if entry.isCustom {
            var custom = loadCustomManifest()
            custom.removeAll(where: { $0.id == entry.id })
            saveCustomManifest(custom)
        }
    }

    public func downloadModel(
        _ entry: LocalModelEntry,
        onProgress: @escaping @Sendable (LocalModelDownloadProgress) -> Void
    ) async throws -> URL {
        try fileManager.createDirectory(at: modelsDirectory, withIntermediateDirectories: true)
        let finalURL = modelsDirectory.appendingPathComponent(entry.filename)
        if fileManager.fileExists(atPath: finalURL.path) {
            if entry.sha256.isEmpty || (try? Self.sha256Hex(fileURL: finalURL)) == entry.sha256 {
                return finalURL
            }
            try? fileManager.removeItem(at: finalURL)
        }

        let urls = [entry.huggingFaceURL, entry.mirrorFallbackURL].compactMap { $0 }
        guard !urls.isEmpty else {
            throw LocalModelStoreError.missingDownloadURL(entry.name)
        }

        var lastError: Error = LocalModelStoreError.missingDownloadURL(entry.name)
        for url in urls {
            try Task.checkCancellation()
            do {
                try await streamDownload(from: url, to: finalURL, expectedBytes: entry.sizeBytes, expectedSHA256: entry.sha256, onProgress: onProgress)
                return finalURL
            } catch is CancellationError {
                throw CancellationError()
            } catch {
                lastError = error
            }
        }
        throw lastError
    }

    private func streamDownload(
        from remoteURL: URL,
        to destinationURL: URL,
        expectedBytes: Int64,
        expectedSHA256: String,
        onProgress: @escaping @Sendable (LocalModelDownloadProgress) -> Void
    ) async throws {
        let partURL = modelsDirectory.appendingPathComponent("\(destinationURL.lastPathComponent).part")
        try? fileManager.removeItem(at: partURL)
        fileManager.createFile(atPath: partURL.path, contents: nil)
        let handle = try FileHandle(forWritingTo: partURL)
        defer { try? handle.close() }

        var request = URLRequest(url: remoteURL)
        request.timeoutInterval = 60
        let (byteStream, response) = try await session.bytes(for: request)
        guard let http = response as? HTTPURLResponse else {
            throw LocalModelStoreError.httpError(-1)
        }
        guard (200...299).contains(http.statusCode) else {
            throw LocalModelStoreError.httpError(http.statusCode)
        }

        let totalBytes = max(expectedBytes, http.expectedContentLength)
        var downloaded: Int64 = 0
        var chunkBuffer: [UInt8] = []
        chunkBuffer.reserveCapacity(65_536)
        var lastReportedTime = Date.distantPast

        onProgress(.downloading(fraction: 0, downloadedBytes: 0, totalBytes: totalBytes))

        for try await byte in byteStream {
            try Task.checkCancellation()
            chunkBuffer.append(byte)
            if chunkBuffer.count >= 65_536 {
                try handle.write(contentsOf: chunkBuffer)
                downloaded += Int64(chunkBuffer.count)
                chunkBuffer.removeAll(keepingCapacity: true)
                let now = Date()
                if now.timeIntervalSince(lastReportedTime) >= 0.15 {
                    lastReportedTime = now
                    let fraction = totalBytes > 0 ? min(1.0, Double(downloaded) / Double(totalBytes)) : 0
                    onProgress(.downloading(fraction: fraction, downloadedBytes: downloaded, totalBytes: totalBytes))
                }
            }
        }
        if !chunkBuffer.isEmpty {
            try handle.write(contentsOf: chunkBuffer)
            downloaded += Int64(chunkBuffer.count)
        }
        try handle.synchronize()
        try handle.close()

        onProgress(.verifying)
        _ = try GgufHeaderValidator.inspect(fileURL: partURL)
        if !expectedSHA256.isEmpty {
            let actualSHA = try Self.sha256Hex(fileURL: partURL)
            guard actualSHA.caseInsensitiveCompare(expectedSHA256) == .orderedSame else {
                try? fileManager.removeItem(at: partURL)
                throw LocalModelStoreError.sha256Mismatch(expected: expectedSHA256, actual: actualSHA)
            }
        }

        if fileManager.fileExists(atPath: destinationURL.path) {
            try fileManager.removeItem(at: destinationURL)
        }
        try fileManager.moveItem(at: partURL, to: destinationURL)
    }

    public static func sha256Hex(fileURL: URL) throws -> String {
        let handle = try FileHandle(forReadingFrom: fileURL)
        defer { try? handle.close() }
        var ctx = CC_SHA256_CTX()
        CC_SHA256_Init(&ctx)
        while true {
            let chunk = try handle.read(upToCount: 1_048_576) ?? Data()
            if chunk.isEmpty { break }
            chunk.withUnsafeBytes { raw in
                if let ptr = raw.baseAddress {
                    _ = CC_SHA256_Update(&ctx, ptr, CC_LONG(chunk.count))
                }
            }
        }
        var digest = [UInt8](repeating: 0, count: Int(CC_SHA256_DIGEST_LENGTH))
        CC_SHA256_Final(&digest, &ctx)
        return digest.map { String(format: "%02x", $0) }.joined()
    }

    private func importMatchingFilesFromHuggingFaceCache(for entries: [LocalModelEntry]) {
        let hfHub = fileManager.homeDirectoryForCurrentUser.appendingPathComponent(".cache/huggingface/hub", isDirectory: true)
        guard fileManager.fileExists(atPath: hfHub.path) else { return }

        for entry in entries where !entry.repository.isEmpty && !entry.filename.isEmpty {
            let dest = modelsDirectory.appendingPathComponent(entry.filename)
            guard !fileManager.fileExists(atPath: dest.path) else { continue }
            let hfFolder = "models--" + entry.repository.replacingOccurrences(of: "/", with: "--")
            let snapshotsDir = hfHub.appendingPathComponent(hfFolder).appendingPathComponent("snapshots", isDirectory: true)
            guard let revisions = try? fileManager.contentsOfDirectory(at: snapshotsDir, includingPropertiesForKeys: nil) else {
                continue
            }
            for revDir in revisions {
                let candidate = revDir.appendingPathComponent(entry.filename).resolvingSymlinksInPath()
                guard fileManager.fileExists(atPath: candidate.path) else { continue }
                let size = ((try? fileManager.attributesOfItem(atPath: candidate.path)[.size]) as? NSNumber)?.int64Value ?? 0
                guard entry.sizeBytes == 0 || size == entry.sizeBytes else { continue }
                if (try? GgufHeaderValidator.inspect(fileURL: candidate)) != nil {
                    if (try? fileManager.linkItem(at: candidate, to: dest)) == nil {
                        try? fileManager.copyItem(at: candidate, to: dest)
                    }
                    break
                }
            }
        }
    }

    private func loadCustomManifest() -> [LocalModelEntry] {
        lock.lock()
        defer { lock.unlock() }
        guard let data = try? Data(contentsOf: customManifestURL),
              let entries = try? JSONDecoder().decode([LocalModelEntry].self, from: data) else {
            return []
        }
        return entries
    }

    private func saveCustomManifest(_ entries: [LocalModelEntry]) {
        lock.lock()
        defer { lock.unlock() }
        try? fileManager.createDirectory(at: customManifestURL.deletingLastPathComponent(), withIntermediateDirectories: true)
        if let data = try? JSONEncoder().encode(entries) {
            try? data.write(to: customManifestURL, options: .atomic)
        }
    }
}
