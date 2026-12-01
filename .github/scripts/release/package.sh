#!/usr/bin/env bash
set -euo pipefail
if ! jq -e 'type == "array" and length > 0 and all(.[]; (.name | type == "string") and (.version | test("^(v[1-9][0-9]*|[0-9]+\\.[0-9]+\\.[0-9]+)$")))' \
  <<< "$MODS" >/dev/null; then
  echo "::error::MODS must contain mod names and valid versions."
  exit 1
fi
if [[ ! "${ONI_BUILD:-}" =~ ^[0-9]+$ ]]; then
  echo "::error::ONI build metadata is invalid."
  exit 1
fi
entries=$(jq -r '.[] | [.name, .version] | @tsv' <<< "$MODS")
while IFS=$'\t' read -r mod version; do
  bash scripts/package.sh "$mod" "$version" "$RUNNER_TEMP/package"
  if [[ ! -s "$RUNNER_TEMP/package/$mod-$ONI_BUILD-$version.zip" ]]; then
    echo "::error::Package for '$mod' version '$version' is missing."
    exit 1
  fi
done <<< "$entries"
