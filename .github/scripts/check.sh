#!/usr/bin/env bash
set -euo pipefail

root=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)
shopt -s nullglob

if [[ $# -gt 1 || ( $# -eq 1 && "$1" != "--without-game" ) ]]; then
    echo "Usage: .github/scripts/check.sh [--without-game]" >&2
    exit 1
fi

if [[ ${1:-} != "--without-game" ]]; then
    echo "Checking required ONI libraries..."
    python3 "$root/.github/scripts/oni_references.py" check "$root/lib"
    export ONI_MANAGED_DIR="$root/lib"
    export GameManagedDir="$root/lib"
fi

export PYTHONDONTWRITEBYTECODE=1
echo "Testing release scripts..."
python3 -m unittest discover -s "$root/tests/release"
echo "Testing ONI reference handling..."
bash "$root/tests/oni-references/check.sh"

projects=(
    "$root"/scripts/OniBuildInfo/OniBuildInfo.csproj
    "$root"/tests/*/*.csproj
)
if [[ ${1:-} != "--without-game" ]]; then
    projects+=("$root"/*/*.csproj)
fi
for project in "${projects[@]}"; do
    echo "Checking formatting: ${project#"$root"/}"
    dotnet format "$project" --verify-no-changes
done

test_projects=("$root"/tests/*/*.csproj)
for project in "${test_projects[@]}"; do
    echo "Running tests: ${project#"$root"/}"
    dotnet test "$project" -c Release
done

if [[ ${1:-} != "--without-game" ]]; then
    echo "Building and packaging mods..."
    package_dir=$(mktemp -d "${TMPDIR:-/tmp}/oni-ci-package.XXXXXXXX")
    trap 'rm -rf -- "$package_dir"' EXIT
    bash "$root/scripts/package.sh" --all "" "$package_dir"
fi
echo "All checks passed."
