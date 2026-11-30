#!/usr/bin/env bash
set -euo pipefail

if ! jq -e 'type == "array" and length > 0 and all(.[]; (.name | type == "string") and (.version | test("^(v[1-9][0-9]*|[0-9]+\\.[0-9]+\\.[0-9]+)$")))' \
  <<< "$MODS" >/dev/null; then
  echo "::error::MODS must contain mod names and valid versions."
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
  echo '## Changelog'
  changelog_entries=$(jq -r '.[] | [.name, (.previous_tag // "")] | @tsv' <<< "$MODS")
  while IFS=$'\t' read -r mod previous_tag; do
    range="$CHANGELOG_COMMIT"
    if [[ -n "$previous_tag" ]]; then
      range="$previous_tag..$CHANGELOG_COMMIT"
    fi
    echo "### $mod"
    changes=$(git log "$range" --no-merges --format='- %s (%h)' -- "$mod/")
    if [[ -n "$changes" ]]; then
      printf '%s\n' "$changes"
    else
      echo "No commits for $mod since the previous release."
    fi
    echo
  done <<< "$changelog_entries"
} > "$notes"

if gh release view "$TAG" --json tagName >/dev/null 2>&1; then
  gh release upload "$TAG" "${archives[@]}" --clobber
  gh release edit "$TAG" --title "Release $TAG" --notes-file "$notes" --draft=false --latest
else
  gh release create "$TAG" "${archives[@]}" --title "Release $TAG" \
    --notes-file "$notes" --target "$COMMIT" --latest
fi
