#!/usr/bin/env bash
set -euo pipefail

root=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)
cd "$root"
shopt -s nullglob

without_game=false
all_tests=false
for arg in "$@"; do
    case "$arg" in
        --without-game)
            without_game=true
            ;;
        --all-tests)
            all_tests=true
            ;;
        *)
            echo "Usage: .github/scripts/check.sh [--without-game] [--all-tests]" >&2
            exit 1
            ;;
    esac
done

if [[ "$without_game" != true ]]; then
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
if [[ "$without_game" == true ]]; then
    for project in "${projects[@]}"; do
        echo "Checking formatting: ${project#"$root"/}"
        dotnet format "$project" --verify-no-changes
    done
else
    projects+=("$root"/*/*.csproj)
    solution_projects=$(dotnet sln "$root/ONIMods.sln" list)
    solution_projects=${solution_projects//\\//}
    for project in "${projects[@]}"; do
        relative_project=${project#"$root"/}
        if ! grep -Fxq -- "$relative_project" <<< "$solution_projects"; then
            echo "Project is missing from ONIMods.sln: $relative_project" >&2
            exit 1
        fi
    done
    echo "Checking solution formatting..."
    dotnet format "$root/ONIMods.sln" --verify-no-changes
fi

changed_paths=""
if [[ "$all_tests" != true ]]; then
    changed_paths=$(git -C "$root" diff --name-only HEAD --)
    if [[ -z "$changed_paths" ]]; then
        if git -C "$root" rev-parse --verify HEAD^ >/dev/null 2>&1; then
            changed_paths=$(git -C "$root" diff --name-only HEAD^ HEAD --)
        fi
    fi
fi

test_all=$all_tests
test_mods=()
if [[ -z "$changed_paths" ]]; then
    test_all=true
else
    while IFS= read -r path; do
        case "$path" in
            Directory.Build.props|Directory.Build.targets|ONIMods.sln|global.json|metadata.json|lib/*)
                test_all=true
                ;;
            tests/*/*.csproj)
                test_dir=${path#tests/}
                test_dir=${test_dir%%/*}
                mod=${test_dir%.Tests}
                test_mods+=("$mod")
                ;;
            tests/*.Tests/*)
                test_dir=${path#tests/}
                test_dir=${test_dir%%/*}
                mod=${test_dir%.Tests}
                test_mods+=("$mod")
                ;;
            */*)
                mod=${path%%/*}
                if [[ -f "$root/$mod/$mod.csproj" ]]; then
                    test_mods+=("$mod")
                fi
                ;;
        esac
    done <<< "$changed_paths"
fi

test_projects=()
if [[ "$test_all" == true ]]; then
    test_projects=("$root"/tests/*/*.csproj)
else
    for mod in $(printf '%s\n' "${test_mods[@]}" | sort -u); do
        project="$root/tests/$mod.Tests/$mod.Tests.csproj"
        if [[ -f "$project" ]]; then
            test_projects+=("$project")
        fi
    done
fi

for project in "${test_projects[@]}"; do
    echo "Running tests: ${project#"$root"/}"
    dotnet test "$project" -c Release
done

if [[ "$without_game" != true ]]; then
    echo "Building and packaging mods..."
    package_dir=$(mktemp -d "${TMPDIR:-/tmp}/oni-ci-package.XXXXXXXX")
    trap 'rm -rf -- "$package_dir"' EXIT
    bash "$root/scripts/package.sh" --all "" "$package_dir"
fi
echo "All checks passed."
