import Foundation
import Combine
import SwiftUI

/// AppEnvironment is the composition root for Svaram macOS.
/// It instantiates and wires all dedicated stores and platform services.
/// Adheres to Clean Code Rule 1: strictly under 400 lines.
@MainActor
public final class AppEnvironment: ObservableObject {
    public static let shared = AppEnvironment()

    // Core Stores
    public let settings: SettingsStore
    public let history: HistoryStore
    public let dictionary: DictionaryStore
    public let wallet: WalletStore
    public let session: SessionStore

    // Platform Services
    public let auth: AuthService
    public let audioService: AudioCaptureService
    public let accessibilityBridge: AccessibilityBridge
    public let hotkeyService: GlobalHotkeyService

    // Lifecycle Tasks & Observers
    private var retentionTimerTask: Task<Void, Never>?
    private var cancellables = Set<AnyCancellable>()

    // Global App Callbacks
    public var onFloatingPillVisibilityChanged: ((Bool) -> Void)?
    public var onOpenHubRequested: (() -> Void)? {
        didSet {
            session.onOpenHubRequested = onOpenHubRequested
        }
    }

    public init(
        settings: SettingsStore? = nil,
        history: HistoryStore? = nil,
        dictionary: DictionaryStore? = nil,
        wallet: WalletStore? = nil,
        audioService: AudioCaptureService? = nil,
        accessibilityBridge: AccessibilityBridge? = nil,
        hotkeyService: GlobalHotkeyService? = nil
    ) {
        let audio = audioService ?? AudioCaptureService()
        let bridge = accessibilityBridge ?? AccessibilityBridge()
        let hotkey = hotkeyService ?? GlobalHotkeyService()

        let setStore = settings ?? SettingsStore()
        let histStore = history ?? HistoryStore()
        let dictStore = dictionary ?? DictionaryStore()
        let walStore = wallet ?? WalletStore()

        let sessStore = SessionStore(
            audioService: audio,
            accessibilityBridge: bridge,
            settings: setStore,
            history: histStore,
            dictionary: dictStore,
            wallet: walStore
        )

        self.auth = AuthService.shared
        self.audioService = audio
        self.accessibilityBridge = bridge
        self.hotkeyService = hotkey

        self.settings = setStore
        self.history = histStore
        self.dictionary = dictStore
        self.wallet = walStore
        self.session = sessStore

        bindServices()
        bindPillVisibility()
        startRetentionSweepTimer()
    }

    private func bindServices() {
        hotkeyService.selectedHotkey = settings.selectedHotkey

        settings.onHotkeyChanged = { [weak self] newHotkey in
            self?.hotkeyService.selectedHotkey = newHotkey
        }

        settings.onRetentionChanged = { [weak self] retention in
            self?.history.purgeExpiredHistory(retention: retention)
        }

        hotkeyService.isCurrentlyRecording = { [weak self] in
            self?.audioService.isRecording ?? false
        }

        hotkeyService.isCurrentlyLocked = { [weak self] in
            if case .listeningLocked = self?.session.pillState { return true }
            return false
        }

        hotkeyService.onStartPushToTalk = { [weak self] in
            self?.session.startVoiceSession(locked: true)
        }

        hotkeyService.onPromoteToLockedMode = { [weak self] in
            guard let self = self, self.audioService.isRecording else { return }
            self.session.pillState = .listeningLocked
        }

        hotkeyService.onStopRecording = { [weak self] in
            self?.session.finishVoiceSession()
        }

        hotkeyService.onCancelRecording = { [weak self] in
            self?.session.cancelVoiceSession()
        }
    }

    private func bindPillVisibility() {
        session.onPillStateChanged = { [weak self] state in
            guard let self = self else { return }
            let visible = self.settings.showFloatingPill && (state != .resting)
            self.onFloatingPillVisibilityChanged?(visible)
        }

        settings.onFloatingPillVisibilityChanged = { [weak self] showPill in
            guard let self = self else { return }
            let visible = showPill && (self.session.pillState != .resting)
            self.onFloatingPillVisibilityChanged?(visible)
        }
    }

    private func startRetentionSweepTimer() {
        retentionTimerTask?.cancel()
        retentionTimerTask = Task { [weak self] in
            while !Task.isCancelled {
                try? await Task.sleep(nanoseconds: 60 * 1_000_000_000)
                guard !Task.isCancelled, let self = self else { break }
                self.history.purgeExpiredHistory(retention: self.settings.historyRetention)
            }
        }
    }
}
