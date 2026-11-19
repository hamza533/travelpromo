# TravelPromo showcase video: design spec

Co-creation mode (video-shotcraft). This file is the reference for production and the final review.
Status: brief, decisions, visual direction, shot mapping, script and storyboard approved (2026-11-15) = production release.

## 1. Product brief (approved 2026-11-14)

| Item | Decision |
|---|---|
| What it is | AI marketing studio for tour agencies: one tour itinerary → on-brand Reels, carousels, image posts and stories, then schedule and publish |
| Audience | Owners and marketing staff at small and mid-size tour agencies without a video team |
| Use | Landing page hero, YouTube/LinkedIn, sales demos |
| Main message | "Your itinerary in, a week of posts out" |
| Length / format / language | ~80 s, 1920×1080 @ 30 fps, English narration + short on-screen captions; 9:16 cut-down later (optional) |
| Voice / music | Gemini text-to-speech (ask before each paid call); a calm, upbeat track kept low under the voice; also a version without music |
| Data on screen | Sunrise Tours demo agency. Hide the real Facebook page / Instagram handle, the user's email and all keys/tokens |
| End card | "Your tours. Ready to post." (no URL given) |

## 2. Decisions table

| Decision | Evidence | Affects | Choice |
|---|---|---|---|
| Purpose | Brief | Story, CTA | Hook → flow → payoff → end card |
| Audience | Brief | Pace, words | Plain language, benefits first, nothing technical (no n8n / Remotion / model names) |
| Features | Brief, 7 items | Screens, shots | Tour → builder → posts generating → footage per stop → revise → calendar & publish → brand kit/samples/analytics montage |
| Length | ~80 s | Shot count, captions | 9 shots + outro; ~175 words of narration (~140 wpm) |
| Voice / music | Gemini TTS | Timing | Warm, confident, mid-paced; music ducked under the voice |
| Data | Demo data | Capture, review | Tidy in the screenshots only (DOM edits at capture time, the database is untouched): title case ("5 Days in Hunza"), "bonefire" → "bonfire", hide the revision note, test campaigns ("Quota test", "Round-trip test"), red failed-publish markers and `pexels-…` file names; email → hello@sunrisetours.example, @handles → @sunrisetours. Only use clean renders (no round-4 image post: overlapping text). |
| Look | Styleframes | Tokens, motion | Direction A "Golden Hour Studio" + C's dotted coral route line as the link between sections |

## 3. Visual direction: A "Golden Hour Studio" + route line (approved 2026-11-15)

- **Idea:** real light-theme screens floating over full-bleed travel photos/footage from the generated posts; a dotted coral route line travels between sections, mirroring "itinerary stops".
- **Colour tokens** (from `frontend/src/app/globals.css`): canvas `oklch(0.985 0.004 180)`, ink `oklch(0.2 0.02 230)`, muted `oklch(0.5 0.02 230)`, teal `oklch(0.56 0.11 185)`, teal-soft `oklch(0.955 0.02 185)`, coral `oklch(0.665 0.18 35)`, coral-deep `oklch(0.585 0.18 33)`, border `oklch(0.91 0.01 210)`; warm sunset glow `oklch(0.8 0.14 45 / 0.45)`.
- **Type:** Geist 600–650 for headlines (tracking −0.03em), Geist 400–500 body, Geist Mono 500 uppercase (tracking 0.14em) for labels.
- **Shape:** 12 px radius (app `--radius`), soft two-layer shadows, white 6 px borders on post cards.
- **Logo:** rebuilt from `components/app-shell.tsx` BrandMark: rounded square (radius 0.467 × size), gradient teal-500 → coral-500 to bottom-right, lucide Plane at −12°. Wordmark "Travel" ink + "Promo" coral.
- **Motion tokens** (preset "friendly/approachable", nudged calmer for narration): main move ~26–30 f, entrance easing `cubic-bezier(0.25,0.46,0.45,0.94)`, overshoot ≤1.04, squash ≤0.05; camera glides slow (≥3 s arcs), no shake, no beat pumps. Route line draws with eased stroke-dashoffset (~30–40 f per segment). Light-leak "golden hour" transition at most twice.
- Styleframes: `styleframes/out/a1–a3.png` (A), `c1–c3.png` (route line source).

