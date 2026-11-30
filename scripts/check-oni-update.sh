#!/usr/bin/env bash
set -euo pipefail

current_build=${1:-}
references_out_of_sync=${2:-false}
if [[ ! "$current_build" =~ ^[0-9]+$ ]]; then
  echo "::error::The checked-in ONI build number is invalid."
  exit 1
fi
if [[ "$references_out_of_sync" != true && "$references_out_of_sync" != false ]]; then
  echo "::error::The reference-sync flag must be true or false."
  exit 1
fi

latest_build=""
for attempt in 1 2; do
  if page=$(curl --fail --silent --show-error --location --connect-timeout 10 --max-time 30 \
    'https://kleiforums.com/game-updates/oni-alpha/'); then
    if links=$(printf '%s\n' "$page" |
      grep -oE '<a[[:space:]][^>]*>' |
      grep -E "class=['\"]cRelease['\"]" |
      grep -E '[[:space:]]data-currentRelease([[:space:]>]|=)' |
      sed -nE "s|.*href=['\"]https://kleiforums.com/game-updates/oni-alpha/([0-9]+)-r[0-9]+/['\"].*|\\1|p"); then
      latest_build=${links%%$'\n'*}
    fi
    if [[ "$latest_build" =~ ^[0-9]+$ ]]; then
      break
    fi
    echo "::warning::Could not identify a release build on Klei's update page (attempt $attempt of 2)."
  else
    echo "::warning::Could not download Klei's update page (attempt $attempt of 2)."
  fi
  if (( attempt == 1 )); then
    sleep 5
  fi
done

if [[ ! "$latest_build" =~ ^[0-9]+$ ]]; then
  echo "::error::Could not determine the latest ONI release after two attempts."
  exit 1
fi

echo "Checked-in ONI build: $current_build; latest Klei release: $latest_build."
echo "current_build=$current_build" >> "$GITHUB_OUTPUT"
echo "latest_build=$latest_build" >> "$GITHUB_OUTPUT"
if [[ "$current_build" == "$latest_build" && "$references_out_of_sync" == false ]]; then
  echo "ONI libraries are up to date; skipping the download."
  echo "update_needed=false" >> "$GITHUB_OUTPUT"
else
  if [[ "$references_out_of_sync" == true ]]; then
    echo "The ONI reference set is incomplete or contains extra files; checking Steam to regenerate it."
  else
    echo "A different ONI release is available; checking Steam."
  fi
  echo "update_needed=true" >> "$GITHUB_OUTPUT"
fi
