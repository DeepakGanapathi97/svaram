import Foundation

private final class SvaramResourceFinder {}

/// Safely resolves the SwiftPM resource bundle or packaged `.app` Resources directory without trapping on `Bundle.module`.
public enum SvaramResources {
    public static let bundle: Bundle = resolveBundle()

    public static func resolveBundle(
        mainBundle: Bundle = .main,
        anchorBundle: Bundle? = nil,
        environment: [String: String] = ProcessInfo.processInfo.environment
    ) -> Bundle {
        let bundleNames = ["Svaram_SvaramResources", "Svaram_SvaramCore"]
        var searchDirectories: [URL] = []

        #if DEBUG
        if let override = environment["PACKAGE_RESOURCE_BUNDLE_PATH"]
            ?? environment["PACKAGE_RESOURCE_BUNDLE_URL"] {
            searchDirectories.append(URL(fileURLWithPath: override))
        }
        #endif

        let resolvedAnchor = anchorBundle ?? Bundle(for: SvaramResourceFinder.self)
        let candidateDirs: [URL?] = [
            mainBundle.resourceURL,
            resolvedAnchor.resourceURL,
            resolvedAnchor.bundleURL.deletingLastPathComponent(),
            mainBundle.executableURL?.deletingLastPathComponent(),
            mainBundle.bundleURL
        ]
        for dir in candidateDirs.compactMap({ $0 }) {
            searchDirectories.append(dir)
        }

        for dir in searchDirectories {
            for bundleName in bundleNames {
                let candidateURL = dir.appendingPathComponent("\(bundleName).bundle")
                if let resolved = Bundle(url: candidateURL) {
                    return resolved
                }
            }
        }

        // Fallback safely to `.app/Contents/Resources` or main bundle when fonts are bundled directly (never fatalError at launch).
        return mainBundle
    }
}
