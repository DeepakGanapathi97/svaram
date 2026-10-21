// Svaram Live Backend & Vercel Verification Test Suite
// Verifies all deployed Supabase Edge Functions, CORS headers, security barriers, and Vercel portal.

const SUPABASE_BASE = "https://bphgqkpyuebnqaoosszg.supabase.co/functions/v1";
const VERCEL_APP = "https://svaram-app.vercel.app";

let passed = 0;
let failed = 0;

function assert(condition, message) {
  if (condition) {
    console.log(`  ✓ PASS: ${message}`);
    passed++;
  } else {
    console.error(`  ✗ FAIL: ${message}`);
    failed++;
  }
}

async function runTests() {
  console.log("=================================================");
  console.log(" Running Svaram Pay-As-You-Go Live Verification  ");
  console.log("=================================================\n");

  // 1. Test Vercel Web Landing & Top-Up Portal
  console.log("1. Testing Vercel Portal (svaram-app.vercel.app)...");
  try {
    const res = await fetch(VERCEL_APP);
    assert(res.status === 200, `Vercel portal returns HTTP 200 (Got ${res.status})`);
    const html = await res.text();
    assert(html.includes("Svaram"), "Vercel portal HTML contains 'Svaram'");
    assert(html.includes("Starter Pack"), "Vercel portal contains Top-Up Packs");
    assert(html.includes("bphgqkpyuebnqaoosszg"), "Vercel portal contains Supabase project reference");
  } catch (err) {
    assert(false, `Vercel portal fetch failed: ${err.message}`);
  }

  // 2. Test /wallet Edge Function
  console.log("\n2. Testing Supabase Edge Function: /wallet...");
  try {
    const optRes = await fetch(`${SUPABASE_BASE}/wallet`, { method: "OPTIONS" });
    assert(optRes.status === 200, `OPTIONS /wallet returns HTTP 200 CORS preflight`);
    assert(optRes.headers.get("access-control-allow-origin") === "*", "CORS allow-origin is *");

    const unauthRes = await fetch(`${SUPABASE_BASE}/wallet`, { method: "GET" });
    assert(unauthRes.status === 401, `GET /wallet without JWT returns 401 Unauthorized (Got ${unauthRes.status})`);
  } catch (err) {
    assert(false, `/wallet test failed: ${err.message}`);
  }

  // 3. Test /transform Edge Function
  console.log("\n3. Testing Supabase Edge Function: /transform...");
  try {
    const optRes = await fetch(`${SUPABASE_BASE}/transform`, { method: "OPTIONS" });
    assert(optRes.status === 200, `OPTIONS /transform returns HTTP 200 CORS preflight`);

    const unauthRes = await fetch(`${SUPABASE_BASE}/transform`, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ text: "Hello", style: "formal" }),
    });
    assert(unauthRes.status === 401, `POST /transform without JWT returns 401 Unauthorized (Got ${unauthRes.status})`);
  } catch (err) {
    assert(false, `/transform test failed: ${err.message}`);
  }

  // 4. Test /dictate Edge Function
  console.log("\n4. Testing Supabase Edge Function: /dictate...");
  try {
    const optRes = await fetch(`${SUPABASE_BASE}/dictate`, { method: "OPTIONS" });
    assert(optRes.status === 200, `OPTIONS /dictate returns HTTP 200 CORS preflight`);

    const unauthRes = await fetch(`${SUPABASE_BASE}/dictate`, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ audio_base64: "dGVzdA==" }),
    });
    assert(unauthRes.status === 401, `POST /dictate without JWT returns 401 Unauthorized (Got ${unauthRes.status})`);
  } catch (err) {
    assert(false, `/dictate test failed: ${err.message}`);
  }

  // 5. Test /create-topup-link Edge Function
  console.log("\n5. Testing Supabase Edge Function: /create-topup-link...");
  try {
    const optRes = await fetch(`${SUPABASE_BASE}/create-topup-link`, { method: "OPTIONS" });
    assert(optRes.status === 200, `OPTIONS /create-topup-link returns HTTP 200 CORS preflight`);

    const unauthRes = await fetch(`${SUPABASE_BASE}/create-topup-link`, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ pack: "standard" }),
    });
    assert(unauthRes.status === 401, `POST /create-topup-link without JWT returns 401 Unauthorized (Got ${unauthRes.status})`);
  } catch (err) {
    assert(false, `/create-topup-link test failed: ${err.message}`);
  }

  // 6. Test /razorpay-webhook Edge Function
  console.log("\n6. Testing Supabase Edge Function: /razorpay-webhook...");
  try {
    const noSigRes = await fetch(`${SUPABASE_BASE}/razorpay-webhook`, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ event: "payment.captured" }),
    });
    assert(noSigRes.status === 400, `POST /razorpay-webhook without signature returns 400 Bad Request (Got ${noSigRes.status})`);

    const fakeSigRes = await fetch(`${SUPABASE_BASE}/razorpay-webhook`, {
      method: "POST",
      headers: {
        "Content-Type": "application/json",
        "x-razorpay-signature": "deadbeef1234567890abcdef",
      },
      body: JSON.stringify({ event: "payment.captured" }),
    });
    assert(fakeSigRes.status === 400, `POST /razorpay-webhook with invalid HMAC signature returns 400 Bad Request (Got ${fakeSigRes.status})`);
  } catch (err) {
    assert(false, `/razorpay-webhook test failed: ${err.message}`);
  }

  console.log("\n=================================================");
  console.log(` Summary: ${passed} Passed, ${failed} Failed`);
  console.log("=================================================");

  if (failed > 0) {
    process.exit(1);
  }
}

runTests();
