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
        .target(
            name: "SvaramCore",
            path: "macos/Sources/Svaram",
            resources: [
                .copy("Resources")
            ],
            linkerSettings: [
                .linkedFramework("AppKit"),
                .linkedFramework("SwiftUI"),
                .linkedFramework("AVFoundation"),
                .linkedFramework("AudioToolbox"),
                .linkedFramework("ApplicationServices"),
                .linkedFramework("Carbon"),
                .linkedFramework("Security")
            ]
        ),
        .executableTarget(
            name: "Svaram",
            dependencies: ["SvaramCore"],
            path: "macos/Sources/SvaramLauncher"
        ),
        .executableTarget(
            name: "SvaramUnitTests",
            dependencies: ["SvaramCore"],
            path: "macos/Tests/SvaramTests",
            linkerSettings: [
                .linkedFramework("Foundation"),
                .linkedFramework("AppKit"),
                .linkedFramework("AVFoundation"),
                .linkedFramework("AudioToolbox"),
                .linkedFramework("Security")
            ]
        )
    ]
)
