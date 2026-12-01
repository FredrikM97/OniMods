#!/usr/bin/env bash

get_mod_changes() {
  local mod=$1 revision=$2 previous_tag=$3 range=$2
  if [[ -n "$previous_tag" ]]; then
    range="$previous_tag..$revision"
  fi
  git log "$range" --no-merges --format='- %s (%h)' -- "$mod/"
}

mod_heading() {
  printf '### %s' "$1"
}

write_mod_changelog() {
  printf '%s\n%s\n\n' "$(mod_heading "$1")" "$2"
}

if [[ "${BASH_SOURCE[0]}" != "$0" ]]; then
  return
fi
set -euo pipefail

body=$(gh release view "$TAG" --repo "$REPOSITORY" --json body --jq '.body // ""') || {
  echo "::error::Could not read release notes for '$TAG'."
  exit 1
}
if [[ -z "$body" ]]; then
  echo "::error::Release '$TAG' has no release notes."
  exit 1
fi

changes=$(awk -v heading="$(mod_heading "$MOD")" '
  $0 == "## Changelog" { in_changelog = 1; next }
  in_changelog && /^## / { exit }
  in_changelog && $0 == heading { in_mod = 1; next }
  in_mod && /^### / { exit }
  in_mod { print }
' <<< "$body")

if [[ -z "${changes//[[:space:]]/}" ]]; then
  if [[ "$TAG" =~ ^v[0-9]{4}\.[0-9]{2}\.[0-9]{2}\.[0-9]{6}$ ]]; then
    echo "::error::Release '$TAG' has no changelog for '$MOD'."
    exit 1
  fi
  echo "::warning::Release '$TAG' has no mod-specific changelog; using its complete historical release notes."
  changes="$body"
fi

note=$(printf 'Release %s (mod %s)\n' "$TAG" "$VERSION")
release_link="https://github.com/$REPOSITORY/releases/tag/$TAG"
suffix=$(printf '\nMore changes: %s' "$release_link")
suffix_bytes=$(printf '%s' "$suffix" | wc -c)
truncated=false
while IFS= read -r line || [[ -n "$line" ]]; do
  candidate="${note}"$'\n'"$line"
  candidate_bytes=$(printf '%s' "$candidate" | wc -c)
  if (( candidate_bytes + suffix_bytes > 950 )); then
    truncated=true
    break
  fi
  note="$candidate"
done <<< "$changes"
if [[ "$truncated" == true ]]; then
  echo "::warning::Workshop change note is too long; remaining changes are linked in the GitHub release."
  note+="$suffix"
fi

# The deployment action inserts this text directly into a quoted VDF value.
if [[ "$note" == *\"* || "$note" == *\\* ]]; then
  echo "::warning::Replacing quotes and backslashes in the Workshop change note for VDF compatibility."
  note=${note//\"/\'}
  note=${note//\\//}
fi

delimiter=$(< /proc/sys/kernel/random/uuid)
while grep -Fxq "$delimiter" <<< "$note"; do
  delimiter=$(< /proc/sys/kernel/random/uuid)
done
{
  printf 'note<<%s\n' "$delimiter"
  printf '%s\n' "$note"
  printf '%s\n' "$delimiter"
} >> "$GITHUB_OUTPUT"