## 4. Feature → shot mapping (approved)

| Feature | Primary shot (card · style) | Alternative | What it shows | Screen state needed |
|---|---|---|---|---|
| Hook | `blur-slide` headline + `element-body-moves · contact-shadow-lift` posts | `text-as-mask` | Problem → promise over a valley photo | Real post renders |
| Add a tour | `document-typewriter-reveal` | `type-and-filter` | The itinerary writes itself into the tour form | New-tour dialog with Hunza itinerary |
| Campaign builder | `cursor-flyover` | `chip-grid-single-select-blackout` | Cursor tours formats, footage source, music, samples | Builder steps, Reel + Carousel + Story selected |
| Posts appear as they're made | `ai-stream-response` | `list-stack-press` | Drafts stream in with scores, then "ready" | Studio drafts list, 3 concepts |
| Hero post | `spotlight-hero-card` (real Reel MP4 playing in the phone frame via ClipCard) | `light-play-moves · sheen-sweep` | The Value Reel lifts, plays, settles | Studio preview + Reel MP4 |
| Footage per stop | Route line (C) drawn stop to stop + `bezier-source-converge-merge` | `wall-reveal-moves · bento-light-up` | Each itinerary stop pulls its matching photo/clip from the library folders | Media page with folders/tags, itinerary stops |
| Revise | `before-after-slider-scrub` | `card-flip-reveal` | Request in plain words → new round compared | Two rounds of the same post |
| Schedule & publish | `input-trigger-moves · cursor-performance` + `icon-performance-moves · pop-burst-confirm` | `speed-ramp-freeze · freeze-annotate` | Drag a post onto a calendar day → "Published" to Facebook + Instagram | Calendar with ready-to-schedule list |
| Brand kit, samples, analytics | `wall-reveal-moves · bento-light-up` | `floating-glossy-label-pills` | Four tiles light up: brand kit, sample posts, folders, analytics | Settings → Brand, Samples, Media folders, Analytics |
| Outro | `outro-group-photo-launch` → wordmark hold ≥1 s | `logo-shrink-wordmark-lockup` | Posts from the film gather around the logo | Logo, 3 clean posts |
| Section links | `line-carry-transition` (the route line carries into the next frame) + `transition-hidden-cut · light-leak-burn` ≤2× | `shot-transitions · mask-wipe` | Continuity | — |

## 5. Storyboard and script (approved 2026-11-15)

Times are targets; final frame timing follows the recorded narration.

