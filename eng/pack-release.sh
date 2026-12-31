#!/bin/bash
set -euo pipefail

RID="${1:?runtime identifier required}"
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
OUT="$ROOT/dist"
STAGE="$OUT/stage-$RID"
VERSION="$(sed -n 's/.*<Version>\(.*\)<\/Version>.*/\1/p' "$ROOT/Directory.Build.props" | head -n 1)"

to_native_path() {
  if command -v cygpath >/dev/null 2>&1; then
    cygpath -w "$1"
  else
    printf '%s\n' "$1"
  fi
}

rm -rf "$STAGE"
mkdir -p "$STAGE" "$OUT"

case "$RID" in
  osx-arm64|osx-x64)
    dotnet publish "$ROOT/src/Patchover.App/Patchover.App.csproj" -c Release -r "$RID" --self-contained true \
      -p:DebugType=None -p:DebugSymbols=false --nologo -o "$STAGE/publish"
    APP="$STAGE/publish/Patchover.app"
    [[ -d "$APP" ]] || { echo "Patchover.app was not produced for $RID" >&2; exit 1; }
    codesign --force --deep --sign - "$APP"
    ARCH="${RID#osx-}"
    ditto -c -k --keepParent "$APP" "$OUT/Patchover-macOS-${ARCH}.zip"
    ;;
  win-x64|win-arm64)
    publish_dir="$(to_native_path "$STAGE/publish")"
    dotnet publish "$ROOT/src/Patchover.App/Patchover.App.csproj" -c Release -r "$RID" --self-contained true \
      -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true \
      -p:DebugType=None -p:DebugSymbols=false --nologo -o "$publish_dir"
    ARCH="${RID#win-}"
    EXE="$STAGE/publish/Patchover.exe"
    [[ -f "$EXE" ]] || { echo "Patchover.exe was not produced for $RID" >&2; exit 1; }
    mkdir -p "$STAGE/zip"
    cp "$EXE" "$STAGE/zip/Patchover.exe"
    if command -v zip >/dev/null 2>&1; then
      (
        cd "$STAGE/zip"
        zip -q -r "$OUT/Patchover-Windows-${ARCH}.zip" Patchover.exe
      )
    else
      exe_native="$(to_native_path "$STAGE/zip/Patchover.exe")"
      zip_native="$(to_native_path "$OUT/Patchover-Windows-${ARCH}.zip")"
      powershell -NoProfile -Command "Compress-Archive -LiteralPath '$exe_native' -DestinationPath '$zip_native' -Force"
    fi
    ;;
  *)
    echo "Unsupported RID: $RID" >&2
    exit 1
    ;;
esac

echo "Packed $RID ($VERSION)"
