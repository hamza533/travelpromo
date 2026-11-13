#!/bin/sh
set -e
cd /app

# Until Phase 4 scaffolds the Next.js app, keep the container up (and healthy) instead of crash-looping.
if [ ! -f package.json ]; then
  echo "[frontend] /app/package.json not found - scaffold the Next.js app, then: docker compose restart frontend"
  touch /tmp/bootstrap-idle
  exec tail -f /dev/null
fi
rm -f /tmp/bootstrap-idle

# node_modules is an anonymous volume, so install inside the container whenever the manifests change.
# (`npm install`, not `npm ci`: ci tries to rmdir node_modules, which fails on a mount point.)
DEPS_HASH="$(cat package.json package-lock.json 2>/dev/null | sha256sum | cut -d' ' -f1)"
if [ "$(cat node_modules/.deps-hash 2>/dev/null)" != "$DEPS_HASH" ]; then
  echo "[frontend] dependencies changed - running npm install"
  npm install --no-audit --no-fund
  echo "$DEPS_HASH" > node_modules/.deps-hash
fi

# The inspector is passed to `next dev` rather than via NODE_OPTIONS: with NODE_OPTIONS every node
# process (npm itself, healthchecks, Next's workers) would race for port 9229 and the debugger would
# end up attached to the wrong one.
exec npm run dev -- --hostname 0.0.0.0 --port 3000 --inspect=0.0.0.0:9229
