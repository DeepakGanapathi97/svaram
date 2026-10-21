// Svaram Supabase Edge Function: /transform
// Rewrites existing text into another style using gemini-3.5-flash-lite (Free/Unlimited for users)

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

    const geminiApiKey = Deno.env.get("GEMINI_API_KEY") ?? "";
    if (!geminiApiKey) {
      return new Response(JSON.stringify({ error: "GEMINI_API_KEY is not configured" }), {
        status: 500,
        headers: { ...corsHeaders, "Content-Type": "application/json" },
      });
    }

    const supabaseUrl = Deno.env.get("SUPABASE_URL") ?? "";
    const supabaseServiceKey = Deno.env.get("SUPABASE_SERVICE_ROLE_KEY") ?? "";
    const supabase = createClient(supabaseUrl, supabaseServiceKey);

    const jwt = authHeader.replace("Bearer ", "");
    const { data: { user }, error: userError } = await supabase.auth.getUser(jwt);

    if (userError || !user) {
      return new Response(JSON.stringify({ error: "Unauthorized" }), {
        status: 401,
        headers: { ...corsHeaders, "Content-Type": "application/json" },
      });
    }

    const body = await req.json();
    const { source_text, target_mode = "polish", custom_instruction = "" } = body;

    if (!source_text || source_text.trim().length === 0) {
      return new Response(JSON.stringify({ error: "Missing source_text" }), {
        status: 400,
        headers: { ...corsHeaders, "Content-Type": "application/json" },
      });
    }

    const wordCount = source_text.trim().split(/\s+/).length;

    // Atomic wallet deduction: checks free_transforms_left, otherwise deducts 0.10 credits
    const { data: deductResult, error: deductError } = await supabase.rpc(
      "deduct_transform_usage",
      {
        p_user_id: user.id,
        p_mode: target_mode,
        p_word_count: wordCount,
      }
    );

    if (deductError) {
      const errMsg = deductError.message || "";
      if (errMsg.includes("INSUFFICIENT_CREDITS")) {
        return new Response(
          JSON.stringify({
            error: "Low balance. Please top up your wallet to rewrite text styles.",
            code: "INSUFFICIENT_CREDITS",
          }),
          {
            status: 402,
            headers: { ...corsHeaders, "Content-Type": "application/json" },
          }
        );
      }
      return new Response(JSON.stringify({ error: `Deduction error: ${errMsg}` }), {
        status: 400,
        headers: { ...corsHeaders, "Content-Type": "application/json" },
      });
    }

    const systemInstruction = buildSystemPrompt(target_mode, custom_instruction);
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
              text: `Transform the following text according to your system instructions:\n\n"""\n${source_text}\n"""`,
            },
          ],
        },
      ],
      generationConfig: {
        temperature: 0.3,
        thinkingConfig: {
          thinkingLevel: "minimal",
        },
      },
    };

    const res = await fetch(rewriteUrl, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify(rewritePayload),
    });

    if (!res.ok) {
      const errText = await res.text();
      return new Response(JSON.stringify({ error: `API Error: ${errText}` }), {
        status: 502,
        headers: { ...corsHeaders, "Content-Type": "application/json" },
      });
    }

    const data = await res.json();
    let transformedText = "";
    const parts = data?.candidates?.[0]?.content?.parts || [];
    for (const part of parts) {
      if (part.text && !part.thought) transformedText += part.text;
    }

    return new Response(
      JSON.stringify({
        transformed_text: transformedText.trim().length > 0 ? transformedText.trim() : source_text,
        target_mode,
        remaining_credits: deductResult?.balance_credits ?? 0.0,
        remaining_free_transforms: deductResult?.free_transforms_left ?? 0,
        remaining_free_requests: deductResult?.free_requests_left ?? 0,
        is_free_transform: deductResult?.is_free_transform ?? false,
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

function buildSystemPrompt(mode: string, customInstruction: string): string {
  if (customInstruction && customInstruction.trim().length > 0) {
    return customInstruction;
  }
  switch (mode) {
    case "structured_prompt":
      return `Convert the text into a clean, structured AI prompt with sections: **Objective:**, **Context & Key Points:**, **Output Requirements:**. Output ONLY the prompt.`;
    case "key_points":
      return `Distill the text into a concise bulleted list of key points (• ). Output ONLY the bullets.`;
    case "formal":
      return `Rewrite the text into an executive, highly professional tone. Output ONLY the rewritten text.`;
    case "short":
      return `Condense the text into 1-2 sharp sentences. Output ONLY the condensed version.`;
    case "long":
      return `Expand the text into an articulate, well-structured paragraph. Output ONLY the expanded text.`;
    default:
      return `Polish the text by fixing grammar, punctuation, and flow while keeping the authentic voice. Output ONLY the polished text.`;
  }
}
