#!/usr/bin/env bash
set -euo pipefail

root=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)
tmp=$(mktemp -d)
trap 'rm -rf -- "$tmp"' EXIT
mkdir -p "$tmp/bin" "$tmp/workspace" "$tmp/repo/scripts/release" "$tmp/assets"
cp "$root/scripts/release/prepare.sh" "$tmp/repo/scripts/release/prepare.sh"
cat > "$tmp/repo/workshop-ids.json" <<'EOF'
{"Alpha":"12345","Beta":""}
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
export PATH="$tmp/bin:$PATH"
export GITHUB_WORKSPACE="$tmp/workspace" GITHUB_OUTPUT="$tmp/output"
export EVENT_NAME=workflow_dispatch RELEASE_TAG='' RELEASE_ACTION=publish_all
export SELECTED_MODS='' BUMP=patch GITHUB_SHA=test-commit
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
  (cd "$GITHUB_WORKSPACE" && bash "$tmp/repo/scripts/release/prepare.sh")
}

run_prepare
test "$(wc -l < "$GITHUB_OUTPUT")" -eq 5
grep -Fxq 'tag=v1.0.3' "$GITHUB_OUTPUT"
grep -Fxq 'version=1.0.3' "$GITHUB_OUTPUT"
grep -Fxq 'last_tag=v1.0.2' "$GITHUB_OUTPUT"
grep -Fxq 'ref=test-commit' "$GITHUB_OUTPUT"
sed -n 's/^mods=//p' "$GITHUB_OUTPUT" | jq -e \
  'length == 2 and .[0] == {name:"Alpha",workshop_id:"12345",version:"1.2.4",previous_version:"1.2.3",tag:"v1.0.3"} and .[1] == {name:"Beta",workshop_id:"",version:"1.0.1",previous_version:"1.0.0",tag:"v1.0.3"}' >/dev/null
grep -Fxq 'version: 1.0.0' "$GITHUB_WORKSPACE/Alpha/mod_info.yaml"
grep -Fxq 'version: 1.0.0' "$GITHUB_WORKSPACE/Beta/mod_info.yaml"

git -C "$GITHUB_WORKSPACE" tag v1.0.3
printf 'Alpha-1.2.4.zip\nBeta-1.0.1.zip\n' > "$GH_ASSET_DIR/v1.0.3"
export GH_RELEASES=$'v1.0.3\nv1.0.2'
export RELEASE_ACTION=publish_selected SELECTED_MODS='Alpha, Beta' BUMP=minor
run_prepare
grep -Fxq 'tag=v1.0.4' "$GITHUB_OUTPUT"
sed -n 's/^mods=//p' "$GITHUB_OUTPUT" | jq -e \
  'length == 2 and .[0].version == "1.3.0" and .[1].version == "1.1.0" and all(.[]; .tag == "v1.0.4")' >/dev/null

git -C "$GITHUB_WORKSPACE" tag v1.0.4
printf 'Alpha-1.3.0.zip\n' > "$GH_ASSET_DIR/v1.0.4"
export GH_RELEASES=$'v1.0.4\nv1.0.3\nv1.0.2'
export SELECTED_MODS=Beta BUMP=patch
run_prepare
grep -Fxq 'tag=v1.0.5' "$GITHUB_OUTPUT"
sed -n 's/^mods=//p' "$GITHUB_OUTPUT" | jq -e \
  'length == 1 and .[0].name == "Beta" and .[0].previous_version == "1.0.1" and .[0].version == "1.0.2"' >/dev/null

export SELECTED_MODS=Alpha,Missing
if run_prepare > "$tmp/error" 2>&1; then
  echo "Expected an unknown selected mod to fail" >&2
  exit 1
fi
grep -Fq "Unknown mod 'Missing'" "$tmp/error"

git -C "$GITHUB_WORKSPACE" tag v1.0.5
printf 'Beta-1.0.2.zip\n' > "$GH_ASSET_DIR/v1.0.5"
export EVENT_NAME=release RELEASE_TAG=v1.0.5
run_prepare
grep -Fxq 'ref=v1.0.5' "$GITHUB_OUTPUT"
sed -n 's/^mods=//p' "$GITHUB_OUTPUT" | jq -e \
  'length == 1 and .[0].tag == "v1.0.5" and .[0].version == "1.0.2" and .[0].workshop_id == ""' >/dev/null

echo "Generic release preparation tests passed."
