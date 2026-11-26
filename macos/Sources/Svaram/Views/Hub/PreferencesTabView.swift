import SwiftUI
import AppKit

/// Two-column Warm Stone Preferences view placing compact API key + expanded prompt customizer on the left
/// and Usage & Cost Estimator, compact Hands-Free Shortcut integration, and History Retention on the right.
public struct PreferencesTabView: View {
    @ObservedObject public var appState: AppState
    @ObservedObject public var audioService: AudioCaptureService
    @ObservedObject public var accessibilityBridge: AccessibilityBridge

    public init(appState: AppState) {
        self.appState = appState
        self.audioService = appState.audioService
        self.accessibilityBridge = appState.accessibilityBridge
    }

    public var body: some View {
        ScrollViewReader { proxy in
            ScrollView {
                HStack(alignment: .top, spacing: 16) {
                    // Left Column: Compact Gemini API Key + Expanded Prompt Instructions Editor
                    VStack(spacing: 14) {
                        apiKeyAndEngineCard
                        promptInstructionsCard
                    }
                    .frame(maxWidth: .infinity)

                    // Right Column: Usage & Cost Estimator (Top), Compact Shortcut & Integration (Middle), History Retention (Bottom)
                    VStack(spacing: 14) {
                        usageAndCostCard
                            .id("usage_cost_estimator_section")
                        shortcutAndIntegrationCard
                            .id("hands_free_shortcut_section")
                        historyRetentionCard
                    }
                    .frame(maxWidth: .infinity)
                }
                .padding(20)
            }
            .background(SvaramTokens.bgCanvas)
            .onChange(of: appState.scrollToShortcutSettingsTrigger) { _, _ in
                DispatchQueue.main.asyncAfter(deadline: .now() + 0.08) {
                    withAnimation(.easeInOut(duration: 0.35)) {
                        proxy.scrollTo("hands_free_shortcut_section", anchor: .top)
                    }
                }
            }
            .onChange(of: appState.scrollToUsageSettingsTrigger) { _, _ in
                DispatchQueue.main.asyncAfter(deadline: .now() + 0.08) {
                    withAnimation(.easeInOut(duration: 0.35)) {
                        proxy.scrollTo("usage_cost_estimator_section", anchor: .top)
                    }
                }
            }
            .onAppear {
                if appState.draftInstructionText.isEmpty {
                    appState.editingMode = appState.selectedMode
                    appState.draftInstructionText = appState.instruction(for: appState.editingMode)
                }
                if appState.scrollToShortcutSettingsTrigger > 0 {
                    DispatchQueue.main.asyncAfter(deadline: .now() + 0.12) {
                        withAnimation(.easeInOut(duration: 0.35)) {
                            proxy.scrollTo("hands_free_shortcut_section", anchor: .top)
                        }
                    }
                } else if appState.scrollToUsageSettingsTrigger > 0 {
                    DispatchQueue.main.asyncAfter(deadline: .now() + 0.12) {
                        withAnimation(.easeInOut(duration: 0.35)) {
                            proxy.scrollTo("usage_cost_estimator_section", anchor: .top)
                        }
                    }
                }
            }
        }
    }

