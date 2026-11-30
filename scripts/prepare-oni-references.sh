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

required_references=(
  Assembly-CSharp.dll
  Assembly-CSharp-firstpass.dll
  0Harmony.dll
  UnityEngine.dll
  UnityEngine.CoreModule.dll
  UnityEngine.TextRenderingModule.dll
  Unity.TextMeshPro.dll
  UnityEngine.UI.dll
  Newtonsoft.Json.dll
  UnityEngine.InputLegacyModule.dll
)
managed_dir="$root/lib"
for reference in "${required_references[@]}"; do
  if [[ ! -s "$managed_dir/$reference" ]]; then
    managed_dir=""
    break
  fi
done

if [[ -z "$managed_dir" ]]; then
  managed_dir=$1
  bash "$root/scripts/get-oni-references.sh" "$managed_dir"
else
  echo "Using tracked ONI references from lib/."
fi

printf 'ONI_MANAGED_DIR=%s\n' "$managed_dir" >> "$GITHUB_ENV"
