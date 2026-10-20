// Svaram Supabase Edge Function: /dictate
// Receives audio from Svaram macOS/Android client, runs dual-engine pipeline, deducts credits, and returns text.

import { serve } from "https://deno.land/std@0.168.0/http/server.ts";
import { createClient } from "https://esm.sh/@supabase/supabase-js@2.39.0";

const corsHeaders = {
  "Access-Control-Allow-Origin": "*",
  "Access-Control-Allow-Headers": "authorization, x-client-info, apikey, content-type",
  "Access-Control-Allow-Methods": "POST, OPTIONS",
};

serve(async (req) => {
  if (req.method === "OPTIONS") {
    return new Response("ok", { headers: corsHeaders });
  }

  try {
    const authHeader = req.headers.get("Authorization");
    if (!authHeader) {
      return new Response(JSON.stringify({ error: "Missing Authorization header" }), {
        status: 401,
        headers: { ...corsHeaders, "Content-Type": "application/json" },
      });
    }

    // 1. Initialize Supabase Admin Client
    const supabaseUrl = Deno.env.get("SUPABASE_URL") ?? "";
    const supabaseServiceKey = Deno.env.get("SUPABASE_SERVICE_ROLE_KEY") ?? "";
    const geminiApiKey = Deno.env.get("GEMINI_API_KEY") ?? "";

    if (!geminiApiKey) {
      return new Response(JSON.stringify({ error: "Server GEMINI_API_KEY is not configured" }), {
        status: 500,
        headers: { ...corsHeaders, "Content-Type": "application/json" },
      });
    }

    const supabase = createClient(supabaseUrl, supabaseServiceKey);

    // 2. Validate User JWT
    const jwt = authHeader.replace("Bearer ", "");
    const { data: { user }, error: userError } = await supabase.auth.getUser(jwt);

    if (userError || !user) {
      return new Response(JSON.stringify({ error: "Invalid or expired token" }), {
        status: 401,
        headers: { ...corsHeaders, "Content-Type": "application/json" },
      });
    }

    // 3. Pre-flight Balance Check
    const { data: wallet, error: walletError } = await supabase
      .from("wallets")
      .select("balance_credits, free_requests_left, is_active")
      .eq("user_id", user.id)
      .single();

    if (walletError || !wallet) {
      return new Response(JSON.stringify({ error: "Wallet not found" }), {
        status: 404,
        headers: { ...corsHeaders, "Content-Type": "application/json" },
      });
    }

    if (!wallet.is_active) {
      return new Response(JSON.stringify({ error: "Account is inactive" }), {
        status: 403,
        headers: { ...corsHeaders, "Content-Type": "application/json" },
      });
    }

    if (wallet.free_requests_left <= 0 && wallet.balance_credits <= 0) {
      return new Response(
        JSON.stringify({
          error: "INSUFFICIENT_CREDITS",
          message: "You have used all your free dictations. Please top up your wallet to continue speaking.",
          free_requests_left: 0,
          balance_credits: 0,
        }),
        {
          status: 402,
          headers: { ...corsHeaders, "Content-Type": "application/json" },
        }
      );
    }

    // 4. Parse Request Body (Base64 WAV Audio + Output Mode + Context)
    const body = await req.json();
    const {
      audio_base64,
      audio_duration_seconds = 10,
      mode = "polish",
      custom_instruction = "",
      app_name = "",
      dictionary_terms = [],
    } = body;

    if (!audio_base64) {
      return new Response(JSON.stringify({ error: "Missing audio_base64" }), {
        status: 400,
        headers: { ...corsHeaders, "Content-Type": "application/json" },
      });
    }

    const startTime = Date.now();

    // 5. Dual-Engine Step 1: Speech-to-Text with gemini-3.5-transcribe
    const transcribeUrl = `https://generativelanguage.googleapis.com/v1beta/models/gemini-3.5-transcribe:generateContent?key=${geminiApiKey}`;
    const transcribePayload = {
      contents: [
        {
          role: "user",
          parts: [
            {
              inlineData: {
                mimeType: "audio/wav",
                data: audio_base64,
              },
            },
            {
              text: "Transcribe this audio accurately. If silent or empty, output [SILENT].",
            },
          ],
        },
      ],
      generationConfig: {
        temperature: 0.0,
      },
    };

    const transcribeRes = await fetch(transcribeUrl, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify(transcribePayload),
    });

    if (!transcribeRes.ok) {
      const errText = await transcribeRes.text();
      return new Response(JSON.stringify({ error: `Transcription API Error: ${errText}` }), {
        status: 502,
        headers: { ...corsHeaders, "Content-Type": "application/json" },
      });
    }

    const transcribeData = await transcribeRes.json();
    let verbatimTranscript = "";
    const candidateParts = transcribeData?.candidates?.[0]?.content?.parts || [];
    for (const part of candidateParts) {
      if (part.text) verbatimTranscript += part.text;
    }
    verbatimTranscript = verbatimTranscript.trim();

    if (verbatimTranscript === "[SILENT]" || !verbatimTranscript) {
      return new Response(
        JSON.stringify({
          original_transcript: "",
          structured_output: "",
          is_silent: true,
          free_requests_left: wallet.free_requests_left,
          balance_credits: wallet.balance_credits,
        }),
        {
          status: 200,
          headers: { ...corsHeaders, "Content-Type": "application/json" },
        }
      );
    }

    // 6. Dual-Engine Step 2: Structuring / Rewriting with gemini-3.5-flash-lite
    let structuredOutput = verbatimTranscript;

    if (mode !== "polish" || custom_instruction.length > 0) {
      const systemInstruction = buildSystemPrompt(mode, custom_instruction, app_name, dictionary_terms);
      const rewriteUrl = `https://generativelanguage.googleapis.com/v1beta/models/gemini-3.5-flash-lite:generateContent?key=${geminiApiKey}`;

      const rewritePayload = {
        systemInstruction: {
          parts: [{ text: systemInstruction }],
        },
        contents: [
          {
            role: "user",
            parts: [
              {
                text: `Transform the following spoken transcript according to your system instructions:\n\n"""\n${verbatimTranscript}\n"""`,
              },
            ],
          },
        ],
        generationConfig: {
          temperature: 0.3,
          thinkingConfig: {
            thinkingBudget: 0, // Strict zero-thinking budget to save cost & latency
          },
        },
      };

      const rewriteRes = await fetch(rewriteUrl, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify(rewritePayload),
      });

      if (rewriteRes.ok) {
        const rewriteData = await rewriteRes.json();
        let rewriteText = "";
        const parts = rewriteData?.candidates?.[0]?.content?.parts || [];
        for (const part of parts) {
          if (part.text && !part.thought) rewriteText += part.text;
        }
        if (rewriteText.trim().length > 0) {
          structuredOutput = rewriteText.trim();
        }
      }
    }

    // 7. Atomic Wallet Deduction
    const audioSeconds = Math.max(1, Math.round(audio_duration_seconds));
    const { data: deductionResult, error: deductError } = await supabase.rpc("deduct_wallet_usage", {
      p_user_id: user.id,
      p_audio_seconds: audioSeconds,
      p_session_id: `dictate_${Date.now()}`,
    });

    if (deductError) {
      console.error("Deduction error:", deductError);
    }

    const latencyMs = Date.now() - startTime;

    return new Response(
      JSON.stringify({
        original_transcript: verbatimTranscript,
        structured_output: structuredOutput,
        latency_ms: latencyMs,
        free_requests_left: deductionResult?.free_requests_left ?? wallet.free_requests_left,
        balance_credits: deductionResult?.balance_credits ?? wallet.balance_credits,
        is_free_request: deductionResult?.is_free_request ?? false,
      }),
      {
        status: 200,
        headers: { ...corsHeaders, "Content-Type": "application/json" },
      }
    );
  } catch (err: any) {
    return new Response(JSON.stringify({ error: err.message || "Internal server error" }), {
      status: 500,
      headers: { ...corsHeaders, "Content-Type": "application/json" },
    });
  }
});

