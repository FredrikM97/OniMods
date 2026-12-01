#!/usr/bin/env bash
set -euo pipefail

root=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)
tmp=$(mktemp -d)
trap 'rm -rf -- "$tmp"' EXIT
mkdir -p "$tmp/bin" "$tmp/runner/package/TestMod" "$tmp/workspace" "$tmp/source/TestMod/anim"
mkdir -p "$tmp/package-project/.github/scripts/release" "$tmp/package-project/scripts"
cp "$root/.github/scripts/release/package.sh" "$tmp/package-project/.github/scripts/release/package.sh"
mkdir -p "$tmp/package-script/scripts" "$tmp/package-script/TestMod"
cp "$root/scripts/package.sh" "$tmp/package-script/scripts/package.sh"
cp "$root/THIRD-PARTY-NOTICES.txt" "$tmp/package-script/THIRD-PARTY-NOTICES.txt"
printf 'project\n' > "$tmp/package-script/TestMod/TestMod.csproj"
for file in mod.yaml mod_info.yaml README.md; do
  printf 'metadata\n' > "$tmp/package-script/TestMod/$file"
done

cat > "$tmp/bin/dotnet" <<'EOF'
#!/usr/bin/env bash
set -euo pipefail
if [[ ${DOTNET_FAIL:-0} == 1 ]]; then
  exit 1
fi
if [[ "$1" == msbuild ]]; then
  echo /game/Managed
  exit
fi
if [[ "$1" == run ]]; then
  printf '123\n' > "${@: -1}"
  exit
fi
for arg in "$@"; do
  case "$arg" in
    -p:ModOutputDir=*) output=${arg#-p:ModOutputDir=} ;;
  esac
done
mkdir -p "$output"
printf 'mod\n' > "$output/TestMod.dll"
printf 'version: v1\n' > "$output/mod_info.yaml"
EOF
chmod +x "$tmp/bin/dotnet"

cat > "$tmp/bin/gh" <<'EOF'
#!/usr/bin/env bash
case "$1 $2" in
  "release list")
    if [[ "$*" == *'select(.isDraft == false)'* ]]; then
      printf '%s\n' "${GH_RELEASES:-}"
    else
      printf '%s\n' "${GH_DRAFT_STATE:-missing}"
    fi
    ;;
  "release view")
    if [[ "${GH_FAIL:-}" == 1 ]]; then
      echo "Simulated release lookup failure" >&2
      exit 1
    fi
    if [[ "$*" == *'--json assets'* ]]; then
      echo "$*" >> "$GH_ASSET_QUERY_CALLS"
      cat "$GH_ASSET_DIR/$3"
      exit
    fi
    if [[ "${4:-}" == "--repo" ]]; then
      cat "$GH_BODY_FILE"
      exit
    fi
    [[ "${GH_EXISTING:-}" == 1 ]] || exit 1
    echo "{\"tagName\":\"$3\"}"
    ;;
  "release create")
    if [[ "${GH_FAIL:-}" == 1 ]]; then
      echo "Simulated release creation failure" >&2
      exit 1
    fi
    echo "$*" >> "$GH_CALLS"
    ;;
  "release upload" | "release edit") echo "$*" >> "$GH_CALLS" ;;
  "release download")
    echo "$*" >> "$GH_DOWNLOAD_CALLS"
    if [[ "${GH_DOWNLOAD_FAIL_ONCE:-0}" == 1 && ! -e "$GH_DOWNLOAD_FAILED" ]]; then
      : > "$GH_DOWNLOAD_FAILED"
      echo "HTTP 500 (https://api.github.com/repos/example/repo/releases/assets/123)" >&2
      exit 1
    fi
    pattern=""
    target_dir="$RUNNER_TEMP"
    while [[ $# -gt 0 ]]; do
      case "$1" in
        --pattern) pattern=$2; shift 2 ;;
        --dir) target_dir=$2; shift 2 ;;
        *) shift ;;
      esac
    done
    mkdir -p "$target_dir"
    cp "$FIXTURE" "$target_dir/$pattern"
    ;;
  *) echo "Unexpected gh command" >&2; exit 1 ;;
esac
EOF
chmod +x "$tmp/bin/gh"
export PATH="$tmp/bin:$PATH"
export RUNNER_TEMP="$tmp/runner" GITHUB_WORKSPACE="$tmp/workspace" GITHUB_ENV="$tmp/env"
export MOD=TestMod VERSION=1.2.3 TAG=v1.2.3 REPOSITORY=example/repo
export FIXTURE="$tmp/fixture.zip" GH_CALLS="$tmp/gh-calls"
export GH_DOWNLOAD_FAILED="$tmp/gh-download-failed"
export GH_DOWNLOAD_CALLS="$tmp/gh-download-calls"
export GH_ASSET_QUERY_CALLS="$tmp/gh-asset-query-calls"

