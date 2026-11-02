// swift-tools-version: 5.10
import PackageDescription

let package = Package(
    name: "Svaram",
    platforms: [
        .macOS(.v14)
    ],
    products: [
        .executable(name: "Svaram", targets: ["Svaram"]),
        .library(name: "SvaramCore", targets: ["SvaramCore"])
    ],
    targets: [
        .target(
            name: "SvaramCore",
            path: "macOS/Sources/SvaramCore"
        ),
        .executableTarget(
            name: "Svaram",
            dependencies: [
                "SvaramCore"
            ],
            path: "macOS/Sources/Svaram",
            resources: [
                .process("Resources")
            ],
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
            name: "SvaramCoreTests",
            dependencies: [
                "SvaramCore"
            ],
            path: "macOS/Tests/SvaramCoreTests"
        )
    ]
)
