import AppKit
import SwiftUI
import UniformTypeIdentifiers
import SvaramModels
import SvaramState
import SvaramDesign
import SvaramComponents

/// Local helper state for inline catalog drawer visibility without relying on `@State` macro plugins.
@MainActor
private final class LocalEnginesUIModel: ObservableObject {
    @Published var isCatalogExpanded = false
    @Published var pendingDeleteModel: LocalModelEntry? = nil
    @Published var importErrorMessage: String? = nil
}

/// Unified AI engine configuration supporting built-in Apple Speech + Apple Intelligence,
/// downloadable open-source GGUF / local Ollama models, and user-supplied Gemini API keys.
public struct LocalEnginesCardView: View {
    @ObservedObject public var appState: AppState
    @StateObject private var uiModel = LocalEnginesUIModel()

    public init(appState: AppState) {
        self.appState = appState
    }

    public var body: some View {
        VStack(alignment: .leading, spacing: SvaramTokens.spaceMd) {
            VStack(alignment: .leading, spacing: SvaramTokens.spaceXs) {
                Text("AI Engine")
                    .font(SvaramFonts.cardTitle)
                    .foregroundStyle(SvaramTokens.textPrimary)
                Text("Choose whether Apple, open-source models, or Gemini handles speech and formatting.")
                    .font(SvaramFonts.control)
                    .foregroundStyle(SvaramTokens.textSecondary)
                    .fixedSize(horizontal: false, vertical: true)
            }

            unifiedEngineSection
            if appState.transcriptionSource == .localOpenSource {
                Rectangle().fill(SvaramTokens.borderHairline).frame(height: 1)
                catalogHeaderRow

                if uiModel.isCatalogExpanded {
                    catalogSection
                }
            }
        }
        .svaramPreferencesCard()
        .onAppear {
            appState.refreshLocalEngineStatuses()
        }
        .onChange(of: appState.transcriptionSource) { _, newSource in
            if newSource != .localOpenSource {
                uiModel.isCatalogExpanded = false
            }
        }
        .confirmationDialog(
            "Delete downloaded model?",
            isPresented: Binding(
                get: { uiModel.pendingDeleteModel != nil },
                set: { if !$0 { uiModel.pendingDeleteModel = nil } }
            ),
            presenting: uiModel.pendingDeleteModel
        ) { entry in
            Button("Delete Model", role: .destructive) {
                appState.deleteDownloadedModel(entry)
                uiModel.pendingDeleteModel = nil
            }
            Button("Cancel", role: .cancel) {
                uiModel.pendingDeleteModel = nil
            }
        } message: { entry in
            Text("Removes \(entry.name) (\(entry.formattedSize)) from this Mac.")
        }
    }

    // MARK: - Unified Engine Selector

    private var unifiedEngineSection: some View {
        VStack(alignment: .leading, spacing: SvaramTokens.spaceSm) {
            HStack(alignment: .center, spacing: SvaramTokens.spaceSm) {
                Text("Engine")
                    .font(SvaramFonts.controlStrong)
                    .foregroundStyle(SvaramTokens.textPrimary)

                Spacer(minLength: SvaramTokens.spaceSm)

                Picker("Engine", selection: $appState.transcriptionSource) {
                    ForEach(TranscriptionSource.allCases) { source in
                        Text(source.title).tag(source)
                    }
                }
                .pickerStyle(.segmented)
                .labelsHidden()
                .fixedSize()
            }

            switch appState.transcriptionSource {
            case .appleSpeech:
                appleEngineDetailsRow
            case .localOpenSource:
                openSourceEngineDetailsRow
            case .geminiCloud:
                Text(
                    appState.isApiKeySaved
                        ? "Uses your saved Gemini API key below for speech and text formatting."
                        : "Save your Gemini API key below to dictate and format with Gemini."
                )
                .font(SvaramFonts.caption)
                .foregroundStyle(appState.isApiKeySaved ? SvaramTokens.statusSuccessInk : SvaramTokens.textMuted)
                .fixedSize(horizontal: false, vertical: true)
            }
        }
    }

