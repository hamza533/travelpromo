#!/bin/sh
set -e

API_PROJECT="/app/TravelApp.Api/TravelApp.Api.csproj"

# Until Phase 2 scaffolds the solution, keep the container up (and healthy) instead of crash-looping.
if [ ! -f "$API_PROJECT" ]; then
  echo "[backend] $API_PROJECT not found - scaffold the .NET solution, then: docker compose restart backend"
  touch /tmp/bootstrap-idle
  exec tail -f /dev/null
fi
rm -f /tmp/bootstrap-idle

# --no-launch-profile: ports/env come from compose, not Properties/launchSettings.json.
exec dotnet watch run --project "$API_PROJECT" --non-interactive --no-launch-profile
