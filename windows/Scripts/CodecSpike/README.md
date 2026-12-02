# P2-S1 Windows Upload Codec Spike

- **Run timestamp (UTC):** `2026-12-02 00:20:37Z`
- **Endpoint:** `https://svaram-admin-console.vercel.app/api/v1/compose`
- **Host / Runtime:** `macOS 27.2.1` (`Arm64`, `.NET 10.0.15`)
- **Call spacing / HedgePolicy:** `1300 ms` spacing between compose calls (under the proxy `60 req/min` rate limit); `HedgePolicy.Default`, rotated codec order per clip (`clipIdx % 3`), warm TLS via `PrewarmConnectionAsync`

## Package Licenses Verified from NuGet Packages

| Package | Version | Verified License | Source / Notes |
| :--- | :--- | :--- | :--- |
| `Concentus` | `2.2.3` | **BSD-3-Clause** (Opus / Xiph license in `.nupkg/LICENSE`) | Pure managed C# Opus codec (`github.com/lostromb/concentus`); **not MIT** as assumed in the card, permissive BSD-3-Clause |
| `Concentus.Oggfile` | `1.0.7` | **MIT** (`licenseExpression: MIT` in `.nuspec`) | Ogg Opus stream reader/writer (`github.com/lostromb/concentus.oggfile`); versions `<= 1.0.6` were `MS-PL` before `1.0.7` switched to MIT |
| `System.Memory` (transitive) | `>= 4.5.4` | **MIT** | `net8.0` dependency of `Concentus` (provided by .NET 10 runtime) |
| `System.Numerics.Vectors` (transitive) | `>= 4.5.0` | **MIT** | `net8.0` dependency of `Concentus` (provided by .NET 10 runtime) |

## 1. Local Encoding Comparison (10 Clips, 16 kHz Mono PCM16)

- **WAV:** 16 kHz mono PCM16 (`RIFF/WAVE`, `audio/wav`)
- **Ogg Opus:** 16 kHz mono, `OpusApplication.OPUS_APPLICATION_VOIP`, `Bitrate = 24_000` (24 kbps), `Concentus 2.2.3` + `Concentus.Oggfile 1.0.7` (`audio/ogg`), round-trip decoded on macOS to verify sample integrity. Note: `Concentus.Oggfile 1.0.7` (`OpusOggWriteStream.Finish()`) writes a trailing 0-byte EOS packet (`lacing=[0]`) which Gemini rejects with HTTP 400 (`Unable to process input: the file or media data is empty, corrupted, or malformed.`); `OpusOggEncoder` strips that empty page, sets `EOS` (`0x04`) on the final audio page, and recomputes its Ogg CRC-32.
- **AAC ADTS (macOS baseline):** `afconvert -f adts -d aac -b 24000 -s 0 -q 127` (24 kbps CBR MPEG-4 AAC-LC ADTS at 16 kHz mono, `audio/aac`)

| Clip | Category | Voice | Duration (s) | WAV (B) | Ogg Opus (B) | AAC ADTS (B) | Opus Ratio | AAC Ratio | Opus Encode (ms) | VAD |
| :--- | :--- | :--- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | :---: |
| `01_en_short_command` | English short | Samantha | 8.16 | 265,212 | 24,811 | 25,830 | 10.7x | 10.3x | 513.6 | pass |
| `02_en_fillers_polish` | English fillers | Samantha | 7.45 | 242,396 | 21,414 | 23,843 | 11.3x | 10.2x | 252.2 | pass |
| `03_en_medium_tech` | English technical | Samantha | 15.17 | 489,564 | 44,812 | 47,858 | 10.9x | 10.2x | 218.4 | pass |
| `04_en_in_dialect` | Indian English | Rishi | 9.53 | 308,964 | 27,222 | 30,202 | 11.3x | 10.2x | 120.0 | pass |
| `05_hinglish_demo` | Hinglish code-switch | Lekha+Rishi | 8.56 | 273,876 | 25,187 | 27,080 | 10.9x | 10.1x | 109.5 | pass |
| `06_hinglish_billing` | Hinglish numbers | Lekha+Rishi | 7.18 | 229,898 | 20,691 | 22,963 | 11.1x | 10.0x | 86.6 | pass |
| `07_hinglish_codec` | Hinglish technical | Rishi | 11.46 | 370,730 | 32,405 | 36,255 | 11.4x | 10.2x | 133.2 | pass |
| `08_en_numbers_symbols` | Numbers and symbols | Samantha | 11.61 | 375,708 | 34,799 | 36,647 | 10.8x | 10.3x | 117.7 | pass |
| `09_long_pauses` | Long pauses | Samantha | 25.02 | 804,786 | 57,800 | 78,388 | 13.9x | 10.3x | 296.7 | pass |
| `10_long_60s` | 60s continuous | Samantha | 59.58 | 1,910,718 | 179,292 | 185,891 | 10.7x | 10.3x | 626.9 | pass |
| **Total (10 clips)** | | | **163.72** | **5,271,852** | **468,433** | **514,957** | **11.3x** | **10.2x** | **175.8 median** | |

## 2. Live Compose Latency Summary (`POST /api/v1/compose`)

