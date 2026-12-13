#!/usr/bin/env bash
set -euo pipefail

root=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)
cd "$root"
shopt -s nullglob

without_game=false
all_tests=false
changed_paths_file=""
while (($#)); do
    arg=$1
    case "$arg" in
        --without-game)
            without_game=true
            shift
            ;;
        --all-tests)
            all_tests=true
            shift
            ;;
        --changed-paths-file)
            if (($# < 2)); then
                echo "Usage: .github/scripts/check.sh [--without-game] [--all-tests] [--changed-paths-file <file>]" >&2
                exit 1
            fi
            changed_paths_file=$2
            shift 2
            ;;
        *)
            echo "Usage: .github/scripts/check.sh [--without-game] [--all-tests] [--changed-paths-file <file>]" >&2
            exit 1
            ;;
    esac
done

changed_paths=()
if [[ -n "$changed_paths_file" ]]; then
    if [[ ! -f "$changed_paths_file" ]]; then
        echo "Changed paths file does not exist: $changed_paths_file" >&2
        exit 1
    fi
    mapfile -d '' -t changed_paths < "$changed_paths_file"
elif [[ "$all_tests" != true ]]; then
    mapfile -d '' -t changed_paths < <(git -C "$root" diff --name-only -z HEAD --)
    if ((${#changed_paths[@]} == 0)); then
        if git -C "$root" rev-parse --verify HEAD^ >/dev/null 2>&1; then
            mapfile -d '' -t changed_paths < <(git -C "$root" diff --name-only -z HEAD^ HEAD --)
        fi
    fi
fi

test_all=$all_tests
test_mods=()
package_mods=()
format_projects=()
check_release_scripts=false
check_check_scripts=false
check_oni_references=false
check_solution=false
if ((${#changed_paths[@]} == 0)); then
    if [[ -z "$changed_paths_file" ]]; then
        test_all=true
    fi
else
    for path in "${changed_paths[@]}"; do
        case "$path" in
            Directory.Build.props|Directory.Build.targets|global.json|lib/*)
                test_all=true
                ;;
            .github/scripts/release/*|tests/release/*)
                check_release_scripts=true
                ;;
            .github/scripts/check.sh|.devcontainer/hooks/pre-commit|tests/check/*)
                check_check_scripts=true
                ;;
            .github/scripts/oni_references.py|tests/oni-references/*)
                check_oni_references=true
                ;;
            ONIMods.sln)
                check_solution=true
                ;;
            tests/*/*.csproj)
                test_dir=${path#tests/}
                test_dir=${test_dir%%/*}
                mod=${test_dir%.Tests}
                test_mods+=("$mod")
                format_projects+=("$root/tests/$mod.Tests/$mod.Tests.csproj")
                ;;
            tests/*.Tests/*)
                test_dir=${path#tests/}
                test_dir=${test_dir%%/*}
                mod=${test_dir%.Tests}
                test_mods+=("$mod")
                format_projects+=("$root/tests/$mod.Tests/$mod.Tests.csproj")
                ;;
            */*)
                mod=${path%%/*}
                if [[ -f "$root/$mod/$mod.csproj" ]]; then
                    test_mods+=("$mod")
                    package_mods+=("$mod")
                    format_projects+=("$root/$mod/$mod.csproj")
                fi
                ;;
        esac
    done
fi

if [[ "$test_all" == true ]]; then
    check_release_scripts=true
    check_check_scripts=true
    check_oni_references=true
    check_solution=true
    package_mods=()
fi

export PYTHONDONTWRITEBYTECODE=1
if [[ "$check_release_scripts" == true ]]; then
    echo "Testing release scripts..."
    python3 -m unittest discover -s "$root/tests/release"
fi
if [[ "$check_check_scripts" == true ]]; then
    echo "Testing check scripts..."
    python3 -m unittest discover -s "$root/tests/check"
fi
if [[ "$check_oni_references" == true ]]; then
    echo "Testing ONI reference handling..."
    bash "$root/tests/oni-references/check.sh"
fi

if [[ "$without_game" != true && ( "$test_all" == true || ${#package_mods[@]} -gt 0 ) ]]; then
    echo "Checking required ONI libraries..."
    python3 "$root/.github/scripts/oni_references.py" check "$root/lib"
    export ONI_MANAGED_DIR="$root/lib"
    export GameManagedDir="$root/lib"
fi

if [[ "$test_all" == true ]]; then
    format_projects=(
        "$root"/scripts/OniBuildInfo/OniBuildInfo.csproj
        "$root"/tests/*/*.csproj
    )
fi

if [[ "$without_game" != true && "$test_all" == true ]]; then
    format_projects+=("$root"/*/*.csproj)
fi

for project in "${format_projects[@]}"; do
    if [[ -f "$project" ]]; then
        echo "Checking formatting: ${project#"$root"/}"
        dotnet format "$project" --verify-no-changes
    fi
done

if [[ "$without_game" != true && "$check_solution" == true ]]; then
    projects=(
        "$root"/scripts/OniBuildInfo/OniBuildInfo.csproj
        "$root"/tests/*/*.csproj
        "$root"/*/*.csproj
    )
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

if ((${#test_projects[@]})); then
    test_output_dir=$(mktemp -d "${TMPDIR:-/tmp}/oni-check-tests.XXXXXXXX")
    test_pids=()
    test_outputs=()
    test_project_names=()
    for i in "${!test_projects[@]}"; do
        project=${test_projects[$i]}
        output="$test_output_dir/$i.log"
        echo "Running tests: ${project#"$root"/}"
        dotnet test "$project" -c Release > "$output" 2>&1 &
        test_pids+=("$!")
        test_outputs+=("$output")
        test_project_names+=("${project#"$root"/}")
    done

    test_failed=false
    for i in "${!test_pids[@]}"; do
        if wait "${test_pids[$i]}"; then
            status=0
        else
            status=$?
            test_failed=true
        fi
        cat "${test_outputs[$i]}"
        if ((status != 0)); then
            echo "Tests failed: ${test_project_names[$i]}" >&2
        fi
    done
    rm -rf -- "$test_output_dir"
    if [[ "$test_failed" == true ]]; then
        exit 1
    fi
fi

if [[ "$without_game" != true && "$test_all" == true ]]; then
    echo "Building and packaging mods..."
    package_dir=$(mktemp -d "${TMPDIR:-/tmp}/oni-ci-package.XXXXXXXX")
    trap 'rm -rf -- "$package_dir"' EXIT
    bash "$root/scripts/package.sh" --all "" "$package_dir"
elif [[ "$without_game" != true && ${#package_mods[@]} -gt 0 ]]; then
    echo "Building and packaging changed mods..."
    package_dir=$(mktemp -d "${TMPDIR:-/tmp}/oni-ci-package.XXXXXXXX")
    trap 'rm -rf -- "$package_dir"' EXIT
    for mod in $(printf '%s\n' "${package_mods[@]}" | sort -u); do
        bash "$root/scripts/package.sh" "$mod" "" "$package_dir"
    done
fi
echo "All checks passed."
