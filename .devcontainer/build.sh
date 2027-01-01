#!/usr/bin/env bash
# Builds the screens and the API. Runs once when the test computer is made; run it again after an update.
set -euo pipefail
cd "$(dirname "$0")/.."
(cd frontend && npm ci --no-audit --no-fund && npm run build)
dotnet build backend -c Release
echo
echo "Ready. Start the app with:  bash .devcontainer/start.sh"
