# Svaram Backend: Supabase Pay-As-You-Go Architecture

This directory contains the production-ready Supabase backend for Svaram's managed pay-as-you-go credit wallet.

## Live Deployment Status

- **Supabase Project:** `svaram` (`bphgqkpyuebnqaoosszg`)
- **Supabase Region:** `ap-south-1` (Mumbai, India)
- **Supabase Base URL:** `https://bphgqkpyuebnqaoosszg.supabase.co`
- **Edge Functions Base URL:** `https://bphgqkpyuebnqaoosszg.supabase.co/functions/v1`
- **Web App & Top-Up Portal:** `https://svaram-app.vercel.app` (Vercel Project `svaram`)

## Architecture

- **Database:** PostgreSQL with Row Level Security (RLS) and atomic credit reservation/deduction functions.
- **Ledger:** Append-only `transactions` table recording all grants, top-ups, and audio usage.
- **Active Edge Functions:**
  - `/dictate` (ACTIVE): Dual-engine pipeline (`gemini-3.5-transcribe` + `gemini-3.5-flash-lite`), atomic wallet deduction, returns transcript + formatted text.
  - `/transform` (ACTIVE): Style pill reformatting with `gemini-3.5-flash-lite` (0 credits / free).
  - `/create-topup-link` (ACTIVE): Generates Razorpay Payment Links for ₹99, ₹299, and ₹999 packs.
  - `/razorpay-webhook` (ACTIVE): Verifies HMAC-SHA256 signature and credits user wallet atomically.
  - `/wallet` (ACTIVE): Returns user wallet balance and free requests left.

---

## Deployment & Setup Guide

### 1. Create a Supabase Project
1. Log in to [supabase.com](https://supabase.com) and click **New Project**.
2. Name: `svaram-backend`.
3. Region: **South Asia (Mumbai) - `ap-south-1`** (Crucial for sub-100ms latency across India).
4. Note your **Project Reference ID**, **Project URL**, and **Service Role API Key** from **Project Settings → API**.

### 2. Push Database Schema & Migrations
From this repository's root:
```bash
# Log in to Supabase CLI
supabase login

# Link your remote project
supabase link --project-ref <your-project-ref>

# Push the schema and atomic functions
supabase db push
```

### 3. Configure Supabase Environment Secrets
Run the following commands using the Supabase CLI:
```bash
# 1. Google Gemini API Master Key (Billed through Google Cloud India in INR)
supabase secrets set GEMINI_API_KEY="AIzaSy..."

# 2. Razorpay Credentials (from Razorpay Dashboard -> Settings -> API Keys)
supabase secrets set RAZORPAY_KEY_ID="rzp_live_..."
supabase secrets set RAZORPAY_KEY_SECRET="your_razorpay_secret"
supabase secrets set RAZORPAY_WEBHOOK_SECRET="your_webhook_secret"
```

### 4. Deploy Edge Functions
Deploy all 5 functions to the Mumbai region:
```bash
supabase functions deploy dictate
supabase functions deploy transform
supabase functions deploy create-topup-link
supabase functions deploy razorpay-webhook --no-verify-jwt
supabase functions deploy wallet
```
*(Note: `--no-verify-jwt` is used on `razorpay-webhook` because Razorpay signs webhooks with HMAC-SHA256 instead of Supabase user JWTs).*

---

## Razorpay Setup

1. In Razorpay Dashboard (**Settings → Webhooks**):
   - Add New Webhook:
   - URL: `https://<your-project-ref>.supabase.co/functions/v1/razorpay-webhook`
   - Secret: Enter a strong random secret and save it in `RAZORPAY_WEBHOOK_SECRET`.
   - Active Events: `payment.captured`, `payment_link.paid`.
2. Payment Methods Enabled:
   - UPI (GPay, PhonePe, Paytm, CRED) — 0% MDR on UPI rail.
   - Domestic Debit/Credit Cards.
   - NetBanking.

---

## Free Trial Policy
Every new user who signs up automatically receives **10 Free Dictation Requests** (`free_requests_left: 10`).  
Once the 10 free requests are used, the app prompts them to top up with ₹99 (100 minutes), ₹299 (300 minutes), or ₹999 (1,000 minutes).
