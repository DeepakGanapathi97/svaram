// macOS/Sources/Svaram/Services/Auth/AuthService+Password.swift
// Native email/password authentication extensions for Svaram.

import Foundation
import SvaramCore

extension AuthService {
    public func signInWithPassword(email: String, password: String) async {
        let trimmedEmail = email.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !trimmedEmail.isEmpty, !password.isEmpty else {
            self.errorMessage = "Please enter both email and password."
            return
        }

        self.errorMessage = nil
        self.isBusy = true
        defer { self.isBusy = false }

        let tokenURL = SvaramConfig.supabaseURL.appendingPathComponent("auth/v1/token")
        var urlComponents = URLComponents(url: tokenURL, resolvingAgainstBaseURL: false)!
        urlComponents.queryItems = [URLQueryItem(name: "grant_type", value: "password")]

        var request = URLRequest(url: urlComponents.url!)
        request.httpMethod = "POST"
        request.setValue("application/json", forHTTPHeaderField: "Content-Type")
        request.setValue(SvaramConfig.supabaseAnonKey, forHTTPHeaderField: "apikey")

        let body = ["email": trimmedEmail, "password": password]
        do {
            request.httpBody = try JSONSerialization.data(withJSONObject: body)
            let (data, response) = try await URLSession.shared.data(for: request)
            guard let http = response as? HTTPURLResponse else {
                self.errorMessage = "Network request failed"
                return
            }

            if !(200...299).contains(http.statusCode) {
                if let errObj = try? JSONSerialization.jsonObject(with: data) as? [String: Any],
                   let msg = errObj["error_description"] as? String ?? errObj["msg"] as? String {
                    self.errorMessage = msg
                } else {
                    self.errorMessage = "Sign-in failed (status \(http.statusCode))"
                }
                return
            }

            let decoded = try JSONDecoder().decode(SupabaseTokenResponse.self, from: data)
            tokenStore.setAccessToken(decoded.access_token, expiresIn: decoded.expires_in)
            tokenStore.saveRefreshToken(decoded.refresh_token)
            await fetchUserProfile()
        } catch {
            self.errorMessage = error.localizedDescription
        }
    }

    public func signUpWithPassword(email: String, password: String) async {
        let trimmedEmail = email.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !trimmedEmail.isEmpty, !password.isEmpty else {
            self.errorMessage = "Please enter both email and password."
            return
        }

        self.errorMessage = nil
        self.isBusy = true
        defer { self.isBusy = false }

        let signupURL = SvaramConfig.supabaseURL.appendingPathComponent("auth/v1/signup")
        var request = URLRequest(url: signupURL)
        request.httpMethod = "POST"
        request.setValue("application/json", forHTTPHeaderField: "Content-Type")
        request.setValue(SvaramConfig.supabaseAnonKey, forHTTPHeaderField: "apikey")

        let body = ["email": trimmedEmail, "password": password]
        do {
            request.httpBody = try JSONSerialization.data(withJSONObject: body)
            let (data, response) = try await URLSession.shared.data(for: request)
            guard let http = response as? HTTPURLResponse else {
                self.errorMessage = "Network request failed"
                return
            }

            if !(200...299).contains(http.statusCode) {
                if let errObj = try? JSONSerialization.jsonObject(with: data) as? [String: Any],
                   let msg = errObj["error_description"] as? String ?? errObj["msg"] as? String {
                    self.errorMessage = msg
                } else {
                    self.errorMessage = "Sign-up failed (status \(http.statusCode))"
                }
                return
            }

            if let decoded = try? JSONDecoder().decode(SupabaseTokenResponse.self, from: data),
               !decoded.access_token.isEmpty {
                tokenStore.setAccessToken(decoded.access_token, expiresIn: decoded.expires_in)
                tokenStore.saveRefreshToken(decoded.refresh_token)
                await fetchUserProfile()
            } else {
                self.errorMessage = "Account created! Please check your email to confirm, then sign in."
            }
        } catch {
            self.errorMessage = error.localizedDescription
        }
    }
}