    private var appleEngineDetailsRow: some View {
        VStack(alignment: .leading, spacing: SvaramTokens.spaceXs) {
            HStack(spacing: SvaramTokens.spaceSm) {
                Circle()
                    .fill(appState.appleSpeechStatus.isReady ? SvaramTokens.statusSuccess : SvaramTokens.accentStrong)
                    .frame(width: 6, height: 6)

                Text(appState.appleSpeechStatus.statusText)
                    .font(SvaramFonts.captionStrong)
                    .foregroundStyle(appState.appleSpeechStatus.isReady ? SvaramTokens.statusSuccessInk : SvaramTokens.textPrimary)
                    .lineLimit(2)

                Spacer(minLength: SvaramTokens.spaceSm)

                if case .needsAssetDownload = appState.appleSpeechStatus {
                    Button {
                        appState.downloadSelectedAppleSpeechVoice()
                    } label: {
                        SvaramButtonLabel("Download voice", icon: .refresh)
                    }
                    .buttonStyle(.svaram)
                }

                Menu {
                    ForEach(appState.appleSpeechLocales, id: \.id) { locale in
                        Toggle(
                            locale.name,
                            isOn: Binding(
                                get: { appState.appleSpeechLocale == locale.id },
                                set: { _ in appState.appleSpeechLocale = locale.id }
                            )
                        )
                    }
                } label: {
                    HStack(spacing: SvaramTokens.spaceXs) {
                        SvaramIcon(.globe, size: 12)
                            .foregroundStyle(SvaramTokens.textSecondary)
                        Text(selectedAppleLocaleName)
                            .font(SvaramFonts.controlStrong)
                            .foregroundStyle(SvaramTokens.textPrimary)
                            .lineLimit(1)
                        SvaramIcon(.chevronDown, size: 12)
                            .foregroundStyle(SvaramTokens.textSecondary)
                    }
                    .padding(.horizontal, SvaramTokens.spaceMd)
                    .frame(height: 30)
                    .background(
                        RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                            .fill(SvaramTokens.bgSurface)
                    )
                    .overlay(
                        RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                            .strokeBorder(SvaramTokens.borderStrong, lineWidth: 1)
                    )
                }
                .menuStyle(.button)
                .buttonStyle(.svaram)
                .menuIndicator(.hidden)
                .fixedSize()
            }
            .padding(.horizontal, SvaramTokens.spaceMd)
            .padding(.vertical, SvaramTokens.spaceSm)
            .background(
                RoundedRectangle(cornerRadius: SvaramTokens.controlRadius, style: .continuous)
                    .fill(SvaramTokens.bgInset)
            )
            .overlay(
                RoundedRectangle(cornerRadius: SvaramTokens.controlRadius, style: .continuous)
                    .strokeBorder(SvaramTokens.borderHairline, lineWidth: 1)
            )

            if !appState.appleIntelligenceStatus.isReady {
                Text("Turn on Apple Intelligence in System Settings for Smart and Rewrite modes.")
                    .font(SvaramFonts.caption)
                    .foregroundStyle(SvaramTokens.textSecondary)
                    .fixedSize(horizontal: false, vertical: true)
            }
        }
    }

    private var selectedAppleLocaleName: String {
        appState.appleSpeechLocales.first(where: { $0.id == appState.appleSpeechLocale })?.name
            ?? appState.appleSpeechLocale
    }

