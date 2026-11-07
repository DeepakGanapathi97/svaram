// swift-tools-version: 5.10
import PackageDescription

let package = Package(
    name: "Svaram",
    platforms: [
        .macOS(.v14)
    ],
    products: [
        .executable(name: "Svaram", targets: ["Svaram"])
    ],
    targets: [
        .executableTarget(
            name: "Svaram",
            path: "macos/Sources/Svaram",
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
            name: "SvaramUnitTests",
            dependencies: [],
            path: "macos/Tests/SvaramTests",
            linkerSettings: [
                .linkedFramework("Foundation"),
                .linkedFramework("Security")
            ]
        )
    ]
)
