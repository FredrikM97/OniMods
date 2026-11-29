#!/usr/bin/env bash
set -euo pipefail

root=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)
tmp=$(mktemp -d)
trap 'rm -rf -- "$tmp"' EXIT
mkdir -p "$tmp/bin" "$tmp/runner/package/TestMod" "$tmp/workspace" "$tmp/source/TestMod/anim"
mkdir -p "$tmp/package-project/scripts/release"
cp "$root/scripts/release/package.sh" "$tmp/package-project/scripts/release/package.sh"

cat > "$tmp/bin/gh" <<'EOF'
#!/usr/bin/env bash
case "$1 $2" in
  "release view")
    if [[ "${GH_FAIL:-}" == 1 ]]; then
      echo "Simulated release lookup failure" >&2
      exit 1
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
  "release download") cp "$FIXTURE" "$RUNNER_TEMP/$MOD-$VERSION.zip" ;;
  *) echo "Unexpected gh command" >&2; exit 1 ;;
esac
EOF
chmod +x "$tmp/bin/gh"
export PATH="$tmp/bin:$PATH"
export RUNNER_TEMP="$tmp/runner" GITHUB_WORKSPACE="$tmp/workspace" GITHUB_ENV="$tmp/env"
export MOD=TestMod VERSION=1.2.3 TAG=v1.2.3 REPOSITORY=example/repo
export FIXTURE="$tmp/fixture.zip" GH_CALLS="$tmp/gh-calls"

if MODS=invalid bash "$root/scripts/release/test.sh" > "$tmp/error" 2>&1; then
  echo "Expected invalid test matrix to fail" >&2
  exit 1
fi
if MODS=invalid bash "$root/scripts/release/package.sh" > "$tmp/error" 2>&1; then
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
printf '123\n' > "$output/$mod/oni-build.txt"
printf 'archive\n' > "$output/$mod-$version.zip"
EOF
package_mods='[{"name":"Alpha","version":"1.2.3"},{"name":"Beta","version":"2.3.4"}]'
(cd "$tmp/package-project" && MODS="$package_mods" RUNNER_TEMP="$tmp/runner" \
  bash scripts/release/package.sh)
test -s "$tmp/runner/package/Alpha-1.2.3.zip"
test -s "$tmp/runner/package/Beta-2.3.4.zip"

printf '123\n' > "$RUNNER_TEMP/package/TestMod/oni-build.txt"
printf 'archive\n' > "$RUNNER_TEMP/package/TestMod-1.2.3.zip"
mkdir -p "$RUNNER_TEMP/package/OtherMod"
printf '456\n' > "$RUNNER_TEMP/package/OtherMod/oni-build.txt"
printf 'archive\n' > "$RUNNER_TEMP/package/OtherMod-2.0.0.zip"
git -C "$GITHUB_WORKSPACE" init -q
git -C "$GITHUB_WORKSPACE" -c user.name=test -c user.email=test@example.com \
  commit --allow-empty -qm initial
mkdir -p "$GITHUB_WORKSPACE/TestMod" "$GITHUB_WORKSPACE/OtherMod"
printf 'change\n' > "$GITHUB_WORKSPACE/TestMod/change.txt"
git -C "$GITHUB_WORKSPACE" add TestMod/change.txt
git -C "$GITHUB_WORKSPACE" -c user.name=test -c user.email=test@example.com \
  commit -qm 'TestMod change'
printf 'change\n' > "$GITHUB_WORKSPACE/OtherMod/change.txt"
git -C "$GITHUB_WORKSPACE" add OtherMod/change.txt
git -C "$GITHUB_WORKSPACE" -c user.name=test -c user.email=test@example.com \
  commit -qm 'OtherMod change'
printf 'change\n' > "$GITHUB_WORKSPACE/unrelated.txt"
git -C "$GITHUB_WORKSPACE" add unrelated.txt
git -C "$GITHUB_WORKSPACE" -c user.name=test -c user.email=test@example.com \
  commit -qm 'Unrelated change'
