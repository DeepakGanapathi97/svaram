import Foundation
import Security
import Testing
import SvaramCore

@Suite(.serialized)
struct AppStateAndStoresTests {
    @Test("Isolated Keychain save, load & delete roundtrip")
    func keychainRoundtrip() {
        let service = "com.deepakganapathi.svaram.tests.\(UUID().uuidString)"
        let account = "test_key"

        func deleteTestKey() {
            let query: [String: Any] = [
                kSecClass as String: kSecClassGenericPassword,
                kSecAttrService as String: service,
                kSecAttrAccount as String: account
            ]
            SecItemDelete(query as CFDictionary)
        }
        defer { deleteTestKey() }

        let apiKey = "AIzaSy_TEST_VERIFICATION_KEY_2026"
        deleteTestKey()
        let addQuery: [String: Any] = [
            kSecClass as String: kSecClassGenericPassword,
            kSecAttrService as String: service,
            kSecAttrAccount as String: account,
            kSecValueData as String: Data(apiKey.utf8),
            kSecAttrAccessible as String: kSecAttrAccessibleAfterFirstUnlock
        ]
        #expect(SecItemAdd(addQuery as CFDictionary, nil) == errSecSuccess)

        let loadQuery: [String: Any] = [
            kSecClass as String: kSecClassGenericPassword,
            kSecAttrService as String: service,
            kSecAttrAccount as String: account,
            kSecReturnData as String: true,
            kSecMatchLimit as String: kSecMatchLimitOne
        ]
        var item: CFTypeRef?
        let status = SecItemCopyMatching(loadQuery as CFDictionary, &item)
        let loaded = (status == errSecSuccess) ? (item as? Data).flatMap { String(data: $0, encoding: .utf8) } : nil
        #expect(loaded == apiKey)

        deleteTestKey()
        var missingItem: CFTypeRef?
        #expect(SecItemCopyMatching(loadQuery as CFDictionary, &missingItem) != errSecSuccess)
    }

    @Test("Legacy svara.* to svaram.* UserDefaults migration preserves values and removes old keys")
    func legacyPreferencesMigration() {
        let suiteName = "com.deepakganapathi.svaram.migration.\(UUID().uuidString)"
        let defaults = UserDefaults(suiteName: suiteName)!
        defer { defaults.removePersistentDomain(forName: suiteName) }

        defaults.set(OutputMode.polish.rawValue, forKey: "svara.selectedMode")
        defaults.set(HotkeyOption.fnGlobe.rawValue, forKey: "svara.selectedHotkey")
        defaults.set(false, forKey: "svara.autoPaste")

        PreferencesKeys.migrateLegacyKeysIfNeeded(in: defaults)

        #expect(defaults.string(forKey: PreferencesKeys.selectedMode) == OutputMode.polish.rawValue)
        #expect(defaults.string(forKey: PreferencesKeys.selectedHotkey) == HotkeyOption.fnGlobe.rawValue)
        #expect(defaults.object(forKey: PreferencesKeys.autoPaste) as? Bool == false)
        #expect(defaults.object(forKey: "svara.selectedMode") == nil)
        #expect(defaults.object(forKey: "svara.selectedHotkey") == nil)
        #expect(defaults.object(forKey: "svara.autoPaste") == nil)
    }

