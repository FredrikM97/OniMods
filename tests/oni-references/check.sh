#!/usr/bin/env bash
set -euo pipefail

root=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)
tmp=$(mktemp -d)
trap 'rm -rf -- "$tmp"' EXIT
mkdir -p "$tmp/repo/.github/scripts" "$tmp/repo/Fixture" "$tmp/bin"
cp "$root/.github/scripts/oni_references.py" "$tmp/repo/.github/scripts/"
cp "$root/Directory.Build.props" "$root/Directory.Build.targets" "$tmp/repo/"
cat > "$tmp/repo/Fixture/Fixture.csproj" <<'EOF'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><IsOniMod>true</IsOniMod></PropertyGroup>
  <ItemGroup>
    <Reference Include="Extra"><HintPath>$(GameManagedDir)/Extra.dll</HintPath></Reference>
    <Reference Include="Unrelated"><HintPath>other/Unrelated.dll</HintPath></Reference>
  </ItemGroup>
  <ItemGroup Condition="'$(Configuration)' == 'Release'">
    <Reference Include="ReleaseOnly"><HintPath>$(GameManagedDir)/ReleaseOnly.dll</HintPath></Reference>
  </ItemGroup>
</Project>
EOF
revision=2faede0016540dd5bd994558333fb1d4e95148d3
printf '{"oni":{"referenceRevision":"%s"}}\n' "$revision" > "$tmp/repo/metadata.json"

references=$(python3 "$tmp/repo/.github/scripts/oni_references.py" list)
grep -Fxq 'Extra.dll' <<< "$references"
grep -Fxq 'ReleaseOnly.dll' <<< "$references"
if grep -Fxq 'Unrelated.dll' <<< "$references"; then
  echo "Non-game references must not be downloaded." >&2
  exit 1
fi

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
export PATH="$tmp/bin:$PATH" CALLS_FILE="$tmp/calls" GITHUB_ENV="$tmp/env"

python3 "$tmp/repo/.github/scripts/oni_references.py" prepare "$tmp/refs"
[[ $(wc -l < "$CALLS_FILE") -eq $(wc -l <<< "$references") ]]
grep -Fxq "https://raw.githubusercontent.com/peterhaneve/ONIMods/$revision/Lib/Assembly-CSharp.dll" "$CALLS_FILE"
[[ -s "$tmp/refs/Assembly-CSharp.dll" &&
   -s "$tmp/refs/Extra.dll" ]]
grep -Fxq "ONI_MANAGED_DIR=$tmp/refs" "$GITHUB_ENV"
python3 "$tmp/repo/.github/scripts/oni_references.py" check "$tmp/refs"
rm "$tmp/refs/Extra.dll"
if python3 "$tmp/repo/.github/scripts/oni_references.py" check "$tmp/refs" > "$tmp/error" 2>&1; then
  echo "Expected a missing local reference to fail" >&2
  exit 1
fi
grep -Fq 'Extra.dll' "$tmp/error"

printf '{"oni":{"referenceRevision":"invalid"}}\n' > "$tmp/repo/metadata.json"
if python3 "$tmp/repo/.github/scripts/oni_references.py" prepare "$tmp/invalid" > "$tmp/error" 2>&1; then
  echo "Expected an invalid reference revision to fail" >&2
  exit 1
fi
grep -Fq 'Invalid ONI reference revision' "$tmp/error"

printf '{"oni":{}}\n' > "$tmp/repo/metadata.json"
if python3 "$tmp/repo/.github/scripts/oni_references.py" prepare "$tmp/missing" > "$tmp/error" 2>&1; then
  echo "Expected a missing reference revision to fail" >&2
  exit 1
fi
grep -Fq 'Invalid ONI reference revision' "$tmp/error"

printf '{"oni":{"referenceRevision":"%s"}}\n' "$revision" > "$tmp/repo/metadata.json"
if CURL_FAIL=1 python3 "$tmp/repo/.github/scripts/oni_references.py" prepare "$tmp/failed" > "$tmp/error" 2>&1; then
  echo "Expected a download failure to fail" >&2
  exit 1
fi
[[ ! -e "$tmp/failed/0Harmony.dll" ]]
