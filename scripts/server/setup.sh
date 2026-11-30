#!/usr/bin/env bash
# First-time setup of the demo server (Oracle Cloud Always Free, Ubuntu 24.04, ARM64). Run once as the
# default "ubuntu" user, from the repository folder:   bash scripts/server/setup.sh
# Safe to run again: every step checks whether it's already done.
set -euo pipefail

echo "== Docker"
if ! command -v docker >/dev/null; then
  curl -fsSL https://get.docker.com | sudo sh
  sudo usermod -aG docker "$USER"
  echo "   Docker installed. Log out and back in (or run: newgrp docker) before deploying."
else
  echo "   already installed: $(docker --version)"
fi

echo "== Firewall: allow web traffic (80, 443)"
# Oracle's Ubuntu images block everything but SSH in iptables, on top of the cloud network rules.
for port in 80 443; do
  if ! sudo iptables -C INPUT -p tcp --dport "$port" -m state --state NEW -j ACCEPT 2>/dev/null; then
    sudo iptables -I INPUT 5 -p tcp --dport "$port" -m state --state NEW -j ACCEPT
  fi
done
sudo apt-get install -y -q iptables-persistent >/dev/null 2>&1 || true
sudo netfilter-persistent save >/dev/null 2>&1 || true
echo "   ports 80 and 443 open (also add them in the cloud console: Networking → Security list)"

echo "== Swap (4 GB, a safety net while building images)"
if ! swapon --show | grep -q /swapfile; then
  sudo fallocate -l 4G /swapfile && sudo chmod 600 /swapfile && sudo mkswap /swapfile >/dev/null && sudo swapon /swapfile
  grep -q '/swapfile' /etc/fstab || echo '/swapfile none swap sw 0 0' | sudo tee -a /etc/fstab >/dev/null
fi
swapon --show

echo "== Automatic security updates"
sudo apt-get install -y -q unattended-upgrades >/dev/null
sudo dpkg-reconfigure -f noninteractive unattended-upgrades >/dev/null

echo "== Nightly media backup (03:30, keeps 7)"
CRON="30 3 * * * cd $(pwd) && bash scripts/server/backup-media.sh >> \$HOME/backup-media.log 2>&1"
( crontab -l 2>/dev/null | grep -v backup-media.sh; echo "$CRON" ) | crontab -

echo
echo "Done. Next: bash scripts/server/set-env.sh, then bash scripts/server/deploy.sh"