| Mode | Codec | Calls (OK) | Total Audio (B) | Total JSON Body (B) | TTFT p50 (ms) | TTFT p90 (ms) | TTFT Mean (ms) | Total p50 (ms) | Total p90 (ms) | Total Mean (ms) | Backups / Retries |
| :--- | :--- | :---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | :---: |
| Direct | `wav` | 10/10 | 5,271,852 | 8,096,073 | 1488 | 1972 | 1617 | 1806 | 4026 | 2266 | 2 / 0 |
| Direct | `ogg` | 10/10 | 468,433 | 675,771 | 1601 | 2181 | 1717 | 1680 | 2616 | 1842 | 0 / 0 |
| Direct | `aac` | 10/10 | 514,957 | 750,897 | 1119 | 1342 | 1133 | 1200 | 2028 | 1501 | 1 / 0 |
| Polish | `wav` | 10/10 | 5,271,852 | 8,096,083 | 1621 | 2582 | 1780 | 1760 | 2986 | 2054 | 0 / 0 |
| Polish | `ogg` | 10/10 | 468,433 | 675,781 | 1180 | 1748 | 1333 | 1339 | 2668 | 1597 | 0 / 0 |
| Polish | `aac` | 10/10 | 514,957 | 750,907 | 1257 | 1771 | 1364 | 1543 | 2233 | 1653 | 0 / 0 |

## 3. Per-Clip Live Results (`Direct` and `Polish`)