    // MARK: - Left Top: Compact Gemini Engine & API Routing (Managed Edge Proxy + Optional BYOK)
    private var apiKeyAndEngineCard: some View {
        VStack(alignment: .leading, spacing: 10) {
            HStack(alignment: .center) {
                VStack(alignment: .leading, spacing: 1.5) {
                    Text("Gemini Engine & API Routing")
                        .font(SvaramFonts.sans(13, weight: .bold))
                        .foregroundStyle(SvaramTokens.textPrimary)
                    Text("Works out of the box via Svaram Edge Proxy, or set an optional Keychain BYOK key.")
                        .font(SvaramFonts.sans(11, weight: .regular))
                        .foregroundStyle(SvaramTokens.textSecondary)
                }
                Spacer()
                Link("Get Optional Key ↗", destination: URL(string: "https://aistudio.google.com/app/apikey")!)
                    .font(SvaramFonts.sans(11, weight: .semibold))
                    .foregroundStyle(SvaramTokens.accentPrimary)
            }

            if appState.isApiKeySaved {
                HStack(spacing: 8) {
                    Circle()
                        .fill(SvaramTokens.statusSuccess)
                        .frame(width: 6.5, height: 6.5)

                    Text("BYOK Key Saved & Active")
                        .font(SvaramFonts.sans(11.5, weight: .semibold))
                        .foregroundStyle(SvaramTokens.textPrimary)

                    Text("••••••••••••••••")
                        .font(SvaramFonts.mono(10.5, weight: .regular))
                        .foregroundStyle(SvaramTokens.textMuted)
                        .lineLimit(1)

                    Spacer()

                    Text("Gemini 3.5 Flash-Lite")
                        .font(SvaramFonts.sans(10.5, weight: .semibold))
                        .foregroundStyle(SvaramTokens.accentAmberInk)
                        .padding(.horizontal, 8)
                        .padding(.vertical, 3)
                        .background(Capsule().fill(SvaramTokens.accentAmberWash))

                    Button {
                        appState.replaceApiKey()
                    } label: {
                        Text("Use Proxy / Edit")
                            .font(SvaramFonts.sans(11, weight: .semibold))
                            .foregroundStyle(SvaramTokens.textPrimary)
                            .padding(.horizontal, 10)
                            .padding(.vertical, 4.5)
                            .background(Capsule().fill(SvaramTokens.bgSurface))
                            .overlay(Capsule().strokeBorder(SvaramTokens.borderSubtle, lineWidth: 1))
                    }
                    .buttonStyle(.plain)
                }
                .padding(.horizontal, 10)
                .padding(.vertical, 7)
                .background(
                    RoundedRectangle(cornerRadius: 10, style: .continuous)
                        .fill(SvaramTokens.bgSurfaceSubtle)
                )
                .overlay(
                    RoundedRectangle(cornerRadius: 10, style: .continuous)
                        .strokeBorder(SvaramTokens.borderSubtle, lineWidth: 1)
                )
            } else {
                HStack(spacing: 8) {
                    Circle()
                        .fill(SvaramTokens.statusSuccess)
                        .frame(width: 6.5, height: 6.5)

                    Text("Svaram Edge Proxy Active")
                        .font(SvaramFonts.sans(11.5, weight: .semibold))
                        .foregroundStyle(SvaramTokens.textPrimary)

                    Spacer()

                    Text("Gemini 3.5 Flash-Lite")
                        .font(SvaramFonts.sans(10.5, weight: .semibold))
                        .foregroundStyle(SvaramTokens.accentAmberInk)
                        .padding(.horizontal, 8)
                        .padding(.vertical, 3)
                        .background(Capsule().fill(SvaramTokens.accentAmberWash))
                }
                .padding(.horizontal, 10)
                .padding(.vertical, 7)
                .background(
                    RoundedRectangle(cornerRadius: 10, style: .continuous)
                        .fill(SvaramTokens.bgSurfaceSubtle)
                )
                .overlay(
                    RoundedRectangle(cornerRadius: 10, style: .continuous)
                        .strokeBorder(SvaramTokens.borderSubtle, lineWidth: 1)
                )

                HStack(spacing: 6) {
                    SecureField("Optional BYOK AIzaSy... key (stored in Keychain)", text: $appState.apiKey)
                        .textFieldStyle(.plain)
                        .font(SvaramFonts.mono(11.5, weight: .regular))
                        .padding(.horizontal, 10)
                        .frame(height: 33)
                        .background(
                            RoundedRectangle(cornerRadius: 9, style: .continuous)
                                .fill(SvaramTokens.bgSurfaceSubtle)
                        )
                        .overlay(
                            RoundedRectangle(cornerRadius: 9, style: .continuous)
                                .strokeBorder(SvaramTokens.borderSubtle, lineWidth: 1)
                        )

                    Button {
                        pasteApiKeyFromClipboard()
                    } label: {
                        HStack(spacing: 4) {
                            SvaramIcon(.clipboard, size: 12, lineWidth: 1.85)
                            Text("Paste")
                                .font(SvaramFonts.sans(11, weight: .medium))
                        }
                        .foregroundStyle(SvaramTokens.textPrimary)
                        .padding(.horizontal, 9)
                        .frame(height: 33)
                        .background(
                            RoundedRectangle(cornerRadius: 9, style: .continuous)
                                .fill(SvaramTokens.bgSurfaceSubtle)
                        )
                        .overlay(
                            RoundedRectangle(cornerRadius: 9, style: .continuous)
                                .strokeBorder(SvaramTokens.borderSubtle, lineWidth: 1)
                        )
                    }
                    .buttonStyle(.plain)

                    let hasDraftKey = !appState.apiKey.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty
                    Button {
                        appState.verifyAndSaveApiKey()
                    } label: {
                        HStack(spacing: 4) {
                            if appState.apiKeyVerificationState == .verifying {
                                ProgressView()
                                    .controlSize(.small)
                                    .scaleEffect(0.7)
                            }
                            Text(hasDraftKey ? "Save & Verify" : "Test Proxy")
                                .font(SvaramFonts.sans(11, weight: .semibold))
                        }
                        .foregroundStyle(SvaramTokens.bgSurface)
                        .padding(.horizontal, 12)
                        .frame(height: 33)
                        .background(Capsule().fill(SvaramTokens.textPrimary))
                    }
                    .buttonStyle(.plain)
                }
            }

            switch appState.apiKeyVerificationState {
            case .idle:
                EmptyView()
            case .verifying:
                Text("Checking Gemini connectivity...")
                    .font(SvaramFonts.sans(11, weight: .regular))
                    .foregroundStyle(SvaramTokens.textSecondary)
            case .valid(let count):
                HStack(spacing: 6) {
                    SvaramIcon(.check, size: 11.5, lineWidth: 2.2)
                    Text(appState.isApiKeySaved
                         ? "BYOK key verified (\(count) models available)."
                         : "Managed Edge Proxy ready (\(count) models available).")
                        .font(SvaramFonts.sans(11, weight: .semibold))
                }
                .foregroundStyle(SvaramTokens.statusSuccess)
            case .invalid(let err):
                HStack(spacing: 6) {
                    SvaramIcon(.alert, size: 11.5, lineWidth: 2.0)
                    Text(err)
                        .font(SvaramFonts.sans(11, weight: .medium))
                }
                .foregroundStyle(SvaramTokens.statusError)
            }
        }
        .padding(15)
        .background(
            RoundedRectangle(cornerRadius: SvaramTokens.cardRadius, style: .continuous)
                .fill(SvaramTokens.bgSurface)
        )
        .overlay(
            RoundedRectangle(cornerRadius: SvaramTokens.cardRadius, style: .continuous)
                .strokeBorder(SvaramTokens.borderSubtle, lineWidth: 1)
        )
    }

