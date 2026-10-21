// Svaram Supabase Edge Function: /razorpay-webhook
// Securely receives Razorpay webhook events, verifies HMAC-SHA256 signature, and credits the user's wallet.
// Supports BOTH:
// 1. Official API payment links (with user_id in notes)
// 2. Direct razorpay.me/@deepakganapathi payments (matches by payer email and amount)

import { serve } from "https://deno.land/std@0.168.0/http/server.ts";
import { createClient } from "https://esm.sh/@supabase/supabase-js@2.39.0";

async function verifyHmacSha256(secret: string, body: string, signature: string): Promise<boolean> {
  const encoder = new TextEncoder();
  const key = await crypto.subtle.importKey(
    "raw",
    encoder.encode(secret),
    { name: "HMAC", hash: "SHA-256" },
    false,
    ["sign"]
  );
  const signatureBytes = await crypto.subtle.sign("HMAC", key, encoder.encode(body));
  const hashArray = Array.from(new Uint8Array(signatureBytes));
  const computedHex = hashArray.map((b) => b.toString(16).padStart(2, "0")).join("");
  return computedHex.toLowerCase() === signature.toLowerCase();
}

serve(async (req) => {
  if (req.method !== "POST") {
    return new Response("Method Not Allowed", { status: 405 });
  }

  try {
    const signature = req.headers.get("x-razorpay-signature");
    const webhookSecret = Deno.env.get("RAZORPAY_WEBHOOK_SECRET") ?? "";

    if (!signature || !webhookSecret) {
      return new Response("Missing signature or webhook secret", { status: 400 });
    }

    const rawBody = await req.text();

    // Verify HMAC-SHA256 signature using native Web Crypto API
    const isValid = await verifyHmacSha256(webhookSecret, rawBody, signature);
    if (!isValid) {
      console.error("Razorpay webhook signature mismatch");
      return new Response("Invalid signature", { status: 400 });
    }

    const event = JSON.parse(rawBody);
    const eventType = event.event;

    // Handle payment.captured or payment_link.paid
    if (eventType === "payment.captured" || eventType === "payment_link.paid") {
      const payloadEntity = event.payload?.payment_link?.entity || event.payload?.payment?.entity;
      const notes = payloadEntity?.notes || {};

      let resolvedUserId = notes.user_id;
      let creditsToAdd = parseFloat(notes.credits || "0");
      let amountInr = parseFloat(notes.amount_inr || "0");

      if (!amountInr && payloadEntity?.amount) {
        amountInr = payloadEntity.amount / 100; // Razorpay amounts are in paise
      }

      const paymentId = payloadEntity?.id || event.payload?.payment?.entity?.id || `rzp_${Date.now()}`;
      let packName = notes.pack_key ? `Svaram ${notes.pack_key.toUpperCase()} Pack` : "Top-up Pack";

      // Initialize Supabase Admin Client
      const supabaseUrl = Deno.env.get("SUPABASE_URL") ?? "";
      const supabaseServiceKey = Deno.env.get("SUPABASE_SERVICE_ROLE_KEY") ?? "";
      const supabase = createClient(supabaseUrl, supabaseServiceKey);

      // Fallback for razorpay.me/@deepakganapathi payments without notes.user_id
      if (!resolvedUserId) {
        const payerEmail = payloadEntity?.email || payloadEntity?.customer?.email || notes.email;
        if (payerEmail) {
          const { data: profile } = await supabase
            .from("profiles")
            .select("id")
            .ilike("email", payerEmail)
            .maybeSingle();

          if (profile?.id) {
            resolvedUserId = profile.id;
            console.log(`Matched razorpay.me payment to user ${resolvedUserId} via email ${payerEmail}`);
          }
        }

        if (resolvedUserId && creditsToAdd <= 0 && amountInr > 0) {
          if (amountInr >= 999) {
            creditsToAdd = 1000;
            packName = "Svaram PRO Pack (razorpay.me)";
          } else if (amountInr >= 299) {
            creditsToAdd = 300;
            packName = "Svaram STANDARD Pack (razorpay.me)";
          } else if (amountInr >= 99) {
            creditsToAdd = 100;
            packName = "Svaram STARTER Pack (razorpay.me)";
          } else {
            creditsToAdd = amountInr; // 1 INR = 1 Credit
            packName = `Custom Top-up (₹${amountInr})`;
          }
        }
      }

      if (!resolvedUserId || creditsToAdd <= 0) {
        console.warn("Webhook received without resolvable user_id or credits:", {
          notes,
          email: payloadEntity?.email,
          amountInr
        });
        return new Response("OK (Ignored - User not found or zero credits)", { status: 200 });
      }

      // Execute atomic, idempotent top-up
      const { data, error } = await supabase.rpc("credit_wallet_topup", {
        p_user_id: resolvedUserId,
        p_credits_to_add: creditsToAdd,
        p_payment_id: paymentId,
        p_amount_inr: amountInr,
        p_pack_name: packName,
      });

      if (error) {
        console.error("Failed to credit wallet via RPC:", error);
        return new Response("Database error", { status: 500 });
      }

      console.log(`Successfully credited ${creditsToAdd} credits to user ${resolvedUserId} for payment ${paymentId}`);
      return new Response(JSON.stringify({ success: true, result: data }), {
        status: 200,
        headers: { "Content-Type": "application/json" },
      });
    }

    return new Response("Ignored event type", { status: 200 });
  } catch (err: any) {
    console.error("Webhook error:", err);
    return new Response(err.message || "Webhook processing failed", { status: 500 });
  }
});
