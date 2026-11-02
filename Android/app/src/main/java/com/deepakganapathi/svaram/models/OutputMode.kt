package com.deepakganapathi.svaram.models

data class ModePreset(
    val id: String,
    val title: String,
    val badge: String = "",
    val subtitle: String = "",
    val previewExample: String = ""
)

enum class OutputMode(
    val id: String,
    val title: String,
    val shortLabel: String,
    val iconName: String,
    val summary: String,
    val processingStatusText: String,
    val completedStatusText: String,
    val presets: List<ModePreset>
) {
    SMART_CONTEXTUAL(
        id = "smart_contextual",
        title = "Smart Contextual",
        shortLabel = "Smart",
        iconName = "sparkles",
        summary = "Intelligently adapts your speech to the active app. Short queries stay clean questions; complex instructions become structured specs.",
        processingStatusText = "Adapting to context...",
        completedStatusText = "Smart adapted & pasted!",
        presets = listOf(
            ModePreset("smart_auto", "Smart Contextual (Adaptive)", "Recommended", "Intelligently adapts formatting based on the destination app and speech semantics."),
            ModePreset("smart_raw", "Light Conversational Polish", "", "Fixes stutters, grammar, and punctuation while preserving speech structure.")
        )
    ),
    POLISH(
        id = "polish",
        title = "Polish",
        shortLabel = "Polish",
        iconName = "wand.and.stars",
        summary = "Cleans up spoken dictation by eliminating repeated words/stutters, removing filler words, fixing grammar, and improving flow.",
        processingStatusText = "Polishing text...",
        completedStatusText = "Polished & pasted!",
        presets = listOf(
            ModePreset("polish_natural", "Natural Polish", "Default", "Removes filler words and fixes grammar while keeping your natural voice."),
            ModePreset("polish_clean", "Grammar Only", "", "Only fixes punctuation and grammar; keeps every spoken word.")
        )
    ),
    DIRECT(
        id = "direct",
        title = "Direct Transcript",
        shortLabel = "Direct",
        iconName = "waveform",
        summary = "Raw speech-to-text directly with zero LLM rewriting. Maximum speed and lowest latency.",
        processingStatusText = "Transcribing audio...",
        completedStatusText = "Transcript pasted!",
        presets = listOf(
            ModePreset("direct_raw", "Raw Verbatim", "Fastest", "Outputs exact transcription immediately without rewriting.")
        )
    ),
    STRUCTURED_PROMPT(
        id = "structured_prompt",
        title = "Structured Prompt",
        shortLabel = "Prompt",
        iconName = "sparkles.rectangle.stack.fill",
        summary = "Converts messy spoken thoughts into a structured AI prompt (Objective, Context, Requirements, Output Format).",
        processingStatusText = "Structuring prompt...",
        completedStatusText = "Prompt pasted!",
        presets = listOf(
            ModePreset("standard_spec", "Standard Task Spec", "Recommended", "Turns speech into clear task specifications with context and requirements."),
            ModePreset("role_task_constraints", "Role, Task & Constraints", "", "Organizes speech with Persona, Context, Task, and Constraints."),
            ModePreset("full_technical_spec", "Full Technical Spec", "", "Technical architectural specification format."),
            ModePreset("custom_template", "Custom Template", "Custom", "Use your own custom style prompt up to 1,000 characters.")
        )
    ),
    KEY_POINTS(
        id = "key_points",
        title = "Key points",
        shortLabel = "Key points",
        iconName = "list.bullet.indent",
        summary = "Distills spoken thoughts into crisp, high-signal bulleted key points.",
        processingStatusText = "Extracting key points...",
        completedStatusText = "Key points pasted!",
        presets = listOf(
            ModePreset("bullet_summary", "Bullet Summary", "Default", "Key takeaways and conclusions as bullet points."),
            ModePreset("action_items", "Action Items & Next Steps", "", "Decisions, owners, and immediate action items.")
        )
    ),
    FORMAL(
        id = "formal",
        title = "Formal",
        shortLabel = "Formal",
        iconName = "briefcase.fill",
        summary = "Rewrites your spoken message in a polished, professional, executive tone.",
        processingStatusText = "Formalizing tone...",
        completedStatusText = "Formal text pasted!",
        presets = listOf(
            ModePreset("executive_tone", "Executive Business", "Default", "Articulate, professional business correspondence."),
            ModePreset("client_facing", "Client Correspondence", "", "Polite, warm, and highly professional client communications.")
        )
    ),
    SHORT(
        id = "short",
        title = "Short",
        shortLabel = "Short",
        iconName = "arrow.down.right.and.arrow.up.left",
        summary = "Condenses what you said into its shortest, punchiest version without losing meaning.",
        processingStatusText = "Condensing text...",
        completedStatusText = "Summary pasted!",
        presets = listOf(
            ModePreset("one_liner", "1-2 Punchy Sentences", "Default", "Ultra-concise condensation without fluff."),
            ModePreset("headline_lead", "Headline & Core Lead", "", "Key headline followed by a one-sentence summary.")
        )
    ),
    LONG(
        id = "long",
        title = "Long",
        shortLabel = "Long",
        iconName = "text.alignleft",
        summary = "Expands brief spoken thoughts into a comprehensive, well-structured paragraph or specification.",
        processingStatusText = "Expanding text...",
        completedStatusText = "Expanded text pasted!",
        presets = listOf(
            ModePreset("thorough_expansion", "Thorough Expansion", "Default", "Well-developed paragraphs with context, depth, and transitions."),
            ModePreset("detailed_memo", "Detailed Memo", "", "Structured memo with background, analysis, and recommendations.")
        )
    );

    val description: String get() = summary
    val defaultSystemInstruction: String get() = summary

    companion object {
        fun fromId(id: String): OutputMode {
            return entries.firstOrNull { it.id.equals(id, ignoreCase = true) }
                ?: entries.firstOrNull { it.title.equals(id, ignoreCase = true) }
                ?: entries.firstOrNull { it.shortLabel.equals(id, ignoreCase = true) }
                ?: SMART_CONTEXTUAL
        }

        fun fromTitle(title: String): OutputMode = fromId(title)
    }
}
