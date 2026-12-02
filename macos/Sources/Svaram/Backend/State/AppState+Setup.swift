import Foundation
import SvaramModels

extension AppState {
    /// Opens Setup on the first launch; afterwards the app starts in Studio.
    public func prepareLaunchTab() {
        selectedTab = hasCompletedSetup ? .studio : .guide
    }

    /// Reopens Setup from the help button or the Help menu.
    public func openSetup() {
        selectedTab = .guide
    }

    /// Marks setup as done and moves to Studio. Setup will not open on launch again.
    public func completeSetup() {
        hasCompletedSetup = true
        selectedTab = .studio
    }

    /// True when the active speech engine is ready (Apple Speech installed, GGUF model downloaded, or Gemini API key saved).
    public var hasReadyEngine: Bool {
        switch transcriptionSource {
        case .appleSpeech:
            return appleSpeechStatus.isReady
        case .localOpenSource:
            return localEngineSupervisor.isEngineBinaryAvailable && activeLocalAsrEntry?.isDownloaded == true
        case .geminiCloud:
            return isApiKeySaved
        }
    }

    /// The four setup steps with their live status.
    public var setupSteps: [SetupStep] {
        [
            SetupStep(
                id: .microphone,
                title: "Allow the microphone",
                detail: "Svaram listens only while you are dictating.",
                isComplete: audioService.micPermissionGranted
            ),
            SetupStep(
                id: .accessibility,
                title: "Allow pasting",
                detail: "macOS asks for Accessibility access so Svaram can paste into the app you are using.",
                isComplete: isAccessibilityTrusted
            ),
            SetupStep(
                id: .shortcut,
                title: "Choose your shortcut",
                detail: "Hold it to speak and release to stop, or double-tap to lock hands-free.",
                isComplete: true
            ),
            SetupStep(
                id: .tryIt,
                title: "Try a dictation",
                detail: "Say a sentence in Studio and watch it appear in the draft.",
                isComplete: hasDictatedOnce
            )
        ]
    }
}