    @Test("Isolated AppState settings persistence, BUG-01/BUG-03 sync & navigation triggers")
    @MainActor
    func isolatedSettingsAndPersistence() async throws {
        let suite = "com.deepakganapathi.svaram.settings.\(UUID().uuidString)"
        let storageDir = FileManager.default.temporaryDirectory.appendingPathComponent("svaram_settings_\(UUID().uuidString)", isDirectory: true)
        defer {
            UserDefaults(suiteName: suite)?.removePersistentDomain(forName: suite)
            try? FileManager.default.removeItem(at: storageDir)
        }

        try await withIsolatedAppState(
            preseedDefaults: { d in
                d.set(true, forKey: "svara.skipPolishing")
                d.set("AIzaLegacyKey", forKey: "svara.apiKey")
                d.set(false, forKey: "svara.enableDynamicPersona")
                d.set(false, forKey: "svara.includeCursorContext")
            },
            reuseSuite: suite,
            reuseStorageDir: storageDir,
            cleanup: false
        ) { state, defaults, _ in
            #expect(defaults.object(forKey: "svara.skipPolishing") == nil)
            #expect(defaults.object(forKey: "svara.isSmartContextualPolishingEnabled") == nil)
            #expect(defaults.object(forKey: "svara.useCustomModelId") == nil)
            #expect(defaults.object(forKey: "svara.apiKey") == nil)
            #expect(defaults.object(forKey: "svara.enableDynamicPersona") == nil)
            #expect(defaults.object(forKey: "svara.includeCursorContext") == nil)

            #expect(state.selectedMode == .smartContextual)
            #expect(state.editingMode == .smartContextual)
            #expect(state.effectiveModelId == "gemini-3.5-flash-lite")
            #expect(state.hotkeyService.selectedHotkey == .rightOption)

            state.isStylePresetsExpanded = true
            state.isPromptEditorExpanded = true
            for mode in OutputMode.allCases {
                state.selectedMode = mode
                #expect(state.editingMode == mode)
                #expect(state.draftInstructionText == state.instruction(for: mode))
                if mode == .direct || mode == .smartContextual {
                    #expect(!state.isStylePresetsExpanded && !state.isPromptEditorExpanded)
                }
            }

            state.selectedMode = .structuredPrompt
            state.setPreset(PromptStructurePreset.fullTechnicalSpec.rawValue, for: .structuredPrompt)
            #expect(state.promptStructurePreset == .fullTechnicalSpec)
            #expect(state.selectedPresetId(for: .structuredPrompt) == PromptStructurePreset.fullTechnicalSpec.rawValue)

            state.setInstruction("Custom CEO instruction", for: .formal)
            #expect(state.selectedPresetId(for: .formal) == "custom_template")
            #expect(state.instruction(for: .formal) == "Custom CEO instruction")

            state.resetInstruction(for: .formal)
            #expect(state.selectedPresetId(for: .formal) == (ModeStylePreset.presets(for: .formal).first?.id ?? "default"))
            #expect(state.customPrompts[OutputMode.formal.rawValue] == nil)

            state.selectedHotkey = .fnGlobe
            state.autoPasteIntoActiveApp = false
            state.restoreClipboardAfterPaste = true
            state.showFloatingPill = false
            state.historyRetention = .thirtyDays
            state.selectedCurrency = .usd
            state.usdToInrRate = 88.25
            defaults.set(Date().timeIntervalSince1970, forKey: PreferencesKeys.lastExchangeRateFetchTime)
            state.refreshExchangeRate(force: false)
            #expect(!state.isFetchingExchangeRate)
            #expect((state.exchangeRateFetchStatus ?? "").contains("Updated today"))

            state.setInstruction("Persisted custom formal instruction", for: .formal)
            #expect(state.addDictionaryTerm("TestBrandX"))
            state.selectedMode = .polish

            state.navigateToShortcutSettings()
            #expect(state.selectedTab == .preferences)
            #expect(state.scrollToShortcutSettingsTrigger == 1)

            state.flushStorageForTesting()
        }

        try await withIsolatedAppState(
            reuseSuite: suite,
            reuseStorageDir: storageDir,
            cleanup: false
        ) { state2, _, _ in
            #expect(state2.selectedMode == .polish)
            #expect(state2.selectedHotkey == .fnGlobe)
            #expect(state2.hotkeyService.selectedHotkey == .fnGlobe)
            #expect(!state2.autoPasteIntoActiveApp)
            #expect(state2.restoreClipboardAfterPaste)
            #expect(!state2.showFloatingPill)
            #expect(state2.historyRetention == .thirtyDays)
            #expect(state2.selectedCurrency == .usd)
            #expect(state2.usdToInrRate == 88.25)
            #expect(state2.promptStructurePreset == .fullTechnicalSpec)
            #expect(state2.selectedPresetId(for: .formal) == "custom_template")
            #expect(state2.instruction(for: .formal) == "Persisted custom formal instruction")
            #expect(state2.dictionaryTerms.contains("TestBrandX"))
        }
    }