    private var openSourceEngineDetailsRow: some View {
        let downloadedSpeech = appState.catalogModels.filter { $0.role == .asr && $0.isDownloaded }
        let downloadedLlms = appState.llmModelsInCatalog.filter(\.isDownloaded)
        let localFormatterOptions: [FormatterSource] = [.localLLM, .ollama]

        return VStack(alignment: .leading, spacing: SvaramTokens.spaceSm) {
            VStack(alignment: .leading, spacing: SvaramTokens.spaceSm) {
                HStack(spacing: SvaramTokens.spaceSm) {
                    Circle()
                        .fill(appState.activeLocalAsrEntry != nil ? SvaramTokens.statusSuccess : SvaramTokens.accentStrong)
                        .frame(width: 6, height: 6)

                    Text(
                        appState.activeLocalAsrEntry != nil
                            ? "Speech: \(appState.activeLocalAsrEntry?.name ?? "")"
                            : "Download a speech model below to dictate offline"
                    )
                    .font(SvaramFonts.captionStrong)
                    .foregroundStyle(appState.activeLocalAsrEntry != nil ? SvaramTokens.statusSuccessInk : SvaramTokens.textPrimary)
                    .lineLimit(2)

                    Spacer(minLength: SvaramTokens.spaceSm)

                    if !downloadedSpeech.isEmpty {
                        Menu {
                            ForEach(downloadedSpeech) { entry in
                                Toggle(
                                    entry.name,
                                    isOn: Binding(
                                        get: { appState.selectedLocalAsrModelId == entry.id },
                                        set: { _ in appState.selectLocalSpeechModel(entry.id) }
                                    )
                                )
                            }
                        } label: {
                            HStack(spacing: SvaramTokens.spaceXs) {
                                Text(appState.activeLocalAsrEntry?.name ?? "Choose model")
                                    .font(SvaramFonts.controlStrong)
                                    .foregroundStyle(SvaramTokens.textPrimary)
                                    .lineLimit(1)
                                SvaramIcon(.chevronDown, size: 12)
                                    .foregroundStyle(SvaramTokens.textSecondary)
                            }
                            .padding(.horizontal, SvaramTokens.spaceMd)
                            .frame(height: 30)
                            .background(
                                RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                                    .fill(SvaramTokens.bgSurface)
                            )
                            .overlay(
                                RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                                    .strokeBorder(SvaramTokens.borderStrong, lineWidth: 1)
                            )
                        }
                        .menuStyle(.button)
                        .buttonStyle(.svaram)
                        .menuIndicator(.hidden)
                        .fixedSize()
                    }
                }

                Rectangle().fill(SvaramTokens.borderHairline).frame(height: 1)

                HStack(spacing: SvaramTokens.spaceSm) {
                    Text("Formatting")
                        .font(SvaramFonts.captionStrong)
                        .foregroundStyle(SvaramTokens.textPrimary)

                    Spacer(minLength: SvaramTokens.spaceSm)

                    Menu {
                        ForEach(localFormatterOptions) { option in
                            Toggle(
                                option.title,
                                isOn: Binding(
                                    get: { appState.effectiveFormatterSource == option },
                                    set: { _ in appState.formatterSource = option }
                                )
                            )
                        }
                    } label: {
                        HStack(spacing: SvaramTokens.spaceXs) {
                            Text(appState.effectiveFormatterSource.title)
                                .font(SvaramFonts.captionStrong)
                                .foregroundStyle(SvaramTokens.textPrimary)
                            SvaramIcon(.chevronDown, size: 11)
                                .foregroundStyle(SvaramTokens.textSecondary)
                        }
                        .padding(.horizontal, SvaramTokens.spaceSm)
                        .frame(height: 26)
                        .background(
                            RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                                .fill(SvaramTokens.bgSurface)
                        )
                        .overlay(
                            RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                                .strokeBorder(SvaramTokens.borderHairline, lineWidth: 1)
                        )
                    }
                    .menuStyle(.button)
                    .buttonStyle(.svaram)
                    .menuIndicator(.hidden)
                    .fixedSize()
                }

                if appState.effectiveFormatterSource == .ollama {
                    VStack(alignment: .leading, spacing: SvaramTokens.spaceXs) {
                        HStack(spacing: SvaramTokens.spaceSm) {
                            TextField("http://127.0.0.1:11434", text: $appState.ollamaBaseURL)
                                .textFieldStyle(.plain)
                                .font(SvaramFonts.monoMeta)
                                .padding(.horizontal, SvaramTokens.spaceSm)
                                .frame(height: 28)
                                .background(
                                    RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                                        .fill(SvaramTokens.bgSurface)
                                )
                                .overlay(
                                    RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                                        .strokeBorder(SvaramTokens.borderHairline, lineWidth: 1)
                                )

                            TextField("Model name", text: $appState.ollamaModelName)
                                .textFieldStyle(.plain)
                                .font(SvaramFonts.monoMeta)
                                .padding(.horizontal, SvaramTokens.spaceSm)
                                .frame(width: 140, height: 28)
                                .background(
                                    RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                                        .fill(SvaramTokens.bgSurface)
                                )
                                .overlay(
                                    RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                                        .strokeBorder(SvaramTokens.borderHairline, lineWidth: 1)
                                )

                            Button {
                                appState.refreshOllamaModels()
                            } label: {
                                SvaramButtonLabel("Check", icon: .refresh)
                            }
                            .buttonStyle(.svaram)
                        }

                        if !appState.ollamaAvailableModels.isEmpty {
                            Menu {
                                ForEach(appState.ollamaAvailableModels, id: \.self) { name in
                                    Button(name) { appState.ollamaModelName = name }
                                }
                            } label: {
                                Text("Detected models: \(appState.ollamaAvailableModels.joined(separator: ", "))")
                                    .font(SvaramFonts.caption)
                                    .foregroundStyle(SvaramTokens.statusSuccessInk)
                                    .lineLimit(1)
                            }
                            .buttonStyle(.svaram(.text))
                        }
                    }
                } else if downloadedLlms.isEmpty {
                    Text("Uses built-in text cleanup until you download a formatting model below (such as Qwen2.5 0.5B Instruct).")
                        .font(SvaramFonts.caption)
                        .foregroundStyle(SvaramTokens.textSecondary)
                        .fixedSize(horizontal: false, vertical: true)
                } else {
                    HStack(spacing: SvaramTokens.spaceSm) {
                        Text("Active formatting model")
                            .font(SvaramFonts.caption)
                            .foregroundStyle(SvaramTokens.textSecondary)
                        Spacer()
                        Menu {
                            ForEach(downloadedLlms) { model in
                                Toggle(
                                    model.name,
                                    isOn: Binding(
                                        get: { appState.selectedLocalLlmModelId == model.id },
                                        set: { _ in appState.selectLocalLlmModel(model.id) }
                                    )
                                )
                            }
                        } label: {
                            HStack(spacing: SvaramTokens.spaceXs) {
                                Text(appState.activeLocalLlmEntry?.name ?? appState.activeLocalLlmDisplayName)
                                    .font(SvaramFonts.captionStrong)
                                    .foregroundStyle(SvaramTokens.textPrimary)
                                SvaramIcon(.chevronDown, size: 11)
                                    .foregroundStyle(SvaramTokens.textSecondary)
                            }
                        }
                        .menuStyle(.button)
                        .buttonStyle(.svaram)
                        .menuIndicator(.hidden)
                        .fixedSize()
                    }
                }
            }
            .padding(.horizontal, SvaramTokens.spaceMd)
            .padding(.vertical, SvaramTokens.spaceSm)
            .background(
                RoundedRectangle(cornerRadius: SvaramTokens.controlRadius, style: .continuous)
                    .fill(SvaramTokens.bgInset)
            )
            .overlay(
                RoundedRectangle(cornerRadius: SvaramTokens.controlRadius, style: .continuous)
                    .strokeBorder(SvaramTokens.borderHairline, lineWidth: 1)
            )

            HStack(spacing: SvaramTokens.spaceSm) {
                Text("Memory unload")
                    .font(SvaramFonts.caption)
                    .foregroundStyle(SvaramTokens.textSecondary)
                Spacer(minLength: SvaramTokens.spaceSm)
                Menu {
                    ForEach(EngineUnloadTimeout.allCases) { option in
                        Toggle(
                            option.title,
                            isOn: Binding(
                                get: { appState.engineUnloadTimeout == option },
                                set: { _ in appState.engineUnloadTimeout = option }
                            )
                        )
                    }
                } label: {
                    HStack(spacing: SvaramTokens.spaceXs) {
                        Text(appState.engineUnloadTimeout.title)
                            .font(SvaramFonts.captionStrong)
                            .foregroundStyle(SvaramTokens.textPrimary)
                        SvaramIcon(.chevronDown, size: 11)
                            .foregroundStyle(SvaramTokens.textSecondary)
                    }
                    .padding(.horizontal, SvaramTokens.spaceSm)
                    .frame(height: 26)
                    .background(
                        RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                            .fill(SvaramTokens.bgSurface)
                    )
                    .overlay(
                        RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                            .strokeBorder(SvaramTokens.borderHairline, lineWidth: 1)
                    )
                }
                .menuStyle(.button)
                .buttonStyle(.svaram)
                .menuIndicator(.hidden)
                .fixedSize()
            }
        }
    }