bash "$tmp/package-script/scripts/package.sh" TestMod "" "$tmp/clean-package"
test -s "$tmp/clean-package/TestMod-123.zip"
mkdir -p "$tmp/unsafe-package/TestMod/anim"
printf 'game\n' > "$tmp/unsafe-package/TestMod/anim/Assembly-CSharp.DLL"
if bash "$tmp/package-script/scripts/package.sh" TestMod "" "$tmp/unsafe-package" > "$tmp/error" 2>&1; then
  echo "Expected a package containing another DLL to fail" >&2
  exit 1
fi
grep -Fq 'Unexpected DLL' "$tmp/error"
test ! -e "$tmp/unsafe-package/TestMod-123.zip"

mkdir -p "$tmp/package-script/dist"
printf 'old\n' > "$tmp/package-script/dist/TestMod-v1.zip"
printf 'old\n' > "$tmp/package-script/dist/TestMod-1.0.0.zip"
printf 'old\n' > "$tmp/package-script/dist/TestMod-122-v1.zip"
mkdir -p "$tmp/package-script/dist/TestMod-121-v1"
printf 'old\n' > "$tmp/package-script/dist/TestMod-121-v1/old.txt"
printf 'unrelated\n' > "$tmp/package-script/dist/TestMod-report.zip"
bash "$tmp/package-script/scripts/package.sh" TestMod
test -s "$tmp/package-script/dist/TestMod/TestMod.dll"
grep -Fxq 'version: dev' "$tmp/package-script/dist/TestMod/mod_info.yaml"
test ! -e "$tmp/package-script/dist/TestMod-123"
test ! -e "$tmp/package-script/dist/TestMod-v1.zip"
test ! -e "$tmp/package-script/dist/TestMod-1.0.0.zip"
test ! -e "$tmp/package-script/dist/TestMod-122-v1.zip"
test ! -e "$tmp/package-script/dist/TestMod-121-v1"
test ! -e "$tmp/package-script/dist/TestMod-report.zip"
if DOTNET_FAIL=1 bash "$tmp/package-script/scripts/package.sh" TestMod > "$tmp/error" 2>&1; then
  echo "Expected a failed build to stop packaging" >&2
  exit 1
fi
test ! -e "$tmp/package-script/dist/TestMod"

if MODS=invalid bash "$root/.github/scripts/release/test.sh" > "$tmp/error" 2>&1; then
  echo "Expected invalid test matrix to fail" >&2
  exit 1
fi
if MODS=invalid bash "$root/.github/scripts/release/package.sh" > "$tmp/error" 2>&1; then
  echo "Expected invalid package matrix to fail" >&2
  exit 1
fi

cat > "$tmp/package-project/scripts/package.sh" <<'EOF'
#!/usr/bin/env bash
set -euo pipefail
mod=$1
version=$2
output=$3
mkdir -p "$output/$mod"
printf 'archive\n' > "$output/$mod-$ONI_BUILD-$version.zip"
EOF
export ONI_BUILD=123
package_mods='[{"name":"Alpha","version":"v1"},{"name":"Beta","version":"2.3.4"}]'
(cd "$tmp/package-project" && MODS="$package_mods" RUNNER_TEMP="$tmp/runner" \
  bash .github/scripts/release/package.sh)
test -s "$tmp/runner/package/Alpha-123-v1.zip"
test -s "$tmp/runner/package/Beta-123-2.3.4.zip"

printf 'archive\n' > "$RUNNER_TEMP/package/TestMod-123-v1.zip"
mkdir -p "$RUNNER_TEMP/package/OtherMod"
printf 'archive\n' > "$RUNNER_TEMP/package/OtherMod-123-2.0.0.zip"
git -C "$GITHUB_WORKSPACE" init -q
git -C "$GITHUB_WORKSPACE" -c user.name=test -c user.email=test@example.com \
  commit --allow-empty -qm initial
mkdir -p "$GITHUB_WORKSPACE/TestMod" "$GITHUB_WORKSPACE/OtherMod"
printf 'change\n' > "$GITHUB_WORKSPACE/TestMod/change.txt"
git -C "$GITHUB_WORKSPACE" add TestMod/change.txt
git -C "$GITHUB_WORKSPACE" -c user.name=test -c user.email=test@example.com \
  commit -qm 'TestMod change'
