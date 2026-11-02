// macOS/Sources/SvaramCore/StateMachine.swift
// Dictation session state machine and transitions

import Foundation

public enum DictationState: Equatable {
    case idle
    case listening(startedAt: Date)
    case processing(label: String)
    case completed(text: String, label: String)
    case failed(error: String, retryable: Bool)

    public var isRecording: Bool {
        if case .listening = self { return true }
        return false
    }

    public var isProcessing: Bool {
        if case .processing = self { return true }
        return false
    }

    public var isIdle: Bool {
        if case .idle = self { return true }
        return false
    }
}
