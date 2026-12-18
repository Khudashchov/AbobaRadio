#!/usr/bin/env bash
# One-time preparation of a fresh Ubuntu 24.04 VM (Oracle Cloud Ampere A1) for AbobaRadio (D-032).
# Run as the default user with sudo rights: bash setup.sh
# Safe to run again: every step checks whether it is already done.
set -euo pipefail

if [[ $EUID -eq 0 ]]; then
  echo "Run this script as the regular user (ubuntu), not as root." >&2
  exit 1
fi

echo "==> System update"
sudo apt-get update
sudo DEBIAN_FRONTEND=noninteractive apt-get -y upgrade
sudo DEBIAN_FRONTEND=noninteractive apt-get -y install \
  ca-certificates curl git gnupg unattended-upgrades iptables-persistent

echo "==> Automatic security updates"
sudo dpkg-reconfigure -f noninteractive unattended-upgrades

echo "==> Docker Engine and Compose plugin (official repository)"
if ! command -v docker >/dev/null 2>&1; then
  sudo install -m 0755 -d /etc/apt/keyrings
  sudo curl -fsSL https://download.docker.com/linux/ubuntu/gpg -o /etc/apt/keyrings/docker.asc
  sudo chmod a+r /etc/apt/keyrings/docker.asc
  # shellcheck disable=SC1091
  codename="$(. /etc/os-release && echo "${UBUNTU_CODENAME:-$VERSION_CODENAME}")"
  echo "deb [arch=$(dpkg --print-architecture) signed-by=/etc/apt/keyrings/docker.asc] https://download.docker.com/linux/ubuntu ${codename} stable" \
    | sudo tee /etc/apt/sources.list.d/docker.list >/dev/null
  sudo apt-get update
  sudo apt-get -y install docker-ce docker-ce-cli containerd.io docker-buildx-plugin docker-compose-plugin
fi
sudo usermod -aG docker "$USER"
sudo systemctl enable --now docker

# Keep container logs from filling the disk.
if [[ ! -f /etc/docker/daemon.json ]]; then
  echo '{ "log-driver": "local", "log-opts": { "max-size": "10m", "max-file": "3" } }' \
    | sudo tee /etc/docker/daemon.json >/dev/null
  sudo systemctl restart docker
fi

echo "==> Swap file (2 GB) for image builds"
if ! grep -q "^/swapfile " /proc/swaps; then
  sudo fallocate -l 2G /swapfile
  sudo chmod 600 /swapfile
  sudo mkswap /swapfile
  sudo swapon /swapfile
  grep -q '^/swapfile ' /etc/fstab || echo '/swapfile none swap sw 0 0' | sudo tee -a /etc/fstab >/dev/null
fi

echo "==> Firewall: allow HTTP and HTTPS (Oracle Ubuntu images reject them by default)"
open_port() {
  local proto=$1 port=$2
  if ! sudo iptables -C INPUT -p "$proto" -m state --state NEW --dport "$port" -j ACCEPT 2>/dev/null; then
    # Insert at the top, before the image's final REJECT rule.
    sudo iptables -I INPUT 1 -p "$proto" -m state --state NEW --dport "$port" -j ACCEPT
  fi
}
open_port tcp 80
open_port tcp 443
open_port udp 443
sudo netfilter-persistent save

echo "==> Deploy key for the private GitHub repository"
key="$HOME/.ssh/abobaradio_deploy"
if [[ ! -f $key ]]; then
  mkdir -p "$HOME/.ssh" && chmod 700 "$HOME/.ssh"
  ssh-keygen -t ed25519 -N "" -C "abobaradio-server" -f "$key"
fi
if ! grep -q 'Host github-abobaradio' "$HOME/.ssh/config" 2>/dev/null; then
  cat >>"$HOME/.ssh/config" <<CONFIG
Host github-abobaradio
  HostName github.com
  User git
  IdentityFile $key
  IdentitiesOnly yes
CONFIG
  chmod 600 "$HOME/.ssh/config"
fi
ssh-keyscan -t ed25519 github.com 2>/dev/null >>"$HOME/.ssh/known_hosts"
sort -u -o "$HOME/.ssh/known_hosts" "$HOME/.ssh/known_hosts"

cat <<DONE

Done. Next steps:
1. Add this public key in GitHub: repository Settings -> Deploy keys -> Add deploy key
   (title "oracle-server", leave "Allow write access" unchecked):

$(cat "$key.pub")

2. Log out and back in (so the docker group applies), then:
   git clone github-abobaradio:Khudashchov/AbobaRadio.git ~/abobaradio
   cd ~/abobaradio && bash deploy/server/init-env.sh
DONE