    // MARK: - Left Card: Output Modes, Inline Presets & Collapsible Prompt Editor
    private var promptInstructionsCard: some View {
        let mode = appState.editingMode
        let presets = ModeStylePreset.presets(for: mode)
        let builtInPresets = presets.filter { $0.id != "custom_template" }
        let activePreset = appState.activePreset(for: mode)
        let isEditingStudioActive = (mode == appState.selectedMode)
        let isModified = (appState.selectedPresetId(for: mode) == "custom_template")
        let draftWords = appState.draftInstructionText.split(whereSeparator: { $0.isWhitespace || $0.isNewline }).count
        let rulesStatusBadge = isModified
            ? "Custom · \(draftWords)w"
            : (mode == .direct ? "0 rewrite tokens" : "Default · \(draftWords)w")

        return VStack(alignment: .leading, spacing: 12) {
            // 1. Always-Visible Card Header & Active Studio Badge
            HStack(alignment: .center, spacing: 8) {
                VStack(alignment: .leading, spacing: 2) {
                    Text("Output Modes & Prompt Style")
                        .font(SvaramFonts.sans(13.5, weight: .bold))
                        .foregroundStyle(SvaramTokens.textPrimary)
                    Text("Switch modes and presets right here; expand prompt rules below only to customize.")
                        .font(SvaramFonts.sans(11.5, weight: .regular))
                        .foregroundStyle(SvaramTokens.textSecondary)
                        .lineLimit(2)
                }

                Spacer(minLength: 8)

                if isEditingStudioActive {
                    HStack(spacing: 5) {
                        Circle()
                            .fill(SvaramTokens.statusSuccess)
                            .frame(width: 6, height: 6)
                        Text("Active in Studio")
                            .font(SvaramFonts.sans(10.5, weight: .semibold))
                            .foregroundStyle(SvaramTokens.statusSuccess)
                    }
                    .padding(.horizontal, 9)
                    .padding(.vertical, 4)
                    .background(Capsule().fill(SvaramTokens.statusSuccessWash))
                } else {
                    Button {
                        appState.selectedMode = mode
                    } label: {
                        Text("Set as Active Mode")
                            .font(SvaramFonts.sans(10.5, weight: .semibold))
                            .foregroundStyle(SvaramTokens.accentAmberInk)
                            .padding(.horizontal, 9)
                            .padding(.vertical, 4)
                            .background(Capsule().fill(SvaramTokens.accentAmberWash))
                    }
                    .buttonStyle(.plain)
                }
            }

            // 2. Always-Visible 8-Mode Selector Grid
            SvaramWrapLayout(spacing: 6, lineSpacing: 6) {
                ForEach(OutputMode.allCases) { item in
                    let isEditing = (appState.editingMode == item)
                    let isActiveStudio = (appState.selectedMode == item)
                    Button {
                        appState.editingMode = item
                        appState.draftInstructionText = appState.instruction(for: item)
                    } label: {
                        HStack(spacing: 5.5) {
                            SvaramIcon(.named(item.svaramIconName), size: 12.5, lineWidth: 1.85)
                                .foregroundStyle(isEditing ? SvaramTokens.accentAmber : SvaramTokens.textSecondary)

                            Text(item.title)
                                .font(SvaramFonts.sans(11.5, weight: isEditing ? .semibold : .medium))
                                .foregroundStyle(isEditing ? SvaramTokens.bgSurface : SvaramTokens.textPrimary)

                            if isActiveStudio {
                                Circle()
                                    .fill(isEditing ? SvaramTokens.accentAmber : SvaramTokens.statusSuccess)
                                    .frame(width: 5, height: 5)
                            }
                        }
                        .padding(.horizontal, 10)
                        .padding(.vertical, 6)
                        .background(
                            RoundedRectangle(cornerRadius: 9, style: .continuous)
                                .fill(isEditing ? SvaramTokens.textPrimary : SvaramTokens.bgSurfaceSubtle)
                        )
                        .overlay(
                            RoundedRectangle(cornerRadius: 9, style: .continuous)
                                .strokeBorder(isEditing ? SvaramTokens.textPrimary : SvaramTokens.borderSubtle, lineWidth: 1)
                        )
                    }
                    .buttonStyle(.plain)
                }
            }

            Divider()
                .overlay(SvaramTokens.borderSubtle.opacity(0.75))

            // 3. Always-Visible Mode Overview & One-Click Inline Presets (No Dropdown Menu)
            VStack(alignment: .leading, spacing: 8) {
                HStack(alignment: .center, spacing: 8) {
                    Text(mode.title)
                        .font(SvaramFonts.sans(12.5, weight: .bold))
                        .foregroundStyle(SvaramTokens.textPrimary)

                    if let badge = activePreset?.badge, !badge.isEmpty {
                        Text(badge)
                            .font(SvaramFonts.mono(10, weight: .semibold))
                            .foregroundStyle(SvaramTokens.accentAmberInk)
                            .padding(.horizontal, 7)
                            .padding(.vertical, 2)
                            .background(Capsule().fill(SvaramTokens.accentAmberWash))
                    }
                }

                Text(activePreset?.subtitle.isEmpty == false ? (activePreset?.subtitle ?? mode.summary) : mode.summary)
                    .font(SvaramFonts.sans(11.5, weight: .regular))
                    .foregroundStyle(SvaramTokens.textSecondary)
                    .fixedSize(horizontal: false, vertical: true)

                if builtInPresets.count > 1 {
                    SvaramWrapLayout(spacing: 6, lineSpacing: 6) {
                        ForEach(builtInPresets) { preset in
                            let isSelectedPreset = (!isModified && preset.id == activePreset?.id)
                            Button {
                                appState.setPreset(preset.id, for: mode)
                            } label: {
                                Text(shortName(preset.title))
                                    .font(SvaramFonts.sans(11, weight: isSelectedPreset ? .semibold : .medium))
                                    .foregroundStyle(isSelectedPreset ? SvaramTokens.accentAmberInk : SvaramTokens.textSecondary)
                                    .padding(.horizontal, 9.5)
                                    .padding(.vertical, 4.5)
                                    .background(
                                        Capsule()
                                            .fill(isSelectedPreset ? SvaramTokens.accentAmberWash : SvaramTokens.bgSurfaceSubtle)
                                    )
                                    .overlay(
                                        Capsule()
                                            .strokeBorder(
                                                isSelectedPreset ? SvaramTokens.accentPrimary.opacity(0.45) : SvaramTokens.borderSubtle,
                                                lineWidth: 1
                                            )
                                    )
                            }
                            .buttonStyle(.plain)
                        }
                    }
                    .padding(.top, 2)
                }
            }

            Divider()
                .overlay(SvaramTokens.borderSubtle.opacity(0.75))

            // 4. Collapsible Prompt Customization Section (Second Screenshot Place)
            Button {
                withAnimation(.easeInOut(duration: 0.2)) {
                    appState.isPromptEditorExpanded.toggle()
                }
            } label: {
                HStack(alignment: .center, spacing: 10) {
                    VStack(alignment: .leading, spacing: 1.5) {
                        Text(mode == .direct ? "Verbatim Pipeline Details" : "Customize Prompt Instructions")
                            .font(SvaramFonts.sans(12, weight: .bold))
                            .foregroundStyle(SvaramTokens.textPrimary)
                        Text(
                            mode == .direct
                            ? "Inspect temperature & zero-rewrite configuration."
                            : (appState.isPromptEditorExpanded
                                ? "Edit system rules below and Save Format, or Reset to Default."
                                : "Optional customization for this mode's prompt rules & defaults.")
                        )
                            .font(SvaramFonts.sans(11, weight: .regular))
                            .foregroundStyle(SvaramTokens.textSecondary)
                            .lineLimit(1)
                    }

                    Spacer(minLength: 8)

                    HStack(spacing: 6) {
                        Text(rulesStatusBadge)
                            .font(SvaramFonts.mono(10, weight: .semibold))
                            .foregroundStyle(isModified ? SvaramTokens.accentAmberInk : SvaramTokens.textSecondary)
                            .padding(.horizontal, 7.5)
                            .padding(.vertical, 3)
                            .background(
                                Capsule()
                                    .fill(isModified ? SvaramTokens.accentAmberWash : SvaramTokens.bgSurfaceSubtle)
                            )

                        SvaramIcon(.chevronDown, size: 11.5, lineWidth: 2.0)
                            .foregroundStyle(SvaramTokens.textSecondary)
                            .rotationEffect(.degrees(appState.isPromptEditorExpanded ? 180 : 0))
                            .frame(width: 22, height: 22)
                            .background(Circle().fill(SvaramTokens.bgSurfaceSubtle))
                            .overlay(Circle().strokeBorder(SvaramTokens.borderSubtle, lineWidth: 1))
                    }
                }
                .contentShape(Rectangle())
            }
            .buttonStyle(.plain)

            if appState.isPromptEditorExpanded {
                if mode == .direct {
                    VStack(alignment: .leading, spacing: 10) {
                        Text("Verbatim Audio Pipeline")
                            .font(SvaramFonts.sans(12, weight: .semibold))
                            .foregroundStyle(SvaramTokens.textPrimary)

                        Text("Direct Transcript streams raw spoken speech directly from Gemini 3.5 Flash-Lite at temperature 0.0 without prompt rewriting, role injection, or formatting passes.")
                            .font(SvaramFonts.sans(12, weight: .regular))
                            .foregroundStyle(SvaramTokens.textSecondary)
                            .lineSpacing(3)

                        HStack(spacing: 12) {
                            telemetryChip(label: "TEMPERATURE", value: "0.0")
                            telemetryChip(label: "REWRITE OVERHEAD", value: "0 tokens")
                            telemetryChip(label: "SELF-CORRECTIONS", value: "Raw speech")
                        }
                    }
                    .padding(14)
                    .frame(maxWidth: .infinity, alignment: .topLeading)
                    .background(
                        RoundedRectangle(cornerRadius: SvaramTokens.controlRadius, style: .continuous)
                            .fill(SvaramTokens.bgSurfaceSubtle)
                    )
                    .overlay(
                        RoundedRectangle(cornerRadius: SvaramTokens.controlRadius, style: .continuous)
                            .strokeBorder(SvaramTokens.borderSubtle, lineWidth: 1)
                    )
                } else {
                    TextEditor(text: $appState.draftInstructionText)
                        .font(SvaramFonts.mono(11.5, weight: .regular))
                        .foregroundStyle(SvaramTokens.textPrimary)
                        .scrollContentBackground(.hidden)
                        .padding(10)
                        .frame(minHeight: 142, maxHeight: 200)
                        .background(
                            RoundedRectangle(cornerRadius: SvaramTokens.controlRadius, style: .continuous)
                                .fill(SvaramTokens.bgSurfaceSubtle)
                        )
                        .overlay(
                            RoundedRectangle(cornerRadius: SvaramTokens.controlRadius, style: .continuous)
                                .strokeBorder(SvaramTokens.borderSubtle, lineWidth: 1)
                        )

                    if let example = activePreset?.previewExample, !example.isEmpty {
                        VStack(alignment: .leading, spacing: 3) {
                            Text("EXPECTED OUTPUT SHAPE")
                                .font(SvaramFonts.mono(9.5, weight: .bold))
                                .tracking(0.5)
                                .foregroundStyle(SvaramTokens.textMuted)
                            Text(example)
                                .font(SvaramFonts.mono(10.5, weight: .regular))
                                .foregroundStyle(SvaramTokens.textSecondary)
                                .lineLimit(3)
                                .fixedSize(horizontal: false, vertical: true)
                        }
                        .padding(10)
                        .frame(maxWidth: .infinity, alignment: .leading)
                        .background(
                            RoundedRectangle(cornerRadius: 10, style: .continuous)
                                .fill(SvaramTokens.bgCanvas.opacity(0.65))
                        )
                    }

                    HStack(spacing: 8) {
                        Text("\(appState.draftInstructionText.count) chars · \(draftWords) words\(isModified ? " · Custom" : "")")
                            .font(SvaramFonts.mono(10.5, weight: .medium))
                            .foregroundStyle(SvaramTokens.textMuted)

                        Spacer()

                        Button {
                            appState.resetInstruction(for: mode)
                        } label: {
                            Text("Reset to Default")
                                .font(SvaramFonts.sans(11.5, weight: .medium))
                                .foregroundStyle(SvaramTokens.textSecondary)
                                .padding(.horizontal, 11)
                                .padding(.vertical, 5.5)
                                .background(Capsule().fill(SvaramTokens.bgSurfaceSubtle))
                                .overlay(Capsule().strokeBorder(SvaramTokens.borderSubtle, lineWidth: 1))
                        }
                        .buttonStyle(.plain)

                        Button {
                            appState.setInstruction(appState.draftInstructionText, for: mode)
                        } label: {
                            Text("Save Format")
                                .font(SvaramFonts.sans(11.5, weight: .semibold))
                                .foregroundStyle(SvaramTokens.textOnAccent)
                                .padding(.horizontal, 13)
                                .padding(.vertical, 5.5)
                                .background(Capsule().fill(SvaramTokens.accentAmber))
                        }
                        .buttonStyle(.plain)
                    }
                }
            }
        }
        .padding(16)
        .background(
            RoundedRectangle(cornerRadius: SvaramTokens.cardRadius, style: .continuous)
                .fill(SvaramTokens.bgSurface)
        )
        .overlay(
            RoundedRectangle(cornerRadius: SvaramTokens.cardRadius, style: .continuous)
                .strokeBorder(SvaramTokens.borderSubtle, lineWidth: 1)
        )
    }

