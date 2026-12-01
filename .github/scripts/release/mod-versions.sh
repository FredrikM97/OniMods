#!/usr/bin/env bash

discover_mod_projects() {
  local project mod
  shopt -s nullglob
  projects=("$GITHUB_WORKSPACE"/*/*.csproj)
  if [[ ${#projects[@]} -eq 0 ]]; then
    echo "::error::No top-level mod projects were found."
    return 1
  fi

  project_mods=()
  for project in "${projects[@]}"; do
    mod=$(basename "$project" .csproj)
    if [[ "$(basename "$(dirname "$project")")" != "$mod" ||
          ! "$mod" =~ ^[A-Za-z0-9][A-Za-z0-9_-]*$ ]]; then
      echo "::error::Mod project must be in a matching top-level folder: $project"
      return 1
    fi
    project_mods+=("$mod")
  done
}

latest_release_tag() {
  local excluded=$1 tags dated_tags
  tags=$(git tag --list 'v*' |
    grep -E '^v([0-9]{4}\.[0-9]{2}\.[0-9]{2}\.[0-9]{6}|[0-9]+\.[0-9]+\.[0-9]+)$' |
    grep -Fvx "$excluded" || true)
  dated_tags=$(printf '%s\n' "$tags" |
    grep -E '^v[0-9]{4}\.[0-9]{2}\.[0-9]{2}\.[0-9]{6}$' | sort || true)
  if [[ -n "$dated_tags" ]]; then
    printf '%s\n' "$dated_tags" | tail -n 1
    return
  fi
  tags=$(printf '%s\n' "$tags" | sort -V)
  printf '%s\n' "$tags" | tail -n 1
}

load_latest_mod_versions() {
  local release_tags release_tag assets asset mod found_all matched_mod matched_version named
  release_tags=$(gh release list --limit 1000 --json tagName,isDraft \
    --jq '.[] | select(.isDraft == false) | .tagName') || {
    echo "::error::Could not list published releases to determine mod versions."
    return 1
  }

  while IFS= read -r release_tag; do
    [[ -n "$release_tag" ]] || continue
    assets=$(gh release view "$release_tag" --json assets --jq '.assets[].name') || {
      echo "::error::Could not read package assets for release '$release_tag'."
      return 1
    }

    declare -A seen_assets=()
    while IFS= read -r asset; do
      [[ "$asset" == *.zip ]] || continue
      matched_mod=""
      matched_version=""
      named=false
      for mod in "${selected_mods[@]}"; do
        [[ "$asset" == "$mod-"* ]] && named=true
        if [[ "$asset" =~ ^${mod}-([0-9]+-)?(v[1-9][0-9]*|[0-9]+\.[0-9]+\.[0-9]+)\.zip$ ]]; then
          if [[ -n "$matched_mod" ]]; then
            echo "::error::Package asset '$asset' matches multiple mods."
            return 1
          fi
          matched_mod="$mod"
          matched_version="${BASH_REMATCH[2]}"
        fi
      done
      if [[ -z "$matched_mod" ]]; then
        if [[ "$named" == true ]]; then
          echo "::error::Unexpected package asset '$asset' in release '$release_tag'."
          return 1
        fi
        continue
      fi
      if [[ -n "${seen_assets["$matched_mod"]+present}" ]]; then
        echo "::error::Release '$release_tag' contains multiple packages for '$matched_mod'."
        return 1
      fi
      seen_assets["$matched_mod"]=1
      if [[ -z "${asset_versions["$matched_mod"]+present}" ]]; then
        asset_versions["$matched_mod"]="$matched_version"
        asset_tags["$matched_mod"]="$release_tag"
      fi
    done <<< "$assets"

    found_all=true
    for mod in "${selected_mods[@]}"; do
      if [[ -z "${asset_versions["$mod"]+present}" ]]; then
        found_all=false
        break
      fi
    done
    [[ "$found_all" == true ]] && break
  done <<< "$release_tags"
  return 0
}
