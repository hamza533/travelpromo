#!/bin/sh
set -e
cd /app

# node_modules is an anonymous volume, so install inside the container whenever the manifests change.
# (`npm install`, not `npm ci`: ci tries to rmdir node_modules, which fails on a mount point.)
DEPS_HASH="$(cat package.json package-lock.json 2>/dev/null | sha256sum | cut -d' ' -f1)"
if [ "$(cat node_modules/.deps-hash 2>/dev/null)" != "$DEPS_HASH" ]; then
  echo "[renderer] dependencies changed - running npm install"
  npm install --no-audit --no-fund
  echo "$DEPS_HASH" > node_modules/.deps-hash
fi

exec npm run dev
