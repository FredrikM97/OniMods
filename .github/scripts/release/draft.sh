#!/usr/bin/env bash
set -euo pipefail
script_dir=$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)
source "$script_dir/mod-versions.sh"
source "$script_dir/changelog.sh"

discover_mod_projects
selected_mods=("${project_mods[@]}")
excluded_mod_paths=()
for mod in "${selected_mods[@]}"; do
  excluded_mod_paths+=(":(exclude,top)$mod/")
done
declare -A asset_versions=()
declare -A asset_tags=()
load_latest_mod_versions

last_tag=$(latest_release_tag '')
range=HEAD
if [[ -n "$last_tag" ]]; then
  range="$last_tag..HEAD"
fi
{
  echo '## Changelog'
  echo
  has_changes=false
  for mod in "${selected_mods[@]}"; do
    changes=$(get_mod_changes "$mod" HEAD "${asset_tags[$mod]:-}")
    if [[ -n "$changes" ]]; then
      write_mod_changelog "$mod" "$changes"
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
