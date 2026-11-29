#!/usr/bin/env bash
set -euo pipefail

release_root=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)
workshop_ids_file="$release_root/workshop-ids.json"
if [[ ! -s "$workshop_ids_file" ]] ||
   ! jq -e 'type == "object" and all(.[]; type == "string")' "$workshop_ids_file" >/dev/null 2>&1; then
  echo "::error::Create a valid root workshop-ids.json mapping mod names to Steam Workshop item IDs."
  exit 1
fi

bump_version() {
  local base=$1 bump=$2 major minor patch
  if [[ ! "$base" =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]]; then
    return 1
  fi
  IFS=. read -r major minor patch <<< "$base"
  case "$bump" in
    major) major=$((10#$major + 1)); minor=0; patch=0 ;;
    minor) major=$((10#$major)); minor=$((10#$minor + 1)); patch=0 ;;
    patch) major=$((10#$major)); minor=$((10#$minor)); patch=$((10#$patch + 1)) ;;
    *) return 1 ;;
  esac
  printf '%d.%d.%d' "$major" "$minor" "$patch"
}

latest_release_tag() {
  local excluded=$1 tags
  tags=$(git tag --list 'v*' |
    grep -E '^v[0-9]+\.[0-9]+\.[0-9]+$' |
    grep -Fvx "$excluded" | sort -V || true)
  printf '%s\n' "$tags" | tail -n 1
}

load_latest_mod_versions() {
  local release_tags release_tag assets asset mod found_all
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
      for mod in "${selected_mods[@]}"; do
        [[ "$asset" == "$mod-"* ]] || continue
        if [[ ! "$asset" =~ ^${mod}-([0-9]+\.[0-9]+\.[0-9]+)\.zip$ ]]; then
          echo "::error::Unexpected package asset '$asset' for mod '$mod' in release '$release_tag'."
          return 1
        fi
        if [[ -n "${seen_assets["$mod"]+present}" ]]; then
          echo "::error::Release '$release_tag' contains multiple packages for '$mod'."
          return 1
        fi
        seen_assets["$mod"]=1
        if [[ -z "${asset_versions["$mod"]+present}" ]]; then
          asset_versions["$mod"]="${BASH_REMATCH[1]}"
        fi
      done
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

shopt -s nullglob
projects=("$GITHUB_WORKSPACE"/*/*.csproj)
if [[ ${#projects[@]} -eq 0 ]]; then
  echo "::error::No top-level mod projects were found."
  exit 1
fi

project_mods=()
for project in "${projects[@]}"; do
  mod=$(basename "$project" .csproj)
  if [[ "$(basename "$(dirname "$project")")" != "$mod" ||
        ! "$mod" =~ ^[A-Za-z0-9][A-Za-z0-9_-]*$ ]]; then
    echo "::error::Mod project must be in a matching top-level folder: $project"
    exit 1
  fi
  project_mods+=("$mod")
done

selected_mods=()
declare -A asset_versions=()
release_version=""
if [[ "$EVENT_NAME" == "workflow_dispatch" ]]; then
  case "$RELEASE_ACTION" in
    publish_all)
      selected_mods=("${project_mods[@]}")
      ;;
    publish_selected)
      if [[ -z "$SELECTED_MODS" ]]; then
        echo "::error::Enter one or more comma-separated mod folder names."
        exit 1
      fi
      IFS=',' read -r -a selected_mods <<< "$SELECTED_MODS"
      declare -A requested_mods=()
      for index in "${!selected_mods[@]}"; do
        mod=$(sed -E 's/^[[:space:]]+|[[:space:]]+$//g' <<< "${selected_mods[$index]}")
        selected_mods[$index]="$mod"
        if [[ ! "$mod" =~ ^[A-Za-z0-9][A-Za-z0-9_-]*$ ]]; then
          echo "::error::Invalid mod name '$mod' in the selected mod list."
          exit 1
        fi
        if [[ -n "${requested_mods["$mod"]+present}" ]]; then
          echo "::error::Mod '$mod' was selected more than once."
          exit 1
        fi
        requested_mods["$mod"]=1
      done
      for mod in "${selected_mods[@]}"; do
        found=false
        for project_mod in "${project_mods[@]}"; do
          if [[ "$project_mod" == "$mod" ]]; then
            found=true
            break
          fi
        done
        if [[ "$found" != true ]]; then
          echo "::error::Unknown mod '$mod'. Available mods: ${project_mods[*]}"
          exit 1
        fi
      done
      ;;
    *)
      echo "::error::Expected publish_all or publish_selected."
      exit 1
      ;;
  esac
  if [[ ! "$BUMP" =~ ^(patch|minor|major)$ ]]; then
    echo "::error::Invalid version bump."
    exit 1
  fi
  last_tag=$(latest_release_tag '')
  if [[ -n "$last_tag" ]]; then
    release_version=$(bump_version "${last_tag#v}" patch)
  else
    release_version=1.0.0
  fi
  tag="v$release_version"
  if git rev-parse --verify --quiet "refs/tags/$tag" >/dev/null; then
    echo "::error::Release tag $tag already exists."
    exit 1
  fi
  load_latest_mod_versions || exit 1
elif [[ "$RELEASE_TAG" =~ ^v([0-9]+\.[0-9]+\.[0-9]+)$ ]]; then
  tag="$RELEASE_TAG"
  last_tag=$(latest_release_tag "$RELEASE_TAG")
  assets=$(gh release view "$RELEASE_TAG" --json assets --jq '.assets[].name') || {
    echo "::error::Could not read package assets for release '$RELEASE_TAG'."
    exit 1
  }
  declare -A included_mods=()
  while IFS= read -r asset; do
    [[ "$asset" == *.zip ]] || continue
    if [[ ! "$asset" =~ ^(.+)-([0-9]+\.[0-9]+\.[0-9]+)\.zip$ ]]; then
      echo "::error::Unexpected package asset '$asset' in release '$RELEASE_TAG'."
      exit 1
    fi
    asset_mod="${BASH_REMATCH[1]}"
    asset_version="${BASH_REMATCH[2]}"
    found=false
    for project_mod in "${project_mods[@]}"; do
      if [[ "$project_mod" == "$asset_mod" ]]; then
        found=true
        break
      fi
    done
    if [[ "$found" != true ]]; then
      echo "::error::Release '$RELEASE_TAG' contains a package for unknown mod '$asset_mod'."
      exit 1
    fi
    if [[ -n "${included_mods["$asset_mod"]+present}" ]]; then
      echo "::error::Release '$RELEASE_TAG' contains multiple packages for '$asset_mod'."
      exit 1
    fi
    included_mods["$asset_mod"]=1
    selected_mods+=("$asset_mod")
    asset_versions["$asset_mod"]="$asset_version"
  done <<< "$assets"
  release_version="${RELEASE_TAG#v}"
elif [[ "$RELEASE_TAG" =~ ^([A-Za-z0-9][A-Za-z0-9_-]*)-v([0-9]+\.[0-9]+\.[0-9]+)$ ]]; then
  release_mod="${BASH_REMATCH[1]}"
  release_version="${BASH_REMATCH[2]}"
  tag="$RELEASE_TAG"
  last_tag=$(latest_release_tag '')
  selected_mods=("$release_mod")
  asset_versions["$release_mod"]="$release_version"
else
  echo "::error::Expected a vMAJOR.MINOR.PATCH or legacy MOD-vMAJOR.MINOR.PATCH tag."
  exit 1
fi

if [[ ${#selected_mods[@]} -eq 0 ]]; then
  echo "::error::No mod packages were selected or found in release '$RELEASE_TAG'."
  exit 1
fi

mods='[]'
for project in "${projects[@]}"; do
  mod=$(basename "$project" .csproj)
  selected=false
  for selected_mod in "${selected_mods[@]}"; do
    if [[ "$selected_mod" == "$mod" ]]; then
      selected=true
      break
    fi
  done
  [[ "$selected" == true ]] || continue

  for file in mod.yaml mod_info.yaml README.md; do
    if [[ ! -s "$GITHUB_WORKSPACE/$mod/$file" ]]; then
      echo "::error::Mod '$mod' is missing $mod/$file."
      exit 1
    fi
  done

  workshop_id=$(jq -r --arg name "$mod" '.[$name] // ""' "$workshop_ids_file")
  if [[ -n "$workshop_id" && ! "$workshop_id" =~ ^0*[1-9][0-9]*$ ]]; then
    echo "::error::Workshop ID for '$mod' must be numeric in workshop-ids.json."
    exit 1
  fi

  current_version=$(sed -nE 's/^version: ([0-9]+\.[0-9]+\.[0-9]+)$/\1/p' "$GITHUB_WORKSPACE/$mod/mod_info.yaml" | head -n 1)
  if [[ -z "$current_version" ]]; then
    echo "::error::No valid version in $mod/mod_info.yaml."
    exit 1
  fi

  if [[ "$EVENT_NAME" == "workflow_dispatch" ]]; then
    previous_version="$current_version"
    if [[ -n "${asset_versions["$mod"]+present}" ]]; then
      previous_version="${asset_versions["$mod"]}"
    fi
    version=$(bump_version "$previous_version" "$BUMP") || {
      echo "::error::Could not bump $mod version '$previous_version'."
      exit 1
    }
  else
    version="${asset_versions["$mod"]}"
    previous_version="$current_version"
  fi

  mods=$(jq -c --arg name "$mod" --arg workshop_id "$workshop_id" \
    --arg version "$version" --arg previous_version "$previous_version" --arg tag "$tag" \
    '. + [{name: $name, workshop_id: $workshop_id, version: $version, previous_version: $previous_version, tag: $tag}]' \
    <<< "$mods")
done

if [[ "$mods" == '[]' ]]; then
  echo "::error::No mod packages were selected or found in release '$RELEASE_TAG'."
  exit 1
fi

echo "tag=$tag" >> "$GITHUB_OUTPUT"
echo "version=$release_version" >> "$GITHUB_OUTPUT"
echo "last_tag=$last_tag" >> "$GITHUB_OUTPUT"
echo "mods=$mods" >> "$GITHUB_OUTPUT"
if [[ "$EVENT_NAME" == "workflow_dispatch" ]]; then
  echo "ref=$GITHUB_SHA" >> "$GITHUB_OUTPUT"
else
  echo "ref=$RELEASE_TAG" >> "$GITHUB_OUTPUT"
fi