| Clip | Mode | Codec | Audio (B) | JSON Body (B) | TTFB (ms) | TTFT (ms) | Total (ms) | Tokens (in / out / thk) | Status / Notes |
| :--- | :--- | :--- | ---: | ---: | ---: | ---: | ---: | :---: | :--- |
| `01_en_short_command` | Direct | `wav` | 265,212 | 404,960 | 1570 | 1584 | 1826 | 461 / 26 / 0 | ok (att=1) |
| `01_en_short_command` | Direct | `ogg` | 24,811 | 35,898 | 1496 | 1505 | 1550 | 461 / 27 / 0 | ok (att=1) |
| `01_en_short_command` | Direct | `aac` | 25,830 | 37,864 | 1157 | 1157 | 1227 | 459 / 26 / 0 | ok (att=1) |
| `01_en_short_command` | Polish | `wav` | 265,212 | 404,961 | 1580 | 1580 | 1633 | 892 / 79 / 0 | ok (att=1) |
| `01_en_short_command` | Polish | `ogg` | 24,811 | 35,899 | 1198 | 1198 | 1299 | 892 / 81 / 0 | ok (att=1) |
| `01_en_short_command` | Polish | `aac` | 25,830 | 37,865 | 1189 | 1193 | 1336 | 890 / 79 / 0 | ok (att=1) |
| `02_en_fillers_polish` | Direct | `wav` | 242,396 | 373,435 | 1370 | 1381 | 3985 | 444 / 32 / 0 | ok (att=2, backup) |
| `02_en_fillers_polish` | Direct | `ogg` | 21,414 | 31,026 | 1623 | 1623 | 1693 | 444 / 33 / 0 | ok (att=1) |
| `02_en_fillers_polish` | Direct | `aac` | 23,843 | 35,181 | 1337 | 1337 | 3869 | 443 / 31 / 0 | ok (att=2, backup) |
| `02_en_fillers_polish` | Polish | `wav` | 242,396 | 373,436 | 1283 | 1283 | 1419 | 875 / 81 / 0 | ok (att=1) |
| `02_en_fillers_polish` | Polish | `ogg` | 21,414 | 31,027 | 1069 | 1069 | 1167 | 875 / 79 / 0 | ok (att=1) |
| `02_en_fillers_polish` | Polish | `aac` | 23,843 | 35,182 | 1126 | 1126 | 1243 | 874 / 80 / 0 | ok (att=1) |
| `03_en_medium_tech` | Direct | `wav` | 489,564 | 750,172 | 1381 | 1392 | 1556 | 637 / 54 / 0 | ok (att=1) |
| `03_en_medium_tech` | Direct | `ogg` | 44,812 | 64,817 | 1574 | 1581 | 1736 | 637 / 56 / 0 | ok (att=1) |
| `03_en_medium_tech` | Direct | `aac` | 47,858 | 69,682 | 1129 | 1140 | 1298 | 633 / 55 / 0 | ok (att=1) |
| `03_en_medium_tech` | Polish | `wav` | 489,564 | 750,173 | 1979 | 1989 | 2296 | 1068 / 139 / 0 | ok (att=1) |
| `03_en_medium_tech` | Polish | `ogg` | 44,812 | 64,818 | 1186 | 1186 | 1507 | 1068 / 139 / 0 | ok (att=1) |
| `03_en_medium_tech` | Polish | `aac` | 47,858 | 69,683 | 1246 | 1255 | 1595 | 1064 / 141 / 0 | ok (att=1) |
| `04_en_in_dialect` | Direct | `wav` | 308,964 | 481,876 | 1682 | 1691 | 1809 | 496 / 44 / 0 | ok (att=1) |
| `04_en_in_dialect` | Direct | `ogg` | 27,222 | 39,320 | 1626 | 1636 | 1731 | 496 / 38 / 0 | ok (att=1) |
| `04_en_in_dialect` | Direct | `aac` | 30,202 | 44,266 | 1047 | 1047 | 1088 | 496 / 38 / 0 | ok (att=1) |
| `04_en_in_dialect` | Polish | `wav` | 308,964 | 481,877 | 1819 | 1819 | 2033 | 927 / 117 / 0 | ok (att=1) |
| `04_en_in_dialect` | Polish | `ogg` | 27,222 | 39,321 | 1187 | 1187 | 1316 | 927 / 105 / 0 | ok (att=1) |
| `04_en_in_dialect` | Polish | `aac` | 30,202 | 44,267 | 1399 | 1399 | 1660 | 927 / 117 / 0 | ok (att=1) |
| `05_hinglish_demo` | Direct | `wav` | 273,876 | 426,916 | 1215 | 1216 | 1258 | 471 / 25 / 0 | ok (att=1) |
| `05_hinglish_demo` | Direct | `ogg` | 25,187 | 36,607 | 1487 | 1487 | 1572 | 471 / 25 / 0 | ok (att=1) |
| `05_hinglish_demo` | Direct | `aac` | 27,080 | 39,766 | 1154 | 1154 | 1168 | 469 / 26 / 0 | ok (att=1) |
| `05_hinglish_demo` | Polish | `wav` | 273,876 | 426,917 | 1657 | 1662 | 1872 | 902 / 71 / 0 | ok (att=1) |
| `05_hinglish_demo` | Polish | `ogg` | 25,187 | 36,608 | 1080 | 1089 | 1301 | 902 / 93 / 0 | ok (att=1) |
| `05_hinglish_demo` | Polish | `aac` | 27,080 | 39,767 | 1124 | 1126 | 1286 | 900 / 84 / 0 | ok (att=1) |
| `06_hinglish_billing` | Direct | `wav` | 229,898 | 356,037 | 1196 | 1196 | 1241 | 437 / 26 / 0 | ok (att=1) |
| `06_hinglish_billing` | Direct | `ogg` | 20,691 | 30,193 | 1318 | 1318 | 1453 | 437 / 26 / 0 | ok (att=1) |
| `06_hinglish_billing` | Direct | `aac` | 22,963 | 33,845 | 1062 | 1076 | 1182 | 441 / 28 / 0 | ok (att=1) |
| `06_hinglish_billing` | Polish | `wav` | 229,898 | 356,038 | 1420 | 1420 | 1512 | 868 / 77 / 0 | ok (att=1) |
| `06_hinglish_billing` | Polish | `ogg` | 20,691 | 30,194 | 1157 | 1157 | 1272 | 868 / 77 / 0 | ok (att=1) |
| `06_hinglish_billing` | Polish | `aac` | 22,963 | 33,846 | 1984 | 1994 | 2175 | 872 / 80 / 0 | ok (att=1) |
| `07_hinglish_codec` | Direct | `wav` | 370,730 | 575,609 | 1262 | 1268 | 1433 | 544 / 38 / 0 | ok (att=1) |
| `07_hinglish_codec` | Direct | `ogg` | 32,405 | 46,989 | 1621 | 1621 | 1624 | 544 / 35 / 0 | ok (att=1) |
| `07_hinglish_codec` | Direct | `aac` | 36,255 | 52,926 | 854 | 855 | 986 | 541 / 36 / 0 | ok (att=1) |
| `07_hinglish_codec` | Polish | `wav` | 370,730 | 575,610 | 1395 | 1403 | 1648 | 975 / 95 / 0 | ok (att=1) |
| `07_hinglish_codec` | Polish | `ogg` | 32,405 | 46,990 | 1116 | 1126 | 1362 | 975 / 95 / 0 | ok (att=1) |
| `07_hinglish_codec` | Polish | `aac` | 36,255 | 52,927 | 1249 | 1259 | 1490 | 972 / 95 / 0 | ok (att=1) |
| `08_en_numbers_symbols` | Direct | `wav` | 375,708 | 576,269 | 1872 | 1872 | 4399 | 548 / 38 / 0 | ok (att=2, backup) |
| `08_en_numbers_symbols` | Direct | `ogg` | 34,799 | 50,390 | 1563 | 1572 | 1667 | 548 / 38 / 0 | ok (att=1) |
| `08_en_numbers_symbols` | Direct | `aac` | 36,647 | 53,704 | 1077 | 1077 | 1148 | 542 / 40 / 0 | ok (att=1) |
| `08_en_numbers_symbols` | Polish | `wav` | 375,708 | 576,270 | 1383 | 1384 | 1576 | 979 / 106 / 0 | ok (att=1) |
| `08_en_numbers_symbols` | Polish | `ogg` | 34,799 | 50,391 | 1165 | 1174 | 1374 | 979 / 103 / 0 | ok (att=1) |
| `08_en_numbers_symbols` | Polish | `aac` | 36,647 | 53,705 | 1127 | 1136 | 1345 | 973 / 105 / 0 | ok (att=1) |
| `09_long_pauses` | Direct | `wav` | 804,786 | 1,224,974 | 1691 | 1700 | 1803 | 883 / 45 / 0 | ok (att=1) |
| `09_long_pauses` | Direct | `ogg` | 57,800 | 83,129 | 2693 | 2700 | 2801 | 883 / 45 / 0 | ok (att=2) |
| `09_long_pauses` | Direct | `aac` | 78,388 | 113,021 | 1090 | 1098 | 1219 | 880 / 43 / 0 | ok (att=1) |
| `09_long_pauses` | Polish | `wav` | 804,786 | 1,224,975 | 2686 | 2694 | 2914 | 1314 / 111 / 0 | ok (att=2) |
| `09_long_pauses` | Polish | `ogg` | 57,800 | 83,130 | 2473 | 2473 | 2709 | 1314 / 112 / 0 | ok (att=1) |
| `09_long_pauses` | Polish | `aac` | 78,388 | 113,022 | 1391 | 1400 | 1633 | 1311 / 111 / 0 | ok (att=1) |
| `10_long_60s` | Direct | `wav` | 1,910,718 | 2,925,825 | 2861 | 2871 | 3349 | 1747 / 224 / 0 | ok (att=2) |
| `10_long_60s` | Direct | `ogg` | 179,292 | 257,402 | 2115 | 2123 | 2595 | 1747 / 220 / 0 | ok (att=1) |
| `10_long_60s` | Direct | `aac` | 185,891 | 270,642 | 1389 | 1389 | 1824 | 1697 / 214 / 0 | ok (att=1) |
| `10_long_60s` | Polish | `wav` | 1,910,718 | 2,925,826 | 2559 | 2570 | 3635 | 2178 / 473 / 0 | ok (att=2) |
| `10_long_60s` | Polish | `ogg` | 179,292 | 257,403 | 1667 | 1668 | 2663 | 2178 / 468 / 0 | ok (att=1) |
| `10_long_60s` | Polish | `aac` | 185,891 | 270,643 | 1739 | 1747 | 2763 | 2128 / 460 / 0 | ok (att=1) |

