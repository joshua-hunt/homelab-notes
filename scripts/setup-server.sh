#!/usr/bin/env bash
#
# Prepares a server for deployments from GitHub. Needs Docker and git.
#
#   sudo bash scripts/setup-server.sh <path to .env>
#
# Safe to run again. It asks for a runner token the first time only.

set -euo pipefail

REPO=joshua-hunt/homelab-notes
APP_DIR=/opt/homelab-notes
RUNNER_DIR=/opt/actions-runner
RUNNER_USER=runner
RUNNER_VERSION=2.339.1  # Only for the first install. The runner updates itself.
RUNNER_SHA256=54f810059f43463d2caf9d57fec2fc04fab8f57fd207c6d77be57ff7f07ba11f

log() { printf '\n==> %s\n' "$*"; }
die() { echo "ERROR: $*" >&2; exit 1; }

[[ $EUID -eq 0 ]] || die "Run with sudo"
[[ "$(uname -m)" == x86_64 ]] || die "This script only supports x86_64"
command -v docker >/dev/null || die "Docker is not installed"
here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
env_file="${1:-}"

log "Setting up $APP_DIR"
[[ -d "$APP_DIR/.git" ]] || git clone --quiet "https://github.com/$REPO.git" "$APP_DIR"
if [[ ! -f "$APP_DIR/.env" ]]; then
  [[ -f "$env_file" ]] || die "Give the path to your .env file"
  install -m 600 -o root -g root "$env_file" "$APP_DIR/.env"
fi

log "Installing the deploy command"
install -m 755 -o root -g root "$here/deploy.sh" /usr/local/sbin/deploy-notes

log "Creating the $RUNNER_USER user"
# No SSH, no password and no docker group. It can run one command as root.
id "$RUNNER_USER" >/dev/null 2>&1 ||
  useradd --system --home-dir "$RUNNER_DIR" --shell /usr/sbin/nologin "$RUNNER_USER"
install -d -m 750 -o "$RUNNER_USER" -g "$RUNNER_USER" "$RUNNER_DIR"

sudoers="$(mktemp)"
trap 'rm -f "$sudoers"' EXIT
echo "$RUNNER_USER ALL=(root) NOPASSWD: /usr/local/sbin/deploy-notes" > "$sudoers"
visudo -cqf "$sudoers" || die "Invalid sudoers rule"
install -m 440 -o root -g root "$sudoers" /etc/sudoers.d/deploy-notes

if [[ -f "$RUNNER_DIR/.runner" ]]; then
  log "Runner is already registered"
else
  log "Installing the GitHub runner"
  read -rsp "Runner registration token: " token
  echo
  [[ -n "$token" ]] || die "No token given"
  cd "$RUNNER_DIR"
  sudo -u "$RUNNER_USER" curl -fsSL -o runner.tar.gz \
    "https://github.com/actions/runner/releases/download/v$RUNNER_VERSION/actions-runner-linux-x64-$RUNNER_VERSION.tar.gz"
  echo "$RUNNER_SHA256  runner.tar.gz" | sha256sum -c -
  sudo -u "$RUNNER_USER" tar xzf runner.tar.gz
  rm runner.tar.gz
  sudo -u "$RUNNER_USER" ./config.sh --unattended --url "https://github.com/$REPO" \
    --token "$token" --name "$(hostname)" --labels deploy
  ./svc.sh install "$RUNNER_USER"
  ./svc.sh start
fi

log "Done. The runner should show as Idle in the repo's Settings > Actions > Runners"
