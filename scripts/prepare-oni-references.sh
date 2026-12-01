#!/usr/bin/env bash
set -euo pipefail

root=$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)
if [[ $# -ne 1 || -z "$1" ]]; then
  echo "Usage: scripts/prepare-oni-references.sh FALLBACK_DIRECTORY" >&2
  exit 1
fi
if [[ -z "${GITHUB_ENV:-}" ]]; then
  echo "GITHUB_ENV must be set by the GitHub Actions runner." >&2
  exit 1
fi

managed_dir="$root/lib"
references=$(bash "$root/scripts/list-oni-references.sh")
while IFS= read -r reference; do
  if [[ ! -s "$managed_dir/$reference" ]]; then
    managed_dir=""
    break
  fi
done <<< "$references"

if [[ -z "$managed_dir" ]]; then
  managed_dir=$1
  if ! revision=$(jq -er '.oni.referenceRevision | select(type == "string")' "$root/metadata.json") ||
    [[ ! "$revision" =~ ^[0-9a-f]{40}$ ]]; then
    echo "Invalid ONI reference revision." >&2
    exit 1
  fi
  mkdir -p "$managed_dir"
  temporary=""
  trap 'if [[ -n "$temporary" ]]; then rm -f -- "$temporary"; fi' EXIT
  while IFS= read -r reference; do
    temporary=$(mktemp "$managed_dir/.${reference}.XXXXXXXX")
    curl --fail --silent --show-error --location --retry 2 --connect-timeout 10 --max-time 60 \
      "https://raw.githubusercontent.com/peterhaneve/ONIMods/$revision/Lib/$reference" \
      --output "$temporary"
    if [[ ! -s "$temporary" ]]; then
      echo "Downloaded ONI reference '$reference' is empty." >&2
      exit 1
    fi
    mv -f -- "$temporary" "$managed_dir/$reference"
    temporary=""
  done <<< "$references"
  echo "Downloaded ONI reference assemblies at $revision."
else
  echo "Using tracked ONI references from lib/."
fi

printf 'ONI_MANAGED_DIR=%s\n' "$managed_dir" >> "$GITHUB_ENV"