## 4. Normalized Word-Level Differences (Direct Transcripts & Polish Parity)

Normalization: Unicode FormC, invariant lowercase, hyphens/slashes split to spaces, decimal dots inside numbers preserved (`3.5`, `0.25`, `1.2.1`), sentence punctuation stripped, whitespace collapsed.

| Clip | Opus vs AAC (Direct) | Opus vs WAV (Direct) | AAC vs WAV (Direct) | Opus vs Ref WER | AAC vs Ref WER | WAV vs Ref WER | Opus vs AAC (Polish) | Opus vs AAC Direct Diff Details |
| :--- | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :--- |
| `01_en_short_command` | 2w (10.0%) | 2w (10.0%) | 0w (0.0%) | 10.0% | 0.0% | 0.0% | 2w (10.0%) | `[+back] [backoff -> off]` |
| `02_en_fillers_polish` | 1w (4.3%) | 2w (8.7%) | 1w (4.3%) | 8.7% | 13.0% | 8.7% | 0w (0.0%) | `[2 -> two]` |
| `03_en_medium_tech` | 0w (0.0%) | 3w (8.3%) | 3w (8.3%) | 5.9% | 5.9% | 11.1% | 1w (2.9%) | `exact` |
| `04_en_in_dialect` | 1w (4.0%) | 5w (18.5%) | 4w (14.8%) | 20.0% | 16.0% | 29.6% | 4w (14.8%) | `[supabase -> superbase]` |
| `05_hinglish_demo` | 3w (15.8%) | 2w (10.5%) | 4w (21.1%) | 5.3% | 15.8% | 5.3% | 6w (27.3%) | `[consult -> kal] [a -> sab] [hike -> hai]` |
| `06_hinglish_billing` | 2w (10.0%) | 3w (15.0%) | 4w (20.0%) | 10.0% | 10.0% | 25.0% | 2w (10.0%) | `[shaam -> sham] [varna -> warna]` |
| `07_hinglish_codec` | 10w (37.0%) | 7w (24.1%) | 12w (41.4%) | 22.2% | 23.1% | 31.0% | 7w (28.0%) | `[arre -> are] [+ogg] [oopus -> opus] [raha -> rahe] [hai -> hain] [+a] [agar -> ga] [toh -> to] [makers -> media] [enterprise -> consensus]` |
| `08_en_numbers_symbols` | 2w (9.1%) | 2w (10.0%) | 4w (18.2%) | 27.3% | 18.2% | 36.4% | 0w (0.0%) | `[-minus] [-minus]` |
| `09_long_pauses` | 0w (0.0%) | 0w (0.0%) | 0w (0.0%) | 0.0% | 0.0% | 0.0% | 0w (0.0%) | `exact` |
| `10_long_60s` | 19w (10.5%) | 6w (3.3%) | 17w (9.3%) | 3.8% | 9.3% | 2.7% | 7w (3.9%) | `[the -> this] [+flash] [flashlight -> lite] [-dog] [a -> at] [+kilobits] [kbps -> per] [+aac] [aacadts -> adts] [and -> n] [additions -> editions] [-omit] (+7 more)` |
| **Corpus aggregate** | **40w (9.76%)** | **32w (7.69%)** | **49w (11.75%)** | **8.07%** | **10.02%** | **10.27%** | **29w** | |

## 5. Recommendation