    private func telemetryChip(label: String, value: String) -> some View {
        VStack(alignment: .leading, spacing: 2) {
            Text(label)
                .font(SvaramFonts.mono(9, weight: .bold))
                .foregroundStyle(SvaramTokens.textMuted)
            Text(value)
                .font(SvaramFonts.mono(11, weight: .semibold))
                .foregroundStyle(SvaramTokens.textPrimary)
        }
        .padding(.horizontal, 10)
        .padding(.vertical, 6)
        .background(
            RoundedRectangle(cornerRadius: 8, style: .continuous)
                .fill(SvaramTokens.bgSurface)
        )
        .overlay(
            RoundedRectangle(cornerRadius: 8, style: .continuous)
                .strokeBorder(SvaramTokens.borderSubtle, lineWidth: 1)
        )
    }

    // MARK: - Right Top: Usage & Cost Estimator
    private var usageAndCostCard: some View {
        let tot = appState.totalUsage
        let today = appState.todayUsage
        let curr = appState.selectedCurrency
        let rate = appState.usdToInrRate

        return VStack(alignment: .leading, spacing: 10) {
            HStack(alignment: .top) {
                VStack(alignment: .leading, spacing: 2) {
                    Text("Usage & Cost Estimator")
                        .font(SvaramFonts.sans(13, weight: .bold))
                        .foregroundStyle(SvaramTokens.textPrimary)

                    HStack(spacing: 6) {
                        let regionPrefix = UsageCurrency.isDeviceInIndia ? "Auto-Detected: India (en_IN) · " : ""
                        Text(curr == .inr ? "\(regionPrefix)1 USD ≈ ₹\(String(format: "%.2f", rate)) INR" : "Estimated Gemini 3.5 Flash-Lite telemetry")
                            .font(SvaramFonts.sans(11, weight: .regular))
                            .foregroundStyle(SvaramTokens.textSecondary)

                        if curr == .inr {
                            Button {
                                appState.refreshExchangeRate(force: true)
                            } label: {
                                if appState.isFetchingExchangeRate {
                                    ProgressView()
                                        .controlSize(.mini)
                                        .scaleEffect(0.6)
                                } else {
                                    SvaramIcon(.refresh, size: 11, lineWidth: 2.0)
                                        .foregroundStyle(SvaramTokens.textMuted)
                                }
                            }
                            .buttonStyle(.plain)
                            .disabled(appState.isFetchingExchangeRate)
                        }
                    }
                }

                Spacer()

                HStack(spacing: 6) {
                    HStack(spacing: 2) {
                        ForEach(UsageCurrency.allCases) { option in
                            let isSel = (appState.selectedCurrency == option)
                            Button {
                                appState.selectedCurrency = option
                            } label: {
                                Text(option.displayName)
                                    .font(SvaramFonts.mono(10.5, weight: isSel ? .semibold : .medium))
                                    .foregroundStyle(isSel ? SvaramTokens.bgSurface : SvaramTokens.textSecondary)
                                    .padding(.horizontal, 8)
                                    .padding(.vertical, 3.5)
                                    .background(Capsule().fill(isSel ? SvaramTokens.textPrimary : Color.clear))
                            }
                            .buttonStyle(.plain)
                        }
                    }
                    .padding(2.5)
                    .background(Capsule().fill(SvaramTokens.bgCanvas))
                    .overlay(Capsule().strokeBorder(SvaramTokens.borderSubtle, lineWidth: 1))

                    Button {
                        appState.resetUsage()
                    } label: {
                        Text("Reset")
                            .font(SvaramFonts.sans(10.5, weight: .semibold))
                            .foregroundStyle(SvaramTokens.statusError)
                            .padding(.horizontal, 9)
                            .padding(.vertical, 4.5)
                            .background(Capsule().fill(SvaramTokens.statusErrorWash))
                    }
                    .buttonStyle(.plain)
                }
            }

            HStack(spacing: 8) {
                statTile(
                    title: "Today (\(curr.code))",
                    value: today.formattedCost(currency: curr, usdToInrRate: rate),
                    sub: "\(today.formattedDuration) · \(today.sessionCount) runs",
                    isGreen: false
                )
                statTile(
                    title: "All-Time (\(curr.code))",
                    value: tot.formattedCost(currency: curr, usdToInrRate: rate),
                    sub: "\(tot.formattedDuration) · \(tot.sessionCount) sessions",
                    isGreen: false
                )
                statTile(
                    title: "Words & Pace",
                    value: tot.formattedWPM,
                    sub: "\(tot.formattedWords)",
                    isGreen: true
                )
            }

            HStack(spacing: 10) {
                Text("Natural speech averages ~130 to 160 WPM, about 3x faster than typing.")
                    .font(SvaramFonts.sans(10.5, weight: .regular))
                    .foregroundStyle(SvaramTokens.statusSuccess)
                    .padding(.horizontal, 10)
                    .padding(.vertical, 5.5)
                    .frame(maxWidth: .infinity, alignment: .leading)
                    .background(
                        RoundedRectangle(cornerRadius: 8, style: .continuous)
                            .fill(SvaramTokens.statusSuccessWash.opacity(0.65))
                    )
                    .overlay(
                        RoundedRectangle(cornerRadius: 8, style: .continuous)
                            .strokeBorder(SvaramTokens.statusSuccess.opacity(0.22), lineWidth: 1)
                    )
            }

            Toggle(isOn: $appState.showDailyStatistics) {
                Text("Show Today's Usage & WPM in Top Bar")
                    .font(SvaramFonts.sans(11.5, weight: .medium))
                    .foregroundStyle(SvaramTokens.textPrimary)
            }
            .toggleStyle(.switch)
            .controlSize(.small)
            .tint(SvaramTokens.accentPrimary)
        }
        .padding(15)
        .background(
            RoundedRectangle(cornerRadius: SvaramTokens.cardRadius, style: .continuous)
                .fill(SvaramTokens.bgSurface)
        )
        .overlay(
            RoundedRectangle(cornerRadius: SvaramTokens.cardRadius, style: .continuous)
                .strokeBorder(SvaramTokens.borderSubtle, lineWidth: 1)
        )
    }

