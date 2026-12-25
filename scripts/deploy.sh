#!/usr/bin/env bash
#
# Deploys one published commit, and goes back to the previous one if it fails.
#
#   sudo deploy-homelab-notes <full commit hash>
#
# The server has its own copy of this, installed by setup-runner.sh from the
# homelab-automation repo. It is the only command the GitHub runner can use sudo
# for, so it checks its input. Run setup-runner.sh again after changing it.

set -euo pipefail
export PATH=/usr/sbin:/usr/bin:/sbin:/bin

APP_DIR=/opt/homelab-notes
IMAGES=ghcr.io/joshua-hunt/homelab-notes

die() { echo "ERROR: $*" >&2; exit 1; }

[[ $EUID -eq 0 ]] || die "Run with sudo"
[[ $# -eq 1 && "$1" =~ ^[0-9a-f]{40}$ ]] || die "Usage: deploy-homelab-notes <full commit hash>"
new="$1"
cd "$APP_DIR"

git fetch --quiet origin main
git merge-base --is-ancestor "$new" origin/main 2>/dev/null || die "$new is not on main"
previous="$(git rev-parse HEAD)"

# Uses the Compose file and the images from the same commit.
release() {
  local address
  git checkout --quiet --detach "$1" || return 1
  export IMAGE_TAG="$1"
  docker compose pull --quiet || return 1
  docker compose up -d --no-build --wait --wait-timeout 180 || return 1
  address="$(docker compose port web 8080)" || return 1
  curl -fsS --max-time 10 --retry 20 --retry-delay 3 --retry-all-errors \
    "http://$address/api/health" || return 1
  echo
}

echo "Deploying $new (currently $previous)"
if ! release "$new"; then
  docker compose logs --tail 50 || true
  [[ "$new" != "$previous" ]] || die "Deployment failed"
  echo "Deployment failed. Going back to $previous"
  release "$previous" || die "Going back failed too. The app may be down"
  die "$new failed, so $previous is running again"
fi

# Keeps the current and previous images, so old ones don't fill the disk.
docker image ls --format '{{.Repository}}:{{.Tag}}' |
  { grep "^$IMAGES/" || true; } |
  { grep -vE ":($new|$previous)$" || true; } |
  xargs -r docker image rm >/dev/null || echo "Some old images could not be removed"

echo "Deployed $new"