    @Test("History lifecycle, zero-resurrection (BUG-08), Direct path variants, Quick Compose & missing-key guards")
    @MainActor
    func historyLifecycleQuickComposeAndDirectCopy() async throws {
        let suite = "com.deepakganapathi.svaram.history.\(UUID().uuidString)"
        let storageDir = FileManager.default.temporaryDirectory.appendingPathComponent("svaram_history_\(UUID().uuidString)", isDirectory: true)
        defer {
            UserDefaults(suiteName: suite)?.removePersistentDomain(forName: suite)
            try? FileManager.default.removeItem(at: storageDir)
        }

        try await withIsolatedAppState(reuseSuite: suite, reuseStorageDir: storageDir, cleanup: false) { state, _, _ in
            #expect(state.history.count == 5)
            state.clearHistory()
            #expect(state.history.isEmpty)
            state.flushStorageForTesting()
        }

        try await withIsolatedAppState(reuseSuite: suite, reuseStorageDir: storageDir, cleanup: false) { stateReloaded, _, _ in
            #expect(stateReloaded.history.isEmpty)

            let rec = DictationRecord(
                durationSeconds: 12.0,
                activeMode: .smartContextual,
                modelId: GeminiService.transcriptionModelId,
                targetAppName: "Slack",
                originalTranscript: "hey team lets ship at 4pm",
                structuredOutput: "Hey team, let's ship at 4:00 PM.",
                latencyMs: 320
            )
            stateReloaded.prependHistory(rec)
            #expect(stateReloaded.history.count == 1)

            // Missing-key fast-fail across transform, Studio, voice start, and verification
            stateReloaded.replaceApiKey()
            AppStateMockURLProtocol.reset { _ in
                Issue.record("Unexpected request without API key")
                return (500, Data())
            }
            stateReloaded.selectOrGenerateVariant(for: rec.id, mode: .formal)
            try? await Task.sleep(nanoseconds: 50_000_000)
            #expect(!stateReloaded.isTransformingRecord(rec.id))
            #expect(stateReloaded.history[0].activeMode == .smartContextual)
            #expect(stateReloaded.pillState == .error(GeminiServiceError.missingApiKey.localizedDescription))
            #expect(!stateReloaded.canRetryLastDictation)
            #expect(!stateReloaded.isApiKeySaved)
            #expect(AppStateMockURLProtocol.recordedRequests().isEmpty)

            // Consumer error copy validation
            let userFacingStrings = [
                GeminiServiceError.missingApiKey.localizedDescription,
                GeminiServiceError.apiError(503, "Service busy").localizedDescription,
                GeminiServiceError.emptyModelOutput.localizedDescription
            ]
            #expect(GeminiServiceError.missingApiKey.localizedDescription == "Add a Gemini API key in Preferences")
            let forbiddenJargon = ["proxy", "byok", "models available", "optional key"]
            for text in userFacingStrings {
                #expect(!text.isEmpty)
                for term in forbiddenJargon {
                    #expect(!text.localizedCaseInsensitiveContains(term))
                }
            }

            stateReloaded.verifyAndSaveApiKey()
            #expect(stateReloaded.apiKeyVerificationState == .invalid(GeminiServiceError.missingApiKey.localizedDescription))
            #expect(!stateReloaded.isApiKeySaved)
            #expect(AppStateMockURLProtocol.recordedRequests().isEmpty)

            // Direct variant switching works locally without a key
            stateReloaded.selectOrGenerateVariant(for: rec.id, mode: .direct)
            #expect(stateReloaded.history[0].activeMode == .direct)
            #expect(stateReloaded.history[0].displayedText == "hey team lets ship at 4pm")

            AppStateMockURLProtocol.reset { req in
                #expect(req.url?.host == "generativelanguage.googleapis.com")
                #expect(req.value(forHTTPHeaderField: "x-goog-api-key") == "AIzaMockVerifyKey")
                #expect(req.value(forHTTPHeaderField: "X-Svaram-Client-Key") == nil)
                return (200, Data(#"{"models":[{"name":"models/gemini-3.5-flash-lite"}]}"#.utf8))
            }
            stateReloaded.apiKey = "AIzaMockVerifyKey"
            stateReloaded.verifyAndSaveApiKey()
            await waitUntil { stateReloaded.apiKeyVerificationState == .valid(1) }
            #expect(stateReloaded.isApiKeySaved)

            AppStateMockURLProtocol.reset { _ in
                let errBody = try! JSONSerialization.data(withJSONObject: ["error": ["message": "Rate limit"]])
                return (429, errBody)
            }
            stateReloaded.selectOrGenerateVariant(for: rec.id, mode: .formal)
            await waitUntil { !stateReloaded.isTransformingRecord(rec.id) }
            #expect(stateReloaded.history[0].activeMode == .direct)

            let usageBefore = stateReloaded.usageHistory.count
            AppStateMockURLProtocol.reset { req in
                #expect(req.url?.host == "generativelanguage.googleapis.com")
                #expect(req.value(forHTTPHeaderField: "x-goog-api-key") == "AIzaMockVerifyKey")
                #expect(req.value(forHTTPHeaderField: "X-Svaram-Client-Key") == nil)
                return (200, makeGeminiCandidateJSON(text: "Dear Team,\n\nWe plan to ship at 4:00 PM."))
            }
            stateReloaded.selectOrGenerateVariant(for: rec.id, mode: .formal)
            await waitUntil { !stateReloaded.isTransformingRecord(rec.id) }
            #expect(stateReloaded.history[0].activeMode == .formal)
            #expect(stateReloaded.history[0].displayedText == "Dear Team,\n\nWe plan to ship at 4:00 PM.")
            #expect(stateReloaded.usageHistory.count == usageBefore + 1)

            stateReloaded.toggleShowOriginal(for: rec.id)
            #expect(stateReloaded.history[0].isShowingOriginal && stateReloaded.history[0].displayedText == "hey team lets ship at 4pm")
            stateReloaded.toggleShowOriginal(for: rec.id)
            #expect(!stateReloaded.history[0].isShowingOriginal)

            // Quick compose with star sanitization & secure-field protection
            AppStateMockURLProtocol.reset { req in
                #expect(req.url?.host == "generativelanguage.googleapis.com")
                #expect(req.value(forHTTPHeaderField: "x-goog-api-key") == "AIzaMockVerifyKey")
                #expect(req.value(forHTTPHeaderField: "X-Svaram-Client-Key") == nil)
                let json = #"{"original_transcript":"fix login timeout bug","decision":"Structured Prompt","formatted_text":"**Context & Goal:** Fix login timeout bug."}"#
                return (200, makeGeminiCandidateJSON(text: json, promptTokens: 210, candidateTokens: 28))
            }
            stateReloaded.selectedMode = .smartContextual
            stateReloaded.activeContext = ActiveAppContext(
                appName: "1Password",
                bundleId: "com.1password.1password",
                category: "General",
                windowTitle: "Unlock Vault",
                selectedText: "TOP_SECRET_CREDENTIAL",
                surroundingText: "MASTER_PASSWORD",
                isSecureField: true
            )
            stateReloaded.quickComposeText = "fix login timeout bug"
            stateReloaded.createCardFromQuickText()
            await waitUntil { !stateReloaded.isQuickTransforming }
            #expect(stateReloaded.history.count == 2)
            #expect(stateReloaded.history[0].displayedText == "Context & Goal: Fix login timeout bug.")
            #expect(stateReloaded.quickComposeText.isEmpty)
            let reqBody = AppStateMockURLProtocol.recordedRequests().first?.bodyJSON
            let sysPrompt = ((reqBody?["systemInstruction"] as? [String: Any])?["parts"] as? [[String: Any]])?.first?["text"] as? String ?? ""
            #expect(sysPrompt.contains("protected_secure_field_redacted"))
            #expect(!sysPrompt.contains("TOP_SECRET_CREDENTIAL"))

            let blockedCompetitor = String(data: Data(base64Encoded: "V2lzcHIgRmxvdw==")!, encoding: .utf8)!
            #expect(!stateReloaded.addDictionaryTerm(blockedCompetitor))
            #expect(!stateReloaded.addDictionaryTerm("Gemini 3.8 Flash"))
            #expect(!stateReloaded.addDictionaryTerm("   "))
            #expect(!stateReloaded.addDictionaryTerm("Svaram"))
            #expect(stateReloaded.dictionaryTerms.contains("Hinglish"))
            #expect(stateReloaded.addDictionaryTerm("CoreAudio"))
            #expect(stateReloaded.dictionaryTerms.contains("CoreAudio"))
            stateReloaded.removeDictionaryTerm("CoreAudio")
            #expect(!stateReloaded.dictionaryTerms.contains("CoreAudio"))

            stateReloaded.cancelVoiceSession()
            #expect(stateReloaded.pillState == .resting && stateReloaded.history.count == 2)

            for item in stateReloaded.history {
                stateReloaded.deleteHistoryRecord(item.id)
            }
            #expect(stateReloaded.history.isEmpty)
            stateReloaded.flushStorageForTesting()
        }

        try await withIsolatedAppState(reuseSuite: suite, reuseStorageDir: storageDir, cleanup: false) { stateFinal, _, _ in
            #expect(stateFinal.history.isEmpty)
        }
    }

    @Test("Missing Gemini key fails fast across dictation, Studio, transforms, and prewarm with zero network calls and no retry")
    @MainActor
    func missingKeyFailsFastInAppState() async throws {
        try await withIsolatedAppState { state, _, _ in
            state.showFloatingPill = true
            state.replaceApiKey()
            AppStateMockURLProtocol.reset { _ in
                Issue.record("Unexpected network request without Gemini API key")
                return (500, Data())
            }

            // 1. External dictation started without a key shows Pill error, no recording, no retry button, zero requests
            state.startVoiceSession(locked: true, target: .external)
            #expect(!state.audioService.isRecording)
            #expect(state.activeDictationTarget == .external)
            #expect(state.pillState == .error(GeminiServiceError.missingApiKey.localizedDescription))
            #expect(state.shouldShowFloatingPill)
            #expect(!state.canRetryLastDictation)

            // 2. Studio dictation started without a key shows inline error, hides Pill, no retry button
            state.startVoiceSession(locked: true, target: .studio)
            #expect(!state.audioService.isRecording)
            #expect(state.activeDictationTarget == .studio)
            #expect(state.pillState == .error(GeminiServiceError.missingApiKey.localizedDescription))
            #expect(!state.shouldShowFloatingPill)
            #expect(!state.canRetryLastDictation)

            // 3. Studio Format action without a key fails inline without network call or retry button
            state.pillState = .resting
            state.studioDraft = "format this draft without a key"
            state.selectedMode = .polish
            state.formatStudioDraft()
            try? await Task.sleep(nanoseconds: 50_000_000)
            #expect(!state.isQuickTransforming)
            #expect(state.studioDraft == "format this draft without a key")
            #expect(state.activeDictationTarget == .studio)
            #expect(!state.shouldShowFloatingPill)
            #expect(state.pillState == .error(GeminiServiceError.missingApiKey.localizedDescription))
            #expect(!state.canRetryLastDictation)

            // 4. Quick compose without a key fails fast with error and preserves input
            state.pillState = .resting
            state.quickComposeText = "quick transform without key"
            state.createCardFromQuickText()
            try? await Task.sleep(nanoseconds: 50_000_000)
            #expect(!state.isQuickTransforming)
            #expect(state.quickComposeText == "quick transform without key")
            #expect(state.pillState == .error(GeminiServiceError.missingApiKey.localizedDescription))
            #expect(!state.canRetryLastDictation)

            // 5. Captured audio arriving with no key fails without saving a retryable dictation
            let sine = (0..<32_000).map { i in Int16(9000.0 * sin(2.0 * .pi * 220.0 * Double(i) / 16_000.0)) }
            let capture = AudioCaptureResult(
                wavData: makeSyntheticWAV(samples: sine),
                duration: 2.0,
                hasDetectedSpeech: true,
                peakPower: -6,
                averagePower: -18
            )
            state.processCapturedAudio(capture, target: .external)
            await waitUntil { !state.isProcessingDictation }
            #expect(state.pillState == .error(GeminiServiceError.missingApiKey.localizedDescription))
            #expect(!state.canRetryLastDictation)

            try? await Task.sleep(nanoseconds: 50_000_000)
            #expect(AppStateMockURLProtocol.recordedRequests().isEmpty)
        }
    }

    @Test("Concurrency guards: variant cancel/defer race & quick-compose double-submit guard")
    @MainActor
    func concurrencyGuards() async throws {
        let delayedService = makeDelayedMockGeminiService()
        try await withIsolatedAppState(geminiService: delayedService) { state, _, _ in
            state.clearHistory()
            state.apiKey = "AIzaDelayedMock"
            let rec = DictationRecord(
                durationSeconds: 8.0,
                activeMode: .polish,
                modelId: GeminiService.transcriptionModelId,
                targetAppName: "Slack",
                originalTranscript: "ship release tomorrow at noon",
                structuredOutput: "Ship release tomorrow at noon.",
                latencyMs: 220
            )
            state.prependHistory(rec)

            DelayedMockGeminiURLProtocol.reset { idx, _ in
                if idx == 1 {
                    let err = try! JSONSerialization.data(withJSONObject: ["error": ["message": "Stale formal failure"]])
                    return (0.08, 500, err)
                }
                return (0.14, 200, makeGeminiCandidateJSON(text: "Ship tomorrow 12 PM."))
            }

            state.selectOrGenerateVariant(for: rec.id, mode: .formal)
            #expect(state.isTransformingRecord(rec.id))
            try? await Task.sleep(nanoseconds: 15_000_000)

            state.selectOrGenerateVariant(for: rec.id, mode: .short)
            #expect(state.isTransformingRecord(rec.id))

            try? await Task.sleep(nanoseconds: 85_000_000)
            #expect(state.isTransformingRecord(rec.id))

            await waitUntil { !state.isTransformingRecord(rec.id) }
            #expect(state.history[0].activeMode == .short)
            #expect(state.history[0].displayedText == "Ship tomorrow 12 PM.")
            let pillHasError: Bool = {
                if case .error = state.pillState { return true }
                return false
            }()
            #expect(!pillHasError)

            DelayedMockGeminiURLProtocol.reset { _, _ in
                (0.10, 200, makeGeminiCandidateJSON(text: "- Bullet should not win"))
            }
            state.selectOrGenerateVariant(for: rec.id, mode: .keyPoints)
            #expect(state.isTransformingRecord(rec.id))
            try? await Task.sleep(nanoseconds: 15_000_000)
            state.selectOrGenerateVariant(for: rec.id, mode: .direct)
            #expect(!state.isTransformingRecord(rec.id))
            #expect(state.history[0].activeMode == .direct)
            try? await Task.sleep(nanoseconds: 130_000_000)
            #expect(state.history[0].activeMode == .direct)
            #expect(state.history[0].variants[OutputMode.keyPoints.rawValue] == nil)

            DelayedMockGeminiURLProtocol.reset { _, _ in
                (0.08, 200, makeGeminiCandidateJSON(text: "Structured quick output"))
            }
            state.selectedMode = .formal
            state.quickComposeText = "quick double submit check"
            let countBefore = state.history.count
            state.createCardFromQuickText()
            state.createCardFromQuickText()
            await waitUntil { !state.isQuickTransforming }
            #expect(DelayedMockGeminiURLProtocol.recordedRequests().count == 1)
            #expect(state.history.count == countBefore + 1)
            state.flushStorageForTesting()
        }
    }

    @Test("Gemini key card lifecycle: paste, invalid key preserves field, valid verify unlocks model picker, replace & copy lint")
    @MainActor
    func geminiKeyLifecycleAndModelSelection() async throws {
        let suite = "com.deepakganapathi.svaram.keylifecycle.\(UUID().uuidString)"
        let storageDir = FileManager.default.temporaryDirectory.appendingPathComponent("svaram_keylifecycle_\(UUID().uuidString)", isDirectory: true)
        defer {
            UserDefaults(suiteName: suite)?.removePersistentDomain(forName: suite)
            try? FileManager.default.removeItem(at: storageDir)
        }

        try await withIsolatedAppState(reuseSuite: suite, reuseStorageDir: storageDir, cleanup: false) { state, _, _ in
            #expect(!state.isApiKeySaved)
            #expect(state.maskedApiKey.isEmpty)
            #expect(AppState.geminiApiKeyPortalURL.absoluteString == "https://aistudio.google.com/apikey")

            // Copy lint on Gemini key card strings
            let cardStrings = [AppState.geminiKeyTitle, AppState.geminiKeySubtitle, AppState.geminiKeyReadyStatus]
            let forbiddenJargon = ["proxy", "byok", "models available", "optional key", "Flash-Lite"]
            for text in cardStrings {
                #expect(!text.isEmpty)
                for term in forbiddenJargon {
                    #expect(!text.localizedCaseInsensitiveContains(term))
                }
            }
            #expect(AppState.geminiKeyTitle.contains("Gemini"))
            #expect(AppState.geminiKeyTitle.localizedCaseInsensitiveContains("API key"))

            // Paste helper reads isolated pasteboard and trims whitespace
            state.accessibilityBridge.writeTextToClipboard("  AIzaBadKey4321 \n")
            state.pasteApiKeyFromClipboard()
            #expect(state.apiKey == "AIzaBadKey4321")

            // Invalid key keeps field text so user can fix typo, and leaves isApiKeySaved false
            AppStateMockURLProtocol.reset { _ in
                let err = try! JSONSerialization.data(withJSONObject: ["error": ["message": "API key not valid"]])
                return (401, err)
            }
            state.verifyAndSaveApiKey()
            await waitUntil {
                if case .invalid = state.apiKeyVerificationState { return true }
                return false
            }
            #expect(!state.isApiKeySaved)
            #expect(state.apiKey == "AIzaBadKey4321")
            #expect(state.fetchedRemoteModels.isEmpty)

            // Valid verify populates only audio-transcription models, masks key, and allows selecting an alternate model
            AppStateMockURLProtocol.reset { _ in
                let body = try! JSONSerialization.data(withJSONObject: [
                    "models": [
                        ["name": "models/antigravity-preview-latest", "supportedGenerationMethods": ["generateContent"]],
                        ["name": "models/gemini-2.5-flash", "supportedGenerationMethods": ["generateContent"]],
                        ["name": "models/gemini-2.5-flash-preview-tts", "supportedGenerationMethods": ["generateContent"]],
                        ["name": "models/gemini-3-pro-image", "supportedGenerationMethods": ["generateContent"]],
                        ["name": "models/gemini-3.5-flash-lite", "supportedGenerationMethods": ["generateContent"]],
                        ["name": "models/text-embedding-004", "supportedGenerationMethods": ["embedContent"]]
                    ]
                ])
                return (200, body)
            }
            state.apiKey = "AIzaGoodKey9876"
            state.verifyAndSaveApiKey()
            await waitUntil { state.apiKeyVerificationState == .valid(2) }
            #expect(state.isApiKeySaved)
            #expect(state.maskedApiKey == "••••9876")
            #expect(state.fetchedRemoteModels == ["gemini-2.5-flash", "gemini-3.5-flash-lite"])
            #expect(state.selectableGeminiModels.first == "gemini-3.5-flash-lite")
            #expect(state.selectableGeminiModels.contains("gemini-2.5-flash"))
            #expect(GeminiModelInfo.displayName(for: "gemini-2.5-flash") == "Gemini 2.5 Flash")

            // Persisted non-transcription models fall back safely to default
            UserDefaults(suiteName: suite)?.set("gemini-2.5-flash-preview-tts", forKey: PreferencesKeys.selectedModelId)
            state.selectModel("gemini-2.5-flash-preview-tts")
            #expect(state.effectiveModelId == "gemini-3.5-flash-lite")

            state.selectModel("gemini-2.5-flash")
            #expect(state.selectedModelId == "gemini-2.5-flash")
            #expect(state.effectiveModelId == "gemini-2.5-flash")

            AppStateMockURLProtocol.reset { req in
                #expect(req.url?.path.contains("models/gemini-2.5-flash:") == true)
                return (200, makeGeminiCandidateJSON(text: "Formatted using 2.5 Flash."))
            }
            state.selectedMode = .formal
            state.quickComposeText = "ship update on monday"
            state.createCardFromQuickText()
            await waitUntil { !state.isQuickTransforming }
            #expect(state.history.first?.modelId == "gemini-2.5-flash")
        }

        // Reload persists selectedModelId
        try await withIsolatedAppState(reuseSuite: suite, reuseStorageDir: storageDir) { reloaded, _, _ in
            #expect(reloaded.selectedModelId == "gemini-2.5-flash")
            #expect(reloaded.effectiveModelId == "gemini-2.5-flash")

            reloaded.apiKey = "AIzaTempKey"
            reloaded.isApiKeySaved = true
            reloaded.fetchedRemoteModels = ["gemini-2.5-flash"]
            reloaded.replaceApiKey()
            #expect(reloaded.apiKey.isEmpty)
            #expect(!reloaded.isApiKeySaved)
            #expect(reloaded.maskedApiKey.isEmpty)
            #expect(reloaded.fetchedRemoteModels.isEmpty)
            #expect(reloaded.apiKeyVerificationState == .idle)
        }
    }
}
