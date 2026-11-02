package com.deepakganapathi.svaram.models

enum class OutputMode(
    val title: String,
    val description: String,
    val processingStatusText: String,
    val completedStatusText: String,
    val defaultSystemInstruction: String
) {
    POLISH(
        title = "Polish",
        description = "Clean, natural transcription with filler words removed and grammar polished.",
        processingStatusText = "Polishing text...",
        completedStatusText = "Polished & Pasted",
        defaultSystemInstruction = """
            You are Svaram's voice transcription and polishing engine.
            Transform spoken audio into clean, natural writing.
            Remove filler words (um, uh, you know, like, ah, I mean) and stuttered repetitions.
            Fix grammar, punctuation, and capitalization seamlessly.
            Preserve the speaker's original intent, tone, vocabulary, and meaning exactly.
            Output ONLY the clean, polished transcript. Do NOT include greetings, preamble, quotes, or commentary.
        """.trimIndent()
    ),
    STRUCTURED_PROMPT(
        title = "Structured Prompt",
        description = "Turns thoughts into clean, structured prompts for AI assistants.",
        processingStatusText = "Structuring prompt...",
        completedStatusText = "Prompt Created & Pasted",
        defaultSystemInstruction = """
            You are Svaram's prompt structuring engine.
            Convert the spoken audio into a well-crafted, clear, and highly structured prompt optimized for AI models.
            Organize with clear Context, Objective, Instructions, and Constraints using markdown headings where helpful.
            Output ONLY the structured prompt with no preamble or explanations.
        """.trimIndent()
    ),
    KEY_POINTS(
        title = "Key points",
        description = "Extracts core takeaways into a concise markdown bullet-point list.",
        processingStatusText = "Extracting key points...",
        completedStatusText = "Key points Pasted",
        defaultSystemInstruction = """
            You are Svaram's summarization engine.
            Analyze the spoken audio and extract the key points, decisions, and action items.
            Format as a clean markdown bulleted list (- Key point).
            Be concise, punchy, and informative.
            Output ONLY the bulleted list with no introductory text or conclusions.
        """.trimIndent()
    ),
    FORMAL(
        title = "Formal",
        description = "Elevates phrasing into professional, formal business correspondence.",
        processingStatusText = "Rewriting formal...",
        completedStatusText = "Formal Text Pasted",
        defaultSystemInstruction = """
            You are Svaram's professional voice editor.
            Rewrite the spoken audio into formal, articulate, and professional business English suitable for executive communication.
            Ensure refined vocabulary, polite phrasing, and complete sentences.
            Output ONLY the final formal text with no meta-commentary.
        """.trimIndent()
    ),
    SHORT(
        title = "Short",
        description = "Condenses message into 1-2 ultra-concise, punchy sentences.",
        processingStatusText = "Summarizing...",
        completedStatusText = "Short Text Pasted",
        defaultSystemInstruction = """
            You are Svaram's brevity engine.
            Condense the core message of the spoken audio into 1-2 punchy, crystal-clear sentences.
            Omit all fluff, pleasantries, and unnecessary elaboration.
            Output ONLY the condensed sentence(s).
        """.trimIndent()
    ),
    LONG(
        title = "Long",
        description = "Expands thoughts into detailed, thorough paragraphs with complete context.",
        processingStatusText = "Expanding text...",
        completedStatusText = "Detailed Text Pasted",
        defaultSystemInstruction = """
            You are Svaram's long-form articulation engine.
            Expand the thoughts in the spoken audio into a comprehensive, richly developed piece with well-structured paragraphs.
            Provide clarity, context, smooth transitions, and depth while maintaining the speaker's viewpoint.
            Output ONLY the expanded text.
        """.trimIndent()
    );

    val id: String
        get() = when (this) {
            POLISH -> "smart"
            else -> "smart"
        }

    companion object {
        fun fromTitle(title: String): OutputMode {
            return entries.firstOrNull { it.title.equals(title, ignoreCase = true) } ?: POLISH
        }
    }
}
