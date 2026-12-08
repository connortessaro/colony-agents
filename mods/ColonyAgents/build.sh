#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
dotnet build ColonyAgents.sln
dotnet test ColonyAgents.sln --no-build "$@"
uv run --with pytest pytest -q ../../scripts
