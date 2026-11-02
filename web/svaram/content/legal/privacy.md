# Privacy Policy

**Last Updated:** 2 November 2026

At Svaram ("we", "us", or "our"), privacy is not an afterthought—it is the foundational design principle of our voice-to-text platform. We believe your spoken thoughts, messages, and work belong solely to you. This Privacy Policy details what information we collect, what we strictly refuse to collect or store, how data is processed, and your rights under applicable laws, including the Digital Personal Data Protection Act, 2023 (DPDP Act).

---

## 1. What We Collect

We limit our data collection to the absolute technical minimum required to operate our service and manage your prepaid minute wallet:

- **Account Credentials:** When you sign in with single sign-on or create an account, we receive your email address, full name, and avatar URL to authenticate your sessions and maintain your account profile.
- **Usage Metrics:** We record aggregate usage seconds (the exact duration of your dictated audio), timestamp, and billing debits to maintain your minute ledger and balance.
- **Application Context:** To format your speech appropriately (for example, applying markdown code blocks in an IDE or informal styling in a messaging app), the client sends the active application category (e.g., *IDE*, *Chat*, *Email*, *Document*).
- **Custom Dictionary Terms:** If you define custom vocabulary, technical terms, or personal names in your Svaram dictionary, these terms are transmitted alongside your audio request solely to ensure accurate phonetic transcription.

---

## 2. What We Never Store

Your words are your own. Svaram enforces strict server-side zero-retention policies:

- **No Audio Retention:** Audio transmitted to Svaram is streamed directly to our processing pipeline in volatile memory. We **never** save, store, archive, or retain your audio recordings on persistent disks or databases. Once transcription completes, the audio stream is immediately discarded.
- **No Dictation Storage:** The transcribed text generated from your speech is returned directly to your client application. Svaram does not log, analyze, index, or store your raw or polished dictation transcripts on our servers.
- **No Keystroke Logging or Background Snooping:** On macOS and Android, our accessibility and input services are scoped exclusively to injecting text into the active field upon completion. Svaram does not record background keystrokes or monitor unprompted screen content.

---

## 3. How Audio Is Processed

To deliver near-instantaneous transcription with high accuracy across Indian English, Hinglish, and regional accents, Svaram routes speech through dedicated enterprise AI inference infrastructure:

- **Enterprise Paid-Tier Protections:** We utilize enterprise-grade commercial AI inference APIs operating under legally binding business agreements.
- **Zero Training on Your Data:** Under our enterprise service agreements, your audio and transcription requests are **never** used to train, retrain, or improve any machine learning models.
- **Immediate Discard:** Processing servers operate ephemerally; data exists only during active inference and is discarded immediately upon response completion.

---

## 4. Data Retention and Erasure

- **Account Data:** Account profile details and wallet ledger transaction history are maintained as long as your account remains active.
- **Right to Erasure:** In compliance with the DPDP Act 2023, you have the absolute right to request erasure of your personal data. You may delete your account at any time through the in-app Account Settings or by emailing **privacy@svaram.in**. Upon deletion, your profile, wallet entries, and usage records are permanently deleted from our primary databases within 30 days.

---

## 5. Security Safeguards

We implement industry-standard cryptographic safeguards:
- All data in transit between your device, Svaram servers, and processing endpoints is encrypted using Transport Layer Security (TLS 1.3).
- Financial ledger entries are secured through cryptographically isolated, server-side database functions requiring authenticated tokens.

---

## 6. Children's Privacy

Svaram is intended for users who are at least 18 years of age. We do not knowingly collect personal data from individuals under 18. If we become aware that personal data of a minor has been collected without verifiable parental consent, we will take prompt steps to delete such data.

---

## 7. Grievance Redressal and Contact Details

In accordance with the Digital Personal Data Protection Act, 2023 and the Information Technology (Intermediary Guidelines and Digital Media Ethics Code) Rules, 2021, the designated Grievance Officer for Svaram is:

- **Grievance Officer:** Deepak Ganapathi
- **Company:** Svaram Technologies
- **Email:** grievance@svaram.in
- **General Support:** support@svaram.in
- **Location:** Bengaluru, Karnataka, India

The Grievance Officer will acknowledge any complaint within 48 hours and resolve the grievance within 30 days from the date of receipt.
