#!/usr/bin/env bash
set -euo pipefail

if ! jq -e 'type == "array" and length > 0 and all(.[]; (.name | type == "string") and (.version | test("^[0-9]+\\.[0-9]+\\.[0-9]+$")))' \
  <<< "$MODS" >/dev/null; then
  echo "::error::MODS must contain mod names and semantic versions."
  exit 1
fi

archives=()
notes="$RUNNER_TEMP/release-notes.md"
entries=$(jq -r '.[] | [.name, .version] | @tsv' <<< "$MODS")
{
  echo "# Release $TAG"
  echo
  echo '## Included mods'
  while IFS=$'\t' read -r mod version; do
    archive="$RUNNER_TEMP/package/$mod-$version.zip"
    if [[ ! -s "$archive" ]]; then
      echo "::error::Package for '$mod' version '$version' is missing."
      exit 1
    fi
    oni_build=$(<"$RUNNER_TEMP/package/$mod/oni-build.txt")
    if [[ ! "$oni_build" =~ ^[0-9]+$ ]]; then
      echo "::error::ONI build metadata for '$mod' is invalid."
      exit 1
    fi
    archives+=("$archive")
    echo "- **$mod** - version $version (ONI build $oni_build)"
  done <<< "$entries"
  echo
  echo '## Changes'
  range="$CHANGELOG_COMMIT"
  if [[ -n "$LAST_TAG" ]]; then
    range="$LAST_TAG..$CHANGELOG_COMMIT"
  fi
  changes=$(git log "$range" --no-merges --format='- %s (%h)')
  if [[ -n "$changes" ]]; then
    printf '%s\n' "$changes"
  else
    echo "No commits since the previous release."
  fi
  echo
  if [[ -n "$LAST_TAG" ]]; then
    echo "**Full changelog:** https://github.com/$REPOSITORY/compare/$LAST_TAG...$CHANGELOG_COMMIT"
  else
    echo "**Full changelog:** https://github.com/$REPOSITORY/commits/$CHANGELOG_COMMIT"
  fi
} > "$notes"

if gh release view "$TAG" --json tagName >/dev/null 2>&1; then
  gh release upload "$TAG" "${archives[@]}" --clobber
  gh release edit "$TAG" --title "Release $TAG" --notes-file "$notes" --draft=false --latest
else
  gh release create "$TAG" "${archives[@]}" --title "Release $TAG" \
    --notes-file "$notes" --target "$COMMIT" --latest
fi
