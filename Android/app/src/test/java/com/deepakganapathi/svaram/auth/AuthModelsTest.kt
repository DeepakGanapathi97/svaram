package com.deepakganapathi.svaram.auth

import org.junit.Assert.*
import org.junit.Test

class AuthModelsTest {

    @Test
    fun testAuthStatusTransitions() {
        val signedOut: AuthStatus = AuthStatus.SignedOut
        assertFalse(signedOut.isAuthenticated)
        assertFalse(signedOut.isPendingApproval)

        val signingIn: AuthStatus = AuthStatus.SigningIn
        assertFalse(signingIn.isAuthenticated)
        assertFalse(signingIn.isPendingApproval)

        val pending: AuthStatus = AuthStatus.PendingApproval("user@example.com")
        assertFalse(pending.isAuthenticated)
        assertTrue(pending.isPendingApproval)
        assertEquals("user@example.com", (pending as AuthStatus.PendingApproval).email)

        val user = SvaramUser(
            id = "user-123",
            email = "founder@svaram.app",
            fullName = "Founding Member",
            status = "active"
        )
        val signedIn: AuthStatus = AuthStatus.SignedIn(user)
        assertTrue(signedIn.isAuthenticated)
        assertFalse(signedIn.isPendingApproval)
        assertEquals("user-123", (signedIn as AuthStatus.SignedIn).user.id)
    }
}
