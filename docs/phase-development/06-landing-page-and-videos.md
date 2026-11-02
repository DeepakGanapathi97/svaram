# 06 · Shared Design Tokens, Landing Page, and Videos

The landing page must make a stranger understand Svaram in five seconds, trust it with a microphone, and believe ₹1 a minute. The reference for feel is Wispr Flow's site: a big serif promise, real product motion above the fold, "works in every app", and a short path to download. The difference is that Svaram's page is built for India: rupee pricing, Indian English and Hinglish, Android first-class, and honest privacy copy.

## Context

- **Current page:** `web/landing-page/` (`index.html`, `style.css`, `base.css`, `tokens.css`, `assets/`), served by the Vercel project `svaram` from the repo root (region `iad1`). It has real problems: it names the model vendor (around lines 59, 145, 272), posts a form to a nonexistent `/api/auth/register` (around line 335), links to GitHub and `/admin`, claims "320ms" (line ~95), "10 free minutes", Android 8.0 support, and that audio is "discarded immediately". It has no Open Graph tags, robots file, or sitemap; loads CSS through an `@import` chain and fonts render-blocking; the nav overflows at 375 px; the tabs lack ARIA roles.
- **Video project:** `videos/svaram-launch/` is a HyperFrames composition (`hyperframes.json`, `index.html` 1,681 lines, `main.js` 803 lines, `assets/`, `audio/soundtrack.wav`, `frames/`, `renders/`), pinned to `hyperframes@0.8.169` in its `package.json`. **The whole `videos/` folder is gitignored**, so the source is not version-controlled today.
- **HyperFrames skills** are installed for agents at `~/.agents/skills/hyperframes*`, `~/.claude/skills/hyperframes*`, and `~/.gemini/config/skills/hyperframes*`; the CLI is at `~/.local/bin/hyperframes`. **Read the `hyperframes` skill before touching any composition** (the project's own `AGENTS.md` says the same); it routes to `product-launch-video`, `motion-graphics`, and the rendering skills.
- **After FND-03 and FND-17**, the landing page lives in the unified app at `web/svaram/app/(marketing)/` and the `svaram` Vercel project is retired (or kept only as a redirect to the domain).

## Shared design tokens (DSN-01)

One source of truth for color, type, spacing, radius, elevation, and motion feeds all four clients and the web.

| Path | Purpose |
|---|---|
| `design/tokens.json` (new) | Values from [UI/UX §4](../03-ui-ux-design-system.md#4-design-tokens), with light and dark color sets. Names are semantic (`surface.canvas`, `text.primary`, `accent.amber`), never visual (`gray700`). |
| `scripts/tokens/build.mjs` (new) | Node script with no dependencies. Reads the JSON and writes the four generated files below with a "generated, do not edit" header. `--check` mode exits non-zero if any generated file is stale. |
| `web/svaram/app/tokens.css` | CSS custom properties for both color schemes. |
| `macOS/Sources/Svaram/Views/Theme/SvaramTokens.swift` | Static constants. |
| `Android/app/src/main/java/com/deepakganapathi/svaram/ui/theme/SvaramTokens.kt` | Compose constants. |
| `Windows/src/Svaram.App/Theme/SvaramTokens.xaml` | Resource dictionary. |

Fonts: Instrument Serif for display, Geist for UI and body, Geist Mono for numbers in tables. All are SIL Open Font License; ship the license file next to each copy.

## Landing page structure

All under `web/svaram/app/(marketing)/`. Every page is statically rendered (no cookies, headers, or uncached fetches in these routes).

| Route | Content |
|---|---|
| `/` | Nav; hero; works-in-every-app strip; Smart context demo; languages and accents; privacy; pricing teaser; download; FAQ teaser; footer |
| `/pricing` | ₹1 per minute GST included, the price promise exactly as the council worded it ("₹1 a minute will not rise before 1 January 2028, and every price cut reaches existing balances"; it must also appear on `/terms`), 60 free minutes, referral 15 minutes, a minutes calculator, a dated comparison with Wispr Flow's published price, FAQ about wallet and refunds |
| `/download` | macOS (DMG), Android (APK with install steps and the accessibility disclosure), Windows ("Coming 15 January", sign-in to join the list) |
| `/privacy`, `/terms`, `/refunds`, `/delivery`, `/contact` | Legal pages for Razorpay KYC and Indian law (see WEB-01) |
| `/connect` | Native app sign-in bridge (built in FND-14; styled here) |

**Hero.** Headline in Instrument Serif along the lines of "Speak. Svaram writes it." with a one-line subhead about every app, Indian English and Hinglish, and ₹1 a minute. Primary button "Download for Mac" (detects platform: Android shows "Get the Android app", Windows shows "Join the Windows list"); secondary "See pricing". The hero video (VID-02) plays muted, inline, looping, with a poster.

**Sign-up model.** There is no separate waitlist form. "Get early access" starts Google sign-in, which creates a pending profile; approval is the founding-user gate (D-P2-04). For Windows interest, store a platform interest value on the profile at sign-in (small migration in WEB-04).

**Copy rules.** No model or vendor names, no "BYOK", no "open source", no GitHub links, no `/admin` link. No latency or accuracy number that is not measured and recorded in doc 07. No claims about audio retention beyond what the provider's terms for the paid tier and our own server actually guarantee; the founder approves the privacy wording (WEB-01).

## Video plan

All videos are rendered from HyperFrames compositions to files; the page never runs HyperFrames at runtime (D-P2-08).

| Id | Video | Length | Aspect | Use |
|---|---|---|---|---|
| V1 | Hero loop: a person speaks, the pill appears, polished text lands in WhatsApp, Gmail, Slack, VS Code | 8 to 12 s | 16:9 and 4:5 | Home hero |
| V2 | Smart context: the same sentence becomes a chat message, an email, and a code comment depending on the app | 6 to 8 s | 16:9 | Feature section |
| V3 | Hinglish and Indian accents: mixed speech becomes clean text | 6 to 8 s | 16:9 | Languages section |
| V4 | ₹1 a minute explainer: wallet, top-up, minutes left | 6 to 8 s | 16:9 | Pricing |
| V5 | Vertical cuts of V1 to V4 with captions | 15 to 30 s | 9:16 | Instagram Reels, YouTube Shorts |

Product screens in videos must come from real app captures or be faithful recreations of the shipped UI after MAC-03; never show features that do not exist.

**Encoding budget:** H.264 MP4 (yuv420p, fast start) and VP9 or AV1 WebM, 720p for mobile and 1080p for desktop, no audio track for loops. Hero at most 2.5 MB at 720p and 4 MB at 1080p; each feature loop at most 1.5 MB; poster AVIF plus JPEG from the first frame. Files go in `web/svaram/public/media/` with content-hashed names; total under 15 MB.

## Performance, accessibility, and SEO budget

| Metric (Lighthouse mobile, simulated 4G, and field data later) | Target |
|---|---|
| Largest Contentful Paint | ≤ 2.0 s (the hero poster or headline is the LCP element, never the video) |
| Cumulative Layout Shift | ≤ 0.05 |
| Interaction to Next Paint | ≤ 200 ms |
| Page-specific JavaScript (gzipped, from `next build` output) | ≤ 20 KB for `/`, ≤ 30 KB for `/pricing` |
| Total first-load JavaScript | ≤ 110 KB gzipped (the App Router runtime is most of this; do not add libraries) |
| Lighthouse Performance, Accessibility, Best Practices, SEO | ≥ 90 each on mobile |

Techniques: `next/font/local` with `display: swap`, Latin subsets, and preload only the hero weights; no `@import` chains; server components everywhere except the calculator, platform detection, and video play-pause islands; FAQ with native `details` elements; videos `muted playsinline loop`, hero `preload="metadata"`, others `preload="none"` and played by an `IntersectionObserver` only when visible; `prefers-reduced-motion` shows posters only; images through `next/image` in AVIF and WebP with explicit sizes.

## Tickets

### DSN-01 · Shared tokens and generator
- **Files:** `design/tokens.json`, `scripts/tokens/build.mjs`, the four generated files above, `.github/workflows/web.yml` (run `--check`), `docs/03-ui-ux-design-system.md` §4 (point to `design/tokens.json` as the source of truth).
- **Acceptance:** changing one color in the JSON and running the script updates all four outputs; `--check` fails when an output is stale.

### WEB-01 · Legal pages (first, for Razorpay KYC)
- **Depends on:** FND-03.
- **Files:** `web/svaram/app/(marketing)/{privacy,terms,refunds,delivery,contact}/page.tsx` (new), `web/svaram/content/legal/*.md` (new; plain Markdown rendered at build time so the founder can edit wording), `web/svaram/app/(marketing)/layout.tsx` (footer links).
- **Change:** privacy covers what is collected (account email and name, usage seconds, app category, dictionary terms sent with requests), what is not stored (audio, dictation text on our servers), the processor and its paid-tier terms without naming it in headings, retention, deletion requests, and the grievance officer required by Indian rules. Refunds cover unused wallet balance and the trial. Delivery explains that minutes are credited instantly. Contact lists the business name, address, email, and phone.
- **Acceptance:** all five pages render statically and are linked from the footer. **Founder action:** supply the business name, address, grievance officer, and phone; approve the final wording (ideally with a lawyer) before submitting Razorpay KYC.

### WEB-02 · Port the landing page and remove violations
- **Depends on:** FND-03, DSN-01.
- **Files:** `web/svaram/app/(marketing)/page.tsx` and `layout.tsx` (new), `web/svaram/components/marketing/*` (Nav, Hero, AppStrip, SmartDemo, Languages, Privacy, PricingTeaser, DownloadCta, FaqTeaser, Footer), `web/svaram/public/brand/*` (logo and icons from `web/landing-page/assets/`), `web/landing-page/` (delete in FND-17 after the port).
- **Change:** rebuild sections from the structure above using tokens and brand fonts, fixing every violation listed in Context; the nav collapses into a menu under 640 px; tabs (if kept) use proper ARIA roles and keyboard support.
- **Acceptance:** a search of `web/svaram/app/(marketing)` and `web/svaram/components/marketing` for the vendor name, "GitHub", "BYOK", "open source", "320", and "/admin" finds nothing.

### WEB-03 · Pricing, calculator, comparison, FAQ
- **Depends on:** WEB-02, FND-13 (`/config` exposes the price, trial, referral, and promise date, so the page never hard-codes them).
- **Files:** `web/svaram/app/(marketing)/pricing/page.tsx`, `web/svaram/components/marketing/MinutesCalculator.tsx` (client island; minutes per day times days gives monthly rupees; no external libraries), `web/svaram/components/marketing/Comparison.tsx` (Wispr Flow's published plan in rupees at a stated exchange rate, with the date checked and a link to their pricing page), `web/svaram/content/faq.md`.
- **Acceptance:** price, trial minutes, referral minutes, and promise date come from `/config` at build time with revalidation; the comparison shows the date it was checked.

### WEB-04 · Downloads and sign-up path
- **Depends on:** MAC-09, AND-10, FND-14.
- **Files:** `web/svaram/app/(marketing)/download/page.tsx`, `web/svaram/components/marketing/PlatformButton.tsx` (client island; user-agent hint for the default button), `web/svaram/app/download/[platform]/route.ts` (shared with MAC-09 and WIN-11), `supabase/migrations/<timestamp>_platform_interest.sql` (new; nullable platform interest on profiles, set during sign-in when the user came from the Windows button).
- **Acceptance:** each platform button lands on the right file or flow; Windows interest is visible in the admin growth page.

### WEB-05 · SEO, metadata, mobile, accessibility
- **Depends on:** WEB-02, Q-01 (domain).
- **Files:** `web/svaram/app/(marketing)/opengraph-image.tsx` or static OG images in `public/`, `web/svaram/app/robots.ts`, `web/svaram/app/sitemap.ts`, `web/svaram/app/layout.tsx` (metadata base URL from `env.ts`, canonical URLs, theme color), `web/svaram/public/.well-known/assetlinks.json` (Android App Link, coordinated with AND-03).
- **Acceptance:** the budget table above is met and recorded in doc 07; axe or Lighthouse accessibility shows no serious issues; the page works at 360 px wide.

### WEB-06 · Embed the videos
- **Depends on:** VID-05, WEB-02.
- **Files:** `web/svaram/components/marketing/LoopVideo.tsx` (client island; sources, poster, visibility-based play and pause, reduced-motion handling), `web/svaram/public/media/*`.
- **Acceptance:** LCP stays within budget with videos present; no video downloads on mobile until it is near the viewport (except the hero's metadata).

### VID-01 · Bring the video source under version control and set up the pipeline
- **Files:** `.gitignore` (keep ignoring `videos/**/renders/`, `frames/`, and large audio, but track each project's `index.html`, `main.js`, `hyperframes.json`, `package.json`, `meta.json`, `AGENTS.md`, and small SVG assets), `videos/README.md` (new; how to preview, check, and render with the pinned HyperFrames version), `scripts/encode-video.sh` (new; ffmpeg encode to the MP4, WebM, and poster outputs above with size checks that fail when over budget).
- **Acceptance:** `git status` shows the composition sources tracked and no renders; the encode script refuses files over budget.

### VID-02 · Hero loop (V1)
- **Depends on:** VID-01, MAC-03, MAC-07 (real UI to capture).
- **Files:** `videos/svaram-launch/` (rework the existing composition into the V1 storyboard, following the `product-launch-video` workflow from the `hyperframes` skill), `videos/svaram-launch/captures/` (new; real screen recordings of the macOS app and pill).
- **Acceptance:** a seamless loop with no vendor names and only shipped features; renders pass the encode budget.

### VID-03 · Feature loops (V2, V3, V4)
- **Files:** `videos/svaram-smart/`, `videos/svaram-languages/`, `videos/svaram-pricing/` (new HyperFrames projects, or scenes inside one project if the skill recommends it; use the `motion-graphics` workflow for V4).
- **Acceptance:** each loop is within budget and readable without sound.

### VID-04 · Vertical cuts (V5)
- **Files:** a 9:16 variant per composition with captions burned in.
- **Acceptance:** text stays inside safe areas for Reels and Shorts overlays.

### VID-05 · Final encode and hand-off
- **Files:** `web/svaram/public/media/*` (encoded outputs with hashed names), `videos/README.md` (record final sizes).
- **Acceptance:** total media under 15 MB; posters exist for every loop.