    // MARK: - Downloadable Open-Source Model Catalog

    private var catalogHeaderRow: some View {
        Button {
            withAnimation(SvaramMotion.easeOut(SvaramMotion.standardDuration)) {
                uiModel.isCatalogExpanded.toggle()
            }
        } label: {
            HStack(spacing: SvaramTokens.spaceSm) {
                VStack(alignment: .leading, spacing: 2) {
                    Text("Open-Source Model Catalog")
                        .font(SvaramFonts.bodyStrong)
                        .foregroundStyle(SvaramTokens.textPrimary)
                    Text("\(appState.downloadedSpeechModelsCount) speech models downloaded · Download from Hugging Face or import GGUF")
                        .font(SvaramFonts.caption)
                        .foregroundStyle(SvaramTokens.textSecondary)
                }
                Spacer(minLength: SvaramTokens.spaceSm)
                SvaramIcon(.chevronDown, size: 14)
                    .foregroundStyle(SvaramTokens.textSecondary)
                    .rotationEffect(.degrees(uiModel.isCatalogExpanded ? 180 : 0))
            }
            .contentShape(Rectangle())
        }
        .buttonStyle(.svaram)
    }

    private var catalogSection: some View {
        VStack(alignment: .leading, spacing: SvaramTokens.spaceSm) {
            HStack(spacing: SvaramTokens.spaceSm) {
                Toggle("Show all catalog models", isOn: $appState.showAllCatalogModels)
                    .toggleStyle(.checkbox)
                    .font(SvaramFonts.caption)
                    .foregroundStyle(SvaramTokens.textSecondary)

                Spacer(minLength: SvaramTokens.spaceSm)

                Button {
                    presentCustomGgufPicker(role: .asr)
                } label: {
                    SvaramButtonLabel("Import Speech GGUF", icon: .plus)
                }
                .buttonStyle(.svaram)

                Button {
                    presentCustomGgufPicker(role: .llm)
                } label: {
                    SvaramButtonLabel("Import LLM GGUF", icon: .plus)
                }
                .buttonStyle(.svaram)
            }

            if let importErr = uiModel.importErrorMessage {
                Text(importErr)
                    .font(SvaramFonts.caption)
                    .foregroundStyle(SvaramTokens.statusErrorInk)
            }

            ForEach(appState.catalogModels) { entry in
                catalogRow(entry)
            }
        }
        .padding(.top, SvaramTokens.spaceXs)
    }

