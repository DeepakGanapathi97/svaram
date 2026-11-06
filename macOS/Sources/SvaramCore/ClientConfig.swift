// macOS/Sources/SvaramCore/ClientConfig.swift
// Client configurations, authentication models, and endpoints for native Svaram clients

import Foundation

public struct SvaramConfig {
    public static let supabaseURL = URL(string: "https://bphgqkpyuebnqaoosszg.supabase.co")!
    public static let supabaseAnonKey = "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJpc3MiOiJzdXBhYmFzZSIsInJlZiI6ImJwaGdxa3B5dWVibnFhb29zc3pnIiwicm9sZSI6ImFub24iLCJpYXQiOjE3OTI1ODQ4NzEsImV4cCI6MjEwODE2MDg3MX0.m1PD9FNq12XXOyFbHOrnyGWaAcWkszRoDHQG3Y3luDQ"
    public static let webConnectURL = URL(string: "https://svaram-admin-console.vercel.app/connect")!
    public static let apiBaseURL = URL(string: "https://svaram-admin-console.vercel.app/api/v1")!
    public static let topUpURL = URL(string: "https://svaram-admin-console.vercel.app/account/topup")!
    public static let accountURL = URL(string: "https://svaram-admin-console.vercel.app/account")!
    public static let callbackScheme = "svaram"
    public static let callbackHost = "auth"
    public static let callbackPath = "/callback"
}

public struct SvaramUser: Codable, Equatable, Sendable {
    public let id: String
    public let email: String?
    public let fullName: String?
    public let avatarUrl: String?
    public let status: String

    public init(
        id: String,
        email: String? = nil,
        fullName: String? = nil,
        avatarUrl: String? = nil,
        status: String = "active"
    ) {
        self.id = id
        self.email = email
        self.fullName = fullName
        self.avatarUrl = avatarUrl
        self.status = status
    }
}

public enum AuthStatus: Equatable, Sendable {
    case signedOut
    case signingIn
    case pendingApproval(email: String)
    case signedIn(user: SvaramUser)

    public var isAuthenticated: Bool {
        if case .signedIn = self { return true }
        return false
    }

    public var isPendingApproval: Bool {
        if case .pendingApproval = self { return true }
        return false
    }
}