function buildSystemPrompt(mode: string, customInstruction: string, appName: string, dictionaryTerms: string[]): string {
  let base = "";
  switch (mode) {
    case "structured_prompt":
      base = `You are Svaram's Structured Prompt engine.
Convert the user's spoken thoughts into a clean, structured, high-signal AI prompt ready to paste into an LLM or coding assistant.
Rules:
1. Output ONLY the final structured prompt—never include conversational filler like "Here is your prompt:".
2. Resolve any spoken self-corrections.
3. Use clean markdown sections: **Objective:**, **Context & Key Points:**, **Output Requirements:**.`;
      break;
    case "key_points":
      base = `Extract the core items from the speech into a clean, concise bulleted list (• ). Strip filler words and output ONLY bullets.`;
      break;
    case "formal":
      base = `Rewrite the spoken message in a polished, professional, executive tone. Output ONLY the formal text.`;
      break;
    case "short":
      base = `Condense what was said into 1-2 punchy, direct sentences without losing meaning. Output ONLY the condensed text.`;
      break;
    case "long":
      base = `Expand the spoken thoughts into a thorough, well-structured, articulate paragraph. Output ONLY the expanded text.`;
      break;
    default:
      base = `Clean up the transcript by removing filler words, fixing punctuation, and improving flow while preserving authentic voice.`;
      break;
  }

  if (customInstruction.trim().length > 0) {
    base = customInstruction;
  }

  const extras: string[] = [];
  if (appName) {
    extras.push(`Active application where user is typing: ${appName}. Tailor formatting appropriately.`);
  }
  if (dictionaryTerms.length > 0) {
    extras.push(`Preferred spelling vocabulary: ${dictionaryTerms.join(", ")}`);
  }

  if (extras.length > 0) {
    return `${base}\n\nContext:\n${extras.join("\n")}`;
  }
  return base;
}
