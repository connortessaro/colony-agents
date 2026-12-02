#!/usr/bin/env bash
set -euo pipefail

project_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
built_dll="$project_dir/artifacts/BridgeTools/ColonyTools/ColonyTools.dll"
deploy_dir="/Users/tessaro/Library/Application Support/Steam/steamapps/common/RimWorld/RimWorldMac.app/BridgeTools/ColonyTools"

dotnet build "$project_dir/ColonyTools.csproj" -c Release

if [[ "${1:-}" == "--deploy" ]]; then
  mkdir -p "$deploy_dir"
  cp "$built_dll" "$deploy_dir/ColonyTools.dll"
  echo "Deployed $built_dll to $deploy_dir/ColonyTools.dll"
fi
