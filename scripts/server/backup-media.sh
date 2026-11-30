#!/usr/bin/env bash
# Nightly copy of the media files (uploads, renders, logos) to ~/backups, keeping the last 7.
# The app's data lives on Neon, which has its own restore window. Installed as a cron job by setup.sh.
set -euo pipefail
cd "$(dirname "$0")/../.."
mkdir -p "$HOME/backups"
STAMP=$(date +%Y-%m-%d)
docker run --rm -v travelpromo_media:/data/media:ro -v "$HOME/backups:/backup" alpine \
  tar czf "/backup/media-$STAMP.tar.gz" -C /data media
ls -1t "$HOME"/backups/media-*.tar.gz | tail -n +8 | xargs -r rm -f
echo "$(date -Is) media backup: $(du -h "$HOME/backups/media-$STAMP.tar.gz" | cut -f1)"
