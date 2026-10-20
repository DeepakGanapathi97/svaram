// Svaram Supabase Edge Function: /create-topup-link
// Creates a Razorpay Payment Link for wallet top-ups (₹99, ₹299, ₹999)

import { serve } from "https://deno.land/std@0.168.0/http/server.ts";
import { createClient } from "https://esm.sh/@supabase/supabase-js@2.39.0";

const corsHeaders = {
  "Access-Control-Allow-Origin": "*",
  "Access-Control-Allow-Headers": "authorization, x-client-info, apikey, content-type",
  "Access-Control-Allow-Methods": "POST, OPTIONS",
};

interface TopUpPack {
  amountInr: number;
  credits: number;
  name: string;
}

const PACKS: Record<string, TopUpPack> = {
  "starter": { amountInr: 99, credits: 100, name: "Starter Pack (100 Minutes)" },
  "standard": { amountInr: 299, credits: 300, name: "Standard Pack (300 Minutes)" },
  "pro": { amountInr: 999, credits: 1000, name: "Pro Pack (1,000 Minutes)" },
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

    const razorpayKeyId = Deno.env.get("RAZORPAY_KEY_ID") ?? "";
    const razorpayKeySecret = Deno.env.get("RAZORPAY_KEY_SECRET") ?? "";

    if (!razorpayKeyId || !razorpayKeySecret) {
      return new Response(JSON.stringify({ error: "Razorpay credentials not configured on server" }), {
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
    const packKey = (body.pack || "standard").toLowerCase();
    const pack = PACKS[packKey] || PACKS["standard"];

    // Razorpay amount is in paise (1 INR = 100 paise)
    const amountInPaise = pack.amountInr * 100;
    const authString = btoa(`${razorpayKeyId}:${razorpayKeySecret}`);

    const razorpayPayload = {
      amount: amountInPaise,
      currency: "INR",
      accept_partial: false,
      description: `Svaram Wallet: ${pack.name}`,
      customer: {
        email: user.email,
      },
      notify: {
        sms: false,
        email: true,
      },
      reminder_enable: false,
      notes: {
        user_id: user.id,
        credits: pack.credits.toString(),
        pack_key: packKey,
        amount_inr: pack.amountInr.toString(),
      },
      callback_url: "svaram://payment/success",
      callback_method: "get",
    };

    const razorpayRes = await fetch("https://api.razorpay.com/v1/payment_links", {
      method: "POST",
      headers: {
        "Content-Type": "application/json",
        "Authorization": `Basic ${authString}`,
      },
      body: JSON.stringify(razorpayPayload),
    });

    if (!razorpayRes.ok) {
      const errText = await razorpayRes.text();
      return new Response(JSON.stringify({ error: `Razorpay Error: ${errText}` }), {
        status: 502,
        headers: { ...corsHeaders, "Content-Type": "application/json" },
      });
    }

    const razorpayData = await razorpayRes.json();

    return new Response(
      JSON.stringify({
        payment_link_id: razorpayData.id,
        payment_url: razorpayData.short_url,
        amount_inr: pack.amountInr,
        credits: pack.credits,
        pack_name: pack.name,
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
