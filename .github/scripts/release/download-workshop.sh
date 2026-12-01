#!/usr/bin/env bash
set -euo pipefail
package_source="${PACKAGE_SOURCE:-release}"
case "$package_source" in
  artifact)
    assets=()
    for asset_path in "$RUNNER_TEMP/package/"*.zip; do
      [[ -f "$asset_path" ]] || continue
      assets+=("${asset_path##*/}")
    done
    ;;
  release)
    assets_output=$(gh release view "$TAG" --repo "$REPOSITORY" --json assets --jq '.assets[].name')
    mapfile -t assets <<< "$assets_output"
    ;;
  *)
    echo "::error::Unknown package source '$package_source'."
    exit 1
    ;;
esac
archive_name=""
for asset in "${assets[@]}"; do
  if [[ "$asset" != "$MOD-$VERSION.zip" ]]; then
    [[ "$asset" == "$MOD-"*"-${VERSION}.zip" ]] || continue
    build=${asset#"$MOD"-}
    build=${build%"-$VERSION.zip"}
    [[ "$build" =~ ^[0-9]+$ ]] || continue
  fi
  if [[ -n "$archive_name" ]]; then
    echo "::error::Multiple release packages found for '$MOD' version '$VERSION'."
    exit 1
  fi
  archive_name=$asset
done
if [[ -z "$archive_name" ]]; then
  echo "::error::Release package for '$MOD' version '$VERSION' was not found."
  exit 1
fi
case "$package_source" in
  artifact)
    archive="$RUNNER_TEMP/package/$archive_name"
    if [[ ! -s "$archive" ]]; then
      echo "::error::Generated release package '$archive_name' was not found."
      exit 1
    fi
    ;;
  release)
      mkdir -p "$RUNNER_TEMP/package"
      archive="$RUNNER_TEMP/package/$archive_name"
    download_error=$(mktemp "$RUNNER_TEMP/gh-release-download.XXXXXX")
    trap 'rm -f -- "$download_error"' EXIT
    download_attempt=1
    max_download_attempts=4
    while true; do
      if gh release download "$TAG" --repo "$REPOSITORY" \
        --pattern "$archive_name" --dir "$RUNNER_TEMP/package" 2>"$download_error"; then
        break
      fi
      if (( download_attempt >= max_download_attempts )) ||
        ! grep -Eq 'HTTP (408|429|5[0-9][0-9])([[:space:]]|$)' "$download_error"; then
        cat "$download_error" >&2
        exit 1
      fi
      echo "::warning::Release asset download failed with a transient HTTP error (attempt $download_attempt/$max_download_attempts); retrying."
      sleep "$((2 ** (download_attempt - 1)))"
      ((download_attempt += 1))
    done
    ;;
  *)
    echo "::error::Unknown package source '$package_source'."
    exit 1
    ;;
esac
if [[ "${STAGE_ONLY:-false}" == true ]]; then
  if [[ "$package_source" != release ]]; then
    echo "::error::STAGE_ONLY requires a release package source."
    exit 1
  fi
  exit 0
fi
mkdir -p "$GITHUB_WORKSPACE/workshop-upload"
entries=$(unzip -Z1 "$archive")
declare -A extracted=()
while IFS= read -r entry; do
  if [[ "$entry" != "$MOD/"* ]]; then
    echo "::error::Release package contains an unexpected path."
    exit 1
  fi
  relative=${entry#"$MOD/"}
  if [[ -z "$relative" ]]; then
    continue
  fi
  if [[ "$relative" == *\\* || "$relative" == *[\*\?\[]* ||
        "/$relative/" == *"/../"* || "/$relative/" == *"/./"* ||
        "$relative" == /* || "$relative" == *//* ]]; then
    echo "::error::Release package contains an unsafe path."
    exit 1
  fi
  if [[ "$relative" == */ ]]; then
    continue
  fi
  if [[ -n "${extracted["$relative"]+present}" ]]; then
    echo "::error::Release package contains a duplicate path."
    exit 1
  fi
  extracted["$relative"]=1
  destination="$GITHUB_WORKSPACE/workshop-upload/$relative"
  mkdir -p "$(dirname "$destination")"
  if ! unzip -p "$archive" "$entry" > "$destination"; then
    echo "::error::Failed to extract $entry from the release package."
    exit 1
  fi
done <<< "$entries"
for file in "$MOD.dll" mod.yaml mod_info.yaml; do
  if [[ -z "${extracted["$file"]+present}" || ! -s "$GITHUB_WORKSPACE/workshop-upload/$file" ]]; then
    echo "::error::Release package is missing or contains an empty $file."
    exit 1
  fi
done
if ! grep -Fxq "version: $VERSION" "$GITHUB_WORKSPACE/workshop-upload/mod_info.yaml"; then
  echo "::error::Release package version does not match $TAG."
  exit 1
fi
echo "RELEASE_VERSION=$VERSION" >> "$GITHUB_ENV"
