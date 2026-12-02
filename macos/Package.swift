// swift-tools-version: 6.0
import PackageDescription
import Foundation

private let cltTestingPluginPath = "/Library/Developer/CommandLineTools/usr/lib/swift/host/plugins/testing"
private let xcodeToolchainsPath = "/Applications/Xcode.app/Contents/Developer/Toolchains"
private let testSwiftSettings: [SwiftSetting] = (
    FileManager.default.fileExists(atPath: cltTestingPluginPath)
    && !FileManager.default.fileExists(atPath: xcodeToolchainsPath)
) ? [.unsafeFlags(["-plugin-path", cltTestingPluginPath])] : []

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
            name: "SvaramResources",
            path: "Sources/Svaram/Resources",
            resources: [
                .copy("Fonts")
            ]
        ),
        .target(
            name: "SvaramModels",
            path: "Sources/Svaram/Backend/Models"
        ),
        .target(
            name: "SvaramStores",
            dependencies: ["SvaramModels"],
            path: "Sources/Svaram/Backend/Stores"
        ),
        .target(
            name: "SvaramAudio",
            dependencies: ["SvaramModels"],
            path: "Sources/Svaram/Backend/Audio",
            linkerSettings: [
                .linkedFramework("AVFoundation"),
                .linkedFramework("AudioToolbox"),
                .linkedFramework("CoreGraphics")
            ]
        ),
        .target(
            name: "SvaramAI",
            dependencies: ["SvaramModels", "SvaramAudio"],
            path: "Sources/Svaram/Backend/AI",
            linkerSettings: [
                .linkedFramework("Speech"),
                .linkedFramework("FoundationModels")
            ]
        ),
        .target(
            name: "SvaramSystem",
            dependencies: ["SvaramModels"],
            path: "Sources/Svaram/Backend/System",
            linkerSettings: [
                .linkedFramework("AppKit"),
                .linkedFramework("ApplicationServices"),
                .linkedFramework("Carbon"),
                .linkedFramework("Security")
            ]
        ),
        .target(
            name: "SvaramState",
            dependencies: [
                "SvaramModels",
                "SvaramStores",
                "SvaramAudio",
                "SvaramAI",
                "SvaramSystem"
            ],
            path: "Sources/Svaram/Backend/State"
        ),
        .target(
            name: "SvaramDesign",
            dependencies: ["SvaramResources"],
            path: "Sources/Svaram/Frontend/Design",
            linkerSettings: [
                .linkedFramework("AppKit"),
                .linkedFramework("SwiftUI"),
                .linkedFramework("CoreText")
            ]
        ),
        .target(
            name: "SvaramComponents",
            dependencies: ["SvaramModels", "SvaramDesign"],
            path: "Sources/Svaram/Frontend/Components",
            linkerSettings: [
                .linkedFramework("SwiftUI")
            ]
        ),
        .target(
            name: "SvaramFeatures",
            dependencies: [
                "SvaramModels",
                "SvaramAudio",
                "SvaramState",
                "SvaramDesign",
                "SvaramComponents"
            ],
            path: "Sources/Svaram/Frontend/Features",
            linkerSettings: [
                .linkedFramework("AppKit"),
                .linkedFramework("SwiftUI")
            ]
        ),
        .target(
            name: "SvaramCore",
            dependencies: [
                "SvaramResources",
                "SvaramModels",
                "SvaramStores",
                "SvaramAudio",
                "SvaramAI",
                "SvaramSystem",
                "SvaramState",
                "SvaramDesign",
                "SvaramComponents",
                "SvaramFeatures"
            ],
            path: "Sources/Svaram/App",
            linkerSettings: [
                .linkedFramework("AppKit"),
                .linkedFramework("SwiftUI")
            ]
        ),
        .executableTarget(
            name: "Svaram",
            dependencies: ["SvaramCore"],
            path: "Sources/SvaramLauncher"
        ),
        .testTarget(
            name: "SvaramTests",
            dependencies: ["SvaramCore"],
            path: "Tests/SvaramTests",
            swiftSettings: testSwiftSettings,
            linkerSettings: [
                .linkedFramework("Foundation"),
                .linkedFramework("AppKit"),
                .linkedFramework("AVFoundation"),
                .linkedFramework("AudioToolbox"),
                .linkedFramework("Security"),
                .linkedFramework("Speech"),
                .linkedFramework("FoundationModels")
            ]
        )
    ]
)
