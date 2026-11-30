# Production image for the Remotion renderer (multi-arch: x64 and ARM64; Remotion supports Linux ARM64
# through Chrome Headless Shell). Build from the repository root, because the composition is shared with
# the frontend:  docker build -f renderer/Dockerfile .
# Debian (not Alpine): Chrome Headless Shell needs glibc.
FROM node:22-bookworm-slim

# Shared libraries for Chrome Headless Shell (https://www.remotion.dev/docs/docker), one fallback font
# so text never renders as boxes, and ffmpeg/ffprobe to normalize media-library uploads.
RUN apt-get update && apt-get install -y --no-install-recommends \
      ca-certificates libnss3 libdbus-1-3 libatk1.0-0 libgbm-dev libasound2 libxrandr2 \
      libxkbcommon-dev libxfixes3 libxcomposite1 libxdamage1 libatk-bridge2.0-0 \
      libpango-1.0-0 libcairo2 libcups2 fonts-dejavu-core ffmpeg \
    && rm -rf /var/lib/apt/lists/*

WORKDIR /app
RUN mkdir -p /data/media /data/renders && chown -R node:node /app /data
USER node

COPY --chown=node:node renderer/package.json renderer/package-lock.json ./
RUN npm ci --no-audit --no-fund
# Download Chrome Headless Shell for this machine's architecture now, not on the first render.
RUN node -e "import('@remotion/renderer').then((r) => r.ensureBrowser()).then(() => console.log('browser ready'))"

COPY --chown=node:node renderer/src ./src
COPY --chown=node:node renderer/audio ./audio
COPY --chown=node:node frontend/src/remotion ./composition

ENV NODE_ENV=production PORT=3100 COMPOSITION_ENTRY=/app/composition/index.ts MEDIA_ROOT=/data/media \
    LEGACY_RENDERS_DIR=/data/renders AUDIO_DIR=/app/audio
EXPOSE 3100
HEALTHCHECK --interval=15s --timeout=5s --start-period=60s --retries=10 \
  CMD node -e "fetch('http://127.0.0.1:3100/health').then(r=>process.exit(r.ok?0:1),()=>process.exit(1))"
CMD ["npx", "tsx", "src/server.ts"]
