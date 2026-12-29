#!/usr/bin/env bash
set -uo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
CONFIGURATION="${1:-Debug}"
PHASE="${2:-Beta}"
BUILD_ID="$(python3 "$ROOT/tools/allocate_build_id.py" --phase "$PHASE")" || exit $?

LOG_DIR="/tmp/opencode/wakebyte-build-logs"
mkdir -p "$LOG_DIR"
LOG="$LOG_DIR/build-$BUILD_ID.log"
MANIFEST="$LOG_DIR/build-$BUILD_ID.json"
ARTIFACTS="$ROOT/artifacts"
STAGE="/tmp/opencode/wakebyte-build-$BUILD_ID"
FINAL="$ARTIFACTS/build-$BUILD_ID"

rm -rf "$STAGE"
set +e
dotnet publish "$ROOT/src/Wakebyte/Wakebyte.csproj" \
  -c "$CONFIGURATION" -r win-x64 --self-contained false \
  -p:PublishTrimmed=false -p:PublishSingleFile=false \
  "/p:BuildId=$BUILD_ID" "/p:Phase=$PHASE" -o "$STAGE" 2>&1 | tee "$LOG"
RESULT="${PIPESTATUS[0]}"
set -e

if [ "$RESULT" -eq 0 ]; then
  for required in Wakebyte.exe Wakebyte.dll Wakebyte.deps.json Wakebyte.runtimeconfig.json Lang/PL.json Lang/EN_US.json; do
    if [ ! -f "$STAGE/$required" ]; then
      echo "Flat publish layout is missing $required" >&2
      RESULT=1
    fi
  done
  if [ -d "$STAGE/lib" ]; then
    echo "Unexpected lib folder in flat publish layout" >&2
    RESULT=1
  fi
fi
if [ "$RESULT" -eq 0 ]; then
  if command -v pwsh >/dev/null 2>&1 && [ -f "$ROOT/tools/Copy-Licenses.ps1" ]; then
    pwsh -NoProfile -File "$ROOT/tools/Copy-Licenses.ps1" -Destination "$STAGE" >>"$LOG" 2>&1 || echo "Warning: could not copy licenses (see $LOG)" >&2
  fi
  cat > "$STAGE/START.txt" <<EOF
Wakebyte $PHASE · Build $BUILD_ID — Windows 11 x64 — $CONFIGURATION, framework-dependent
Build ID: $BUILD_ID
Phase: $PHASE
Requires .NET Runtime 10 x64 (Microsoft.NETCore.App), not .NET Framework 4.x.
Start Wakebyte.exe. Keep all files in this folder together, including Lang and LICENSES.
Settings and computers: %LOCALAPPDATA%\\Wakebyte. This folder contains no personal configuration.
Languages: copy Lang/EN_US.json, change code/culture/name and translate strings.
EOF
  mkdir -p "$ARTIFACTS"
  rm -rf "$FINAL"
  mv "$STAGE" "$FINAL"
  python3 "$ROOT/tools/rotate_artifacts.py" --root "$ROOT" --keep 3 || \
    echo "Warning: could not rotate artifacts/ (see above)" >&2
else
  RESULT=1
  rm -rf "$STAGE"
fi

python3 - "$MANIFEST" "$BUILD_ID" "$PHASE" "$CONFIGURATION" "$RESULT" "$LOG" <<'PY'
import datetime
import json
import pathlib
import sys

manifest_path, build_id, phase, configuration, result, log = sys.argv[1:]
ok = int(result) == 0
manifest = {
    "buildId": build_id,
    "phase": phase,
    "configuration": configuration,
    "runtime": "win-x64",
    "selfContained": False,
    "targetFramework": "net10.0",
    "result": "succeeded" if ok else "failed",
    "exitCode": int(result),
    "buildLog": log,
    "completedAtUtc": datetime.datetime.now(datetime.timezone.utc).isoformat(),
}
with open(manifest_path, "w", encoding="utf-8") as handle:
    json.dump(manifest, handle, indent=2)
    handle.write("\n")
PY

if [ "$RESULT" -eq 0 ]; then
  echo "Build complete: $FINAL"
  echo "Build ID: $BUILD_ID ($PHASE, $CONFIGURATION); log: $LOG; manifest: $MANIFEST"
  exit 0
fi
echo "Build failed: $BUILD_ID; log: $LOG; manifest: $MANIFEST" >&2
exit 1
