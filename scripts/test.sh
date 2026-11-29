#!/usr/bin/env bash
# Runs all automated tests against a throwaway local MySQL replica. Never touches production.
set -euo pipefail
cd "$(dirname "$0")/.."
docker compose -f docker-compose.dev.yml up -d mysql
echo "Waiting for MySQL..."
until docker compose -f docker-compose.dev.yml exec -T mysql mysqladmin ping -uportal -pportal_dev_only --silent 2>/dev/null; do sleep 2; done

echo "== Backend tests =="
dotnet test Backend/ClientPortal.slnx

echo "== Frontend unit tests =="
(cd Frontend && npm ci --no-audit --no-fund && npm run test:ci)

# Browser end-to-end tests need the API and Angular dev server running; see README "End-to-end tests".
