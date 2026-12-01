#!/bin/sh
set -eu

mod_folder="$(cd "$(dirname "$0")" && pwd)"
install_folder="$mod_folder/dist/RimMoltGuard"

dotnet test "$mod_folder/Tests/RimMoltGuard.Tests.csproj"
dotnet build "$mod_folder/Source/RimMoltGuard.csproj" -c Release

rm -rf "$install_folder"
mkdir -p "$install_folder/Assemblies"
cp -R "$mod_folder/About" "$install_folder/About"
cp "$mod_folder/Source/bin/Release/net472/RimMoltGuard.dll" "$install_folder/Assemblies/"

echo "Built $install_folder"