    private func statTile(title: String, value: String, sub: String, isGreen: Bool) -> some View {
        VStack(alignment: .leading, spacing: 2) {
            Text(title)
                .font(SvaramFonts.sans(10, weight: .medium))
                .foregroundStyle(SvaramTokens.textMuted)
            Text(value)
                .font(SvaramFonts.mono(15.5, weight: .semibold))
                .foregroundStyle(isGreen ? SvaramTokens.statusSuccess : SvaramTokens.textPrimary)
            Text(sub)
                .font(SvaramFonts.mono(9.5, weight: .regular))
                .foregroundStyle(SvaramTokens.textMuted)
                .lineLimit(1)
        }
        .padding(9)
        .frame(maxWidth: .infinity, alignment: .leading)
        .background(
            RoundedRectangle(cornerRadius: 10, style: .continuous)
                .fill(SvaramTokens.bgSurfaceSubtle)
        )
        .overlay(
            RoundedRectangle(cornerRadius: 10, style: .continuous)
                .strokeBorder(SvaramTokens.borderSubtle, lineWidth: 1)
        )
    }

    // MARK: - Right Middle: Compact Hands-Free Shortcut & macOS Integration
    private var shortcutAndIntegrationCard: some View {
        VStack(alignment: .leading, spacing: 9) {
            // Header + Trigger Key Dropdown
            HStack(alignment: .center, spacing: 8) {
                VStack(alignment: .leading, spacing: 1.5) {
                    Text("Hands-Free Shortcut & macOS Integration")
                        .font(SvaramFonts.sans(13, weight: .bold))
                        .foregroundStyle(SvaramTokens.textPrimary)
                    Text("Tap hotkey once to speak, tap again to paste.")
                        .font(SvaramFonts.sans(11, weight: .regular))
                        .foregroundStyle(SvaramTokens.textSecondary)
                }

                Spacer()

                Menu {
                    ForEach(HotkeyOption.allCases) { hk in
                        Toggle(
                            hk.displayName,
                            isOn: Binding(
                                get: { appState.selectedHotkey == hk },
                                set: { _ in appState.selectedHotkey = hk }
                            )
                        )
                    }
                } label: {
                    HStack(spacing: 6) {
                        SvaramIcon(.keyboard, size: 12, lineWidth: 1.85)
                            .foregroundStyle(SvaramTokens.accentAmber)
                        HotkeyChipLabel(appState.selectedHotkey, compact: true)
                            .font(SvaramFonts.sans(11, weight: .semibold))
                            .foregroundStyle(SvaramTokens.bgSurface)
                        SvaramIcon(.chevronDown, size: 10, lineWidth: 2.0)
                            .foregroundStyle(SvaramTokens.textOnObsidianMuted)
                    }
                    .padding(.horizontal, 10)
                    .padding(.vertical, 5.5)
                    .background(Capsule().fill(SvaramTokens.textPrimary))
                }
                .menuStyle(.borderlessButton)
            }

            // Permissions Status + Pill Preview + TCC Diagnostics Dropdown
            HStack(spacing: 6) {
                HStack(spacing: 4.5) {
                    Circle()
                        .fill(audioService.micPermissionGranted ? SvaramTokens.statusSuccess : SvaramTokens.accentPrimary)
                        .frame(width: 5.5, height: 5.5)
                    Text(audioService.micPermissionGranted ? "Mic Ready" : "Mic Needed")
                        .font(SvaramFonts.sans(10.5, weight: .medium))
                        .foregroundStyle(audioService.micPermissionGranted ? SvaramTokens.statusSuccess : SvaramTokens.accentAmberInk)
                    if !audioService.micPermissionGranted {
                        Button("Grant") {
                            Task { _ = await audioService.requestMicrophonePermission() }
                        }
                        .font(SvaramFonts.sans(10, weight: .semibold))
                        .buttonStyle(.plain)
                    }
                }
                .padding(.horizontal, 8.5)
                .padding(.vertical, 4)
                .background(Capsule().fill(audioService.micPermissionGranted ? SvaramTokens.statusSuccessWash : SvaramTokens.accentAmberWash))

                HStack(spacing: 4.5) {
                    Circle()
                        .fill(accessibilityBridge.isAccessibilityTrusted ? SvaramTokens.statusSuccess : SvaramTokens.accentPrimary)
                        .frame(width: 5.5, height: 5.5)
                    Text(accessibilityBridge.isAccessibilityTrusted ? "Paste Ready" : "Accessibility Needed")
                        .font(SvaramFonts.sans(10.5, weight: .medium))
                        .foregroundStyle(accessibilityBridge.isAccessibilityTrusted ? SvaramTokens.statusSuccess : SvaramTokens.accentAmberInk)
                    if !accessibilityBridge.isAccessibilityTrusted {
                        Button("Authorize") {
                            accessibilityBridge.promptForAccessibilityPermission()
                        }
                        .font(SvaramFonts.sans(10, weight: .semibold))
                        .buttonStyle(.plain)
                    }
                }
                .padding(.horizontal, 8.5)
                .padding(.vertical, 4)
                .background(Capsule().fill(accessibilityBridge.isAccessibilityTrusted ? SvaramTokens.statusSuccessWash : SvaramTokens.accentAmberWash))

                Spacer()

                Button {
                    appState.previewFloatingPill(duration: 5.0)
                } label: {
                    Text("Preview Pill")
                        .font(SvaramFonts.sans(10.5, weight: .semibold))
                        .foregroundStyle(SvaramTokens.textPrimary)
                        .padding(.horizontal, 9)
                        .padding(.vertical, 4)
                        .background(Capsule().fill(SvaramTokens.bgCanvas))
                        .overlay(Capsule().strokeBorder(SvaramTokens.borderSubtle, lineWidth: 1))
                }
                .buttonStyle(.plain)

                Menu {
                    Button("Refresh Trust Status") {
                        accessibilityBridge.refreshTrustStatus()
                    }
                    Button("Reset & Re-Auth TCC") {
                        accessibilityBridge.resetAndReauthorizeAccessibility()
                    }
                    Divider()
                    Button("Open Accessibility Settings ↗") {
                        accessibilityBridge.openAccessibilitySettings()
                    }
                } label: {
                    HStack(spacing: 4) {
                        SvaramIcon(.shieldCheck, size: 11, lineWidth: 1.85)
                        Text("TCC Options")
                            .font(SvaramFonts.sans(10.5, weight: .semibold))
                        SvaramIcon(.chevronDown, size: 9.5, lineWidth: 2.0)
                    }
                    .foregroundStyle(SvaramTokens.accentAmberInk)
                    .padding(.horizontal, 9)
                    .padding(.vertical, 4)
                    .background(Capsule().fill(SvaramTokens.accentAmberWash))
                }
                .menuStyle(.borderlessButton)
            }

            // Compact Vertical Integration Options List
            VStack(spacing: 0) {
                compactListToggle("Auto-paste structured output into active window (⌘V)", isOn: $appState.autoPasteIntoActiveApp)
                Divider().overlay(SvaramTokens.borderSubtle.opacity(0.7)).padding(.horizontal, 10)
                compactListToggle("Restore previous clipboard contents after auto-pasting", isOn: $appState.restoreClipboardAfterPaste)
                Divider().overlay(SvaramTokens.borderSubtle.opacity(0.7)).padding(.horizontal, 10)
                compactListToggle("Show non-activating floating pill at bottom of screen", isOn: $appState.showFloatingPill)
            }
            .background(
                RoundedRectangle(cornerRadius: 10, style: .continuous)
                    .fill(SvaramTokens.bgSurfaceSubtle)
            )
            .overlay(
                RoundedRectangle(cornerRadius: 10, style: .continuous)
                    .strokeBorder(SvaramTokens.borderSubtle, lineWidth: 1)
            )
        }
        .padding(15)
        .background(
            RoundedRectangle(cornerRadius: SvaramTokens.cardRadius, style: .continuous)
                .fill(SvaramTokens.bgSurface)
        )
        .overlay(
            RoundedRectangle(cornerRadius: SvaramTokens.cardRadius, style: .continuous)
                .strokeBorder(SvaramTokens.borderSubtle, lineWidth: 1)
        )
    }

