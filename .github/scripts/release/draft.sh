#!/usr/bin/env bash
set -euo pipefail
script_dir=$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)
source "$script_dir/mod-versions.sh"

shopt -s nullglob
projects=("$GITHUB_WORKSPACE"/*/*.csproj)
if [[ ${#projects[@]} -eq 0 ]]; then
  echo "::error::No top-level mod projects were found."
  exit 1
fi
selected_mods=()
excluded_mod_paths=()
for project in "${projects[@]}"; do
  mod=$(basename "$project" .csproj)
  if [[ "$(basename "$(dirname "$project")")" != "$mod" ||
        ! "$mod" =~ ^[A-Za-z0-9][A-Za-z0-9_-]*$ ]]; then
    echo "::error::Mod project must be in a matching top-level folder: $project"
    exit 1
  fi
  selected_mods+=("$mod")
  excluded_mod_paths+=(":(exclude,top)$mod/")
done
declare -A asset_versions=()
declare -A asset_tags=()
load_latest_mod_versions

last_tag=$(git tag --list 'v*' \
  | grep -E '^v[0-9]{4}\.[0-9]{2}\.[0-9]{2}\.[0-9]{6}$' \
  | sort | tail -n 1 || true)
if [[ -z "$last_tag" ]]; then
  last_tag=$(git tag --list 'v*' \
    | grep -E '^v[0-9]+\.[0-9]+\.[0-9]+$' \
    | sort -V | tail -n 1 || true)
fi
range=HEAD
if [[ -n "$last_tag" ]]; then
  range="$last_tag..HEAD"
fi
{
  echo '## Changelog'
  echo
  has_changes=false
  for mod in "${selected_mods[@]}"; do
    mod_range=HEAD
    if [[ -n "${asset_tags[$mod]:-}" ]]; then
      mod_range="${asset_tags[$mod]}..HEAD"
    fi
    changes=$(git log "$mod_range" --no-merges --format='- %s (%h)' -- "$mod/")
    if [[ -n "$changes" ]]; then
      echo "### $mod"
      printf '%s\n\n' "$changes"
      has_changes=true
    fi
  done
  changes=$(git log "$range" --no-merges --format='- %s (%h)' -- . "${excluded_mod_paths[@]}")
  if [[ -n "$changes" ]]; then
    echo '### Other changes'
    printf '%s\n\n' "$changes"
    has_changes=true
  fi
  if [[ "$has_changes" == false ]]; then
    echo 'No unreleased changes.'
    echo
  fi
  if [[ -n "$last_tag" ]]; then
    echo "**Changes since latest release:** https://github.com/$REPOSITORY/compare/$last_tag...main"
  else
    echo "**Commit history:** https://github.com/$REPOSITORY/commits/main"
  fi
} > release-notes.md

existing=$(gh release list --limit 1000 --json tagName,isDraft \
  --jq '[.[] | select(.tagName == "unreleased") | if .isDraft then "draft" else "published" end] | first // "missing"')
if [[ "$existing" == draft ]]; then
  gh release edit unreleased --title Unreleased --notes-file release-notes.md --target main --draft
elif [[ "$existing" == published ]]; then
  echo "::error::The unreleased release already exists and is not a draft."
  exit 1
else
  gh release create unreleased --title Unreleased --notes-file release-notes.md --target main --draft
fi
