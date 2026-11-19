#!/usr/bin/env bash
# Run a command inside the Remotion container: ./rv.sh npx remotion still ...
# node_modules and the Chrome headless shell live in Docker volumes (fast, survive between runs).
MSYS_NO_PATHCONV=1 exec docker run --rm \
  -v "C:/Workspace/ContentCreationApp/showcase-video:/work" \
  -v showcase_nm:/work/video/node_modules \
  -v showcase_cache:/root/.cache \
  -w /work/video mcr.microsoft.com/playwright:v1.49.1-noble "$@"
