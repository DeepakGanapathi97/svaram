// macOS/Sources/Svaram/Services/API/MultipartBody.swift
// Clean helper for building RFC 7578 multipart/form-data request bodies.

import Foundation

public struct MultipartFormData: Sendable {
    public let boundary: String
    private var body: Data = Data()

    public init(boundary: String = "Boundary-\(UUID().uuidString)") {
        self.boundary = boundary
    }

    public mutating func append(name: String, value: String) {
        body.append("--\(boundary)\r\n".data(using: .utf8)!)
        body.append("Content-Disposition: form-data; name=\"\(name)\"\r\n\r\n".data(using: .utf8)!)
        body.append("\(value)\r\n".data(using: .utf8)!)
    }

    public mutating func append(name: String, filename: String, mimeType: String, data: Data) {
        body.append("--\(boundary)\r\n".data(using: .utf8)!)
        body.append("Content-Disposition: form-data; name=\"\(name)\"; filename=\"\(filename)\"\r\n".data(using: .utf8)!)
        body.append("Content-Type: \(mimeType)\r\n\r\n".data(using: .utf8)!)
        body.append(data)
        body.append("\r\n".data(using: .utf8)!)
    }

    public func finalize() -> Data {
        var finalData = body
        finalData.append("--\(boundary)--\r\n".data(using: .utf8)!)
        return finalData
    }

    public var contentType: String {
        "multipart/form-data; boundary=\(boundary)"
    }
}
