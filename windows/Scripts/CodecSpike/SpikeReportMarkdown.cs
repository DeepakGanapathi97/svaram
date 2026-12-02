using System.Globalization;
using System.Text;

namespace CodecSpike;

/// <summary>Formats the <c>CodecSpike</c> benchmark measurements into a markdown report.</summary>
internal static class SpikeReportMarkdown
{
    public static string Build(SpikeReportDocument doc)
    {
        StringBuilder sb = new();
        sb.AppendLine("# P2-S1 Windows Upload Codec Spike");
        sb.AppendLine();
        sb.AppendLine(CultureInfo.InvariantCulture, $"- **Run timestamp (UTC):** `{doc.GeneratedAtUtc:yyyy-MM-dd HH:mm:ss}Z`");
        sb.AppendLine(CultureInfo.InvariantCulture, $"- **Endpoint:** `{doc.EndpointBaseUri}api/v1/compose`");
        sb.AppendLine(CultureInfo.InvariantCulture, $"- **Host / Runtime:** `{doc.RuntimeOs}` (`{doc.RuntimeArch}`, `.NET {doc.DotNetVersion}`)");
        sb.AppendLine(CultureInfo.InvariantCulture, $"- **Call spacing / HedgePolicy:** `{doc.SpacingMs} ms` spacing between compose calls (under the proxy `60 req/min` rate limit); `HedgePolicy.Default`, rotated codec order per clip (`clipIdx % 3`), warm TLS via `PrewarmConnectionAsync`");
        sb.AppendLine();

        sb.AppendLine("## Package Licenses Verified from NuGet Packages");
        sb.AppendLine();
        sb.AppendLine("| Package | Version | Verified License | Source / Notes |");
        sb.AppendLine("| :--- | :--- | :--- | :--- |");
        sb.AppendLine("| `Concentus` | `2.2.3` | **BSD-3-Clause** (Opus / Xiph license in `.nupkg/LICENSE`) | Pure managed C# Opus codec (`github.com/lostromb/concentus`); **not MIT** as assumed in the card, permissive BSD-3-Clause |");
        sb.AppendLine("| `Concentus.Oggfile` | `1.0.7` | **MIT** (`licenseExpression: MIT` in `.nuspec`) | Ogg Opus stream reader/writer (`github.com/lostromb/concentus.oggfile`); versions `<= 1.0.6` were `MS-PL` before `1.0.7` switched to MIT |");
        sb.AppendLine("| `System.Memory` (transitive) | `>= 4.5.4` | **MIT** | `net8.0` dependency of `Concentus` (provided by .NET 10 runtime) |");
        sb.AppendLine("| `System.Numerics.Vectors` (transitive) | `>= 4.5.0` | **MIT** | `net8.0` dependency of `Concentus` (provided by .NET 10 runtime) |");
        sb.AppendLine();

        sb.AppendLine("## 1. Local Encoding Comparison (10 Clips, 16 kHz Mono PCM16)");
        sb.AppendLine();
        sb.AppendLine("- **WAV:** 16 kHz mono PCM16 (`RIFF/WAVE`, `audio/wav`)");
        sb.AppendLine("- **Ogg Opus:** 16 kHz mono, `OpusApplication.OPUS_APPLICATION_VOIP`, `Bitrate = 24_000` (24 kbps), `Concentus 2.2.3` + `Concentus.Oggfile 1.0.7` (`audio/ogg`), round-trip decoded on macOS to verify sample integrity. Note: `Concentus.Oggfile 1.0.7` (`OpusOggWriteStream.Finish()`) writes a trailing 0-byte EOS packet (`lacing=[0]`) which Gemini rejects with HTTP 400 (`Unable to process input: the file or media data is empty, corrupted, or malformed.`); `OpusOggEncoder` strips that empty page, sets `EOS` (`0x04`) on the final audio page, and recomputes its Ogg CRC-32.");
        sb.AppendLine("- **AAC ADTS (macOS baseline):** `afconvert -f adts -d aac -b 24000 -s 0 -q 127` (24 kbps CBR MPEG-4 AAC-LC ADTS at 16 kHz mono, `audio/aac`)");
        sb.AppendLine();
        sb.AppendLine("| Clip | Category | Voice | Duration (s) | WAV (B) | Ogg Opus (B) | AAC ADTS (B) | Opus Ratio | AAC Ratio | Opus Encode (ms) | VAD |");
        sb.AppendLine("| :--- | :--- | :--- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | :---: |");
        foreach (ClipEncodingSummary enc in doc.Encodings)
        {
            sb.AppendLine(string.Format(
                CultureInfo.InvariantCulture,
                "| `{0}` | {1} | {2} | {3:F2} | {4:N0} | {5:N0} | {6:N0} | {7:F1}x | {8:F1}x | {9:F1} | {10} |",
                enc.Id,
                enc.Category,
                enc.Voice,
                enc.DurationSeconds,
                enc.WavBytes,
                enc.OggBytes,
                enc.AacBytes,
                enc.OggCompressionRatio,
                enc.AacCompressionRatio,
                enc.OggEncodeMs,
                enc.HasAudibleSpeech ? "pass" : "fail"));
        }

        long totalWav = doc.Encodings.Sum(e => (long)e.WavBytes);
        long totalOgg = doc.Encodings.Sum(e => (long)e.OggBytes);
        long totalAac = doc.Encodings.Sum(e => (long)e.AacBytes);
        double totalDuration = doc.Encodings.Sum(e => e.DurationSeconds);
        sb.AppendLine(string.Format(
            CultureInfo.InvariantCulture,
            "| **Total (10 clips)** | | | **{0:F2}** | **{1:N0}** | **{2:N0}** | **{3:N0}** | **{4:F1}x** | **{5:F1}x** | **{6:F1} median** | |",
            totalDuration,
            totalWav,
            totalOgg,
            totalAac,
            (double)totalWav / Math.Max(1, totalOgg),
            (double)totalWav / Math.Max(1, totalAac),
            Percentile(doc.Encodings.Select(e => e.OggEncodeMs), 0.50)));
        sb.AppendLine();

        sb.AppendLine("## 2. Live Compose Latency Summary (`POST /api/v1/compose`)");
        sb.AppendLine();
        sb.AppendLine("| Mode | Codec | Calls (OK) | Total Audio (B) | Total JSON Body (B) | TTFT p50 (ms) | TTFT p90 (ms) | TTFT Mean (ms) | Total p50 (ms) | Total p90 (ms) | Total Mean (ms) | Backups / Retries |");
        sb.AppendLine("| :--- | :--- | :---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | :---: |");
        foreach (string mode in new[] { "Direct", "Polish" })
        {
            foreach (string codec in new[] { "wav", "ogg", "aac" })
            {
                List<LiveComposeMeasurement> group = doc.LiveRuns
                    .Where(r => string.Equals(r.Mode, mode, StringComparison.Ordinal) && string.Equals(r.Codec, codec, StringComparison.Ordinal))
                    .ToList();
                List<LiveComposeMeasurement> ok = group.Where(r => r.Error is null).ToList();
                List<double> ttfts = ok.Where(r => r.TtftMs.HasValue).Select(r => r.TtftMs!.Value).ToList();
                List<double> totals = ok.Select(r => r.TotalMs).ToList();
                int backups = ok.Count(r => r.FromBackup);
                int retries = ok.Count(r => r.HadRetry);

                sb.AppendLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "| {0} | `{1}` | {2}/{3} | {4:N0} | {5:N0} | {6} | {7} | {8} | {9} | {10} | {11} | {12} / {13} |",
                    mode,
                    codec,
                    ok.Count,
                    group.Count,
                    ok.Sum(r => (long)r.RawAudioBytes),
                    ok.Sum(r => r.JsonBodyBytes),
                    FormatMetric(Percentile(ttfts, 0.50)),
                    FormatMetric(Percentile(ttfts, 0.90)),
                    FormatMetric(ttfts.Count > 0 ? ttfts.Average() : null),
                    FormatMetric(Percentile(totals, 0.50)),
                    FormatMetric(Percentile(totals, 0.90)),
                    FormatMetric(totals.Count > 0 ? totals.Average() : null),
                    backups,
                    retries));
            }
        }

        sb.AppendLine();
        sb.AppendLine("## 3. Per-Clip Live Results (`Direct` and `Polish`)");
        sb.AppendLine();
        sb.AppendLine("| Clip | Mode | Codec | Audio (B) | JSON Body (B) | TTFB (ms) | TTFT (ms) | Total (ms) | Tokens (in / out / thk) | Status / Notes |");
        sb.AppendLine("| :--- | :--- | :--- | ---: | ---: | ---: | ---: | ---: | :---: | :--- |");
        foreach (SpikeClipEntry clip in doc.Encodings.Select(e => new SpikeClipEntry { Id = e.Id }))
        {
            foreach (string mode in new[] { "Direct", "Polish" })
            {
                foreach (string codec in new[] { "wav", "ogg", "aac" })
                {
                    LiveComposeMeasurement? run = doc.LiveRuns.FirstOrDefault(r =>
                        string.Equals(r.ClipId, clip.Id, StringComparison.Ordinal)
                        && string.Equals(r.Mode, mode, StringComparison.Ordinal)
                        && string.Equals(r.Codec, codec, StringComparison.Ordinal));
                    if (run is null)
                    {
                        continue;
                    }

                    string notes = run.Error is not null
                        ? $"ERR: {run.Error}"
                        : $"ok (att={run.AttemptCount}{(run.FromBackup ? ", backup" : string.Empty)}{(run.HadRetry ? ", retry" : string.Empty)})";
                    sb.AppendLine(string.Format(
                        CultureInfo.InvariantCulture,
                        "| `{0}` | {1} | `{2}` | {3:N0} | {4:N0} | {5:F0} | {6} | {7:F0} | {8} / {9} / {10} | {11} |",
                        run.ClipId,
                        run.Mode,
                        run.Codec,
                        run.RawAudioBytes,
                        run.JsonBodyBytes,
                        run.TtfbMs,
                        run.TtftMs.HasValue ? run.TtftMs.Value.ToString("F0", CultureInfo.InvariantCulture) : "n/a",
                        run.TotalMs,
                        run.PromptTokens,
                        run.CandidateTokens,
                        run.ThoughtsTokens,
                        notes));
                }
            }
        }

        sb.AppendLine();
        sb.AppendLine("## 4. Normalized Word-Level Differences (Direct Transcripts & Polish Parity)");
        sb.AppendLine();
        sb.AppendLine("Normalization: Unicode FormC, invariant lowercase, hyphens/slashes split to spaces, decimal dots inside numbers preserved (`3.5`, `0.25`, `1.2.1`), sentence punctuation stripped, whitespace collapsed.");
        sb.AppendLine();
        sb.AppendLine("| Clip | Opus vs AAC (Direct) | Opus vs WAV (Direct) | AAC vs WAV (Direct) | Opus vs Ref WER | AAC vs Ref WER | WAV vs Ref WER | Opus vs AAC (Polish) | Opus vs AAC Direct Diff Details |");
        sb.AppendLine("| :--- | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :--- |");
        foreach (ClipWordDiffSummary diff in doc.Diffs)
        {
            sb.AppendLine(string.Format(
                CultureInfo.InvariantCulture,
                "| `{0}` | {1}w ({2:F1}%) | {3}w ({4:F1}%) | {5}w ({6:F1}%) | {7:F1}% | {8:F1}% | {9:F1}% | {10}w ({11:F1}%) | `{12}` |",
                diff.ClipId,
                diff.OpusVsAacDirect.EditDistance,
                diff.OpusVsAacDirect.DiffPercent,
                diff.OpusVsWavDirect.EditDistance,
                diff.OpusVsWavDirect.DiffPercent,
                diff.AacVsWavDirect.EditDistance,
                diff.AacVsWavDirect.DiffPercent,
                diff.OpusVsRefDirect.DiffPercent,
                diff.AacVsRefDirect.DiffPercent,
                diff.WavVsRefDirect.DiffPercent,
                diff.OpusVsAacPolish.EditDistance,
                diff.OpusVsAacPolish.DiffPercent,
                EscapePipe(diff.OpusVsAacDirect.InlineDiff)));
        }

        int totalOpusAacEdits = doc.Diffs.Sum(d => d.OpusVsAacDirect.EditDistance);
        int totalOpusAacDenom = Math.Max(1, doc.Diffs.Sum(d => Math.Max(d.OpusVsAacDirect.ReferenceWords, d.OpusVsAacDirect.HypothesisWords)));
        int totalOpusWavEdits = doc.Diffs.Sum(d => d.OpusVsWavDirect.EditDistance);
        int totalOpusWavDenom = Math.Max(1, doc.Diffs.Sum(d => Math.Max(d.OpusVsWavDirect.ReferenceWords, d.OpusVsWavDirect.HypothesisWords)));
        int totalAacWavEdits = doc.Diffs.Sum(d => d.AacVsWavDirect.EditDistance);
        int totalAacWavDenom = Math.Max(1, doc.Diffs.Sum(d => Math.Max(d.AacVsWavDirect.ReferenceWords, d.AacVsWavDirect.HypothesisWords)));
        double corpusOpusRefWer = doc.Diffs.Sum(d => d.OpusVsRefDirect.EditDistance) * 100.0 / Math.Max(1, doc.Diffs.Sum(d => d.OpusVsRefDirect.ReferenceWords));
        double corpusAacRefWer = doc.Diffs.Sum(d => d.AacVsRefDirect.EditDistance) * 100.0 / Math.Max(1, doc.Diffs.Sum(d => d.AacVsRefDirect.ReferenceWords));
        double corpusWavRefWer = doc.Diffs.Sum(d => d.WavVsRefDirect.EditDistance) * 100.0 / Math.Max(1, doc.Diffs.Sum(d => d.WavVsRefDirect.ReferenceWords));

        sb.AppendLine(string.Format(
            CultureInfo.InvariantCulture,
            "| **Corpus aggregate** | **{0}w ({1:F2}%)** | **{2}w ({3:F2}%)** | **{4}w ({5:F2}%)** | **{6:F2}%** | **{7:F2}%** | **{8:F2}%** | **{9}w** | |",
            totalOpusAacEdits,
            totalOpusAacEdits * 100.0 / totalOpusAacDenom,
            totalOpusWavEdits,
            totalOpusWavEdits * 100.0 / totalOpusWavDenom,
            totalAacWavEdits,
            totalAacWavEdits * 100.0 / totalAacWavDenom,
            corpusOpusRefWer,
            corpusAacRefWer,
            corpusWavRefWer,
            doc.Diffs.Sum(d => d.OpusVsAacPolish.EditDistance)));
        sb.AppendLine();

        sb.AppendLine("## 5. Recommendation");
        sb.AppendLine();
        AppendRecommendation(sb, doc, totalOpusAacEdits * 100.0 / totalOpusAacDenom, corpusOpusRefWer, corpusAacRefWer, corpusWavRefWer);
        sb.AppendLine();

        sb.AppendLine("## 6. Captured Output Texts");
        sb.AppendLine();
        foreach (ClipEncodingSummary enc in doc.Encodings)
        {
            sb.AppendLine(CultureInfo.InvariantCulture, $"### `{enc.Id}` ({enc.Category}, {enc.DurationSeconds:F2}s)");
            sb.AppendLine();
            sb.AppendLine(CultureInfo.InvariantCulture, $"- **Reference:** {enc.ReferenceText}");
            foreach (string mode in new[] { "Direct", "Polish" })
            {
                foreach (string codec in new[] { "wav", "ogg", "aac" })
                {
                    LiveComposeMeasurement? run = doc.LiveRuns.FirstOrDefault(r =>
                        string.Equals(r.ClipId, enc.Id, StringComparison.Ordinal)
                        && string.Equals(r.Mode, mode, StringComparison.Ordinal)
                        && string.Equals(r.Codec, codec, StringComparison.Ordinal));
                    if (run is null)
                    {
                        continue;
                    }

                    string text = run.Error is not null ? $"ERROR: {run.Error}" : run.StructuredOutput.ReplaceLineEndings(" ");
                    sb.AppendLine(CultureInfo.InvariantCulture, $"- **{mode} `{codec}`:** {text}");
                }
            }

            sb.AppendLine();
        }

        return sb.ToString();
    }

    private static void AppendRecommendation(
        StringBuilder sb,
        SpikeReportDocument doc,
        double opusVsAacDiffPct,
        double opusWer,
        double aacWer,
        double wavWer)
    {
        List<double> oggDirectTotals = doc.LiveRuns.Where(r => r.Error is null && r.Mode == "Direct" && r.Codec == "ogg").Select(r => r.TotalMs).ToList();
        List<double> aacDirectTotals = doc.LiveRuns.Where(r => r.Error is null && r.Mode == "Direct" && r.Codec == "aac").Select(r => r.TotalMs).ToList();
        List<double> oggPolishTotals = doc.LiveRuns.Where(r => r.Error is null && r.Mode == "Polish" && r.Codec == "ogg").Select(r => r.TotalMs).ToList();
        List<double> aacPolishTotals = doc.LiveRuns.Where(r => r.Error is null && r.Mode == "Polish" && r.Codec == "aac").Select(r => r.TotalMs).ToList();

        double? oggDirectP50 = Percentile(oggDirectTotals, 0.50);
        double? aacDirectP50 = Percentile(aacDirectTotals, 0.50);
        double? oggPolishP50 = Percentile(oggPolishTotals, 0.50);
        double? aacPolishP50 = Percentile(aacPolishTotals, 0.50);
        int errorCount = doc.LiveRuns.Count(r => r.Error is not null);

        sb.AppendLine(string.Format(
            CultureInfo.InvariantCulture,
            "- **Observed quality:** Direct Opus vs AAC corpus word difference is **{0:F2}%**; WER vs spoken reference is Opus **{1:F2}%**, AAC **{2:F2}%**, WAV **{3:F2}%**.",
            opusVsAacDiffPct,
            opusWer,
            aacWer,
            wavWer));
        sb.AppendLine(string.Format(
            CultureInfo.InvariantCulture,
            "- **Observed latency (p50 total):** Direct Opus `{0}` ms vs AAC `{1}` ms; Polish Opus `{2}` ms vs AAC `{3}` ms (live errors: `{4}`).",
            FormatMetric(oggDirectP50),
            FormatMetric(aacDirectP50),
            FormatMetric(oggPolishP50),
            FormatMetric(aacPolishP50),
            errorCount));

        bool qualityPass = opusWer <= Math.Min(aacWer, wavWer) + 1.5;
        bool polishLatencyPass = oggPolishP50.HasValue && aacPolishP50.HasValue && oggPolishP50.Value <= aacPolishP50.Value * 1.15;
        bool opusRecommended = errorCount == 0 && qualityPass && polishLatencyPass;

        if (opusRecommended)
        {
            long totalWav = doc.Encodings.Sum(e => (long)e.WavBytes);
            long totalOgg = doc.Encodings.Sum(e => (long)e.OggBytes);
            long totalAac = doc.Encodings.Sum(e => (long)e.AacBytes);
            double wavRatio = (double)totalWav / Math.Max(1, totalOgg);
            double savingsVsAacPct = totalAac > 0 ? (totalAac - totalOgg) * 100.0 / totalAac : 0.0;
            double? wavPolishP50 = Percentile(doc.LiveRuns.Where(r => r.Error is null && r.Mode == "Polish" && r.Codec == "wav").Select(r => r.TotalMs), 0.50);
            double? medianEncodeMs = Percentile(doc.Encodings.Select(e => e.OggEncodeMs), 0.50);
            int oggBackups = doc.LiveRuns.Count(r => r.Error is null && r.Codec == "ogg" && r.FromBackup);
            int aacBackups = doc.LiveRuns.Count(r => r.Error is null && r.Codec == "aac" && r.FromBackup);
            int wavBackups = doc.LiveRuns.Count(r => r.Error is null && r.Codec == "wav" && r.FromBackup);

            sb.AppendLine("- **Decision: Adopt Ogg Opus (`audio/ogg`, 16 kHz mono 24 kbps via `Concentus` 2.2.3) for Windows upload, with WAV fallback.**");
            sb.AppendLine(CultureInfo.InvariantCulture, $"  - **Quality & tail fidelity:** Ogg Opus achieved `{opusWer:F2}%` corpus WER vs spoken reference (AAC `{aacWer:F2}%`, WAV `{wavWer:F2}%`). Pairwise Direct diff vs AAC (`{opusVsAacDiffPct:F2}%`) reflects AAC transcription differences and ADTS tail truncation on long speech.");
            sb.AppendLine(CultureInfo.InvariantCulture, $"  - **Size & latency:** Ogg Opus cuts upload bytes to `{totalOgg:N0} B` (`{wavRatio:F1}x` smaller than WAV `{totalWav:N0} B`, `{savingsVsAacPct:F1}%` smaller than 24 kbps AAC `{totalAac:N0} B`, and ~4x smaller than Windows Media Foundation's minimum `48 kHz / 96 kbps` AAC). In `Polish`, Ogg Opus p50 total was `{FormatMetric(oggPolishP50)} ms` (vs `{FormatMetric(aacPolishP50)} ms` AAC and `{FormatMetric(wavPolishP50)} ms` WAV); across all calls, backup hedges fired `{oggBackups}` times for Opus, `{aacBackups}` for AAC, and `{wavBackups}` for WAV.");
            sb.AppendLine(CultureInfo.InvariantCulture, $"  - **Portability & speed:** Pure managed C# with zero Media Foundation / Windows 11 N Media Feature Pack dependency; median local encode time `{medianEncodeMs:F1} ms` with full round-trip decode verified on macOS and portable across Windows/Linux CI.");
            sb.AppendLine("  - **Container implementation note for Phase 2 (`P2-2`):** Do not send unmodified `Concentus.Oggfile 1.0.7` streams — its `Finish()` emits a trailing 0-byte EOS page (`lacing=[0]`) that Gemini rejects with HTTP 400. Either patch `EOS` (`0x04`) onto the final real audio page (as `OpusOggEncoder` here does) or write a minimal RFC 7845 Ogg Opus page writer directly over `Concentus` `2.2.3` (`BSD-3-Clause`), eliminating `Concentus.Oggfile` (`MIT`).");
        }
        else
        {
            sb.AppendLine("- **Decision: Review carefully against the measured metrics above before replacing Media Foundation AAC / WAV.**");
        }
    }

    private static double? Percentile(IEnumerable<double> values, double quantile)
    {
        List<double> sorted = values.OrderBy(v => v).ToList();
        if (sorted.Count == 0)
        {
            return null;
        }

        if (sorted.Count == 1)
        {
            return sorted[0];
        }

        double index = quantile * (sorted.Count - 1);
        int lo = (int)Math.Floor(index);
        int hi = (int)Math.Ceiling(index);
        double frac = index - lo;
        return sorted[lo] + ((sorted[hi] - sorted[lo]) * frac);
    }

    private static string FormatMetric(double? value) =>
        value.HasValue ? value.Value.ToString("F0", CultureInfo.InvariantCulture) : "n/a";

    private static string EscapePipe(string value) =>
        value.Replace("|", "\\|", StringComparison.Ordinal);
}
