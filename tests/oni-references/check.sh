#!/usr/bin/env bash
set -euo pipefail

root=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)
tmp=$(mktemp -d)
trap 'rm -rf -- "$tmp"' EXIT
mkdir -p "$tmp/repo/scripts" "$tmp/repo/.github" "$tmp/bin"
cp "$root/scripts/get-oni-references.sh" "$tmp/repo/scripts/"
cp "$root/scripts/oni-reference-files.txt" "$tmp/repo/scripts/"
revision=2faede0016540dd5bd994558333fb1d4e95148d3
printf '%s\n' "$revision" > "$tmp/repo/.github/oni-reference.txt"

cat > "$tmp/bin/curl" <<'EOF'
#!/usr/bin/env bash
set -euo pipefail
url=""
output=""
while (($#)); do
  case "$1" in
    https://*) url=$1 ;;
    --output) shift; output=$1 ;;
  esac
  shift
done
printf '%s\n' "$url" >> "$CALLS_FILE"
if [[ ${CURL_FAIL:-0} == 1 ]]; then
  exit 1
fi
printf 'reference\n' > "$output"
EOF
chmod +x "$tmp/bin/curl"
export PATH="$tmp/bin:$PATH" CALLS_FILE="$tmp/calls"

bash "$tmp/repo/scripts/get-oni-references.sh" "$tmp/refs"
[[ $(wc -l < "$CALLS_FILE") -eq 21 ]]
grep -Fxq "https://raw.githubusercontent.com/peterhaneve/ONIMods/$revision/Lib/Assembly-CSharp.dll" "$CALLS_FILE"
[[ -s "$tmp/refs/Assembly-CSharp.dll" &&
   -s "$tmp/refs/Assembly-CSharp_public.dll" &&
   -s "$tmp/refs/UnityEngine.InputLegacyModule.dll" ]]

printf 'invalid\n' > "$tmp/repo/.github/oni-reference.txt"
if bash "$tmp/repo/scripts/get-oni-references.sh" "$tmp/invalid" > "$tmp/error" 2>&1; then
  echo "Expected an invalid reference revision to fail" >&2
  exit 1
fi
grep -Fq 'Invalid ONI reference revision' "$tmp/error"

printf '%s\n' "$revision" > "$tmp/repo/.github/oni-reference.txt"
if CURL_FAIL=1 bash "$tmp/repo/scripts/get-oni-references.sh" "$tmp/failed" > "$tmp/error" 2>&1; then
  echo "Expected a download failure to fail" >&2
  exit 1
fi
[[ ! -e "$tmp/failed/Assembly-CSharp.dll" ]]
