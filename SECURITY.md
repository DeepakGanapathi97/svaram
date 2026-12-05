# Security Policy

## Reporting a Vulnerability

Please report security issues through GitHub's private vulnerability reporting: open the repository's **Security** tab, choose **Advisories**, and select **Report a vulnerability**. Do not open a public issue with exploit details.

## Credential & Privacy Boundaries

- **API Keys:** On macOS, Gemini API keys entered in Setup or Preferences are stored in macOS Keychain (or read from `GEMINI_API_KEY` when set in the environment). On Windows, keys belong in Windows Credential Manager (never committed in source or shipped binaries).
- **Direct Audio Transport:** When using Gemini, audio and active context are sent directly over HTTPS (`x-goog-api-key`) to `generativelanguage.googleapis.com` with zero intermediate proxy servers.
- **Sensitive Context Guards:** Password fields (`AXSecureTextField` on macOS, `IsPassword` on Windows UIA) are excluded from context capture, URL query strings/fragments are stripped from document names, and clipboard contents are restored only when unchanged after paste.
- **No Secrets in Logs:** Logs and error messages scrub `?key=` query strings and `AIza...` prefixes before display or diagnostics.