    private func compactListToggle(_ title: String, isOn: Binding<Bool>) -> some View {
        Toggle(title, isOn: isOn)
            .font(SvaramFonts.sans(11.5, weight: .regular))
            .foregroundStyle(SvaramTokens.textPrimary)
            .toggleStyle(.switch)
            .controlSize(.small)
            .tint(SvaramTokens.accentPrimary)
            .padding(.horizontal, 11)
            .padding(.vertical, 6)
            .frame(maxWidth: .infinity, alignment: .leading)
    }

    // MARK: - Right Bottom: History Auto-Cleanup & Expiration
    private var historyRetentionCard: some View {
        VStack(alignment: .leading, spacing: 9) {
            HStack {
                VStack(alignment: .leading, spacing: 1.5) {
                    Text("History Auto-Cleanup & Expiration")
                        .font(SvaramFonts.sans(13, weight: .bold))
                        .foregroundStyle(SvaramTokens.textPrimary)
                    Text("Automatically purge older transcripts after retention period.")
                        .font(SvaramFonts.sans(11, weight: .regular))
                        .foregroundStyle(SvaramTokens.textSecondary)
                }

                Spacer()

                if !appState.history.isEmpty {
                    Button {
                        appState.clearHistory()
                    } label: {
                        Text("Clear All (\(appState.history.count))")
                            .font(SvaramFonts.sans(10.5, weight: .semibold))
                            .foregroundStyle(SvaramTokens.statusError)
                            .padding(.horizontal, 9)
                            .padding(.vertical, 4.5)
                            .background(Capsule().fill(SvaramTokens.statusErrorWash))
                    }
                    .buttonStyle(.plain)
                }
            }

            HStack(spacing: 7) {
                ForEach(HistoryRetentionOption.allCases) { option in
                    let isSelected = (appState.historyRetention == option)
                    Button {
                        appState.historyRetention = option
                    } label: {
                        Text(option.displayName)
                            .font(SvaramFonts.sans(11.5, weight: isSelected ? .semibold : .medium))
                            .foregroundStyle(isSelected ? SvaramTokens.bgSurface : SvaramTokens.textSecondary)
                            .padding(.horizontal, 12)
                            .padding(.vertical, 5.5)
                            .background(Capsule().fill(isSelected ? SvaramTokens.textPrimary : SvaramTokens.bgSurfaceSubtle))
                            .overlay(Capsule().strokeBorder(isSelected ? Color.clear : SvaramTokens.borderSubtle, lineWidth: 1))
                    }
                    .buttonStyle(.plain)
                }
            }

            Divider()
                .overlay(SvaramTokens.borderSubtle.opacity(0.65))

            HStack {
                Text("Auto-sweep runs every 60s · Stores local history only")
                    .font(SvaramFonts.sans(10.5, weight: .regular))
                    .foregroundStyle(SvaramTokens.textMuted)
                Spacer()
                Text("\(appState.history.count) active items")
                    .font(SvaramFonts.mono(10.5, weight: .medium))
                    .foregroundStyle(SvaramTokens.textSecondary)
            }
        }
        .padding(15)
        .background(
            RoundedRectangle(cornerRadius: SvaramTokens.cardRadius, style: .continuous)
                .fill(SvaramTokens.bgSurface)
        )
        .overlay(
            RoundedRectangle(cornerRadius: SvaramTokens.cardRadius, style: .continuous)
                .strokeBorder(SvaramTokens.borderSubtle, lineWidth: 1)
        )
    }

