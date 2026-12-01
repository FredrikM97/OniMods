#!/usr/bin/env bash
set -euo pipefail

root=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)
tmp=$(mktemp -d)
trap 'rm -rf -- "$tmp"' EXIT
mkdir -p "$tmp/bin" "$tmp/workspace" "$tmp/repo/.github/scripts/release" "$tmp/assets"
cp "$root/.github/scripts/release/prepare.sh" "$root/.github/scripts/release/mod-versions.sh" "$tmp/repo/.github/scripts/release/"
cat > "$tmp/repo/metadata.json" <<'EOF'
{"workshopIds":{"Alpha":"12345","Beta":""}}
EOF

cat > "$tmp/bin/gh" <<'EOF'
#!/usr/bin/env bash
case "$1 $2" in
  "release list") printf '%s\n' "$GH_RELEASES" ;;
  "release view")
    asset_file="$GH_ASSET_DIR/$3"
    if [[ ! -f "$asset_file" ]]; then
      echo "No fixture for release '$3'" >&2
      exit 1
    fi
    cat "$asset_file"
    ;;
  *) echo "Unexpected gh command" >&2; exit 1 ;;
esac
EOF
chmod +x "$tmp/bin/gh"
cat > "$tmp/bin/date" <<'EOF'
#!/usr/bin/env bash
printf '%s\n' "$RELEASE_TIME"
EOF
chmod +x "$tmp/bin/date"
export PATH="$tmp/bin:$PATH"
export GITHUB_WORKSPACE="$tmp/workspace" GITHUB_OUTPUT="$tmp/output"
export EVENT_NAME=workflow_dispatch RELEASE_TAG='' RELEASE_ACTION=publish_all
export SELECTED_MODS='' GITHUB_SHA=test-commit RELEASE_TIME=2026.11.30.164500
export GH_ASSET_DIR="$tmp/assets" GH_RELEASES=v1.0.2

for mod in Alpha Beta; do
  mkdir -p "$GITHUB_WORKSPACE/$mod"
  printf 'project\n' > "$GITHUB_WORKSPACE/$mod/$mod.csproj"
  printf 'metadata\n' > "$GITHUB_WORKSPACE/$mod/mod.yaml"
  printf 'version: 1.0.0\n' > "$GITHUB_WORKSPACE/$mod/mod_info.yaml"
  printf 'readme\n' > "$GITHUB_WORKSPACE/$mod/README.md"
done
git -C "$GITHUB_WORKSPACE" init -q
git -C "$GITHUB_WORKSPACE" -c user.name=test -c user.email=test@example.com \
  commit --allow-empty -qm initial
git -C "$GITHUB_WORKSPACE" tag v1.0.2
printf 'Alpha-1.2.3.zip\n' > "$GH_ASSET_DIR/v1.0.2"

run_prepare() {
  : > "$GITHUB_OUTPUT"
  (cd "$GITHUB_WORKSPACE" && bash "$tmp/repo/.github/scripts/release/prepare.sh")
}

run_prepare
test "$(wc -l < "$GITHUB_OUTPUT")" -eq 5
grep -Fxq 'tag=v2026.11.30.164500' "$GITHUB_OUTPUT"
grep -Fxq 'version=2026.11.30.164500' "$GITHUB_OUTPUT"
grep -Fxq 'last_tag=v1.0.2' "$GITHUB_OUTPUT"
grep -Fxq 'ref=test-commit' "$GITHUB_OUTPUT"
sed -n 's/^mods=//p' "$GITHUB_OUTPUT" | jq -e \
  'length == 2 and .[0] == {name:"Alpha",workshop_id:"12345",version:"v1",previous_version:"1.2.3",previous_tag:"v1.0.2",tag:"v2026.11.30.164500"} and .[1] == {name:"Beta",workshop_id:"",version:"v1",previous_version:"1.0.0",previous_tag:"",tag:"v2026.11.30.164500"}' >/dev/null
grep -Fxq 'version: 1.0.0' "$GITHUB_WORKSPACE/Alpha/mod_info.yaml"
grep -Fxq 'version: 1.0.0' "$GITHUB_WORKSPACE/Beta/mod_info.yaml"

git -C "$GITHUB_WORKSPACE" tag v2026.11.30.164500
printf 'Alpha-764961-v1.zip\nBeta-v1.zip\n' > "$GH_ASSET_DIR/v2026.11.30.164500"
export GH_RELEASES=$'v2026.11.30.164500\nv1.0.2'
export RELEASE_ACTION=publish_selected SELECTED_MODS=Alpha RELEASE_TIME=2026.11.30.164501
run_prepare
grep -Fxq 'tag=v2026.11.30.164501' "$GITHUB_OUTPUT"
sed -n 's/^mods=//p' "$GITHUB_OUTPUT" | jq -e \
  'length == 1 and .[0].name == "Alpha" and .[0].version == "v2" and .[0].previous_tag == "v2026.11.30.164500"' >/dev/null

git -C "$GITHUB_WORKSPACE" tag v2026.11.30.164501
printf 'Alpha-764961-v2.zip\n' > "$GH_ASSET_DIR/v2026.11.30.164501"
export GH_RELEASES=$'v2026.11.30.164501\nv2026.11.30.164500\nv1.0.2'
export SELECTED_MODS=Beta RELEASE_TIME=2026.11.30.164502
run_prepare
grep -Fxq 'tag=v2026.11.30.164502' "$GITHUB_OUTPUT"
sed -n 's/^mods=//p' "$GITHUB_OUTPUT" | jq -e \
  'length == 1 and .[0].name == "Beta" and .[0].previous_version == "v1" and .[0].previous_tag == "v2026.11.30.164500" and .[0].version == "v2"' >/dev/null

export RELEASE_TIME=2026.11.30.164501
if run_prepare > "$tmp/error" 2>&1; then
  echo "Expected a duplicate release tag to fail" >&2
  exit 1
fi
grep -Fq 'already exists' "$tmp/error"

export SELECTED_MODS=Alpha,Missing RELEASE_TIME=2026.11.30.164502
if run_prepare > "$tmp/error" 2>&1; then
  echo "Expected an unknown selected mod to fail" >&2
  exit 1
fi
grep -Fq "Unknown mod 'Missing'" "$tmp/error"

git -C "$GITHUB_WORKSPACE" tag v2026.11.30.164502
printf 'Beta-764961-v2.zip\n' > "$GH_ASSET_DIR/v2026.11.30.164502"
export EVENT_NAME=release RELEASE_TAG=v2026.11.30.164502
run_prepare
grep -Fxq 'ref=v2026.11.30.164502' "$GITHUB_OUTPUT"
sed -n 's/^mods=//p' "$GITHUB_OUTPUT" | jq -e \
  'length == 1 and .[0].tag == "v2026.11.30.164502" and .[0].version == "v2" and .[0].workshop_id == ""' >/dev/null

export RELEASE_TAG=v1.0.2
run_prepare
sed -n 's/^mods=//p' "$GITHUB_OUTPUT" | jq -e \
  'length == 1 and .[0].name == "Alpha" and .[0].version == "1.2.3"' >/dev/null

printf '{"workshopIds":{"Alpha":12345}}\n' > "$tmp/repo/metadata.json"
if run_prepare > "$tmp/error" 2>&1; then
  echo "Expected invalid Workshop metadata to fail" >&2
  exit 1
fi
grep -Fq 'valid workshopIds mapping' "$tmp/error"

echo "Generic release preparation tests passed."