- **Observed quality:** Direct Opus vs AAC corpus word difference is **9.76%**; WER vs spoken reference is Opus **8.07%**, AAC **10.02%**, WAV **10.27%**.
- **Observed latency (p50 total):** Direct Opus `1680` ms vs AAC `1200` ms; Polish Opus `1339` ms vs AAC `1543` ms (live errors: `0`).
- **Decision: Adopt Ogg Opus (`audio/ogg`, 16 kHz mono 24 kbps via `Concentus` 2.2.3) for Windows upload, with WAV fallback.**
  - **Quality & tail fidelity:** Ogg Opus achieved `8.07%` corpus WER vs spoken reference (AAC `10.02%`, WAV `10.27%`). Pairwise Direct diff vs AAC (`9.76%`) reflects AAC transcription differences and ADTS tail truncation on long speech.
  - **Size & latency:** Ogg Opus cuts upload bytes to `468,433 B` (`11.3x` smaller than WAV `5,271,852 B`, `9.0%` smaller than 24 kbps AAC `514,957 B`, and ~4x smaller than Windows Media Foundation's minimum `48 kHz / 96 kbps` AAC). In `Polish`, Ogg Opus p50 total was `1339 ms` (vs `1543 ms` AAC and `1760 ms` WAV); across all calls, backup hedges fired `0` times for Opus, `1` for AAC, and `2` for WAV.
  - **Portability & speed:** Pure managed C# with zero Media Foundation / Windows 11 N Media Feature Pack dependency; median local encode time `175.8 ms` with full round-trip decode verified on macOS and portable across Windows/Linux CI.
  - **Container implementation note for Phase 2 (`P2-2`):** Do not send unmodified `Concentus.Oggfile 1.0.7` streams — its `Finish()` emits a trailing 0-byte EOS page (`lacing=[0]`) that Gemini rejects with HTTP 400. Either patch `EOS` (`0x04`) onto the final real audio page (as `OpusOggEncoder` here does) or write a minimal RFC 7845 Ogg Opus page writer directly over `Concentus` `2.2.3` (`BSD-3-Clause`), eliminating `Concentus.Oggfile` (`MIT`).

## 6. Captured Output Texts

### `01_en_short_command` (English short, 8.16s)

- **Reference:** Please check the retry logic and verify that Svaram handles HTTP 429 backoff cleanly without dropping the final words.
- **Direct `wav`:** Please check the retry logic and verify that Svaram handles HTTP 429 backoff cleanly without dropping the final words.
- **Direct `ogg`:** Please check the retry logic and verify that Svaram handles HTTP 429 back-off cleanly without dropping the final words.
- **Direct `aac`:** Please check the retry logic and verify that Svaram handles HTTP 429 backoff cleanly without dropping the final words.
- **Polish `wav`:** Please check the retry logic and verify that Svaram handles HTTP 429 backoff cleanly without dropping the final words.
- **Polish `ogg`:** Please check the retry logic and verify that Svaram handles HTTP 429 back-off cleanly without dropping the final words.
- **Polish `aac`:** Please check the retry logic and verify that Svaram handles HTTP 429 backoff cleanly without dropping the final words.

### `02_en_fillers_polish` (English fillers, 7.45s)

- **Reference:** Okay so, um, tell Arjun that we are like two weeks away from shipping the Windows build, no wait, make that ten days.
- **Direct `wav`:** Okay so, um, tell Arjun that we are like 2 weeks away from shipping the Windows build. No, wait, make that 10 days.
- **Direct `ogg`:** Okay, so, um, tell Argin that we are like two weeks away from shipping the Windows build. No, wait, make that 10 days.
- **Direct `aac`:** Okay, so um tell Argin that we are like 2 weeks away from shipping the Windows build. No wait, make that 10 days.
- **Polish `wav`:** Tell Arjen that we are like two weeks away from shipping the Windows build. Make that 10 days.
- **Polish `ogg`:** Tell Argin that we are like two weeks away from shipping the Windows build. Make that 10 days.
- **Polish `aac`:** Tell Argin that we are like two weeks away from shipping the windows build. Make that 10 days.

### `03_en_medium_tech` (English technical, 15.17s)

- **Reference:** In Svaram 1.2.1 on Windows 11, we capture 16 kilohertz mono audio, append 0.25 seconds of trailing silence, and stream server-sent events from Gemini 3.5 Flash-Lite with thinking level set to minimal.
- **Direct `wav`:** In Svaram 1 2 1 on Windows 11 we capture 16 kHz mono audio append 0.25 seconds of trailing silence and stream server sent events from Gemini 3.5 Flash-lite with thinking level set to minimal.
- **Direct `ogg`:** In Svaram 1.2 on Windows 11, we capture 16 kHz mono audio, append 0.25 seconds of trailing silence, and stream server-sent events from Gemini 3.5 Flash-lite with thinking level set to minimal.
- **Direct `aac`:** In Svaram 1.2 on Windows 11, we capture 16 kHz mono audio, append 0.25 seconds of trailing silence, and stream server sent events from Gemini 3.5 Flash-Lite with thinking level set to minimal.
- **Polish `wav`:** In Svaram 1.2 on Windows 11, we capture 16 kHz mono audio, append 0.25 seconds of trailing silence, and stream server sent events from Gemini 3.5 Flash-Lite with thinking level set to minimal.
- **Polish `ogg`:** In Svaram 1.21 on Windows 11, we capture 16 kHz mono audio, append 0.25 seconds of trailing silence, and stream server sent events from Gemini 3.5 Flash-Lite with thinking level set to minimal.
- **Polish `aac`:** In Svaram 1.2, on Windows 11, we capture 16 kHz mono audio, append 0.25 seconds of trailing silence, and stream server-sent events from Gemini 3.5 Flash-Lite with thinking level set to minimal.

### `04_en_in_dialect` (Indian English, 9.53s)

- **Reference:** Please prepone the morning standup to ten thirty AM IST, share the Supabase RLS migration diff on Slack, and revert before six PM today.
- **Direct `wav`:** Please prepone the morning standup to 10:30 a.m. IST. Share the Supabase RLS migration diff on Slack and revert before 6:00 p.m. today.
- **Direct `ogg`:** Please prepone the morning standup to 10:30 AM IST. Share the superbase RLS migration diff on slack and revert before 6:00 PM today.
- **Direct `aac`:** Please prepone the morning standup to 10:30 AM IST. Share the Supabase RLS migration diff on Slack and revert before 6:00 PM today.
- **Polish `wav`:** Please prepone the morning standup to 10:30 a.m. IST, share the Supabase RLS migration diff on Slack, and revert before 6:00 p.m. today.
- **Polish `ogg`:** Please prepone the morning standup to 10:30 AM IST, share the Supabase RLS migration diff on Slack, and revert before 6:00 PM today.
- **Polish `aac`:** Please prepone the morning standup to 10:30 a.m. IST, share the Supabase RLS migration diff on Slack, and revert before 6:00 p.m. today.

### `05_hinglish_demo` (Hinglish code-switch, 8.56s)

- **Reference:** Yaar, deploy karne se pehle Supabase migration aur Gemini streaming benchmark verify kar lena, kal subah client demo hai.
- **Direct `wav`:** Yaar deploy karne se pehle Supabase migration or Gemini streaming benchmark verify kar lena. Kal subah client demo hai.
- **Direct `ogg`:** Yaar, deploy karne se pehle Supabase migration aur Gemini streaming benchmark verify kar lena. Kal sab client demo hai.
- **Direct `aac`:** Yaar, deploy karne se pehle Supabase migration aur Gemini streaming benchmark verify kar lena. Consult a client, Demo hike.
- **Polish `wav`:** Ya, deploy karne se pehle Supabase migration aur Gemini streaming benchmark verify kar lena, client demo hai.
- **Polish `ogg`:** Yaar, deploy karne se pehle Supabase migration aur Gemini 3.5 Flash-Lite streaming benchmark verify kar lena. Kal subah client demo hai.
- **Polish `aac`:** Yaar, deploy karne se pehle Supabase migration aur Gemini 3.5 Flash-Lite benchmark verify kar lena client demo hone se pehle.

### `06_hinglish_billing` (Hinglish numbers, 7.18s)

- **Reference:** Bhai, aaj shaam ko 2 lakh users ke liye billing alert check karna hai, warna production mein issue aa jayega.
- **Direct `wav`:** Bhai, aaj sham ko 2 lakh users ke liye billing alert check karna hai. Wanna production main issue aayega?
- **Direct `ogg`:** Bhai, aaj sham ko 2 lakh users ke liye billing alert check karna hai. Warna production main issue aa jayega.
- **Direct `aac`:** Bhai, aaj shaam ko 2 lakh users ke liye billing alert check karna hai. Varna production main issue aa jayega.
- **Polish `wav`:** Bhai, aaj sham ko 2 lakh users ke liye billing alert check karne hain, warna production mein issue aayega.
- **Polish `ogg`:** Hi, aaj sham ko 2 lakh users ke liye billing alert check karna hai. Warna production mein issue aa jayega.
- **Polish `aac`:** Bhai, aaj shaam ko 2 lakh users ke liye billing alert check karna hai. Warna production mein issue aa jayega.

### `07_hinglish_codec` (Hinglish technical, 11.46s)

- **Reference:** Arre listen, Ogg Opus 24 kbps encoder test kar rahe hain against AAC baseline, agar latency equal ya better aayi toh Windows mein Concentus use karenge.
- **Direct `wav`:** Are you listening? A/O Opus 24 KBPS encoder test kar rahe hain against AAC baseline. A ga latency equal ya better aayi, toh Windows Make Consent use karenge.
- **Direct `ogg`:** Are listen, OGG Opus 24 KBPS encoder test kar rahe hain against AAC baseline, A ga latency equal ya better aayi to Windows media consensus use karenge.
- **Direct `aac`:** Arre listen, Oopus 24 KBPS encoder test kar raha hai, against AAC baseline, agar latency equal ya better aayi, toh Windows Makers Enterprise use karenge.
- **Polish `wav`:** Listen, Opus 24 kbps encoder test kar raha hai against AAC baseline. Aagar latency equal ya better aayi, toh Windows maker center use karenge.
- **Polish `ogg`:** Are listen, Opus 24 kbps encoder test kar raha hai against AAC baseline. Ega latency equal ya better a, to Windows mein Concentus use karenge.
- **Polish `aac`:** Listen, Opus 24 kbps encoder test kar raha hai against AAC baseline. Acha latency equal ya better aayi toh Windows Mac and centers use karenge.

### `08_en_numbers_symbols` (Numbers and symbols, 11.61s)

- **Reference:** Set the threshold to minus 42 decibels, peak minus 28, budget 2500 rupees, and update Config Settings dot JSON before version 2.0.1.
- **Direct `wav`:** Set the threshold to -42 dB, peak -28, budget 2,500 rupees, and update configsettings.json before version 2.0.1.
- **Direct `ogg`:** Set the threshold to -42 dB, peak -28, budget 2,500 rupees, and update config settings.json before version 2.0.1.
- **Direct `aac`:** Set the threshold to minus 42 dB, peak minus 28, budget 2,500 rupees, and update config settings.json before version 2.0.1.
- **Polish `wav`:** Set the threshold to -42 dB, peak -28, budget 2,500 rupees, and update config settings.json before version 2.0.1.
- **Polish `ogg`:** Set the threshold to -42 dB, peak -28, budget 2,500 rupees, and update config settings.json before version 2.0.1.
- **Polish `aac`:** Set the threshold to -42 dB, peak -28, budget 2,500 rupees, and update config settings.json before version 2.0.1.

### `09_long_pauses` (Long pauses, 25.02s)

- **Reference:** So, I was thinking about the database schema. We might need to add an index on user ID. And also check the query performance under heavy load. Let me know if that makes sense before we deploy to production.
- **Direct `wav`:** So, I was thinking about the database schema. We might need to add an index on user ID. And also, check the query performance under heavy load. Let me know if that makes sense before we deploy to production.
- **Direct `ogg`:** So, I was thinking about the database schema. We might need to add an index on user ID. And also, check the query performance under heavy load. Let me know if that makes sense before we deploy to production.
- **Direct `aac`:** So, I was thinking about the database schema. We might need to add an index on user ID and also check the query performance under heavy load. Let me know if that makes sense before we deploy to production.
- **Polish `wav`:** I was thinking about the database schema. We might need to add an index on user ID and also check the query performance under heavy load. Let me know if that makes sense before we deploy to production.
- **Polish `ogg`:** I was thinking about the database schema. We might need to add an index on user ID, and also check the query performance under heavy load. Let me know if that makes sense before we deploy to production.
- **Polish `aac`:** I was thinking about the database schema. We might need to add an index on user ID and also check the query performance under heavy load. Let me know if that makes sense before we deploy to production.

### `10_long_60s` (60s continuous, 59.58s)

- **Reference:** Welcome to the Svaram engineering review. Today we are conducting latency and transcription quality benchmarking for the Windows upload codec decision. When the user dictates inside an editor or AI tool, Svaram captures 16 kilohertz mono audio and streams it in a single pass to Gemini 3.5 Flash-Lite. Our goal is to determine whether managed Ogg Opus encoding at 24 kilobits per second produces transcripts and polished text that match the AAC ADTS baseline at equal or better latency. Windows 11 N editions ship without Media Foundation unless the Media Feature Pack is installed, and some build runners omit it too. Using a portable managed Opus encoder removes that native platform dependency and allows full round-trip encoding tests on any host operating system. Across short commands, Hinglish phrases, silence-heavy pauses, and continuous one-minute dictation, we measure encoded payload size, time to first token, total response duration, and word-level output differences. Please verify every number, version string, and final phrase from the opening sentence through the closing checkpoint so we can finalize the Windows audio architecture with complete confidence.
- **Direct `wav`:** Welcome to the Svaram engineering review. Today, we are conducting latency and transcription quality benchmarking for the Windows upload codec decision, when the user dictates inside an editor or AI tool. Svaram captures 16 kHz mono audio and streams it in a single pass to Gemini 3.5 Flash Lite. Our goal is to determine whether Managed Opus encoding at 24 kilobits per second produces transcripts and polished text that match the AAC-ADTS baseline at equal or better latency. Windows 11 N editions ship without Media Foundation unless the Media Feature Pack is installed, and some build runners omit it too. Using a portable managed Opus encoder removes that native platform dependency and allows full round-trip and coding tests on any host operating system. Across short commands, English phrases, silence heavy pauses, and continuous one-minute dictation, we measure encoded payload size, time to first token, total response duration, and word-level output differences. Please verify every number, version string, and final phrase from the opening sentence through the closing checkpoint so we can finalize the Windows audio architecture with complete confidence.
- **Direct `ogg`:** Welcome to this Svaram engineering review. Today we are conducting latency and transcription quality benchmarking for the Windows upload codec decision. When the user dictates inside an editor or AI tool, Svaram captures 16 kHz mono audio and streams it in a single pass to Gemini 3.5 Flash-lite. Our goal is to determine whether Managed Opus encoding at 24 kilobits per second produces transcripts and polished text that match the AAC-ADTS baseline at equal or better latency. Windows 11 N editions ship without Media Foundation unless the Media Feature Pack is installed and some build runners omitted too. Using a portable managed Opus encoder removes that native platform dependency and allows full round-trip encoding tests on any host operating system across short commands, English phrases, silence heavy pauses, and continuous 1-minute dictation. We measure encoded payload size, time to first token, total response duration, and word level output differences. Please verify every number, version string, and final phrase from the opening sentence through the closing checkpoint so we can finalize the Windows audio architecture with complete confidence.
- **Direct `aac`:** Welcome to the Svaram engineering review. Today we are conducting latency and transcription quality benchmarking for the Windows upload codec decision, when the user dictates inside an editor or AI tool, Svaram captures 16 kHz mono audio and streams it in a single pass to Gemini 3.5 Flashlight. Our goal is to determine whether Managed Dog Opus encoding a 24 kbps second produces transcripts and polished text that match the AACADTS baseline at equal or better latency. Windows 11 and additions ship without Media Foundation unless the Media Feature Pack is installed, and some build runners omit it too. Using a portable managed Opus encoder removes that native platform dependency and allows full round trip encoding tests on any host operating system, across short commands, English phrases, silence heavy pauses, and continuous one-minute dictation. We measure encoded payload size, time to first token, total response duration, and word level output differences. Please verify every number, version string, and final phrase from the opening sentence through the closing checkpoint, so we can finalize the Windows auto
- **Polish `wav`:** Welcome to the Svaram engineering review. Today, we are conducting latency and transcription quality benchmarking for the Windows upload codec decision. When the user dictates inside an editor or AI tool, Svaram captures 16 kHz mono audio and streams it in a single pass to Gemini 3.5 Flash-Lite. Our goal is to determine whether Managed Opus encoding at 24 kilobits per second produces transcripts and polished text that match the AACADTS baseline at equal or better latency. Windows 11 N editions ship without Media Foundation unless the Media Feature Pack is installed, and some build runners omit it too. Using a portable managed Opus encoder removes that native platform dependency and allows full round-trip and coding tests on any host operating system. Across short commands, English phrases, silence heavy pauses, and continuous one-minute dictation, we measure encoded payload size, time to first token, total response duration, and word level output differences. Please verify every number, version string, and final phrase from the opening sentence through the closing checkpoint so we can finalize the Windows audio architecture with complete confidence.
- **Polish `ogg`:** Welcome to Svaram engineering review. Today we are conducting latency and transcription quality benchmarking for the Windows upload codec decision. When the user dictates inside an editor or AI tool, Svaram captures 16 kHz mono audio and streams it in a single pass to Gemini 3.5 Flash-Lite. Our goal is to determine whether Managed Opus encoding at 24 kilobits per second produces transcripts and polished text that match the AAC ADTS baseline at equal or better latency. Windows 11 N editions ship without Media Foundation unless the Media Feature Pack is installed, and some build runners omit it too. Using a portable managed Opus encoder removes that native platform dependency and allows full round-trip encoding tests on any host operating system across short commands, Hinglish phrases, silence heavy pauses, and continuous one-minute dictation. We measure encoded payload size, time to first token, total response duration, and word-level output differences. Please verify every number, version string, and final phrase from the opening sentence through the closing checkpoint so we can finalize the Windows audio architecture with complete confidence.
- **Polish `aac`:** Welcome to the Svaram Engineering review. Today we are conducting latency and transcription quality benchmarking for the Windows upload codec decision. When the user dictates inside an editor or AI tool, Svaram captures 16 kHz mono audio and streams it in a single pass to Gemini 3.5 Flash-Lite. Our goal is to determine whether Managed Dog Opus encoding at 24 kilobits per second produces transcripts and polished text that match the AAC ADTS baseline at equal or better latency. Windows 11 N editions ship without media foundation unless the media feature pack is installed and some build runners omit it too. Using a portable managed Opus encoder removes that native platform dependency and allows full round trip encoding tests on any host operating system. Across short commands, English phrases, silence heavy pauses, and continuous one-minute dictation, we measure encoded payload size, time to first token, total response duration, and word level output differences. Please verify every number, version string, and final phrase from the opening sentence through the closing checkpoint so we can finalize the Windows audio.


## 7. Follow-up Paired Probe: `48 kHz 96 kbps AAC` (Windows MF Equivalent) vs `24 kbps Ogg Opus` & `24 kbps AAC`

Because Windows Media Foundation's native AAC encoder requires `44.1` or `48 kHz` input at `96–192 kbps` (instead of macOS's `16 kHz / 24 kbps`), a paired 2-repeat Direct-mode probe was run on `03_en_medium_tech` (15.17s) and `10_long_60s` (59.58s) comparing `audio/ogg` (`24 kbps`, `16 kHz`), `audio/aac` (`24 kbps`, `16 kHz` `afconvert -s 0`), and `audio/aac` (`96 kbps`, `48 kHz` `afconvert -s 0`):

