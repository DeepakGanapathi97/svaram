package com.deepakganapathi.svaram.auth

data class SvaramUser(
    val id: String,
    val email: String? = null,
    val fullName: String? = null,
    val avatarUrl: String? = null,
    val status: String = "active"
)

sealed class AuthStatus {
    object SignedOut : AuthStatus()
    object SigningIn : AuthStatus()
    data class PendingApproval(val email: String) : AuthStatus()
    data class SignedIn(val user: SvaramUser) : AuthStatus()

    val isAuthenticated: Boolean
        get() = this is SignedIn

    val isPendingApproval: Boolean
        get() = this is PendingApproval
}