mods='[{"name":"TestMod","version":"1.2.3"},{"name":"OtherMod","version":"2.0.0"}]'
if (cd "$GITHUB_WORKSPACE" && GH_FAIL=1 MODS="$mods" TAG=v1.2.3 LAST_TAG='' \
    CHANGELOG_COMMIT=HEAD COMMIT=HEAD \
    bash "$root/scripts/release/publish.sh" > "$tmp/error" 2>&1); then
  echo "Expected release publication to fail" >&2
  exit 1
fi
grep -Fq 'Simulated release creation failure' "$tmp/error"
(cd "$GITHUB_WORKSPACE" && MODS="$mods" TAG=v1.2.3 LAST_TAG='' \
  CHANGELOG_COMMIT=HEAD COMMIT=HEAD \
  bash "$root/scripts/release/publish.sh")
grep -Fq 'release create v1.2.3' "$GH_CALLS"
grep -Fq 'TestMod-1.2.3.zip' "$GH_CALLS"
grep -Fq 'OtherMod-2.0.0.zip' "$GH_CALLS"
grep -Fq '**TestMod** - version 1.2.3' "$RUNNER_TEMP/release-notes.md"
grep -Fq '### TestMod' "$RUNNER_TEMP/release-notes.md"
grep -Fq '### OtherMod' "$RUNNER_TEMP/release-notes.md"
awk '/^### TestMod$/{in_section=1; next} /^### /{in_section=0} in_section' \
  "$RUNNER_TEMP/release-notes.md" > "$tmp/testmod-changelog"
grep -Fq -- '- TestMod change (' "$tmp/testmod-changelog"
if grep -Eq 'OtherMod change|Unrelated change' "$tmp/testmod-changelog"; then
  echo "TestMod changelog included unrelated commits" >&2
  exit 1
fi
(cd "$GITHUB_WORKSPACE" && GH_EXISTING=1 MODS="$mods" TAG=v1.2.3 LAST_TAG='' \
  CHANGELOG_COMMIT=HEAD COMMIT=HEAD \
  bash "$root/scripts/release/publish.sh")
grep -Fq 'release upload v1.2.3' "$GH_CALLS"
grep -Fq 'release edit v1.2.3' "$GH_CALLS"

printf 'binary\n' > "$tmp/source/TestMod/TestMod.dll"
printf 'metadata\n' > "$tmp/source/TestMod/mod.yaml"
printf 'version: 1.2.3\n' > "$tmp/source/TestMod/mod_info.yaml"
printf 'resource\n' > "$tmp/source/TestMod/anim/resource.bin"
(cd "$tmp/source" && zip -qr "$FIXTURE" TestMod)
bash "$root/scripts/release/download-workshop.sh"
cmp "$tmp/source/TestMod/anim/resource.bin" "$GITHUB_WORKSPACE/workshop-upload/anim/resource.bin"
grep -Fxq 'RELEASE_VERSION=1.2.3' "$GITHUB_ENV"

export VERSION=1.2.4
if bash "$root/scripts/release/download-workshop.sh" > "$tmp/error" 2>&1; then
  echo "Expected a package version mismatch to fail" >&2
  exit 1
fi
grep -Fq 'Release package version does not match' "$tmp/error"

export VERSION=1.2.3
zip -dq "$FIXTURE" TestMod/mod.yaml
if bash "$root/scripts/release/download-workshop.sh" > "$tmp/error" 2>&1; then
  echo "Expected a missing package file to fail" >&2
  exit 1
fi
grep -Fq 'missing or contains an empty mod.yaml' "$tmp/error"
(cd "$tmp/source" && zip -q "$FIXTURE" TestMod/mod.yaml)
printf 'unexpected\n' > "$tmp/source/unexpected"
(cd "$tmp/source" && zip -q "$FIXTURE" unexpected)
if bash "$root/scripts/release/download-workshop.sh" > "$tmp/error" 2>&1; then
  echo "Expected an unexpected package path to fail" >&2
  exit 1
fi
grep -Fq 'Release package contains an unexpected path' "$tmp/error"
echo "Release step tests passed."
