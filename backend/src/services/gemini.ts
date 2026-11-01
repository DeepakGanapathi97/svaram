export interface GeminiTranscribePayload {
  audioBase64: string;
  audioSeconds?: number;
  mode?: string;
  customSystemInstruction?: string;
  appContext?: {
    appName?: string;
    windowTitle?: string;
    bundleId?: string;
  };
  dictionaryTerms?: string[];
}

export interface GeminiTranscribeResponse {
  originalTranscript: string;
  structuredOutput: string;
  actionTag: string;
}

export async function processVoiceWithGemini(
  payload: GeminiTranscribePayload
): Promise<GeminiTranscribeResponse> {
  const geminiApiKey = process.env.GEMINI_API_KEY;
  if (!geminiApiKey) {
    throw new Error('GEMINI_API_KEY is not configured on the server');
  }

  const {
    audioBase64,
    mode = 'smartDictate',
    customSystemInstruction = '',
    appContext = {},
    dictionaryTerms = [],
  } = payload;

  const systemPrompt = `You are Svaram, an ultra-fast, intelligent, and context-aware speech-to-text dictation and action assistant.
Your task is to transcribe user audio cleanly and format it according to the requested mode: "${mode}".
Target Application Context: Name: "${appContext.appName || 'Active Window'}", Title: "${appContext.windowTitle || ''}", Bundle: "${appContext.bundleId || ''}".
Dictionary hints: ${(dictionaryTerms || []).join(', ')}.
${customSystemInstruction ? `User specific instructions: ${customSystemInstruction}` : ''}

Respond with valid JSON matching:
{
  "originalTranscript": "Exact verbatim words spoken with clean punctuation",
  "structuredOutput": "Polished text ready to insert into the target application",
  "actionTag": "DICTATION"
}`;

  const geminiUrl = `https://generativelanguage.googleapis.com/v1beta/models/gemini-2.5-flash:generateContent?key=${geminiApiKey}`;

  const geminiPayload = {
    contents: [
      {
        role: 'user',
        parts: [
          { text: systemPrompt },
          {
            inlineData: {
              mimeType: 'audio/wav',
              data: audioBase64,
            },
          },
        ],
      },
    ],
    generationConfig: {
      responseMimeType: 'application/json',
      temperature: 0.2,
    },
  };

  const response = await fetch(geminiUrl, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(geminiPayload),
  });

  if (!response.ok) {
    const errorBody = await response.text();
    throw new Error(`Gemini API Error (${response.status}): ${errorBody}`);
  }

  const jsonResult = await response.json();
  const textOutput = jsonResult.candidates?.[0]?.content?.parts?.[0]?.text;

  try {
    if (textOutput) {
      return JSON.parse(textOutput);
    }
  } catch {
    return {
      originalTranscript: textOutput || '',
      structuredOutput: textOutput || '',
      actionTag: 'DICTATION',
    };
  }

  return {
    originalTranscript: '',
    structuredOutput: '',
    actionTag: 'DICTATION',
  };
}