git -C "$GITHUB_WORKSPACE" tag v1.0.0
printf 'later change\n' >> "$GITHUB_WORKSPACE/TestMod/change.txt"
git -C "$GITHUB_WORKSPACE" add TestMod/change.txt
git -C "$GITHUB_WORKSPACE" -c user.name=test -c user.email=test@example.com \
  commit -qm 'TestMod unreleased change'
git -C "$GITHUB_WORKSPACE" tag v1.0.1
printf 'change\n' > "$GITHUB_WORKSPACE/OtherMod/change.txt"
git -C "$GITHUB_WORKSPACE" add OtherMod/change.txt
git -C "$GITHUB_WORKSPACE" -c user.name=test -c user.email=test@example.com \
  commit -qm 'OtherMod change'
printf 'change\n' > "$GITHUB_WORKSPACE/unrelated.txt"
git -C "$GITHUB_WORKSPACE" add unrelated.txt
git -C "$GITHUB_WORKSPACE" -c user.name=test -c user.email=test@example.com \
  commit -qm 'Unrelated change'
mods='[{"name":"TestMod","version":"v1","previous_tag":"v1.0.0"},{"name":"OtherMod","version":"2.0.0","previous_tag":""}]'
if (cd "$GITHUB_WORKSPACE" && ONI_BUILD=invalid MODS="$mods" TAG=v1.2.3 \
    CHANGELOG_COMMIT=HEAD COMMIT=HEAD \
    bash "$root/.github/scripts/release/publish.sh" > "$tmp/error" 2>&1); then
  echo "Expected invalid ONI build metadata to fail" >&2
  exit 1
fi
grep -Fq 'ONI build metadata is invalid' "$tmp/error"
if (cd "$GITHUB_WORKSPACE" && GH_FAIL=1 MODS="$mods" TAG=v1.2.3 LAST_TAG='' \
    CHANGELOG_COMMIT=HEAD COMMIT=HEAD \
    bash "$root/.github/scripts/release/publish.sh" > "$tmp/error" 2>&1); then
  echo "Expected release publication to fail" >&2
  exit 1
fi
grep -Fq 'Simulated release creation failure' "$tmp/error"
(cd "$GITHUB_WORKSPACE" && MODS="$mods" TAG=v1.2.3 LAST_TAG='' \
  CHANGELOG_COMMIT=HEAD COMMIT=HEAD \
  bash "$root/.github/scripts/release/publish.sh")
grep -Fq 'release create v1.2.3' "$GH_CALLS"
grep -Fq 'TestMod-123-v1.zip' "$GH_CALLS"
grep -Fq 'OtherMod-123-2.0.0.zip' "$GH_CALLS"
grep -Fq '**TestMod** - version v1' "$RUNNER_TEMP/release-notes.md"
grep -Fq 'ONI build 123' "$RUNNER_TEMP/release-notes.md"
grep -Fq '### TestMod' "$RUNNER_TEMP/release-notes.md"
grep -Fq '### OtherMod' "$RUNNER_TEMP/release-notes.md"
awk '/^### TestMod$/{in_section=1; next} /^### /{in_section=0} in_section' \
  "$RUNNER_TEMP/release-notes.md" > "$tmp/testmod-changelog"
grep -Fq -- '- TestMod unreleased change (' "$tmp/testmod-changelog"
if grep -Fq -- '- TestMod change (' "$tmp/testmod-changelog"; then
  echo "TestMod changelog included a change from its previous release" >&2
  exit 1
fi
if grep -Eq 'OtherMod change|Unrelated change' "$tmp/testmod-changelog"; then
  echo "TestMod changelog included unrelated commits" >&2
  exit 1
fi

mkdir -p "$tmp/assets" "$GITHUB_WORKSPACE/UnchangedMod"
for mod in TestMod OtherMod UnchangedMod; do
  printf 'project\n' > "$GITHUB_WORKSPACE/$mod/$mod.csproj"
done
printf 'OtherMod-123-v1.zip\n' > "$tmp/assets/v1.0.1"
printf 'TestMod-v1.zip\n' > "$tmp/assets/v1.0.0"
export GH_ASSET_DIR="$tmp/assets" GH_RELEASES=$'v1.0.1\nv1.0.0' GH_DRAFT_STATE=draft
(cd "$GITHUB_WORKSPACE" && bash "$root/.github/scripts/release/draft.sh")
grep -Fq 'release edit unreleased' "$GH_CALLS"
grep -Fq '### TestMod' "$GITHUB_WORKSPACE/release-notes.md"
grep -Fq '### OtherMod' "$GITHUB_WORKSPACE/release-notes.md"
grep -Fq '### Other changes' "$GITHUB_WORKSPACE/release-notes.md"
awk '/^### TestMod$/{in_section=1; next} /^### /{in_section=0} in_section' \
  "$GITHUB_WORKSPACE/release-notes.md" > "$tmp/draft-testmod"
