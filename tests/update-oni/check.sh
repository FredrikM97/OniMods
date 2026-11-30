#!/usr/bin/env bash
set -euo pipefail

root=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)
tmp=$(mktemp -d)
trap 'rm -rf -- "$tmp"' EXIT
mkdir -p "$tmp/bin"

cat > "$tmp/bin/curl" <<'EOF'
#!/usr/bin/env bash
count=$(<"$CALLS_FILE")
count=$((count + 1))
printf '%s\n' "$count" > "$CALLS_FILE"
if (( count <= FAIL_ATTEMPTS )); then
  exit 1
fi
cat "$PAGE_FILE"
EOF
cat > "$tmp/bin/sleep" <<'EOF'
#!/usr/bin/env bash
exit 0
EOF
chmod +x "$tmp/bin/curl" "$tmp/bin/sleep"

export PATH="$tmp/bin:$PATH"
export CALLS_FILE="$tmp/calls" PAGE_FILE="$tmp/page" GITHUB_OUTPUT="$tmp/output"
export FAIL_ATTEMPTS=0
cat > "$PAGE_FILE" <<'EOF'
<a href='https://kleiforums.com/game-updates/oni-alpha/765000-r100/' class='cRelease' data-releaseID='100'>
<a href='https://kleiforums.com/game-updates/oni-alpha/764961-r99/' class='cRelease' data-releaseID='99' data-currentRelease>
<a href='https://kleiforums.com/game-updates/oni-alpha/763796-r98/' class='cRelease' data-releaseID='98' data-currentRelease>
EOF

printf '0\n' > "$CALLS_FILE"
: > "$GITHUB_OUTPUT"
bash "$root/scripts/check-oni-update.sh" 764961
grep -Fxq 'latest_build=764961' "$GITHUB_OUTPUT"
grep -Fxq 'update_needed=false' "$GITHUB_OUTPUT"

printf '0\n' > "$CALLS_FILE"
: > "$GITHUB_OUTPUT"
export FAIL_ATTEMPTS=1
bash "$root/scripts/check-oni-update.sh" 764025
grep -Fxq 'update_needed=true' "$GITHUB_OUTPUT"
grep -Fxq '2' "$CALLS_FILE"

printf '0\n' > "$CALLS_FILE"
export FAIL_ATTEMPTS=0
printf '<html>No recognizable releases</html>\n' > "$PAGE_FILE"
if bash "$root/scripts/check-oni-update.sh" 764025 > "$tmp/error" 2>&1; then
  echo "Expected an unrecognizable release page to fail" >&2
  exit 1
fi
grep -Fxq '2' "$CALLS_FILE"
grep -Fq 'after two attempts' "$tmp/error"
