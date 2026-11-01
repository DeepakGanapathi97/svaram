import { Router, Request, Response } from 'express';
import { supabaseAdmin } from '../services/supabase';
import { processVoiceWithGemini } from '../services/gemini';

export const transcribeRouter = Router();

transcribeRouter.post('/transcribe', async (req: Request, res: Response): Promise<void> => {
  try {
    const authHeader = req.headers.authorization;
    if (!authHeader || !authHeader.startsWith('Bearer ')) {
      res.status(401).json({ error: 'Missing or invalid Authorization header' });
      return;
    }

    const token = authHeader.replace('Bearer ', '').trim();

    // 1. Verify User from Token
    const { data: { user }, error: userError } = await supabaseAdmin.auth.getUser(token);
    if (userError || !user) {
      res.status(401).json({ error: 'Invalid or expired user session' });
      return;
    }

    // 2. Verify User Status in Profiles
    const { data: profile, error: profileError } = await supabaseAdmin
      .from('profiles')
      .select('status, role')
      .eq('id', user.id)
      .single();

    if (profileError || !profile) {
      res.status(404).json({ error: 'User profile not found' });
      return;
    }

    if (profile.status !== 'approved' && profile.role !== 'admin' && profile.role !== 'owner') {
      res.status(403).json({
        error: 'ACCOUNT_RESTRICTED',
        message: profile.status === 'pending_approval'
          ? 'Your demo account is awaiting administrator approval.'
          : 'Your account access has been restricted by an administrator.',
        status: profile.status,
      });
      return;
    }

    // 3. Verify Wallet Quota
    const { data: wallet, error: walletError } = await supabaseAdmin
      .from('wallets')
      .select('free_requests_left, balance_credits, is_active')
      .eq('user_id', user.id)
      .single();

    if (walletError || !wallet || !wallet.is_active) {
      res.status(403).json({ error: 'Wallet inactive or not found' });
      return;
    }

    if (wallet.free_requests_left <= 0 && wallet.balance_credits <= 0) {
      res.status(402).json({
        error: 'QUOTA_EXHAUSTED',
        message: 'You have used all trial dictations. Please recharge your wallet balance.',
      });
      return;
    }

    // 4. Parse request payload
    const {
      audioBase64,
      audioSeconds = 5,
      mode = 'smartDictate',
      customSystemInstruction = '',
      appContext = {},
      dictionaryTerms = [],
    } = req.body;

    if (!audioBase64) {
      res.status(400).json({ error: 'Missing audioBase64 payload' });
      return;
    }

    // 5. Call Gemini 3.8 Flash using server-side GEMINI_API_KEY
    const geminiResult = await processVoiceWithGemini({
      audioBase64,
      audioSeconds,
      mode,
      customSystemInstruction,
      appContext,
      dictionaryTerms,
    });

    // 6. Deduct usage in Supabase
    const sessionId = `ses_${Date.now()}_${Math.random().toString(36).substring(2, 7)}`;
    const { data: deductionResult } = await supabaseAdmin.rpc('deduct_wallet_usage', {
      p_user_id: user.id,
      p_session_id: sessionId,
      p_audio_seconds: Math.max(1, Math.round(audioSeconds)),
    });

    res.json({
      success: true,
      originalTranscript: geminiResult.originalTranscript,
      structuredOutput: geminiResult.structuredOutput,
      actionTag: geminiResult.actionTag || 'DICTATION',
      remainingRequests: deductionResult?.free_requests_left ?? wallet.free_requests_left - 1,
      balanceCredits: deductionResult?.balance_credits ?? wallet.balance_credits,
      isFreeRequest: deductionResult?.is_free_request ?? true,
    });
  } catch (err: any) {
    res.status(500).json({ error: err.message || 'Internal server error' });
  }
});