| # | Time | Section | Shot | On screen | Voice-over |
|---|---|---|---|---|---|
| 1 | 0:00–0:07 | Hook | `blur-slide` + `element-body-moves · contact-shadow-lift` | Slow push into a valley photo with a warm glow; headline "Turn every tour into scroll-stopping posts."; two real Hunza posts lift in | You plan unforgettable trips. Turning each one into fresh posts takes hours you don't have. |
| 2 | 0:07–0:15 | Add a tour | `document-typewriter-reveal` | Route line draws into the tour form; the itinerary types itself (Day 1 Karimabad … Day 3 Attabad Lake …) | With TravelPromo, add your tour once: the price, and the day-by-day itinerary. |
| 3 | 0:15–0:25 | Builder | `cursor-flyover` | Cursor picks Reel, Carousel, Story; footage "Blend"; music "Auto"; a sample post | Choose your formats, your footage (stock, your own library, or both) and music that fits the mood. |
| 4 | 0:25–0:33 | Posts appear | `ai-stream-response` | Adventure 92, Luxury 88, Value 95 drafts stream in, then "Ready for review" | Hit generate, and posts appear as they're made: three concepts, Adventure, Luxury and Value. |
| 5 | 0:33–0:40 | Hero Reel | `spotlight-hero-card` + ClipCard | Value Reel lifts into a spotlight, plays the real Reel MP4, 95 ring fills, settles | Each one written, cut and branded for you, and scored, so you know which to post first. |
| 6 | 0:40–0:50 | Footage per stop | route line + `bezier-source-converge-merge` | Route runs through four itinerary stops; a matching photo/clip slides out of a library folder at each | Every stop on the itinerary gets footage that matches it: your own photos first, from the folders you keep. |
| 7 | 0:50–0:57 | Revise | `before-after-slider-scrub` | Request bubble "More lake shots, please"; slider sweeps from round 1 to round 2 | Want a change? Just say it, and a fresh round is ready in minutes. |
| 8 | 0:57–1:08 | Publish | `input-trigger-moves · cursor-performance` + `icon-performance-moves · pop-burst-confirm` | Drag a post onto a calendar day; Facebook + Instagram icons; "Published" check; "Meta ad ready (paused)" tag | Drag your favourites onto the calendar. They go out to Facebook and Instagram on time, with a Meta ad ready when you are. |
| 9 | 1:08–1:14 | Montage | `wall-reveal-moves · bento-light-up` | Brand kit, Sample posts, Folders, Analytics tiles light up | Your brand kit and sample posts keep everything on brand, and analytics show what works. |
| 10 | 1:14–1:20 | Outro | `outro-group-photo-launch` | Posts gather around the logo; "Your tours. Ready to post." holds 1.5 s | TravelPromo. Your tours, ready to post. |

Transitions: route line (`line-carry-transition`) 1→2, 5→6, 8→9; `transition-hidden-cut · light-leak-burn` after 1 and before 10; clean cuts elsewhere.
Sound: SFX only on real actions (keys, clicks, chime on ready, riser→soft impact on hero Reel and logo). Music: user-supplied calm track if provided, else the gentlest bundled track; always also deliver a no-music version.
Voice: three Gemini TTS samples of line 1 approved (2026-11-15); the user chose "Warm female" (Sulafat). Full narration recorded 2026-11-16 with gemini-3.8-flash-tts on a separate free-tier key the user supplied for this (`.env` `GEMINI_TTS_API_KEY`).

## 6. Production notes and deliberate deviations (2026-11-15)

- **Demo content:** a clean "5 Days in Hunza" tour + campaign was generated for the film (user approved), plus one revision round ("More shots of Attabad Lake, please."). Three round-2 posts were saved so they appear in "Ready to schedule". The older "5 days in hunza" tour contains a third party's name and phone number in its itinerary and is never shown.
- **Light leak used once** (hook → tour), not twice: the light-leak-burn card allows a single use per film. The outro is reached by a clean cut.
- **Script line 6** changed from "…your own photos first, from the folders you keep" to "…from your own media library first, then royalty-free stock": the demo library has no folders or Hunza photos, so the folder claim could not be shown truthfully.
- **Analytics tile** in the montage shows illustrative KPI figures (12.4K reach etc.) injected in the capture only; the demo account has no real reach yet. Flag to the user before publishing.
- **Hero Reel** is the round-2 Adventure Reel (score 92, the AI pick on the Reel tab); the image-post tab's AI pick (Value, 95) leads shot 4.
- **Before/after** uses the Value carousel cover, round 1 vs round 2 (dark lake → turquoise Attabad water); both are real renders.
- **Transitions:** route line motif lives in shot 6 (hero of the motif); other seams are clean cuts.
- **Narration timing (2026-11-16):** lines run 3.5–7.3 s of speech; each starts 8–14 frames into its shot (outro: 46, after the wordmark stamp). Montage lengthened 180 → 200 frames so its line ends inside the shot. Film is now 2440 frames (81.3 s).
- **Music:** no user track was supplied, so the film uses "House Vibez" (Lily J, Mixkit free license) from the skill library at 0.16, ducked to 0.07 under the voice. A no-music version is always rendered too. Swap `video/public/audio/music.mp3` to change it.
