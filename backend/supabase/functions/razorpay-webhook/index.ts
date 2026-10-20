// Svaram Supabase Edge Function: /razorpay-webhook
// Securely receives Razorpay webhook events, verifies HMAC-SHA256 signature, and credits the user's wallet.

import { serve } from "https://deno.land/std@0.168.0/http/server.ts";
import { createClient } from "https://esm.sh/@supabase/supabase-js@2.39.0";
import { hmac } from "https://deno.land/x/hmac@v2.0.1/mod.ts";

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

    // Verify HMAC-SHA256 signature
    const expectedSignature = hmac("sha256", webhookSecret, rawBody, "utf8", "hex");
    if (signature !== expectedSignature) {
      console.error("Razorpay webhook signature mismatch");
      return new Response("Invalid signature", { status: 400 });
    }

    const event = JSON.parse(rawBody);
    const eventType = event.event;

    // Handle payment.captured or payment_link.paid
    if (eventType === "payment.captured" || eventType === "payment_link.paid") {
      const payloadEntity = event.payload?.payment_link?.entity || event.payload?.payment?.entity;
      const notes = payloadEntity?.notes || {};

      const userId = notes.user_id;
      const creditsToAdd = parseFloat(notes.credits || "0");
      const amountInr = parseFloat(notes.amount_inr || "0");
      const paymentId = payloadEntity?.id || event.payload?.payment?.entity?.id || `rzp_${Date.now()}`;
      const packName = notes.pack_key ? `Svaram ${notes.pack_key.toUpperCase()} Pack` : "Top-up Pack";

      if (!userId || creditsToAdd <= 0) {
        console.warn("Webhook received without valid user_id or credits in notes:", notes);
        return new Response("OK (Ignored - No user_id)", { status: 200 });
      }

      // Initialize Supabase Admin Client
      const supabaseUrl = Deno.env.get("SUPABASE_URL") ?? "";
      const supabaseServiceKey = Deno.env.get("SUPABASE_SERVICE_ROLE_KEY") ?? "";
      const supabase = createClient(supabaseUrl, supabaseServiceKey);

      // Execute atomic, idempotent top-up
      const { data, error } = await supabase.rpc("credit_wallet_topup", {
        p_user_id: userId,
        p_credits_to_add: creditsToAdd,
        p_payment_id: paymentId,
        p_amount_inr: amountInr,
        p_pack_name: packName,
      });

      if (error) {
        console.error("Failed to credit wallet via RPC:", error);
        return new Response("Database error", { status: 500 });
      }

      console.log(`Successfully credited ${creditsToAdd} credits to user ${userId} for payment ${paymentId}`);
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
