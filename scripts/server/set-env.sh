#!/usr/bin/env bash
# Writes .env.production on the server. Random secrets are generated here; everything else is asked,
# with hidden input for secrets. Values are never printed. Run:   bash scripts/server/set-env.sh
# Running it again keeps what's already set and only asks for what's missing (delete a line to change it).
set -euo pipefail
FILE=.env.production
touch "$FILE" && chmod 600 "$FILE"

has() { grep -q "^$1=." "$FILE"; }
put() { grep -v "^$1=" "$FILE" > "$FILE.tmp" || true; printf '%s=%s\n' "$1" "$2" >> "$FILE.tmp"; mv "$FILE.tmp" "$FILE"; chmod 600 "$FILE"; }
ask() {   # name, question, hidden(1/0), default
  has "$1" && return
  local value
  if [ "$3" = 1 ]; then read -rsp "$2: " value; echo; else read -rp "$2${4:+ [$4]}: " value; fi
  put "$1" "${value:-$4}"
}
gen() { has "$1" || put "$1" "$(openssl rand -hex "$2")"; }

IP=$(curl -fsS https://api.ipify.org || true)
DEFAULT_DOMAIN=${IP:+api.${IP//./-}.sslip.io}

echo "Addresses"
ask API_DOMAIN "API address (no https://)" 0 "$DEFAULT_DOMAIN"
ask FRONTEND_PUBLIC_URL "App address on Vercel (https://…, no trailing slash)" 0
echo "Neon: Dashboard → Connect → choose .NET, turn OFF connection pooling, copy the connection string"
ask APP_DATABASE_CONNECTION "Neon connection string (hidden)" 1
echo "Generating secrets"
gen JWT_SIGNING_KEY 48; gen N8N_ENCRYPTION_KEY 32; gen N8N_WEBHOOK_HMAC_SECRET 32; gen N8N_DB_PASSWORD 24
echo "AI and Meta (leave empty to skip for now)"
ask GOOGLE_AI_STUDIO_API_KEY "Gemini API key (hidden)" 1
ask PIXABAY_API_KEY "Pixabay API key (hidden)" 1
ask META_APP_ID "Meta app ID" 0
ask META_APP_SECRET "Meta app secret (hidden)" 1
ask META_LOGIN_CONFIG_ID "Meta Facebook Login configuration ID" 0
for kv in META_GRAPH_API_VERSION=v24.0 ALLOW_REGISTRATION=false BACKGROUND_QUIET_MODE=true TZ=Asia/Karachi \
          STORAGE_QUOTA_BYTES=2147483648 RENDERER_REPLICAS=2 N8N_WORKERS=2 N8N_WORKER_CONCURRENCY=10; do
  has "${kv%%=*}" || put "${kv%%=*}" "${kv#*=}"
done

echo
echo "Saved $FILE (only readable by you). Set:"
cut -d= -f1 "$FILE" | sort | tr '\n' ' '; echo
