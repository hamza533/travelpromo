# Demo deployment: Vercel (free) + Neon (free) + Oracle Cloud Always Free

Decided 2026-11-28, for demos only, at no running cost. Scope: the core app plus Facebook/Instagram
posting to the owner's test Page (Meta app in development mode). WhatsApp stays off. Invite only:
public sign-up is closed.

```
Browser ──▶ Vercel (free): Next.js app screens, /api/backend/* proxy, sign-in cookie
   │            │ server-side, every API call except uploads
   │            ▼
   │        api.<server-ip>.sslip.io (HTTPS, Caddy) on the Oracle server
   │            │
   │            ├─▶ backend (.NET API) ──▶ Neon Postgres (free): app data
   │  uploads   │      ▲ signed callbacks
   └────────────┘      │
                    n8n (main + workers) ── Redis ── Postgres (n8n's own data)
                       │
                    renderer ×2 (behind renderer-lb)
                       │
                    media + renders volumes (served at api.<server-ip>.sslip.io/media)
```

## Where each part runs

| Part | Where | Notes |
|---|---|---|
| App screens (Next.js) | **Vercel Hobby (free)**, project root `frontend/`, functions region `fra1` | Auto-deploys from `main`; address `travelpromo-demo.vercel.app` (or similar). `API_INTERNAL_BASE_URL=https://api.<server-ip>.sslip.io`. Hobby is for personal, non-commercial use: fine for a portfolio demo; move to Pro before selling with it. |
| App database | **Neon Free**, region Frankfurt (`aws-eu-central-1`) | 100 compute-hours and 1 GB per month. Direct (non-pooled) connection, `SSL Mode=Require`. A demo setting makes the API's background checks less frequent, so Neon can sleep between demos (otherwise it stays awake and runs out mid-month). |
| API, AI workflows, video renderers, media | **Oracle Cloud Always Free**: one Ampere A1 server, 4 cores / 24 GB, Ubuntu 24.04 (ARM64), home region **Frankfurt** | Docker Compose (`docker-compose.prod.yml`), images built on the server itself (ARM64): Caddy (automatic HTTPS), backend, n8n + 2 workers, Redis, Postgres (n8n only), 2 renderers + renderer-lb, volumes for media, renders and encryption keys. Up to 200 GB of disk and 10 TB of outbound traffic a month are free. Open ports: 22, 80, 443 only (Oracle network rules and the server's own firewall). The n8n editor is reached through an SSH tunnel, never public. |
| Web address | Vercel: `*.vercel.app`. API: `api.<server-ip>.sslip.io` | Free; HTTPS certificates by Caddy. A real domain later means changing two settings. |
| Email (team invites) | None at first | The invite dialog already shows a copyable link when email isn't set up. |
| AI | Built-in Gemini key (free tier) + Pixabay (free) | Entered in n8n's credential store. Paid AI clips stay off. |

**ARM check:** .NET, n8n, Redis, Postgres, nginx and Caddy all publish ARM64 images. The renderer uses
Remotion's Chrome Headless Shell, which Remotion supports on Linux ARM64; it gets a test render before
anything else.

**Oracle's free-server caveats:**
- Free A1 servers are often "out of capacity": creating one may need a few retries, or another
  availability domain.
- Oracle may reclaim an Always Free server that stays idle for 7 days (very low CPU, network and memory).
  Upgrading the account to Pay As You Go removes that risk and makes capacity easier to get, and Always
  Free resources stay $0. Set a $1 budget alert anyway.
- The home region is chosen at sign-up and can't be changed later: pick **Germany Central (Frankfurt)**,
  next to Neon and Vercel's `fra1`.

## Code changes to build

1. **Production images, built for ARM64:** `backend/Dockerfile` (multi-stage, `aspnet:10.0`, non-root) and `renderer/Dockerfile` (packages, Chrome Headless Shell and the composition from `frontend/src/remotion` baked in).
2. **`docker-compose.prod.yml` + `infra/caddy/Caddyfile`:** no source mounts or dev tools, restart policies, health checks, log rotation; only Caddy has public ports.
3. **Database migrations:** a migration bundle run as a one-off step on each deploy, against Neon.
4. **Uploads straight to the API:** Vercel functions accept at most 4.5 MB per request, and media uploads go up to 500 MB. The app asks the API (through the proxy) for a short-lived upload pass, then sends the file directly to `api.<server-ip>.sslip.io`. The API accepts the pass only on upload endpoints, and only from the Vercel address (CORS).
5. **Invite only:** an `Auth__AllowRegistration` setting (off in the demo) that closes `POST /api/auth/register`; the sign-in page hides "Create an account". Team invites keep working.
6. **Demo settings:** the Neon connection string; public addresses (`BACKEND_PUBLIC_URL`, `BACKEND_APP_URL`, `FRONTEND_PUBLIC_URL`, `CONNECTED_TOOLS_API_URL`); `Production` environment (no API docs page); forwarded headers behind Caddy; slower background checks so Neon can sleep.
7. **`scripts/` + runbook:** first-time server setup (Docker, firewall, swap), deploy (`git pull`, build, migrate, restart), n8n workflow import, a nightly copy of the media volume, a health check.

## What only you can do (step-by-step instructions to follow)

- **Oracle Cloud:** sign up (card for verification), home region Frankfurt; optionally upgrade to Pay As You Go; create the A1 server (4 cores / 24 GB, Ubuntu 24.04) with your SSH key.
- **Neon:** sign up, create a project in Frankfurt.
- **Vercel:** sign up with GitHub and import the repository (root `frontend`).
- **Secrets:** put them in the server's `.env` and in Vercel's settings (database, JWT, n8n, Meta app secret, Gemini, Pixabay) through masked prompts and a checklist; I never see the values.
- **Meta app:** add the Vercel address to App Domains, the redirect URI `https://<vercel>/api/meta/oauth/callback`, and point the deauthorize and data-deletion callbacks at `https://api.<server-ip>.sslip.io`.

## Demo data

A fresh database, not a copy of the local one (it has test data and a tour with a third party's
details). After the first deploy: create the Sunrise Tours owner account (sign-up opened once, then
closed), set up the brand kit and logo, add the Hunza tour and generate its posts on the server.

## Cost

€0 a month while within the free limits: Vercel Hobby, Neon Free, Oracle Always Free, Gemini and
Pixabay free tiers, Remotion free for companies of up to 3 people. Oracle and Neon need a card or
account verification but don't charge for these resources.

## Step by step

Order matters a little: Neon first, then the server (its IP gives the API address), then Vercel (needs
the API address), then the server's settings (need the Vercel address).

### 1. Neon (database)
1. Sign up at neon.com → **New project** → region **AWS Europe Central 1 (Frankfurt)**.
2. **Connect** → choose **.NET**, turn **Connection pooling off**, keep the connection string for step 4.

### 2. Oracle Cloud (server)
1. Sign up at cloud.oracle.com, home region **Germany Central (Frankfurt)**. Optional but recommended:
   upgrade to **Pay As You Go** (Always Free stays free; avoids idle reclaim and capacity limits) and add a
   **$1 budget alert** (Billing → Budgets).
2. On your PC, make an SSH key if you don't have one: `ssh-keygen -t ed25519` (it's in `~/.ssh/id_ed25519.pub`).
3. **Compute → Instances → Create instance**:
   - Image: **Canonical Ubuntu 24.04** (aarch64). Shape: **Ampere → VM.Standard.A1.Flex, 4 OCPUs, 24 GB**.
   - Networking: create a new virtual cloud network with a **public subnet**, assign a **public IPv4 address**.
   - SSH keys: paste your public key. Boot volume: 100 GB.
   - "Out of capacity": try another availability domain, or again later.
