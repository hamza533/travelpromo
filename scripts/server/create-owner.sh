#!/usr/bin/env bash
# Creates the demo's first account (the agency owner) on a fresh database. Sign-up is closed on the
# demo server, but the very first agency is still allowed in. Everyone else joins by invitation
# (Settings → Team). Run on the server:   bash scripts/server/create-owner.sh
set -euo pipefail
cd "$(dirname "$0")/../.."
ENV_FILE=${ENV_FILE:-.env.production}   # another file for a local test run
COMPOSE="docker compose -f docker-compose.prod.yml --env-file $ENV_FILE"

read -rp "Agency name: " AGENCY
read -rp "Your name: " NAME
read -rp "Email: " EMAIL
read -rsp "Password (8+ characters, hidden): " PASSWORD; echo

# JSON built by python3 (always on Ubuntu), so quotes in names or passwords can't break it.
BODY=$(AGENCY="$AGENCY" NAME="$NAME" EMAIL="$EMAIL" PASSWORD="$PASSWORD" python3 -c '
import json, os
e = os.environ
print(json.dumps({"agencyName": e["AGENCY"], "fullName": e["NAME"], "email": e["EMAIL"], "password": e["PASSWORD"]}))')
CODE=$(printf '%s' "$BODY" | $COMPOSE exec -T backend curl -s -o /tmp/owner.json -w '%{http_code}' \
  -X POST http://127.0.0.1:5000/api/auth/register -H 'content-type: application/json' --data-binary @-)
case "$CODE" in
  200) echo "Account created. Sign in on the app's address." ;;
  403) echo "Not created: this server already has an agency. Invite people from Settings → Team instead." ;;
  *)   echo "Not created ($CODE):"; $COMPOSE exec -T backend sh -c 'cat /tmp/owner.json; echo' | grep -o '"errors":{[^}]*}' || true ;;
esac
$COMPOSE exec -T backend rm -f /tmp/owner.json
