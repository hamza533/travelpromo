# n8n workflows

| Workflow | Webhook | Purpose |
|---|---|---|
| `TravelApp - Generate tour promo` | `POST /webhook/generate-tour-promo` | Gemini copy → stock and/or the agency's own media (ranked per scene) → Remotion renders → `POST /api/webhooks/n8n/content-ready` |
| `TravelApp - Publish to Meta` | `POST /webhook/publish-to-meta` | Facebook video + Instagram Reel and/or a **paused** Marketing API ad → `POST /api/webhooks/n8n/publish-result` |
| `TravelApp - Draft tour from text` | `POST /webhook/draft-tour` | **Synchronous**: Gemini turns free-text notes into tour details; answers `{ draft }` or `{ error, detail }` (422) |
| `TravelApp - Process media upload` | `POST /webhook/process-media` | Renderer normalizes an upload (ffmpeg) → Gemini vision tags + description → Gemini embedding → `POST /api/webhooks/n8n/media-processed` |
| `TravelApp - Render drafts from a connected tool` | `POST /webhook/render-drafts` | Posts a connected tool (Claude, Cursor, Codex) wrote: the API sends ready-made renderer requests → Remotion renders each → `post-ready` per post, `content-ready` at the end (no AI copy, no stock search) |

All webhooks reject anything not signed by the backend (HMAC-SHA256 over `"{timestamp}.{rawBody}"`,
headers `X-TravelApp-Timestamp` / `X-TravelApp-Signature`), and both callbacks are signed the same way.

```
n8n/
├── src/                 Code-node sources (edit these)
├── build-workflows.mjs  assembles + syntax-checks the workflow JSON
├── workflows/           generated, importable workflow JSON
└── credentials/         placeholder credentials (import once)
```

## Setting up credentials (once)

The workflows reference two credentials by fixed id. Placeholders were imported for you; paste
your real keys into them in the n8n UI. Keys never go into this repo. (Pexels was dropped: it no
longer issues keys. Pixabay now supplies both stock photos and stock video clips.)

1. **Google AI Studio (Gemini)** — free tier
   1. Go to <https://aistudio.google.com/apikey>, sign in, click **Create API key**, copy it.
   2. In n8n (<http://localhost:5678>) open **Overview → Credentials → Gemini API key**.
   3. Leave *Name* as `x-goog-api-key`; paste the key into *Value*; **Save**.
2. **Pixabay** (photos and videos) — free
   1. Sign in at <https://pixabay.com>, then open <https://pixabay.com/api/docs/> — your key is shown under *Parameters → key*.
   2. Open **Credentials → Pixabay API key**; leave *Name* as `key`; paste the key into *Value*; **Save**.

Credentials are encrypted with `N8N_ENCRYPTION_KEY` and live in n8n's database, so they survive
container restarts. **Don't re-run `import:credentials`** afterwards — it would reset them to the placeholders.

## Changing a workflow

Edit `src/`, then rebuild, re-import and re-publish (n8n only picks up CLI changes on restart):

```bash
docker run --rm -v "${PWD}/n8n:/n8n" -w /n8n node:22-alpine node build-workflows.mjs
docker compose exec n8n n8n import:workflow --input=/opt/travelapp/workflows/generate-tour-promo.json
docker compose exec n8n n8n publish:workflow --id=tvlGenerate00001
docker compose restart n8n
```

(`publish-to-meta.json` / `tvlPublish000001` for the publish workflow, `process-media.json` /
`tvlMedia00000001` for media processing, `draft-tour.json` / `tvlDraftTour0001` for AI drafts, `render-drafts.json` / `tvlRenderDrafts1` for drafts from connected tools.) Changes made directly in
the n8n editor are overwritten by the next import — port them back to `src/` first.

## Settings

Tunables live at the top of the first Code node of each workflow:

- `src/generate/prepare-job.js` — Gemini model (`gemini-flash-latest`), renderer URL, target video length, the prompt and JSON schema.
- `src/publish/prepare-publish.js` — Graph API version, ad objective, **ad target countries (default `US`)**, ad status (`PAUSED`), polling.
- `src/media/prepare-media.js` — vision model (+ fallback) and the embedding model/dimensions. These must
  match `embeddingModel` / `embeddingDimensions` in `prepare-job.js`, because scene matching compares the two.

## Media library matching

When a campaign uses **My media** or **Blend**, the backend sends up to 60 ready library items
(tags, AI description, 768-d embedding). `Gemini: embed scenes` embeds each concept's keywords and
`Assemble render jobs` ranks the items per concept by 0.65 × cosine similarity + 0.35 × tag overlap.
If the embedding call fails, tag overlap alone is used. Blend puts the best library shots first
and fills the remaining scenes with stock.

## Meta publishing notes

- **Video URLs must be public.** Meta downloads `videoUrl` from its own servers, so `localhost`
  URLs fail. Locally, expose the renderer's media through a tunnel (e.g. Cloudflare Tunnel); on the
  VPS, serve it from the public domain.
- **Tokens.** Store a long-lived *user* or *system-user* token; the workflow exchanges it for the
  Page token. Organic posting needs `pages_show_list`, `pages_read_engagement`,
  `pages_manage_posts`, `instagram_basic`, `instagram_content_publish`; ads need `ads_management`.
  While the Meta app is in development mode, only people with a role on the app can use it.
- **Ads are created PAUSED** — campaign, ad set, creative and ad. Nothing spends until someone
  activates it in Ads Manager. `dailyBudget` is read in the **ad account's** billing currency.
- The publish workflow doesn't save successful executions (its payload contains a decrypted
  token). Failed executions are saved for debugging; switch that off too in production
  (*Workflow settings → Save failed production executions*).

## Troubleshooting

| Symptom (campaign `lastError`) | Cause |
|---|---|
| `n8n rejected /webhook/... with HTTP 404` | Workflow not imported/published, or n8n not restarted after publishing |
| `Gemini: concepts: HTTP 400: API key not valid` | Gemini credential still has the placeholder |
| `Assemble render jobs: No stock footage matched the itinerary's stops` | Pixabay key invalid, or nothing found that really matches the stops (check the "Rank requests" and "Gemini: embed stock" outputs) |
| `All renders failed: ...` | Renderer not running (added in Phase 4) or a render error |
| Anything Gemini-based fails with `Try spacing your requests out using the batching settings` | That's n8n's wording for HTTP **429**: the Gemini key's free quota is used up. Wait for the reset, or enable billing on the key |
| Media stays untagged; API log says `AI analysis incomplete: … 503` | Gemini free tier was overloaded; the item is still usable with your own tags |
| Media upload marked Failed: `Couldn't process this file` | The renderer's ffmpeg couldn't read it (corrupt or unsupported codec) |
| Webhook returns 401 | `N8N_WEBHOOK_HMAC_SECRET` differs between backend and n8n, or clocks are >5 min apart |
