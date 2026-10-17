// swift-tools-version: 5.10
import PackageDescription

let package = Package(
    name: "Svara",
    platforms: [
        .macOS(.v14)
    ],
    products: [
        .executable(name: "Svara", targets: ["Svara"])
    ],
    targets: [
        .executableTarget(
            name: "Svara",
            path: "macos/Sources/Svara",
            linkerSettings: [
                .linkedFramework("AppKit"),
                .linkedFramework("SwiftUI"),
                .linkedFramework("AVFoundation"),
                .linkedFramework("ApplicationServices"),
                .linkedFramework("Carbon"),
                .linkedFramework("Security")
            ]
        ),
        .executableTarget(
            name: "SvaraUnitTests",
            dependencies: [],
            path: "macos/Tests/SvaraTests",
            linkerSettings: [
                .linkedFramework("Foundation"),
                .linkedFramework("Security")
            ]
        )
    ]
)
