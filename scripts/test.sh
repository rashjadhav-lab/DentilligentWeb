#!/usr/bin/env bash
# Runs all automated tests against a throwaway local MySQL replica. Never touches production.
set -euo pipefail
cd "$(dirname "$0")/.."
docker compose -f docker-compose.dev.yml up -d mysql
echo "Waiting for MySQL..."
until docker compose -f docker-compose.dev.yml exec -T mysql mysqladmin ping -uportal -pportal_dev_only --silent 2>/dev/null; do sleep 2; done
dotnet test Backend/ClientPortal.slnx
# Frontend tests are added in M6.
