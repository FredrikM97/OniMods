#!/usr/bin/env bash
set -euo pipefail
if ! jq -e 'type == "array" and length > 0 and all(.[]; (.name | type == "string") and (.version | test("^(v[1-9][0-9]*|[0-9]+\\.[0-9]+\\.[0-9]+)$")))' \
  <<< "$MODS" >/dev/null; then
  echo "::error::MODS must contain mod names and valid versions."
  exit 1
fi
entries=$(jq -r '.[] | [.name, .version] | @tsv' <<< "$MODS")
while IFS=$'\t' read -r mod version; do
  bash scripts/package.sh "$mod" "$version" "$RUNNER_TEMP/package"
  oni_build=$(<"$RUNNER_TEMP/package/$mod/oni-build.txt")
  if [[ ! "$oni_build" =~ ^[0-9]+$ || ! -s "$RUNNER_TEMP/package/$mod-$version.zip" ]]; then
    echo "::error::Package for '$mod' version '$version' is missing or has invalid ONI build metadata."
    exit 1
  fi
done <<< "$entries"
