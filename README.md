# TravelPromo – AI marketing studio for travel agencies

![The studio: a generated Reel for a 5-day Hunza tour, with AI copy, hashtags and the Adventure / Luxury concepts](showcase-video/video/public/textures/studio-reel.png)

**Turn a tour package into ready-to-publish Reels, image posts, carousels and stories in minutes, review them as a team, and publish to Facebook and Instagram from one calendar.**

For tour and travel agencies that need a steady stream of on-brand social content but don't have a designer or video editor. The agency adds a tour once; the AI writes the copy, picks footage that follows the itinerary stop by stop, renders branded videos and images, and nothing goes out until a person approves it.

[Showcase film & screenshots](portfolio/README.md) · [What it does](#what-it-does) · [Architecture](#architecture) · [Stack & why](#stack--why) · [Quick start](#quick-start) · [Deployment runbook](docs/deployment.md) · [Connected tools (MCP)](#connected-tools-claude-cursor-codex-antigravity) · [Case study](docs/case-study.md)

## What it does

- **One tour, a full campaign.** Describe a tour in plain words and the AI drafts the tour form (itinerary, price, highlights). Each campaign produces three concepts (Adventure, Luxury, Value) in any of four formats: **Reel** (9:16 MP4), **image post** (4:5), **carousel** (4–5 slides) and **story** (9:16).
- **Footage that follows the itinerary.** The AI lists the trip's stops in travel order; each stop is searched on Pixabay and in the agency's own media library, and every result is ranked by meaning against the stop with embeddings, so "Attabad Lake" never brings up the wrong lake.
- **On-brand rendering.** Remotion renders every video and image with the agency's brand kit (logo, colours, fonts), per-mood music and the style learned from the agency's sample posts. Drafts appear in the studio one by one as they render.
- **Review, then publish.** Owners, editors and reviewers edit captions, request revisions and save drafts. Approved posts are scheduled on a drag-and-drop calendar and published to Facebook and Instagram, optionally as a **paused** paid ad that only an owner or editor can switch on after confirming the spend.
- **Analytics.** Daily insights from Meta (reach, views, engagement, clicks, ad spend) compared with the previous period, per post and per channel.
- **WhatsApp (opt-in).** Chat links with tour codes, click-to-WhatsApp ads, a team inbox with an AI assistant that drafts or sends replies within code guardrails (unknown prices, bookings and complaints always go to a person), voice-note transcription and approved follow-up templates.
- **Bring your own AI model.** An agency can use its own OpenAI, Claude, Gemini, Mistral or any OpenAI-compatible key for copy and tagging; the key is encrypted and never leaves the API.
- **Connected tools (MCP).** An MCP server lets Claude, Cursor or Codex on the agency's computer create tours, upload local media and draft posts through scoped personal access keys. Publishing needs an owner-granted permission; paid ads are never possible with a key.

## Screens

| | |
|---|---|
| ![Campaign review before generating: package, itinerary, formats and footage settings](showcase-video/video/public/textures/builder-review.png) | ![Calendar with posts ready to schedule](showcase-video/video/public/textures/calendar-full.png) |

## How it is built to hold up

- **Long-running work never blocks the app.** Generation runs in n8n queue mode with several Remotion renderers behind a least-connections load balancer. Two campaigns started together render side by side in about 3 minutes instead of about 6.
- **Failures are contained.** The main Gemini model gets one 30-second try, then a lighter model takes over with retries; a generation round that never reports back is closed after 60 minutes, keeping whatever drafts arrived. Pixabay calls are paced to stay within its rate limit.
- **Every request is scoped and checked.** All queries are scoped to the agency, and the member's current role is read from the database on every request, so role changes apply immediately.
- **Secrets stay secret.** Meta, WhatsApp and bring-your-own-model keys are encrypted with ASP.NET Data Protection; webhooks between the API and n8n are signed both ways.
- **Costs are bounded.** Opt-in AI video clips are reserved against a monthly allowance before a round starts, so a round can't overspend; storage quotas block new work instead of deleting files.
- **Tested.** 147 xUnit tests across the domain and application layers, plus tests for the MCP connector.

## Architecture

```mermaid
flowchart LR
  B[Browser] -->|/api/backend/* proxy, JWT in httpOnly cookie| FE[Next.js 16 app]
  FE --> API[.NET 10 API<br/>clean architecture + MediatR]
  API --> DB[(PostgreSQL)]
  API -->|signed webhook| N8N[n8n workflows<br/>queue mode + Redis]
  N8N --> GEM[Gemini<br/>copy, vision, embeddings]
  N8N --> PIX[Pixabay stock]
  N8N --> LB[Renderer load balancer] --> R[Remotion renderers]
  N8N -->|signed callbacks| API
  N8N --> META[Meta Graph &<br/>Marketing API]
  API --> META
  WA[WhatsApp Cloud API] -->|signed webhook| API
  MCP[MCP connector<br/>Claude, Cursor, Codex] -->|personal access key| API
```

The API owns every business rule and all data; n8n orchestrates the long-running AI and rendering steps and reports back through signed callbacks; the renderers only draw.

## Stack & why

| Component | Choice | Why |
|---|---|---|
| API | .NET 10, clean architecture, MediatR slices, FluentValidation, EF Core | One feature per slice keeps a large product maintainable; rules live in the domain with unit tests |
| Frontend | Next.js 16 (App Router), React 19, TanStack Query, shadcn/ui | Server components by default; the browser only talks to the API through a proxy, so tokens never reach JavaScript |
| Orchestration | n8n (queue mode, Redis) | Generation and publishing steps are visible and adjustable; workers scale out |
| AI | Gemini (copy, vision tagging, embeddings), optional Gemini Omni Flash clips, or the agency's own model | Free tier for development, one key for every AI step, provider switchable per agency |
| Rendering | Remotion behind nginx | Videos and images are React components, so the brand kit and layouts stay in code |
| Social | Meta Graph and Marketing API, WhatsApp Cloud API | Official APIs for publishing, paused ads, insights and messaging |
| Data | PostgreSQL | One database; embeddings stored as `real[]` and matched over at most 60 candidates, so no vector extension is needed |
| Integration | MCP server (TypeScript, stdio) | Lets an agency's own AI assistant work in the product with scoped keys |
| Deployment | Docker Compose; demo on Vercel + Neon + one Oracle Always Free ARM server with Caddy | Runs anywhere with Docker; [runbook](docs/deployment.md) |

## Quick start

| Service | URL | Code |
|---|---|---|
| Web app | http://localhost:3000 | `frontend/` (feature slices in `src/features/*`) |
| API + docs | http://localhost:5000/scalar | `backend/` (Clean Architecture + vertical slices) |
| n8n | http://localhost:5678 | `n8n/` (workflows built from `n8n/src`) |
| Renderer | http://localhost:3100/health | `renderer/` (composition lives in `frontend/src/remotion`) |
| Postgres | localhost:5432 | migrations in `backend/TravelApp.Infrastructure/Persistence/Migrations` |

### Run

```bash
cp .env.example .env          # fill the REQUIRED secrets
docker compose up -d --build
docker compose exec backend dotnet ef database update --project TravelApp.Infrastructure --startup-project TravelApp.Api
```

Then import the n8n workflows and add API keys (see [n8n/README.md](n8n/README.md)), add music
tracks if you want soundtracks ([renderer/audio/README.md](renderer/audio/README.md)), register at
http://localhost:3000/register and set up your brand kit.

Debugging: `.vscode/launch.json` attaches to the .NET API (pick the `TravelApp.Api` process) and
the Next.js server (port 9229).

## Developer notes

- **Scaling (queue mode + several renderers).**
  - **n8n queue mode:** `n8n` takes webhooks and serves the editor, and puts each run on a Redis queue (`redis`). `n8n-worker` copies run the queued work in parallel. All of them share one environment block (`x-n8n-environment` in `docker-compose.yml`).
  - **Renderers:** several `renderer` copies sit behind `renderer-lb` (nginx, `infra/renderer-lb/nginx.conf`). Each renderer makes one post at a time, so "least connections" sends each new job to the least busy one, and a job is never retried on another renderer once it started.
  - **Sizing:** set `RENDERER_REPLICAS`, `N8N_WORKERS` and `N8N_WORKER_CONCURRENCY` in `.env`, then `docker compose up -d`. A renderer needs about 1–2 GB of memory while rendering.
  - **Tested:** two campaigns started together render side by side, finishing in about 3 min instead of about 6.
  - **Safety:**
    - Workers get 10 minutes to finish running jobs when stopped (`stop_grace_period`).
    - A round that never reports back is closed after 60 minutes (`FailStaleGenerationsCommand`): its drafts are kept if some arrived, otherwise it's marked failed.
    - Pixabay calls are paced (3 a second per step) and a refused search is retried, to stay within its 100-a-minute limit.
    - "My media only" rounds skip stock searches.
  - **First start:** a new renderer copy installs its packages and browser, which takes a few minutes.
  - **Commands:** `docker compose exec renderer …` runs in copy 1 (`--index 2` for the second).

- **Windows file watching.** Docker Desktop doesn't forward file events into bind mounts from
  `C:\`, so .NET and Next.js poll (`DOTNET_USE_POLLING_FILE_WATCHER`, `NEXT_WATCH_POLL_INTERVAL_MS`).
  Cloning into the WSL2 filesystem is faster; then set `NEXT_WATCH_POLL_INTERVAL_MS=0`.
- **Hot reload of .NET signature changes** can leave `dotnet watch` in a bad state — `docker compose restart backend`.
- **Meta publishing needs public media URLs.** Meta downloads videos/images from
  `BACKEND_PUBLIC_URL/media/**`, so point `BACKEND_PUBLIC_URL` at a tunnel or domain that serves the
  API before publishing for real. The app's own pages load media from `BACKEND_APP_URL`
  (`http://localhost:5000` locally, the same domain in production), so a tunnel going down never
  breaks previews. Logo addresses are built from the stored file on every request, never saved.
- **Folders.** Tours, Media (photos & clips) and the Library each have one-level folders (`Folders` table,
  `FolderId` on Tour/MediaAsset/Post; `/api/folders`, `?folder=<id>|unfiled` on the list endpoints). Drag a card
  onto a folder chip or use its "Move to folder" menu; deleting a folder keeps its items (unfiled). Owners and
  editors change folders; reviewers see them.
- **Music.** Built-in tracks: drop 2–3 royalty-free files per mood into `renderer/audio/<mood>/` (git-ignored;
  `GET renderer:3100/health` shows `musicTracks`). Agencies upload their own MP3/M4A tracks (Media → Music, mood
  per track). A campaign's Reels use Automatic (agency track matching each idea's mood, else built-in, else any
  agency track), one chosen track, or no music; tracks loop to the end of the video.
- **Sample posts.** Settings → Sample posts holds one example per format (Reel video, image post, 2–5 carousel
  images, story). The `analyze-sample` workflow (renderer `POST /samples/frames` → Gemini vision or the agency's
  own model) stores style notes, text amount, pace and music mood; generation adds them to the prompt per format
  (style only, never facts) and a Reel's pace sets its scene count and length. A campaign can use its own sample
  per format (uploaded in the builder, attached on create; unused ones are deleted after 24 h).
- **Dialogs** keep their header and footer fixed; put the content in `DialogBody` (the only part that scrolls).
- **Drafts appear as they render.** The generate workflow renders one post at a time (images first,
  Reels last) and sends each to `POST /api/webhooks/n8n/post-ready`; the studio shows it right away
  with an "N of M ready" bar. `content-ready` still lists every post (duplicates are skipped) and
  completes the round. The main Gemini model gets one 30 s try, then the lighter fallback model
  takes over with retries.
- **Remotion licensing.** Remotion is free for individuals and companies of up to 3 people;
  larger companies need a [Company License](https://www.remotion.dev/license) (then set
  `REMOTION_LICENSE_KEY`). The Player's `acknowledgeRemotionLicense` prop is intentionally not set.
- **MediatR** is pinned to 12.5.0, the last Apache-2.0 release.
- **Media & storage.** Uploads (logos) live in the `media` volume and are served by the API at
  `BACKEND_PUBLIC_URL/media/**` (unguessable names, public so Meta can fetch them). Every stored file
  is a `MediaFile` row; their sum is the agency's usage against `STORAGE_QUOTA_BYTES` (per-agency
  override: `Agencies.StorageQuotaBytes`). When full, new generations are refused with 409 `storage_full`.
- **Posts, library and publishing.** Each generation round produces draft `Post`s (one per
  format × concept). "Save to library" keeps them; deleting a post deletes its files and frees quota.
  Publishing creates a `Publication` (post → Page's Facebook/Instagram, optional paused ad), either
  now or at a time in the agency's time zone. A background scheduler in the API dispatches due
  publications every 30 s (retries a failed dispatch once, times out silent workflows after 30 min);
  retrying a partly published one only redoes the platforms that failed.
- **Tours and media library.** `/tours` is the reusable tour catalog; campaigns copy a tour's
  details when they start, so later edits never change generated content. `/media` holds the
  agency's own photos (≤20 MB) and clips (≤500 MB). Each upload is normalized by the renderer
  (H.264, ≤1920 px, ≤60 s, no audio, plus a poster frame), tagged by Gemini vision, and embedded. A
  campaign's footage is **Stock**, **My media** (needs ≥3 ready items) or **Blend**. Embeddings are a
  plain `real[]` column: matching runs in n8n over at most 60 candidates, so no pgvector (switching
  the Alpine Postgres image to the Debian-based pgvector one would risk index corruption from the
  different text collation).
- **Footage follows the itinerary.**
  - **Stops:** the AI lists the trip's stops in travel order. Each stop has an exact search ("Attabad Lake Hunza") and an unambiguous visual fallback ("turquoise mountain lake boat").
  - **Search:** each stop is searched on Pixabay, videos and photos. (Pexels was removed: it no longer issues keys.)
  - **Ranking:** every result and library item is scored by meaning against the stop (`gemini-embedding-001`). Results below `minStockSimilarity` are dropped, so "cones" never brings ice cream. If the embedding step fails, a strict word match is used instead.
  - **Your library:**
    - Matched per stop, using its title, tags, AI description, folder name and a meaningful original file name.
    - In Blend, an item wins its stop when it's labelled for the place or fits as well as stock (`ownScoreMargin`), and always when the campaign uses a chosen folder or picked items.
    - A campaign can draw from one media folder ("Folder" in the Footage pane).
  - **Reel footage** (campaign setting):
    - **Video clips** (default): the best clip per stop, used only if it scores within `videoScoreMargin` of the stop's best photo; otherwise that photo.
    - **Best match:** clip or photo per stop.
    - **Photos:** photos only.
  - **Tuning:** settings are at the top of `n8n/src/generate/prepare-job.js`. Video-clip Reels take longer to render than photo Reels (about 2.5 min vs 45 s each on this PC).
- **Formats.** A campaign produces any of **Reel** (9:16 MP4), **Image post** (4:5 JPEG),
  **Carousel** (4–5 4:5 JPEG slides) and **Story** (9:16 JPEG, no caption): one post per format ×
  concept. The stills are Remotion `<Still>` compositions in `frontend/src/remotion/stills.tsx`,
  rendered with `renderStill`. They publish to Facebook (`/photos`, multi-photo `/feed`,
  `/photo_stories`) and Instagram (image, `CAROUSEL`, `STORIES` containers). Paid ads (always
  paused) work for Reels and image posts.
- **AI tour drafts.** "Describe your tour" in the studio sends free text to the synchronous n8n
  `draft-tour` workflow (Gemini, lite model first). The form is prefilled for review; nothing is
  saved until you generate.
- **Team roles.** Owner (everything, including the team), Editor (create, publish, spend, settings),
  Reviewer (read, edit captions, save drafts, request revisions; no publishing, deleting or uploads).
  The API checks the member's *current* role in the database on every request, so role changes and
  removals apply immediately. Invites (Settings → Team) are single-use links valid for 7 days, stored
  only as SHA-256 hashes; emails go to Mailpit in development (http://localhost:8025), and the owner
  can always copy the link. Removed members keep their history and can be invited back.
- **Facebook Login.** Create a Meta app, add Facebook Login for Business, set `META_APP_ID` /
  `META_APP_SECRET` (optionally `META_LOGIN_CONFIG_ID`) and register the redirect URI
  `{FRONTEND_PUBLIC_URL}/api/meta/oauth/callback`. "Continue with Facebook" exchanges the code for a
  long-lived user token, lists your Pages (with Instagram) and ad accounts, and stores the Pages you
  pick with the token encrypted. Also set these app callback URLs: deauthorize
  `{BACKEND_PUBLIC_URL}/api/meta/deauthorize` and data deletion `{BACKEND_PUBLIC_URL}/api/meta/data-deletion`
  (both verify Meta's `signed_request`). Every 6 hours the API asks Facebook whether stored tokens still
  work and marks dead connections. Without an app, pasting a token still works (Advanced).
- **Ads manager.** `/ads` lists the ads this app created (they're always created paused). Owners and
  editors can activate one (campaign, ad set and ad are switched on, only after ticking a
  spend confirmation), pause it, and change its daily budget or end date. Every change goes to Meta
  first (`MetaGraphClient`, from the API, never n8n) and is then recorded in the ad's history
  (`AdChanges`: who, what, when). "Refresh" re-reads status/budget from Meta; Meta stays the source
  of truth. Needs the `ads_management` / `ads_read` permissions on the connection.
- **Analytics.** `InsightsSyncService` checks hourly and pulls each agency's insights once a day
  (posts published in the last 90 days: Facebook post, Instagram media and ad metrics); "Refresh from
  Meta" on `/analytics` runs it on demand (at most every 10 minutes). Each item stores one lifetime
  snapshot per day (`InsightSnapshots`); daily activity and period totals are differences between
  days, so the dashboard compares this period with the one before. Meta keeps renaming organic
  metrics, so the client asks for all metrics at once and falls back to one at a time, skipping
  rejected ones (a missing metric shows as "—"). Per-post numbers are on the library detail page;
  calendar chips show reach. Needs `read_insights` and `instagram_manage_insights` (reconnect Pages
  connected before this was added).
- **AI-generated footage (opt-in, paid).** Settings → Preferences → "Generative AI video" turns on
  the studio's **AI-generated** footage option and sets a monthly clip limit (default 30). Google
  retired Veo from the Gemini API on 2026-10-22, so clips come from **Gemini Omni Flash**
  (`gemini-omni-1.2-flash`, 9:16, 5 s at 720p, about $0.07 per second, no free tier), called by n8n with
  the same Gemini key. A generation makes up to 2 clips per concept (6 clips, about $2.10) for the
  opening scenes; stock fills the rest and replaces any clip that fails. Clips are **reserved**
  against the month's allowance before the round starts (a round can't overspend) and settled
  when n8n reports what was actually made. Unmade clips are released, made ones count even if the
  render later fails. The renderer strips the model's audio and stores the clips as media-library
  assets marked **AI**, and revisions/retries of that campaign reuse them for free. Prices are
  estimates (`AiFootage.PricePerSecondUsd`); Google's bill is authoritative.
- **Price basis.** Every tour (and campaign) price is **per person** (default) or the **total
  package**. The AI copy states it, the AI tour draft detects it from the notes, and every video
  and image shows it ("from $899 / person" or "$1,800 total").
- **Plain language in the app.** Users never see tool names, codes or raw upstream errors. Stored
  errors are translated at the API edge (`Application/Common/FriendlyErrors.cs`; the raw text stays
  in the database and logs), `GlobalExceptionHandler` only sends customer-written details, and
  `npm run lint` runs `frontend/scripts/check-copy.mjs`, which fails on technical words in UI text.
- **Own AI model (bring your own key).** Settings → AI model (Owner only) lets an agency use its own
  account with OpenAI, Anthropic (Claude, via the official SDK), Google Gemini, Mistral, DeepSeek,
  xAI, OpenRouter, Groq, or any OpenAI-compatible service (custom address) for captions/post copy,
  tour drafts and/or media tagging. Unset jobs keep the built-in AI; library matching and AI video
  clips always do. The key is encrypted, write-only and never leaves the API: n8n sends the same
  request it would send to the built-in model to the signed gateway
  `POST /api/webhooks/n8n/ai/generate`, which calls the provider and answers in the built-in model's
  response shape. Custom addresses must be public `https` (DNS-checked on every connection);
  `Ai__AllowPrivateEndpoints=true` is for local development only (e.g. a model running on your machine).
- **Testing Meta calls locally.** `Meta__GraphBaseUrl` (default `https://graph.facebook.com`) can
  point the backend at a local stand-in Graph server through a compose override, so ad and insights
  flows can be exercised without sending anything to Meta.
- **UI.** Home is the calendar (`/calendar`): drag a saved post onto a day to schedule it, drag a
  scheduled item to move it (`PATCH /api/publications/{id}`). Campaigns live in the Create studio
  (`/create`, old `/campaigns/*` links redirect). Colors come from one tone map,
  `frontend/src/lib/tones.ts` (format, status and section hues), used by `IconTile`, `ToneBadge` and
  `EmptyState`. Charts follow one rule set: single-series columns with a hover/focus tooltip and a
  table view, and validated channel colors (Facebook blue, Instagram magenta, ads yellow).
- **Tests:** `docker compose exec backend dotnet test TravelApp.Domain.Tests`.

## WhatsApp

Settings → WhatsApp has one switch per feature (the agency Owner changes them; switching one off
stops it but keeps what was sent or stored):

| Feature | Needs | How it works |
|---|---|---|
| Chat links | The agency's WhatsApp number + country (Agency profile) | Facebook captions get a `wa.me` link, Instagram captions the number as text. The pre-filled message carries a tour code (`(ref T1F150)`, `Tour.RefCode`), so a chat is matched to its tour. "Copy WhatsApp link" on posts and tours. |
| Share to WhatsApp Status | — | WhatsApp has no Status API: phones get the share sheet, computers a download. |
| WhatsApp chat ads | Page with a WhatsApp number linked; `pages_manage_ads` (agencies reconnect Meta once) | Ad goal "Get WhatsApp chats" (`n8n/src/publish/create-ad.js`: `OUTCOME_ENGAGEMENT`, destination `WHATSAPP`, `WHATSAPP_MESSAGE` button, greeting + pre-filled tour message). Ads are created PAUSED. Ad countries come from the agency's country. |
| Inbox | A connected WhatsApp Business number | Meta calls `BACKEND_PUBLIC_URL/api/webhooks/meta/whatsapp` (verify token `WHATSAPP_WEBHOOK_VERIFY_TOKEN`, body signed with the Meta app secret). Chats are keyed by WhatsApp's business-scoped user id; replies only within 24 h of the customer's last message. |
| AI assistant | Inbox + an AI model | Off / Suggest (drafts for the team) / Auto. Runs in the API (`WhatsAppAssistantWorker`, every 2 s, after an 8 s wait so a burst of messages gets one reply). Uses the agency's own model when "WhatsApp chats" is ticked in Settings → AI model, else the built-in Gemini key (`Ai__BuiltIn__ApiKey` = `GOOGLE_AI_STUDIO_API_KEY`). Code guardrails: amounts not in the tour/notes turn the reply into a draft; booking, payment, complaints, "talk to a person" and low confidence hand over; a daily cap; STOP opts out. |
| Voice notes | Inbox | Downloaded, stored (`MediaKind.WhatsApp`, counts toward storage) and written out by the built-in model. |
| Follow-ups | Inbox | Two templates per agency (still interested / enquiry update) submitted to Meta for approval; sent only to customers who agreed to updates. Price estimates come from `WhatsApp:Rates:<country>:Marketing|Utility` (USD, from Meta's rate card); without them the app links to the rate card. |

**Meta setup (once, for production).** Add the WhatsApp product to the Meta app, finish Tech
Provider onboarding and business verification, get App Review for `whatsapp_business_management`
and `whatsapp_business_messaging`, create a Facebook Login for Business configuration of the
"WhatsApp Embedded Signup" kind (`WHATSAPP_SIGNUP_CONFIG_ID`), and register the callback address
above with the verify token (subscribe to `messages`, `smb_message_echoes`,
`message_template_status_update`). Use a **paid** Gemini key in production: WhatsApp's terms forbid
customer messages being used to train models.

**Development.** Meta's free test number (WhatsApp → API Setup) goes in `WHATSAPP_DEV_*`; then
"Connect test number" appears in Settings → WhatsApp (messages work with up to 5 allowed phones).
Without a phone, `scripts/whatsapp-simulate.mjs` posts signed sample messages to the local API.

## Connected tools (Claude, Cursor, Codex, Antigravity…)

Agencies can let an AI assistant on their own computer make posts. The assistant runs the
**connector** (`connector/`, an MCP server over stdio, Node 20+), which talks to the API with a
**personal access key** and reads only the local folders the agency lists.

- **Access keys** (Settings → Connected tools): `Authorization: Bearer tp_…`. The key acts as the
  member who made it, so their role still applies (and removing them stops their keys). Stored as a
  SHA-256 hash, shown once. Permissions: view (always), drafts (upload media, tours, drafts), and —
  only the Owner can grant them — schedule and publish. Paid ads are never possible with a key.
  Endpoints are closed to keys unless listed in `AccessKeyRoutes.Allowed`
  (`backend/TravelApp.Api/Authorization/AccessKeyPolicies.cs`); team, settings, AI model, WhatsApp
  and Meta connections stay app-only. 120 requests and 30 uploads per minute per key; every change
  a key makes is listed under "Recent activity".
- **Two ways to make drafts:** `POST /api/campaigns` (TravelPromo's AI writes them, as in the app)
  or `POST /api/campaigns/from-copy` (the assistant writes them: up to 3 posts per format, each with
  its words and library media). From-copy rounds go to the n8n workflow
  `TravelApp - Render drafts from a connected tool` (`render-drafts.json`), which renders each post
  with the brand kit and reports it like a generated one. Those drafts show "From Claude" (etc.) in
  the studio; asking for changes hands the campaign to the AI.
- **Uploads into a folder:** `POST /api/media` takes an optional `folderId` form field.
- **Address tools use:** `CONNECTED_TOOLS_API_URL` (empty = `BACKEND_APP_URL`).

The connector's tools: `agency_overview`, `list_tours`, `get_tour`, `create_tour`,
`browse_local_folder`, `view_local_image`, `view_local_video` (frames need ffmpeg),
`upload_local_files`, `list_media`, `list_media_folders`, `view_media`, `list_music`,
`create_posts_from_copy`, `generate_posts`, `request_changes`, `wait_for_drafts`, `list_posts`,
`view_post`, `update_post_text`, `save_posts`, and — only when the key allows it —
`list_social_pages`, `schedule_post`, `publish_post_now` (each needs `confirm: true`). See
`connector/README.md` for setup in each assistant and how to test it.

## License

MIT, see [LICENSE](LICENSE). Remotion has its own licence terms (see Developer notes).
