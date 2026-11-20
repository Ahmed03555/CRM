#!/usr/bin/env bash
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
OUT="${1:-$ROOT/artifacts}"
DOTNET="${DOTNET:-dotnet}"
mkdir -p "$OUT/client" "$OUT/server" "$OUT/owner"
for item in 'Crm.Desktop:client' 'Crm.Retail.Server:server' 'Crm.LicenseTool:owner'; do
  project="${item%%:*}"
  target="${item##*:}"
  printf '\nPublishing %s for Windows x64\n' "$project"
  "$DOTNET" publish "$ROOT/$project/$project.csproj" -c Release -r win-x64 --self-contained true \
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true \
    -p:EnableCompressionInSingleFile=true -p:DebugType=None -p:DebugSymbols=false -p:RetailProduction=true \
    -o "$OUT/$target"
done
cp "$ROOT/branding/mizan.ico" "$OUT/client/mizan.ico"
cp "$ROOT/branding/Harmony-LICENSE.txt" "$OUT/client/Harmony-LICENSE.txt"
if [[ -f "$ROOT/Crm.Desktop/Assets/Fonts/OFL.txt" ]]; then
  cp "$ROOT/Crm.Desktop/Assets/Fonts/OFL.txt" "$OUT/client/Noto-Font-LICENSE.txt"
elif [[ -f "$ROOT/Crm.Desktop/Assets/Fonts/LICENSE.txt" ]]; then
  cp "$ROOT/Crm.Desktop/Assets/Fonts/LICENSE.txt" "$OUT/client/Noto-Font-LICENSE.txt"
elif [[ -f "$ROOT/Crm.Desktop/Assets/Fonts/copyright" ]]; then
  cp "$ROOT/Crm.Desktop/Assets/Fonts/copyright" "$OUT/client/Noto-Font-LICENSE.txt"
fi
cp "$ROOT/README-AR.md" "$OUT/README-AR.md"
cp "$ROOT/scripts/start-local-server.cmd" "$OUT/start-local-server.cmd"
cp "$ROOT/scripts/start-lan-server.cmd" "$OUT/start-lan-server.cmd"
printf '\nPublished client, server, owner. Do not ship owner private keys to customers.\n'
