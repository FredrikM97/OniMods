#!/usr/bin/env bash
set -euo pipefail

root=$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)

if [[ $# -gt 3 ]]; then
    echo "Usage: scripts/package.sh [MOD_NAME|--all [VERSION [OUTPUT_DIRECTORY]]]" >&2
    exit 1
fi

mod_name=${1:-}
version=${2:-}
output_root=${3:-"$root/dist"}

if [[ -n "$version" && ! "$version" =~ ^(v[1-9][0-9]*|[0-9]+\.[0-9]+\.[0-9]+)$ ]]; then
    echo "Version must use vN or legacy MAJOR.MINOR.PATCH format." >&2
    exit 1
fi
shopt -s nullglob
projects=("$root"/*/*.csproj)
if [[ ${#projects[@]} -eq 0 ]]; then
    echo "No mod projects found in top-level mod folders." >&2
    exit 1
fi

mods=()
for project in "${projects[@]}"; do
    project_dir=$(dirname "$project")
    project_name=$(basename "$project" .csproj)
    if [[ "$(basename "$project_dir")" != "$project_name" ]]; then
        echo "Mod directory and project must have the same name: $project" >&2
        exit 1
    fi
    mods+=("$project_name")
done
all_mods=("${mods[@]}")

if [[ -n "$mod_name" && "$mod_name" != "--all" ]]; then
    if [[ ! "$mod_name" =~ ^[A-Za-z0-9][A-Za-z0-9_-]*$ ]]; then
        echo "Invalid mod name '$mod_name'." >&2
        exit 1
    fi
    found=false
    for candidate in "${mods[@]}"; do
        if [[ "$candidate" == "$mod_name" ]]; then
            found=true
            break
        fi
    done
    if [[ "$found" != true ]]; then
        echo "Unknown mod '$mod_name'. Available mods: ${mods[*]}" >&2
        exit 1
    fi
    mods=("$mod_name")
fi

if ! command -v zip >/dev/null; then
    echo "zip is required to create mod packages." >&2
    exit 1
fi

mkdir -p "$output_root"
output_root=$(cd "$output_root" && pwd)

temporary_archive=""
staging_dir=""
build_info=""
cleanup() {
    if [[ -n "$temporary_archive" ]]; then
        rm -f -- "$temporary_archive"
    fi
    if [[ -n "$staging_dir" ]]; then
        rm -rf -- "$staging_dir"
    fi
    if [[ -n "$build_info" ]]; then
        rm -f -- "$build_info"
    fi
}
trap cleanup EXIT

for mod in "${mods[@]}"; do
    source_dir="$root/$mod"
    project="$source_dir/$mod.csproj"
    package_root="$output_root"
    if [[ "$output_root" == "$root/dist" ]]; then
        staging_dir=$(mktemp -d "${TMPDIR:-/tmp}/oni-package.XXXXXXXX")
        package_root="$staging_dir"
    fi
    mod_dir="$package_root/$mod"
    for file in mod.yaml mod_info.yaml README.md; do
        if [[ ! -s "$source_dir/$file" ]]; then
            echo "Mod '$mod' is missing $source_dir/$file." >&2
            exit 1
        fi
    done

    dotnet build "$project" -c Release -p:ModOutputDir="$mod_dir"
    if [[ ! -s "$mod_dir/$mod.dll" ]]; then
        echo "Build did not create the expected output for '$mod'." >&2
        exit 1
    fi
    if [[ ! -s "$root/THIRD-PARTY-NOTICES.txt" ]]; then
        echo "Third-party notices are missing: $root/THIRD-PARTY-NOTICES.txt" >&2
        exit 1
    fi
    cp -- "$root/THIRD-PARTY-NOTICES.txt" "$mod_dir/"
    rm -f -- "$mod_dir/oni-build.txt"

    managed_dir=$(dotnet msbuild "$project" -nologo -getProperty:GameManagedDir -p:Configuration=Release)
    if [[ "$managed_dir" != /* ]]; then
        managed_dir="$source_dir/$managed_dir"
    fi
    build_info=$(mktemp "${TMPDIR:-/tmp}/oni-build.XXXXXXXX")
    dotnet run --project "$root/scripts/OniBuildInfo/OniBuildInfo.csproj" -- \
        "$managed_dir/Assembly-CSharp.dll" "$build_info"
    oni_build=$(<"$build_info")
    rm -f -- "$build_info"
    build_info=""
    if [[ ! "$oni_build" =~ ^[0-9]+$ ]]; then
        echo "Unable to determine the ONI build for '$mod'." >&2
        exit 1
    fi
    if [[ -n "${ONI_BUILD:-}" && "$oni_build" != "$ONI_BUILD" ]]; then
        echo "ONI build for '$mod' does not match the release build." >&2
        exit 1
    fi

    unexpected_dll=$(find -L "$mod_dir" -type f -iname '*.dll' ! -path "$mod_dir/$mod.dll" -print -quit)
    if [[ -n "$unexpected_dll" ]]; then
        echo "Unexpected DLL in '$mod' package: $unexpected_dll" >&2
        exit 1
    fi

    if [[ -n "$version" ]]; then
        sed "s/^version: .*/version: $version/" "$mod_dir/mod_info.yaml" > "$mod_dir/mod_info.yaml.tmp"
        mv "$mod_dir/mod_info.yaml.tmp" "$mod_dir/mod_info.yaml"
        grep -Fx "version: $version" "$mod_dir/mod_info.yaml"
    fi

    archive="$output_root/$mod-$oni_build"
    if [[ -n "$version" ]]; then
        archive="$archive-$version"
    fi
    archive="$archive.zip"

    if [[ -n "$staging_dir" ]]; then
        for other_mod in "${all_mods[@]}"; do
            if [[ "$other_mod" != "$mod" && "$archive" == "$output_root/$other_mod.zip" ]]; then
                echo "Package name conflicts with mod '$other_mod': $archive" >&2
                exit 1
            fi
        done
    fi

    temporary_archive=$(mktemp "$output_root/.$mod.XXXXXXXX.zip")
    rm -f -- "$temporary_archive"
    (
        cd "$package_root"
        zip -qr "$temporary_archive" "$mod" -x "$mod/README.md"
    )
    mv -f -- "$temporary_archive" "$archive"
    temporary_archive=""

    if [[ -n "$staging_dir" ]]; then
        for old_archive in "$output_root"/*.zip; do
            [[ "$old_archive" == "$archive" ]] && continue
            old_name=${old_archive##*/}
            belongs_to_other_mod=false
            for other_mod in "${all_mods[@]}"; do
                if [[ "$other_mod" != "$mod" && ${#other_mod} -gt ${#mod} &&
                      ( "$old_name" == "$other_mod.zip" || "$old_name" == "$other_mod-"* ) ]]; then
                    belongs_to_other_mod=true
                    break
                fi
            done
            [[ "$belongs_to_other_mod" == true ]] && continue
            if [[ "$old_name" == "$mod.zip" ]]; then
                rm -f -- "$old_archive"
            elif [[ "$old_name" == "$mod-"*.zip ]]; then
                old_version=${old_name#"$mod"-}
                old_version=${old_version%.zip}
                if [[ "$old_version" =~ ^([0-9]+(-((v[1-9][0-9]*)|([0-9]+\.[0-9]+\.[0-9]+)))?|v[1-9][0-9]*|[0-9]+\.[0-9]+\.[0-9]+)$ ]]; then
                    rm -f -- "$old_archive"
                fi
            fi
        done
        rm -rf -- "$staging_dir"
        staging_dir=""
    fi
    echo "Package created: $archive"
done