    private func catalogRow(_ entry: LocalModelEntry) -> some View {
        let dlState = appState.modelDownloadStates[entry.id] ?? .idle
        let isSelected = (entry.role == .asr && appState.transcriptionSource == .localOpenSource && appState.selectedLocalAsrModelId == entry.id)
            || (entry.role == .llm && appState.transcriptionSource == .localOpenSource && appState.effectiveFormatterSource == .localLLM && appState.selectedLocalLlmModelId == entry.id)

        return VStack(alignment: .leading, spacing: SvaramTokens.spaceXs) {
            HStack(alignment: .top, spacing: SvaramTokens.spaceSm) {
                VStack(alignment: .leading, spacing: 2) {
                    HStack(spacing: SvaramTokens.spaceXs) {
                        Text(entry.name)
                            .font(SvaramFonts.controlStrong)
                            .foregroundStyle(SvaramTokens.textPrimary)
                        Text(entry.languageBadge)
                            .font(SvaramFonts.caption)
                            .foregroundStyle(SvaramTokens.textSecondary)
                            .padding(.horizontal, 6)
                            .padding(.vertical, 2)
                            .background(Capsule().fill(SvaramTokens.bgRaised))
                        Text(entry.formattedSize)
                            .font(SvaramFonts.monoMeta)
                            .foregroundStyle(SvaramTokens.textMuted)
                    }
                    Text(entry.description)
                        .font(SvaramFonts.caption)
                        .foregroundStyle(SvaramTokens.textSecondary)
                        .fixedSize(horizontal: false, vertical: true)
                }

                Spacer(minLength: SvaramTokens.spaceSm)

                catalogRowActions(entry: entry, downloadState: dlState, isSelected: isSelected)
            }

            if case .downloading(let fraction, let bytes, let total) = dlState {
                HStack(spacing: SvaramTokens.spaceSm) {
                    ProgressView(value: fraction)
                        .progressViewStyle(.linear)
                    Text("\(Int((fraction * 100).rounded()))% (\(ByteCountFormatter.string(fromByteCount: bytes, countStyle: .file)) / \(ByteCountFormatter.string(fromByteCount: total, countStyle: .file)))")
                        .font(SvaramFonts.monoMeta)
                        .foregroundStyle(SvaramTokens.textSecondary)
                }
            } else if case .verifying = dlState {
                Text("Verifying checksum cleanly")
                    .font(SvaramFonts.caption)
                    .foregroundStyle(SvaramTokens.textSecondary)
            } else if case .failed(let message) = dlState {
                Text(message)
                    .font(SvaramFonts.caption)
                    .foregroundStyle(SvaramTokens.statusErrorInk)
                    .fixedSize(horizontal: false, vertical: true)
            }
        }
        .padding(SvaramTokens.spaceSm)
        .background(
            RoundedRectangle(cornerRadius: SvaramTokens.controlRadius, style: .continuous)
                .fill(isSelected ? SvaramTokens.bgRaised : SvaramTokens.bgInset)
        )
        .overlay(
            RoundedRectangle(cornerRadius: SvaramTokens.controlRadius, style: .continuous)
                .strokeBorder(isSelected ? SvaramTokens.accentStrong : SvaramTokens.borderHairline, lineWidth: 1)
        )
    }

