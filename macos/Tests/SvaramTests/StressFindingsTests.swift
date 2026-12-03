import Foundation
import Testing
import SvaramCore

/// Regressions found by the live stress test and the UI walkthrough on 2026-11-30.
@Suite("Stress test findings")
struct StressFindingsTests {
    // MARK: - Speaking pace ignores typed text

    @Test("Formatting typed text does not change the speaking pace")
    func typedTextDoesNotInflateWPM() {
        let spoken = UsageEvent(audioDurationSeconds: 60, inputTokens: 100, outputTokens: 50, wordCount: 150, isPolished: true)
        let typed = UsageEvent(audioDurationSeconds: 0, inputTokens: 80, outputTokens: 40, wordCount: 100, isPolished: true)
        let summary = UsageStore.summarize(events: [spoken, typed])
        #expect(summary.formattedWPM == "150 WPM")
        #expect(summary.totalWords == 250)
        #expect(UsageStore.summarize(events: [typed]).formattedWPM == "-- WPM")
    }

    @Test("A typed draft has no duration and no speaking pace in history")
    func typedRecordHasNoPace() {
        let rec = DictationRecord(
            durationSeconds: 0, activeMode: .smartContextual, modelId: GeminiService.transcriptionModelId,
            targetAppName: "Svaram Studio",
            originalTranscript: Array(repeating: "word", count: 30).joined(separator: " "),
            structuredOutput: "Done.", latencyMs: 900
        )
        #expect(rec.wordsPerMinute == 0)
        #expect(!rec.formattedTimeAndDuration.contains("|"))
    }

    // MARK: - No invented sign-offs

    @Test("An unspoken sign-off or name placeholder is removed")
    func unspokenSignOffIsRemoved() {
        let source = "write an email to Priya saying the launch moves to Wednesday and ask her to tell sales"
        let email = "Hi Priya,\n\nThe launch is moving to Wednesday. Could you let the sales team know?\n\nBest regards"
        #expect(SmartPromptBuilder.stripUnspokenSignOff(email, source: source)
            == "Hi Priya,\n\nThe launch is moving to Wednesday. Could you let the sales team know?")

        let formal = "We need two more weeks.\n\nSincerely,\n[Your Name]"
        #expect(SmartPromptBuilder.stripUnspokenSignOff(formal, source: "we need like two more weeks") == "We need two more weeks.")

        let singlePlaceholderAfterSignOff = SmartPromptBuilder.stripUnspokenFraming("[u] \n\nBest regards\n[Your Name]", source: "")
        #expect(singlePlaceholderAfterSignOff == "[u] ")
        #expect(SmartPromptBuilder.stripUnspokenFraming(singlePlaceholderAfterSignOff, source: "") == "[u] ")
        #expect(SmartPromptBuilder.stripUnspokenFraming("Hi,\nSubject: Update\nBody", source: "") == "Body")
    }

    @Test("An unspoken Subject line is removed; a spoken one is kept")
    func unspokenSubjectIsRemoved() {
        let email = "Subject: Correction Required on Invoice\n\nDear Arjun,\n\nPlease resend the invoice."
        #expect(SmartPromptBuilder.stripUnspokenSubject(email, source: "hey arjun please resend the invoice")
            == "Dear Arjun,\n\nPlease resend the invoice.")
        #expect(SmartPromptBuilder.stripUnspokenSubject(email, source: "email arjun, subject correction required") == email)
        #expect(SmartPromptBuilder.stripUnspokenSubject("Subject: only line", source: "x") == "Subject: only line")
    }

    @Test("A spoken sign-off is kept")
    func spokenSignOffIsKept() {
        let email = "Hi Arjun,\n\nCan we talk Thursday?\n\nBest,\nKiran"
        #expect(SmartPromptBuilder.stripUnspokenSignOff(email, source: "hi arjun can we talk thursday best kiran") == email)
        let thanks = "Please let the sales team know.\n\nThanks"
        #expect(SmartPromptBuilder.stripUnspokenSignOff(thanks, source: "ask her to let the sales team know. Thanks") == thanks)
        let body = "Thanks for the update.\nBest regards from the team are in the doc."
        #expect(SmartPromptBuilder.stripUnspokenSignOff(body, source: "thanks for the update") == body)
    }
}