awk '/^### OtherMod$/{in_section=1; next} /^### /{in_section=0} in_section' \
  "$GITHUB_WORKSPACE/release-notes.md" > "$tmp/draft-othermod"
awk '/^### Other changes$/{in_section=1; next} /^### /{in_section=0} in_section' \
  "$GITHUB_WORKSPACE/release-notes.md" > "$tmp/draft-other"
grep -Fq -- '- TestMod unreleased change (' "$tmp/draft-testmod"
cmp "$tmp/testmod-changelog" "$tmp/draft-testmod"
grep -Fq -- '- OtherMod change (' "$tmp/draft-othermod"
grep -Fq -- '- Unrelated change (' "$tmp/draft-other"
if grep -Eq 'OtherMod change|Unrelated change' "$tmp/draft-testmod"; then
  echo "Draft mixed unrelated changes into the TestMod section" >&2
  exit 1
fi
if grep -Eq '### UnchangedMod|- TestMod change \(' "$GITHUB_WORKSPACE/release-notes.md"; then
  echo "Draft included an unchanged mod or a previously released change" >&2
  exit 1
fi

mkdir -p "$tmp/draft-empty/NoChanges"
git -C "$tmp/draft-empty" init -q
printf 'project\n' > "$tmp/draft-empty/NoChanges/NoChanges.csproj"
git -C "$tmp/draft-empty" add NoChanges/NoChanges.csproj
git -C "$tmp/draft-empty" -c user.name=test -c user.email=test@example.com \
  commit -qm 'Initial mod'
git -C "$tmp/draft-empty" tag v1.0.0
printf 'NoChanges-v1.zip\n' > "$tmp/assets/v1.0.0"
(cd "$tmp/draft-empty" && GITHUB_WORKSPACE="$tmp/draft-empty" GH_RELEASES=v1.0.0 \
  GH_DRAFT_STATE=missing bash "$root/.github/scripts/release/draft.sh")
grep -Fq 'release create unreleased' "$GH_CALLS"
grep -Fq 'No unreleased changes.' "$tmp/draft-empty/release-notes.md"

export GH_BODY_FILE="$RUNNER_TEMP/release-notes.md" GITHUB_OUTPUT="$tmp/note-output"
: > "$GITHUB_OUTPUT"
TAG=v2026.11.30.164500 VERSION=v1 MOD=TestMod bash "$root/.github/scripts/release/changelog.sh"
grep -Fq 'Release v2026.11.30.164500 (mod v1)' "$GITHUB_OUTPUT"
grep -Fq -- '- TestMod unreleased change (' "$GITHUB_OUTPUT"
if grep -Eq 'TestMod change|OtherMod change|Unrelated change' "$GITHUB_OUTPUT"; then
  echo "Workshop change note included unrelated or previously released changes" >&2
  exit 1
fi
if TAG=v2026.11.30.164500 VERSION=v1 MOD=Missing \
    bash "$root/.github/scripts/release/changelog.sh" > "$tmp/error" 2>&1; then
  echo "Expected a missing mod changelog to fail" >&2
  exit 1
fi
grep -Fq "has no changelog for 'Missing'" "$tmp/error"
printf '## Changes\n- Historical change with "quotes" and path\\name\n' > "$tmp/legacy-notes"
GH_BODY_FILE="$tmp/legacy-notes" TAG=v1.0.0 VERSION=1.0.0 MOD=TestMod \
  bash "$root/.github/scripts/release/changelog.sh" > "$tmp/warning"
grep -Fq 'complete historical release notes' "$tmp/warning"
grep -Fq -- "- Historical change with 'quotes' and path/name" "$GITHUB_OUTPUT"
printf '## Changelog\n### TestMod\n- Short change\n- %0950d\n' 0 > "$tmp/long-notes"
: > "$GITHUB_OUTPUT"
GH_BODY_FILE="$tmp/long-notes" TAG=v2026.11.30.164500 VERSION=v1 MOD=TestMod \
  bash "$root/.github/scripts/release/changelog.sh" > "$tmp/warning"
