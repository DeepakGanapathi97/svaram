// macOS/Sources/SvaramCore/APIModels.swift
// API request/response models and consumer error catalog mapping

import Foundation

public enum SvaramErrorCode: String, Codable, Sendable {
    case unauthenticated = "UNAUTHENTICATED"
    case accountPending = "ACCOUNT_PENDING"
    case accountSuspended = "ACCOUNT_SUSPENDED"
    case insufficientBalance = "INSUFFICIENT_BALANCE"
    case invalidRequest = "INVALID_REQUEST"
    case audioTooLong = "AUDIO_TOO_LONG"
    case audioUnsupported = "AUDIO_UNSUPPORTED"
    case noSpeechDetected = "NO_SPEECH_DETECTED"
    case clientUpdateRequired = "CLIENT_UPDATE_REQUIRED"
    case rateLimited = "RATE_LIMITED"
    case engineUnavailable = "ENGINE_UNAVAILABLE"
    case servicePaused = "SERVICE_PAUSED"
    case internalError = "INTERNAL"

    public var title: String {
        switch self {
        case .insufficientBalance: return "Out of minutes"
        case .noSpeechDetected: return "Didn't catch that"
        case .engineUnavailable: return "Couldn't finish"
        case .servicePaused: return "Service paused"
        case .rateLimited: return "Slow down"
        case .audioTooLong: return "Recording too long"
        case .accountPending: return "Approval pending"
        case .accountSuspended: return "Account suspended"
        case .clientUpdateRequired: return "Update required"
        case .unauthenticated: return "Sign in required"
        case .invalidRequest, .audioUnsupported, .internalError: return "Something went wrong"
        }
    }

    public var body: String {
        switch self {
        case .insufficientBalance: return "Your dictation is saved. Add minutes from ₹10."
        case .noSpeechDetected: return "No charge. Try again a little closer to the mic."
        case .engineUnavailable: return "Saved to History. We'll retry automatically."
        case .servicePaused: return "Svaram is temporarily paused for maintenance."
        case .rateLimited: return "Too many requests. Please wait a few seconds."
        case .audioTooLong: return "Maximum recording length is 10 minutes."
        case .accountPending: return "Your account is in the founding access queue."
        case .accountSuspended: return "Please contact support@svaram.app."
        case .clientUpdateRequired: return "A newer version of Svaram is required."
        case .unauthenticated: return "Please sign in to continue using Svaram."
        case .invalidRequest, .audioUnsupported, .internalError: return "Please try again in a moment."
        }
    }

    public var isRetryable: Bool {
        switch self {
        case .noSpeechDetected, .engineUnavailable: return true
        default: return false
        }
    }
}

public struct SvaramErrorEnvelope: Codable {
    public let error: ErrorDetails

    public struct ErrorDetails: Codable {
        public let code: SvaramErrorCode
        public let message: String
        public let retryable: Bool
        public let request_id: String
    }
}

public struct SvaramAPIError: LocalizedError, Sendable {
    public let code: SvaramErrorCode
    public let message: String
    public let retryable: Bool

    public init(code: SvaramErrorCode, message: String, retryable: Bool = false) {
        self.code = code
        self.message = message
        self.retryable = retryable
    }

    public var errorDescription: String? {
        message
    }
}

public struct DictationResponsePayload: Codable, Equatable {
    public let dictation_id: String
    public let text: String
    public let transcript: String?
    public let action_tag: String?
    public let display_status: String?
    public let billed_seconds: Int
    public let new_balance_seconds: Int
    public let low_balance: Bool
}

public struct TransformResponsePayload: Codable, Equatable {
    public let transform_id: String
    public let text: String
    public let action_tag: String
    public let display_status: String
    public let seconds_charged: Int
    public let remaining_paid_seconds: Int
    public let prompt_version: String
}

public struct WalletResponsePayload: Codable, Equatable {
    public let trial_seconds: Int
    public let paid_seconds: Int
    public let total_seconds: Int
    public let status: String?
    public let trial_expires_at: String?
    public let is_low_balance: Bool?
    public let display: DisplayDetails?

    public struct DisplayDetails: Codable, Equatable {
        public let trial_minutes: Int?
        public let paid_minutes: Int?
        public let total_minutes: Int?
        public let paid_rupees: Double?

        public init(
            trial_minutes: Int? = nil,
            paid_minutes: Int? = nil,
            total_minutes: Int? = nil,
            paid_rupees: Double? = nil
        ) {
            self.trial_minutes = trial_minutes
            self.paid_minutes = paid_minutes
            self.total_minutes = total_minutes
            self.paid_rupees = paid_rupees
        }
    }

    public init(
        trial_seconds: Int,
        paid_seconds: Int,
        total_seconds: Int,
        status: String? = nil,
        trial_expires_at: String? = nil,
        is_low_balance: Bool? = nil,
        display: DisplayDetails? = nil
    ) {
        self.trial_seconds = trial_seconds
        self.paid_seconds = paid_seconds
        self.total_seconds = total_seconds
        self.status = status
        self.trial_expires_at = trial_expires_at
        self.is_low_balance = is_low_balance
        self.display = display
    }
}