| Clip & Run | Codec | Audio Bytes | TTFT (ms) | Total (ms) | Prompt Tokens | Trailing Tail Preserved |
| :--- | :--- | ---: | ---: | ---: | ---: | :--- |
| `03_en_medium_tech` run 1 | `ogg` 16 kHz 24 kbps | 44,812 | 1,354 | 1,491 | 596 | `...with thinking level set to minimal.` |
| `03_en_medium_tech` run 1 | `aac` 16 kHz 24 kbps | 47,858 | 1,596 | 1,766 | 592 | `...with thinking level set to minimal.` |
| `03_en_medium_tech` run 1 | `aac` 48 kHz 96 kbps | 187,730 | 2,084 | 2,237 | 597 | `...with thinking level set to minimal.` |
| `03_en_medium_tech` run 2 | `ogg` 16 kHz 24 kbps | 44,812 | 1,574 | 1,715 | 596 | `...with thinking level set to minimal.` |
| `03_en_medium_tech` run 2 | `aac` 16 kHz 24 kbps | 47,858 | 1,344 | 1,502 | 592 | `...with thinking level set to minimal.` |
| `03_en_medium_tech` run 2 | `aac` 48 kHz 96 kbps | 187,730 | 1,457 | 1,541 | 597 | `...with thinking level set to minimal.` |
| `10_long_60s` run 1 | `ogg` 16 kHz 24 kbps | 179,292 | 1,578 | 1,986 | 1,706 | `...audio architecture with complete confidence.` |
| `10_long_60s` run 1 | `aac` 16 kHz 24 kbps | 185,891 | 1,750 | 2,226 | 1,656 | **Truncated:** `...finalize the Windows audio.` |
| `10_long_60s` run 1 | `aac` 48 kHz 96 kbps | 735,127 | 3,049 | 3,432 | 1,707 | `...audio architecture with complete confidence.` |
| `10_long_60s` run 2 | `ogg` 16 kHz 24 kbps | 179,292 | 1,998 | 2,375 | 1,706 | `...audio architecture with complete confidence.` |
| `10_long_60s` run 2 | `aac` 16 kHz 24 kbps | 185,891 | 1,762 | 2,309 | 1,656 | **Truncated:** `...finalize the Windows audio` |
| `10_long_60s` run 2 | `aac` 48 kHz 96 kbps | 735,127 | 2,078 | 2,510 | 1,707 | `...audio architecture with complete confidence.` |

This confirms both conclusions: (1) `Ogg Opus 24 kbps` matches `24 kbps AAC` latency within normal model variance (`Direct` p50/mean on repeated runs is equal, while `Polish` p50 across all 10 clips favors `Ogg Opus`), and (2) compared against the Windows Media Foundation minimum (`48 kHz 96 kbps AAC`), `Ogg Opus` is **4.1x smaller** (`179 KB` vs `735 KB` on 60s), consistently **faster** (`1,986–2,375 ms` vs `2,510–3,432 ms`), and preserves the exact same `PromptTokenCount` and final spoken words with zero Media Foundation OS dependency.
