#!/bin/bash
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
CACHE="$ROOT/.patchover"
APP_CACHE="$CACHE/Patchover.app"
REPO="Torres999/Patchover"

say() {
  printf '%s\n' "$1"
}

fail() {
  say "$1"
  exit 1
}

arch_name() {
  case "$(uname -m)" in
    arm64) printf 'arm64' ;;
    x86_64) printf 'x64' ;;
    *) fail "当前 Mac 架构暂不支持：$(uname -m)" ;;
  esac
}

local_app() {
  local candidate
  for candidate in \
    "$ROOT/src/Patchover.App/bin/Release/net10.0/Patchover.app" \
    "$ROOT/src/Patchover.App/bin/Debug/net10.0/Patchover.app"
  do
    if [[ -x "$candidate/Contents/MacOS/Patchover" ]]; then
      printf '%s' "$candidate"
      return 0
    fi
  done
  return 1
}

launch_app() {
  local app="$1"
  if [[ "${PATCHOVER_DRY_RUN:-}" == "1" ]]; then
    say "DRY_RUN $app"
    return 0
  fi
  open "$app"
}

download_app() {
  local arch asset url tmp zip
  arch="$(arch_name)"
  asset="Patchover-macOS-${arch}.zip"
  url="https://github.com/${REPO}/releases/latest/download/${asset}"
  tmp="$(mktemp -d)"
  zip="$tmp/$asset"

  say "正在下载 Patchover（${arch}）…"
  say "Downloading Patchover (${arch})…"
  if ! curl --progress-bar -fL --retry 3 --retry-delay 1 -o "$zip" "$url"; then
    rm -rf "$tmp"
    fail "还没有可下载的安装包。请稍后重试，或到 https://github.com/${REPO}/releases 查看。"
  fi

  rm -rf "$CACHE"
  mkdir -p "$CACHE"
  ditto -x -k "$zip" "$CACHE"
  rm -rf "$tmp"

  if [[ ! -d "$APP_CACHE" ]]; then
    local found
    found="$(find "$CACHE" -maxdepth 2 -name 'Patchover.app' -type d | head -n 1 || true)"
    if [[ -n "$found" && "$found" != "$APP_CACHE" ]]; then
      mv "$found" "$APP_CACHE"
    fi
  fi

  [[ -x "$APP_CACHE/Contents/MacOS/Patchover" ]] || fail "下载完成，但没有找到 Patchover.app。"
  xattr -dr com.apple.quarantine "$APP_CACHE" 2>/dev/null || true
  codesign --force --deep --sign - "$APP_CACHE" >/dev/null 2>&1 || true
}

if [[ "$(uname -s)" != "Darwin" ]]; then
  fail "请在 macOS 上双击“打开 Patchover.command”。Windows 请双击“打开 Patchover.bat”。"
fi

if local_path="$(local_app)"; then
  say "正在打开本机已构建的 Patchover…"
  launch_app "$local_path"
  exit 0
fi

if [[ -x "$APP_CACHE/Contents/MacOS/Patchover" ]]; then
  say "正在打开 Patchover…"
  launch_app "$APP_CACHE"
  exit 0
fi

download_app
say "正在打开 Patchover…"
launch_app "$APP_CACHE"