    @ViewBuilder
    private func catalogRowActions(
        entry: LocalModelEntry,
        downloadState: LocalModelDownloadProgress,
        isSelected: Bool
    ) -> some View {
        switch downloadState {
        case .downloading, .verifying:
            Button {
                appState.cancelModelDownload(entry.id)
            } label: {
                SvaramButtonLabel("Cancel", icon: .close)
            }
            .buttonStyle(.svaram)

        case .idle, .failed:
            if entry.isDownloaded {
                HStack(spacing: SvaramTokens.spaceXs) {
                    if entry.role == .asr {
                        Button {
                            appState.selectLocalSpeechModel(entry.id)
                        } label: {
                            SvaramButtonLabel(isSelected ? "Active" : "Use", kind: isSelected ? .primary : .secondary)
                        }
                        .buttonStyle(.svaram)
                    } else if entry.role == .llm {
                        Button {
                            appState.selectLocalLlmModel(entry.id)
                        } label: {
                            SvaramButtonLabel(isSelected ? "Active" : "Use", kind: isSelected ? .primary : .secondary)
                        }
                        .buttonStyle(.svaram)
                    } else {
                        Text("Ready")
                            .font(SvaramFonts.captionStrong)
                            .foregroundStyle(SvaramTokens.statusSuccessInk)
                    }

                    Button {
                        uiModel.pendingDeleteModel = entry
                    } label: {
                        SvaramIcon(.trash, size: 13)
                            .foregroundStyle(SvaramTokens.statusErrorInk)
                            .padding(6)
                    }
                    .buttonStyle(.svaram)
                    .help("Delete model file from this Mac")
                }
            } else {
                Button {
                    appState.startModelDownload(entry)
                } label: {
                    SvaramButtonLabel(downloadState == .idle ? "Download" : "Retry")
                }
                .buttonStyle(.svaram)
            }
        }
    }

    private func presentCustomGgufPicker(role: LocalModelRole) {
        let panel = NSOpenPanel()
        panel.canChooseFiles = true
        panel.canChooseDirectories = false
        panel.allowsMultipleSelection = false
        if let ggufType = UTType(filenameExtension: "gguf") {
            panel.allowedContentTypes = [ggufType]
        }
        panel.prompt = "Import Model"
        panel.message = "Choose a downloaded .gguf model file to add to Svaram."
        if panel.runModal() == .OK, let url = panel.url {
            do {
                try appState.importCustomGgufModel(from: url, role: role)
                uiModel.importErrorMessage = nil
            } catch {
                uiModel.importErrorMessage = error.localizedDescription
            }
        }
    }
}
