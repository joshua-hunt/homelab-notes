#!/usr/bin/env bash
# Checks that a running stack works from nginx through to PostgreSQL.
# Expects an empty database, so use it on a throwaway stack.
#
#   bash scripts/smoke-test.sh http://127.0.0.1:8080

set -euo pipefail
url="${1:?Usage: smoke-test.sh <url>}"

curl -fsS --retry 15 --retry-delay 2 --retry-all-errors "$url/api/health"
curl -fsS "$url/" | grep '<title>Notes</title>'

id="$(curl -fsS "$url/api/notes" --json '{"text":"from CI"}' | jq -e .id)"
curl -fsS "$url/api/notes" | jq -e --argjson id "$id" 'any(.id == $id and .text == "from CI")'

curl -fsS -X DELETE "$url/api/notes/$id"
curl -fsS "$url/api/notes" | jq -e 'length == 0'

echo "Smoke test passed"
