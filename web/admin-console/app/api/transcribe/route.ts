import { createAdminClient } from '@/lib/supabase/admin';
import { NextResponse } from 'next/server';

export async function POST(request: Request) {
  try {
    const authHeader = request.headers.get('Authorization');
    if (!authHeader || !authHeader.startsWith('Bearer ')) {
      return NextResponse.json({ error: 'Missing or invalid Authorization header' }, { status: 401 });
    }

    const token = authHeader.replace('Bearer ', '').trim();
    const adminClient = createAdminClient();

    // 1. Verify User from Token
    const { data: { user }, error: userError } = await adminClient.auth.getUser(token);
    if (userError || !user) {
      return NextResponse.json({ error: 'Invalid or expired user session' }, { status: 401 });
    }

    // 2. Verify User Status (Must be 'approved')
    const { data: profile, error: profileError } = await adminClient
      .from('profiles')
      .select('status, role')
      .eq('id', user.id)
      .single();

    if (profileError || !profile) {
      return NextResponse.json({ error: 'User profile not found' }, { status: 404 });
    }

    if (profile.status !== 'approved' && profile.role !== 'admin' && profile.role !== 'owner') {
      return NextResponse.json({
        error: 'ACCOUNT_RESTRICTED',
        message: profile.status === 'pending_approval' 
          ? 'Your demo account is awaiting administrator approval.' 
          : 'Your account access has been restricted by an administrator.',
        status: profile.status,
      }, { status: 403 });
    }

    // 3. Verify Wallet Quota
    const { data: wallet, error: walletError } = await adminClient
      .from('wallets')
      .select('free_requests_left, balance_credits, is_active')
      .eq('user_id', user.id)
      .single();

    if (walletError || !wallet || !wallet.is_active) {
      return NextResponse.json({ error: 'Wallet inactive or not found' }, { status: 403 });
    }

    if (wallet.free_requests_left <= 0 && wallet.balance_credits <= 0) {
      return NextResponse.json({
        error: 'QUOTA_EXHAUSTED',
        message: 'You have used all trial dictations. Please recharge your wallet balance.',
      }, { status: 402 });
    }

    // 4. Parse payload
    const body = await request.json();
    const { 
      audioBase64, 
      audioSeconds = 5, 
      mode = 'smartDictate', 
      customSystemInstruction = '',
      appContext = {},
      dictionaryTerms = []
    } = body;

    if (!audioBase64) {
      return NextResponse.json({ error: 'Missing audioBase64 payload' }, { status: 400 });
    }

    // 5. Call Gemini 3.8 Flash using server-side GEMINI_API_KEY
    const geminiApiKey = process.env.GEMINI_API_KEY;
    if (!geminiApiKey) {
      return NextResponse.json({ 
        error: 'GEMINI_KEY_NOT_CONFIGURED',
        message: 'Server Gemini API key is missing. Please set GEMINI_API_KEY in Vercel environment variables.' 
      }, { status: 500 });
    }

    // Prepare prompt
    const systemPrompt = `You are Svaram, an ultra-fast, intelligent, and context-aware speech-to-text dictation and action assistant for macOS and desktop.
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

    const geminiResponse = await fetch(geminiUrl, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(geminiPayload),
    });

    if (!geminiResponse.ok) {
      const errText = await geminiResponse.text();
      return NextResponse.json({ 
        error: 'GEMINI_API_ERROR', 
        status: geminiResponse.status, 
        message: errText 
      }, { status: 502 });
    }

    const geminiResult = await geminiResponse.json();
    const candidateText = geminiResult.candidates?.[0]?.content?.parts?.[0]?.text;

    let parsedResult = {
      originalTranscript: '',
      structuredOutput: '',
      actionTag: 'DICTATION',
    };

    try {
      if (candidateText) {
        parsedResult = JSON.parse(candidateText);
      }
    } catch {
      parsedResult.originalTranscript = candidateText || '';
      parsedResult.structuredOutput = candidateText || '';
    }

    // 6. Deduct Usage in Supabase
    const sessionId = `ses_${Date.now()}_${Math.random().toString(36).substring(2, 7)}`;
    const { data: deductionResult } = await adminClient.rpc('deduct_wallet_usage', {
      p_user_id: user.id,
      p_session_id: sessionId,
      p_audio_seconds: Math.max(1, Math.round(audioSeconds)),
    });

    return NextResponse.json({
      success: true,
      originalTranscript: parsedResult.originalTranscript,
      structuredOutput: parsedResult.structuredOutput,
      actionTag: parsedResult.actionTag || 'DICTATION',
      remainingRequests: deductionResult?.free_requests_left ?? wallet.free_requests_left - 1,
      balanceCredits: deductionResult?.balance_credits ?? wallet.balance_credits,
      isFreeRequest: deductionResult?.is_free_request ?? true,
    });
  } catch (err: any) {
    return NextResponse.json({ error: err.message || 'Internal server error' }, { status: 500 });
  }
}
