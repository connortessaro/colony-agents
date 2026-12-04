#!/usr/bin/env bash
set -euo pipefail
export DOTNET_ROOT="$HOME/.dotnet"
export PATH="$HOME/.dotnet:$PATH"
cd "$(dirname "$0")"
dotnet build ColonyAgents.sln
dotnet test ColonyAgents.sln --no-build "$@"
uv run --with pytest pytest -q ../../scripts