grep -Fq 'Workshop change note is too long' "$tmp/warning"
grep -Fq -- '- Short change' "$GITHUB_OUTPUT"
grep -Fq 'More changes: https://github.com/example/repo/releases/tag/v2026.11.30.164500' "$GITHUB_OUTPUT"
(cd "$GITHUB_WORKSPACE" && GH_EXISTING=1 MODS="$mods" TAG=v1.2.3 LAST_TAG='' \
  CHANGELOG_COMMIT=HEAD COMMIT=HEAD \
  bash "$root/.github/scripts/release/publish.sh")
grep -Fq 'release upload v1.2.3' "$GH_CALLS"
grep -Fq 'release edit v1.2.3' "$GH_CALLS"

printf 'binary\n' > "$tmp/source/TestMod/TestMod.dll"
printf 'metadata\n' > "$tmp/source/TestMod/mod.yaml"
export VERSION=v1
printf 'version: v1\n' > "$tmp/source/TestMod/mod_info.yaml"
printf 'resource\n' > "$tmp/source/TestMod/anim/resource.bin"
(cd "$tmp/source" && zip -qr "$FIXTURE" TestMod)
printf 'TestMod-123-v1.zip\n' > "$GH_ASSET_DIR/$TAG"
bash "$root/.github/scripts/release/download-workshop.sh"
cmp "$tmp/source/TestMod/anim/resource.bin" "$GITHUB_WORKSPACE/workshop-upload/anim/resource.bin"
grep -Fxq 'RELEASE_VERSION=v1' "$GITHUB_ENV"
rm -f "$GH_DOWNLOAD_FAILED"
GH_DOWNLOAD_FAIL_ONCE=1 bash "$root/.github/scripts/release/download-workshop.sh" > "$tmp/download-output" 2>&1
grep -Fq 'transient HTTP error (attempt 1/4); retrying.' "$tmp/download-output"
cmp "$tmp/source/TestMod/anim/resource.bin" "$GITHUB_WORKSPACE/workshop-upload/anim/resource.bin"
rm "$RUNNER_TEMP/package/TestMod-123-v1.zip"
rm -rf "$GITHUB_WORKSPACE/workshop-upload"
STAGE_ONLY=true bash "$root/.github/scripts/release/download-workshop.sh"
test -s "$RUNNER_TEMP/package/TestMod-123-v1.zip"
test ! -e "$GITHUB_WORKSPACE/workshop-upload"
mkdir -p "$RUNNER_TEMP/package"
cp "$FIXTURE" "$RUNNER_TEMP/package/TestMod-123-v1.zip"
download_attempts_before=$(wc -l < "$GH_DOWNLOAD_CALLS")
asset_queries_before=$(wc -l < "$GH_ASSET_QUERY_CALLS")
PACKAGE_SOURCE=artifact bash "$root/.github/scripts/release/download-workshop.sh"
test "$(wc -l < "$GH_DOWNLOAD_CALLS")" -eq "$download_attempts_before"
test "$(wc -l < "$GH_ASSET_QUERY_CALLS")" -eq "$asset_queries_before"
cmp "$tmp/source/TestMod/anim/resource.bin" "$GITHUB_WORKSPACE/workshop-upload/anim/resource.bin"

export VERSION=v2
printf 'TestMod-123-v2.zip\n' > "$GH_ASSET_DIR/$TAG"
if bash "$root/.github/scripts/release/download-workshop.sh" > "$tmp/error" 2>&1; then
  echo "Expected a package version mismatch to fail" >&2
  exit 1
fi
grep -Fq 'Release package version does not match' "$tmp/error"

export VERSION=v1
printf 'TestMod-v1.zip\n' > "$GH_ASSET_DIR/$TAG"
zip -dq "$FIXTURE" TestMod/mod.yaml
if bash "$root/.github/scripts/release/download-workshop.sh" > "$tmp/error" 2>&1; then
  echo "Expected a missing package file to fail" >&2
  exit 1
fi
grep -Fq 'missing or contains an empty mod.yaml' "$tmp/error"
(cd "$tmp/source" && zip -q "$FIXTURE" TestMod/mod.yaml)
printf 'unexpected\n' > "$tmp/source/unexpected"
(cd "$tmp/source" && zip -q "$FIXTURE" unexpected)
if bash "$root/.github/scripts/release/download-workshop.sh" > "$tmp/error" 2>&1; then
  echo "Expected an unexpected package path to fail" >&2
  exit 1
fi
grep -Fq 'Release package contains an unexpected path' "$tmp/error"
echo "Release step tests passed."
