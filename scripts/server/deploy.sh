#!/usr/bin/env bash
# Deploys (or updates) the demo server from the repository folder:   bash scripts/server/deploy.sh
#   1. pulls the latest code   2. builds the images (natively for this server's CPU)
#   3. updates the database    4. starts everything   5. loads the AI workflows and their keys
#   6. checks the API answers over HTTPS
set -euo pipefail
cd "$(dirname "$0")/../.."
[ -f "${ENV_FILE:-.env.production}" ] || { echo "Missing ${ENV_FILE:-.env.production}: run bash scripts/server/set-env.sh first"; exit 1; }
# Local test runs only: ENV_FILE, EXTRA_COMPOSE_FILE, SKIP_PULL=1, SKIP_BUILD=1.
ENV_FILE=${ENV_FILE:-.env.production}
COMPOSE="docker compose -f docker-compose.prod.yml ${EXTRA_COMPOSE_FILE:+-f $EXTRA_COMPOSE_FILE} --env-file $ENV_FILE"
env_value() { grep -m1 "^$1=" "$ENV_FILE" | cut -d= -f2-; }

echo "== 1. Code"
[ "${SKIP_PULL:-}" = 1 ] || git pull --ff-only

echo "== 2. Images"
[ "${SKIP_BUILD:-}" = 1 ] || $COMPOSE build --pull

echo "== 3. Database updates (Neon)"
$COMPOSE run --rm migrator

echo "== 4. Start"
$COMPOSE up -d --remove-orphans

echo "== 5. AI workflows"
for i in $(seq 1 30); do $COMPOSE exec -T n8n node -e "fetch('http://127.0.0.1:5678/healthz').then(r=>process.exit(r.ok?0:1),()=>process.exit(1))" && break; sleep 4; done
# Keys from .env.production go straight into n8n's encrypted credential store (never printed).
CREDS=$(mktemp) && chmod 600 "$CREDS"
cat > "$CREDS" <<JSON
[
  { "id": "tvlCredGemini001", "name": "Gemini API key", "type": "httpHeaderAuth",
    "data": { "name": "x-goog-api-key", "value": "$(env_value GOOGLE_AI_STUDIO_API_KEY)" } },
  { "id": "tvlCredPixabay01", "name": "Pixabay API key", "type": "httpQueryAuth",
    "data": { "name": "key", "value": "$(env_value PIXABAY_API_KEY)" } }
]
JSON
$COMPOSE cp "$CREDS" n8n:/tmp/credentials.json >/dev/null && rm -f "$CREDS"
$COMPOSE exec -T n8n n8n import:credentials --input=/tmp/credentials.json | tail -1
# Copied in as root: remove it as root.
$COMPOSE exec -T -u root n8n rm -f /tmp/credentials.json
for file in n8n/workflows/*.json; do
  id=$(grep -m1 '"id"' "$file" | sed 's/.*"id": *"\([^"]*\)".*/\1/')
  $COMPOSE exec -T n8n n8n import:workflow --input="/opt/travelapp/workflows/$(basename "$file")" | tail -1
  $COMPOSE exec -T n8n n8n publish:workflow --id="$id" | tail -1
done
$COMPOSE restart n8n n8n-worker >/dev/null

echo "== 6. Check"
API="https://$(env_value API_DOMAIN)"
for i in $(seq 1 40); do curl -fsS "$API/health" >/dev/null 2>&1 && break; sleep 5; done
if curl -fsS "$API/health" >/dev/null; then echo "   $API is up"; else echo "   $API isn't answering yet: $COMPOSE logs --tail 50 caddy backend"; exit 1; fi
docker image prune -f >/dev/null
$COMPOSE ps --format 'table {{.Service}}\t{{.Status}}'
