#!/usr/bin/env bash
set -euo pipefail

root=$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)
if [[ $# -ne 1 || -z "$1" ]]; then
  echo "Usage: scripts/get-oni-references.sh OUTPUT_DIRECTORY" >&2
  exit 1
fi

# Commit behind Peter Han's PLib 4.26 release tag.
revision=$(<"$root/.github/oni-reference.txt")
if [[ ! "$revision" =~ ^[0-9a-f]{40}$ ]]; then
  echo "Invalid ONI reference revision." >&2
  exit 1
fi

mkdir -p "$1"
temporary=""
trap 'if [[ -n "$temporary" ]]; then rm -f -- "$temporary"; fi' EXIT
while IFS= read -r dll || [[ -n "$dll" ]]; do
  if [[ ! "$dll" =~ ^[A-Za-z0-9_.-]+\.dll$ ]]; then
    echo "Invalid ONI reference filename '$dll'." >&2
    exit 1
  fi
  temporary=$(mktemp "$1/.${dll}.XXXXXXXX")
  curl --fail --silent --show-error --location --retry 2 --connect-timeout 10 --max-time 60 \
    "https://raw.githubusercontent.com/peterhaneve/ONIMods/$revision/Lib/$dll" \
    --output "$temporary"
  if [[ ! -s "$temporary" ]]; then
    echo "Downloaded ONI reference '$dll' is empty." >&2
    exit 1
  fi
  mv -f -- "$temporary" "$1/$dll"
  temporary=""
done < "$root/scripts/oni-reference-files.txt"
echo "Downloaded ONI reference assemblies at $revision."
