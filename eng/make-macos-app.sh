#!/bin/bash
set -euo pipefail

output_dir="${1:?output directory required}"
project_dir="${2:?project directory required}"
version="${3:-0.2.0}"

output_dir="${output_dir%/}"
app="$output_dir/Patchover.app"
macos="$app/Contents/MacOS"
resources="$app/Contents/Resources"

rm -rf "$app"
mkdir -p "$macos" "$resources"

shopt -s nullglob dotglob
for item in "$output_dir"/*; do
  name="$(basename "$item")"
  if [[ "$name" == "Patchover.app" ]]; then
    continue
  fi
  cp -R "$item" "$macos/"
done

cp "$project_dir/Assets/AppIcon.icns" "$resources/AppIcon.icns"
sed "s/VERSION_PLACEHOLDER/${version}/g" "$project_dir/Mac/Info.plist" > "$app/Contents/Info.plist"
chmod +x "$macos/Patchover"
touch "$app"