    private func shortName(_ title: String) -> String {
        if let idx = title.firstIndex(of: "(") {
            return String(title[..<idx]).trimmingCharacters(in: .whitespaces)
        }
        return title
    }

    private func pasteApiKeyFromClipboard() {
        if let str = NSPasteboard.general.string(forType: .string) {
            let trimmed = str.trimmingCharacters(in: .whitespacesAndNewlines)
            if !trimmed.isEmpty {
                appState.apiKey = trimmed
                appState.verifyAndSaveApiKey()
            }
        }
    }
}

private struct SvaramWrapLayout: Layout {
    var spacing: CGFloat = 6
    var lineSpacing: CGFloat = 6

    func sizeThatFits(proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) -> CGSize {
        let maxWidth = proposal.width ?? .infinity
        var rowWidth: CGFloat = 0
        var rowHeight: CGFloat = 0
        var totalHeight: CGFloat = 0
        var maxUsedWidth: CGFloat = 0

        for subview in subviews {
            let size = subview.sizeThatFits(.unspecified)
            if rowWidth > 0 && rowWidth + spacing + size.width > maxWidth {
                maxUsedWidth = max(maxUsedWidth, rowWidth)
                totalHeight += rowHeight + lineSpacing
                rowWidth = size.width
                rowHeight = size.height
            } else {
                rowWidth = rowWidth > 0 ? rowWidth + spacing + size.width : size.width
                rowHeight = max(rowHeight, size.height)
            }
        }
        maxUsedWidth = max(maxUsedWidth, rowWidth)
        totalHeight += rowHeight
        return CGSize(width: proposal.width ?? maxUsedWidth, height: totalHeight)
    }

    func placeSubviews(in bounds: CGRect, proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) {
        var x = bounds.minX
        var y = bounds.minY
        var rowHeight: CGFloat = 0

        for subview in subviews {
            let size = subview.sizeThatFits(.unspecified)
            if x > bounds.minX && x + spacing + size.width > bounds.maxX {
                x = bounds.minX
                y += rowHeight + lineSpacing
                rowHeight = 0
            }
            subview.place(at: CGPoint(x: x, y: y), proposal: ProposedViewSize(size))
            x += size.width + spacing
            rowHeight = max(rowHeight, size.height)
        }
    }
}