@Suite("Enhance and rewrite findings")
struct EnhanceRewriteFindingsTests {
    @Test("Follow-up speech with no words, such as noise heard as \"3\", is ignored")
    func noiseFollowUpIsIgnored() {
        #expect(!AppState.isMeaningfulFollowUp("3"))
        #expect(!AppState.isMeaningfulFollowUp("  . "))
        #expect(AppState.isMeaningfulFollowUp("shorter"))
        #expect(AppState.isMeaningfulFollowUp("make it 3 bullets"))
    }

    @Test("Rewriting a Studio transcript does not name Svaram Studio as the target app")
    func studioIsNotATargetApp() {
        let instruction = SmartPromptBuilder.buildTextTransformSystemInstruction(
            targetMode: .structuredPrompt, customSystemInstruction: "",
            appContext: .studio, dictionaryTerms: []
        )
        #expect(!instruction.contains("Target Application Context: Svaram Studio"))
    }
}

@Suite("Vocabulary findings")
struct VocabularyFindingsTests {
    @Test("A term that differs only in letter case is not added twice")
    func caseOnlyDuplicateIsRejected() {
        #expect(DictionaryStore.canInsert("svaram", existing: ["Svaram"]) == nil)
        #expect(DictionaryStore.canInsert("  SVARAM ", existing: ["Svaram"]) == nil)
        #expect(DictionaryStore.canInsert("Supabase", existing: ["Svaram"]) == "Supabase")
    }
}

@Suite("Retry timing findings")
struct RetryTimingFindingsTests {
    @Test("A rate-limited request waits longer before its one retry")
    func rateLimitBacksOffLonger() {
        #expect(GeminiService.retryDelaySeconds(for: GeminiServiceError.apiError(429, "Too many requests")) >= 2.0)
        #expect(GeminiService.retryDelaySeconds(for: URLError(.timedOut)) == GeminiService.transientRetryDelaySeconds)
    }
}

@Suite("Output cleanup findings")
struct OutputCleanupFindingsTests {
    @Test("Doubled list markers and a dash glued to a colon are cleaned up")
    func doubledMarkersAreCleaned() {
        #expect(SmartPromptBuilder.normalizeListMarkers("Proposal\n\n- • Offline: yes\n- • Sync: later")
            == "Proposal\n\n- Offline: yes\n- Sync: later")
        #expect(SmartPromptBuilder.normalizeListMarkers("the following requirements:-\n- Hero section")
            == "the following requirements:\n- Hero section")
        #expect(SmartPromptBuilder.normalizeListMarkers("Range 5-10: fine\n- item") == "Range 5-10: fine\n- item")
    }

    @Test("A bare greeting the speaker never said is removed; a spoken one is kept")
    func unspokenBareGreetingIsRemoved() {
        let text = "Hi,\n\nWe won't be able to meet the deadline."
        #expect(SmartPromptBuilder.stripUnspokenFraming(text, source: "we can't make the deadline") == "We won't be able to meet the deadline.")
        #expect(SmartPromptBuilder.stripUnspokenFraming(text, source: "hi, we can't make the deadline") == text)
        let named = "Hi Arjun,\n\nPlease resend."
        #expect(SmartPromptBuilder.stripUnspokenFraming(named, source: "hey arjun please resend") == named)
    }

    @Test("A chat message keeps its greeting on the first line")
    func chatGreetingIsJoined() {
        #expect(SmartPromptBuilder.joinChatGreeting("Hey Rahul,\n\nCan you push the build tonight?", decision: "Chat Message")
            == "Hey Rahul, can you push the build tonight?")
        #expect(SmartPromptBuilder.joinChatGreeting("Hi Priya,\n\nThe launch moved.", decision: "Executive Email")
            == "Hi Priya,\n\nThe launch moved.")
        #expect(SmartPromptBuilder.joinChatGreeting("Hey team,\n\nQA starts now.", decision: "Chat Message")
            == "Hey team,\nQA starts now.")
    }
}
