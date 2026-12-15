#!/usr/bin/env bash
# Builds the third-party plugins used by the "Home Screen Sections" render scenario
# (File Transformation, Home Screen Sections, Plugin Pages by IAmParadox27) from
# their sources, for the Jellyfin version under test.
#
# Usage: build-thirdparty.sh <output dir> [jellyfin version]
set -euo pipefail

OUT="$(realpath -m "${1:?output dir}")"
JELLYFIN_VERSION="${2:-12.4.0}"
WORK="$(mktemp -d)"
trap 'rm -rf "$WORK"' EXIT

# Pinned commits (default branches at the time the tests were written).
declare -A COMMITS=(
  [jellyfin-plugin-file-transformation]=2dd4279bc7aedd082de0639278f9142ead229a52
  [jellyfin-plugin-home-sections]=6911dac616bd65231134f37484320dd8f3f7751b
  [jellyfin-plugin-pages]=5dab0dbcc25dd1534dd5e4c3263ec5bb94910f0f
)

mkdir -p "$OUT"
for repo in "${!COMMITS[@]}"; do
  git -C "$WORK" init -q "$repo"
  git -C "$WORK/$repo" fetch -q --depth 1 "https://github.com/IAmParadox27/$repo" "${COMMITS[$repo]}"
  git -C "$WORK/$repo" checkout -q FETCH_HEAD
  project="$(ls "$WORK/$repo"/src/*/*.csproj | head -1)"
  name="$(basename "$project" .csproj)"
  dotnet build "$project" -c Release -p:JellyfinVersion="$JELLYFIN_VERSION" -o "$WORK/build/$name" >/dev/null
  # Only the plugin assembly is needed: everything else ships with Jellyfin.
  mkdir -p "$OUT/${name#Jellyfin.Plugin.}"
  cp "$WORK/build/$name/$name.dll" "$OUT/${name#Jellyfin.Plugin.}/"
  echo "Built $name ($JELLYFIN_VERSION) -> $OUT/${name#Jellyfin.Plugin.}"
done
