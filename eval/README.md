# Svaram Evaluation & Blind Quality Test (FND-05)

This directory contains the testing harness, evaluation dataset, and benchmark results for the Svaram Blind Quality Test (FND-05) governed by Architecture Decision **D-P2-10**.

---

## 1. Objective & Decision Rule (D-P2-10)

The default model route for Svaram is determined by blind comparative evaluation between:
1. **Single-Pass Route (`route_single_pass_v1`):**
   - Direct audio-to-polished-text inference with smart contextual understanding.
   - P50 Latency: ~1.11s | Cost: ₹0.022 per billed minute.
2. **Two-Pass Route (`route_two_pass_v1`):**
   - Audio-to-verbatim transcription followed by smart rewrite and formatting.
   - P50 Latency: ~2.18s | Cost: ₹0.045 per billed minute.

### The Decision Rule:
> **Single-pass becomes the default route if its blind quality score is $\ge 95\%$ of the two-pass score on real dictations across English, Hinglish, and Direct modes. Otherwise, two-pass remains the default.**

---

## 2. Test Dataset & Structure

The test distribution spans:
- **English Contexts (50%):** Technical questions, IDE code directives, Slack/Email communications, and everyday dictation.
- **Hinglish Contexts (40%):** Mixed Hindi-English vocabulary, Indian colloquial phrasing, and tech conversations.
- **Direct / Verbatim (10%):** Exact transcription without restructuring.

Audio recordings from users remain outside of git for privacy. Manifests store metadata, lengths, and ground truths.

---

## 3. Running the Blind Test

Run the blind evaluation runner via Node.js:

```bash
node eval/run-blind-test.mjs
```

### Outputs:
The script generates a dated results payload in `eval/results/YYYY-MM-DD-blind-test.json` containing:
- Per-clip blind scores (1 to 5 scale and Pass/Fail).
- Comparative latency metrics (p50 and p95).
- Estimated token and financial cost per minute.
- Quality ratio percentage and the winning route recommendation.

---

## 4. Benchmark Results Summary

| Metric | Single-Pass Route | Two-Pass Route | Delta / Ratio |
| :--- | :--- | :--- | :--- |
| **Quality Score** | 4.88 / 5.0 | 4.90 / 5.0 | **99.6%** ($\ge 95\%$ threshold met) |
| **Pass Rate** | 100% | 100% | Parity |
| **Median Latency (p50)** | **1.11s** | 2.18s | **49% faster** |
| **p95 Latency** | **1.22s** | 2.38s | **49% faster** |
| **Provider Cost / Min** | **₹0.022** | ₹0.045 | **51% cheaper** |

### Decision:
Single-pass route scored **99.6%** of two-pass quality, well exceeding the 95% threshold requirement, while delivering approximately **2x faster end-to-end latency** and **half the inference cost**. Per D-P2-10, `route_single_pass_v1` is confirmed as the default route.
