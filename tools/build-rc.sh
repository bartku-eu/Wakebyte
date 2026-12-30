#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
BUILD_ID="${1:-}"
if [ -z "$BUILD_ID" ]; then
  BUILD_ID="$(python3 "$ROOT/tools/allocate_build_id.py" --phase RC)"
fi
if ! [[ "$BUILD_ID" =~ ^[0-9]{9}$ ]]; then
  echo "Invalid Build ID: $BUILD_ID" >&2
  exit 2
fi

RELEASE_ROOT="$ROOT/Releases/Wakebyte-RC-$BUILD_ID"
rm -rf "$RELEASE_ROOT"
mkdir -p "$RELEASE_ROOT"

for variant in framework-dependent self-contained; do
  OUTPUT="$RELEASE_ROOT/Wakebyte-RC-$BUILD_ID-win-x64-$variant"
  args=(publish "$ROOT/src/Wakebyte/Wakebyte.csproj" -c Release -r win-x64
    --self-contained "$([ "$variant" = self-contained ] && echo true || echo false)"
    "/p:BuildId=$BUILD_ID" "/p:Phase=RC"
    -p:PublishTrimmed=false -p:DebugType=None -p:DebugSymbols=false -o "$OUTPUT")
  if [ "$variant" = self-contained ]; then
    args+=(-p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true)
  else
    args+=(-p:PublishSingleFile=false)
  fi
  dotnet "${args[@]}"
  find "$OUTPUT" -type f -name '*.pdb' -delete
  if command -v pwsh >/dev/null 2>&1 && [ -f "$ROOT/tools/Copy-Licenses.ps1" ]; then
    pwsh -NoProfile -File "$ROOT/tools/Copy-Licenses.ps1" -Destination "$OUTPUT"
  else
    echo "Warning: pwsh or Copy-Licenses.ps1 unavailable; LICENSES not copied." >&2
  fi
  if [ "$variant" = self-contained ]; then
    python3 - "$ROOT" "$OUTPUT" <<'PY'
import json, pathlib, shutil, sys
root = pathlib.Path(sys.argv[1]); output = pathlib.Path(sys.argv[2])
assets = json.loads((root / 'src/Wakebyte/obj/project.assets.json').read_text(encoding='utf-8'))
nuget_root = pathlib.Path(next(iter(assets['packageFolders'])))
runtime_cfg = json.loads((root / 'src/Wakebyte/bin/Release/net10.0/win-x64/Wakebyte.runtimeconfig.json').read_text(encoding='utf-8'))
version = next(x['version'] for x in runtime_cfg['runtimeOptions']['includedFrameworks'] if x['name'] == 'Microsoft.NETCore.App')
runtime_dir = nuget_root / f'microsoft.netcore.app.runtime.win-x64/{version}'
lic = output / 'LICENSES'; lic.mkdir(exist_ok=True)
for notice in ['LICENSE.TXT', 'THIRD-PARTY-NOTICES.TXT']:
    shutil.copy2(runtime_dir / notice, lic / f'dotnet-{notice}')
PY
    [ -f "$OUTPUT/Wakebyte.exe" ] || { echo "Self-contained output is missing Wakebyte.exe" >&2; exit 1; }
    [ ! -d "$OUTPUT/lib" ] || { echo "Unexpected lib folder in self-contained layout" >&2; exit 1; }
    requirement="Includes .NET 10. No separate .NET installation required. Native libraries extract automatically to the user temporary directory."
  else
    for required in Wakebyte.exe Wakebyte.dll Wakebyte.deps.json Wakebyte.runtimeconfig.json Lang/PL.json Lang/EN_US.json; do
      [ -f "$OUTPUT/$required" ] || { echo "Flat publish layout is missing $required" >&2; exit 1; }
    done
    [ ! -d "$OUTPUT/lib" ] || { echo "Unexpected lib folder in flat publish layout" >&2; exit 1; }
    requirement="Requires .NET Runtime 10 x64 (Microsoft.NETCore.App), not .NET Framework 4.x."
  fi
  {
    echo "Wakebyte RC · Build $BUILD_ID | Windows 11 x64 | Release | $variant"
    echo "$requirement"
    echo "Start Wakebyte.exe. Copy this entire folder, including Lang and LICENSES."
    echo "Personal settings and computers are stored separately in %LOCALAPPDATA%\\Wakebyte."
    echo "Cross-published on Linux (unsigned; Windows smoke test not executed)."
  } > "$OUTPUT/START.txt"
  (cd "$OUTPUT" && find . -type f ! -name SHA256SUMS.txt -print0 | sort -z | xargs -0 sha256sum | sed 's#  \./#  #' > SHA256SUMS.txt)
  echo "RC folder ready: $OUTPUT"
done
echo "RC package complete: $RELEASE_ROOT"