4. **Networking → your VCN → Security list → Add ingress rules**: source `0.0.0.0/0`, TCP, ports **80** and **443**.
5. Note the server's public IP. The free API address is `api.<ip-with-dashes>.sslip.io`
   (e.g. `130.61.12.34` → `api.130-61-12-34.sslip.io`).

### 3. Vercel (app screens)
1. Sign up at vercel.com with GitHub → **Add New → Project** → import `travelpromo`.
2. **Root Directory: `frontend`**. Framework: Next.js (detected).
3. Environment variables: `API_INTERNAL_BASE_URL` = `https://api.<ip-with-dashes>.sslip.io` and
   `SIGNUP_OPEN` = `false`. Deploy, and note the address (e.g. `https://travelpromo-demo.vercel.app`).

### 4. Server
```bash
ssh ubuntu@<server-ip>
# The repository is private: give the server a read-only deploy key.
ssh-keygen -t ed25519 -N "" -f ~/.ssh/id_ed25519 && cat ~/.ssh/id_ed25519.pub
#   → GitHub → travelpromo → Settings → Deploy keys → Add (read-only), paste the key
git clone git@github.com:hamza533/travelpromo.git && cd travelpromo
bash scripts/server/setup.sh          # Docker, firewall, swap, updates, nightly media backup
newgrp docker                         # or log out and back in
bash scripts/server/set-env.sh        # addresses, Neon string, keys (hidden input); secrets generated
bash scripts/server/deploy.sh         # build, update the database, start, load the AI workflows, check
bash scripts/server/create-owner.sh   # the demo's first account (the agency owner)
```
The first build takes 10–20 minutes on the server.

### 5. Meta app (test posting)
In developers.facebook.com → your app (development mode):
- **App settings → Basic → App domains**: the Vercel address (without https://).
- **Facebook Login for Business → Settings → Valid OAuth redirect URIs**: `https://<vercel-address>/api/meta/oauth/callback`.
- **Deauthorize / data deletion callback URLs**: `https://<api-address>/api/meta/deauthorize` and `https://<api-address>/api/meta/data-deletion`.
Only people with a role on the app (you, testers) can connect a Page while it's in development mode.

### 6. Check
Sign in on the Vercel address with the owner account → Settings → Brand kit (upload the logo: this
tests direct uploads) → add a tour → create posts (tests the AI workflows and the renderers).

## Day to day

- **Update:** push to `main` → Vercel redeploys the app screens by itself; on the server run
  `bash scripts/server/deploy.sh`.
- **n8n editor:** `ssh -L 5678:localhost:5678 ubuntu@<server-ip>`, then open http://localhost:5678
  (first visit: create the n8n owner login).
- **Logs:** `docker compose -f docker-compose.prod.yml --env-file .env.production logs -f backend`
  (or `renderer`, `n8n`, `caddy`).
- **Invite people:** Settings → Team in the app. Without email set up, copy the invite link from the dialog.
- **Backups:** media files nightly to `~/backups` (7 kept); the database is covered by Neon's restore window.
