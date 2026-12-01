#!/usr/bin/env bash
set -euo pipefail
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
  echo '## Changes'
  git log "$range" --no-merges --format='- %s (%h)'
  echo
  if [[ -n "$last_tag" ]]; then
    echo "**Full changelog:** https://github.com/$REPOSITORY/compare/$last_tag...main"
  else
    echo "**Full changelog:** https://github.com/$REPOSITORY/commits/main"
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
