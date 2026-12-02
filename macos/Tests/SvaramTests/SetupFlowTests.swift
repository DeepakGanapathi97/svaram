import Foundation
import Testing
import SvaramCore

/// Phase D: first-launch setup replaces the How It Works page (R6).
@Suite("First-Launch Setup (Phase D)")
struct SetupFlowTests {
    @Test("Setup opens on first launch, closes for good once done, and can be reopened from Help")
    @MainActor
    func setupLifecycle() async throws {
        let suite = "com.deepakganapathi.svaram.test.setup.\(UUID().uuidString)"
        let dir = FileManager.default.temporaryDirectory.appendingPathComponent("svaram_setup_\(UUID().uuidString)")
        try await withIsolatedAppState(reuseSuite: suite, reuseStorageDir: dir, cleanup: false) { state, _, _ in
            #expect(!state.hasCompletedSetup)
            state.prepareLaunchTab()
            #expect(state.selectedTab == .guide)
            #expect(HubTab.guide.topBarTitle == "Setup")

            state.completeSetup()
            #expect(state.hasCompletedSetup)
            #expect(state.selectedTab == .studio)
        }
        try await withIsolatedAppState(reuseSuite: suite, reuseStorageDir: dir) { state, _, _ in
            #expect(state.hasCompletedSetup)
            state.prepareLaunchTab()
            #expect(state.selectedTab == .studio)
            state.openSetup()
            #expect(state.selectedTab == .guide)
        }
    }

    @Test("Setup steps report readiness from permissions and the chosen shortcut")
    @MainActor
    func setupSteps() async throws {
        try await withIsolatedAppState { state, _, _ in
            let steps = state.setupSteps
            #expect(steps.map(\.id) == [.microphone, .accessibility, .shortcut, .tryIt])
            #expect(steps.first(where: { $0.id == .shortcut })?.isComplete == true)
            #expect(steps.allSatisfy { !$0.title.isEmpty && !$0.detail.isEmpty })
            #expect(!state.hasReadyEngine)
            state.apiKey = "AIzaSetupKey1234"
            state.isApiKeySaved = true
            #expect(state.hasReadyEngine)
        }
    }
}
