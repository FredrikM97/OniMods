#!/usr/bin/env bash
set -euo pipefail

root=$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)
if [[ $# -ne 0 ]]; then
  echo "Usage: bash scripts/list-oni-references.sh" >&2
  exit 1
fi

shopt -s nullglob
projects=("$root"/*/*.csproj)
if [[ ${#projects[@]} -eq 0 ]]; then
  echo "No mod projects found." >&2
  exit 1
fi

temporary=$(mktemp -d)
trap 'rm -rf -- "$temporary"' EXIT
for project in "${projects[@]}"; do
  for configuration in Debug Release; do
    dotnet msbuild "$project" -nologo -verbosity:quiet -target:WriteOniReferenceFiles \
      "-property:Configuration=$configuration" \
      "-property:GameManagedDir=$temporary/managed" \
      "-property:OniReferenceListFile=$temporary/references.txt" >&2
  done
done
if [[ ! -s "$temporary/references.txt" ]]; then
  echo "No ONI references found in the mod projects." >&2
  exit 1
fi

while IFS= read -r reference || [[ -n "$reference" ]]; do
  if [[ ! "$reference" =~ ^[A-Za-z0-9_.-]+\.dll$ ]]; then
    echo "Invalid ONI reference filename '$reference'." >&2
    exit 1
  fi
done < "$temporary/references.txt"
LC_ALL=C sort -u "$temporary/references.txt"
