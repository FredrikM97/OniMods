#!/usr/bin/env bash
set -euo pipefail

root=$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)

if [[ $# -ne 0 ]]; then
  echo "Usage: bash scripts/download-oni-local.sh" >&2
  echo "DepotDownloader will prompt for your password and Steam Guard authentication." >&2
  exit 1
fi

if [[ "$(uname -s)" != Linux ]]; then
  echo "This script must run in the Linux container." >&2
  exit 1
fi
data_dir=/opt/oni-data

case "$(uname -m)" in
  x86_64) architecture=x64 ;;
  arm64|aarch64) architecture=arm64 ;;
  *)
    echo "DepotDownloader requires an x86-64 or ARM64 environment." >&2
    exit 1
    ;;
esac

if [[ "$architecture" == x64 ]] &&
  grep -Eq '^Features[[:space:]]*:.*[[:space:]]asimd([[:space:]]|$)' /proc/cpuinfo; then
  echo "This x86-64 container is running on an ARM host under emulation; DepotDownloader can crash while downloading manifests." >&2
  echo "Run 'Dev Containers: Rebuild Container Without Cache' to use a native ARM64 image, then rerun this script." >&2
  exit 1
fi

for command in curl unzip; do
  if ! command -v "$command" >/dev/null 2>&1; then
    echo "Required command not found: $command" >&2
    exit 1
  fi
done

if [[ ! -t 0 || ! -t 1 ]]; then
  echo "Run this script in an interactive terminal for Steam login." >&2
  exit 1
fi

if ! IFS= read -r -p "Steam username: " steam_username; then
  echo "Could not read the Steam username." >&2
  exit 1
fi
if [[ -z "$steam_username" || "$steam_username" == -* ]]; then
  echo "Enter a valid Steam username." >&2
  exit 1
fi

downloader_version=3.4.0
downloader_dir="$data_dir/depotdownloader-$downloader_version-linux-$architecture"
steam_home="$data_dir/home"
install_dir="$data_dir/game"
managed_dir="$install_dir/OxygenNotIncluded_Data/Managed"

umask 077
mkdir -p "$downloader_dir" "$steam_home" "$install_dir"

if [[ ! -x "$downloader_dir/DepotDownloader" ]]; then
  archive=$(mktemp "$data_dir/depotdownloader.XXXXXXXX")
  trap 'rm -f -- "$archive"' EXIT
  curl --fail --silent --show-error --location --retry 2 \
    "https://github.com/SteamRE/DepotDownloader/releases/download/DepotDownloader_$downloader_version/DepotDownloader-linux-$architecture.zip" \
    --output "$archive"
  unzip -q -o "$archive" -d "$downloader_dir"
  chmod +x "$downloader_dir/DepotDownloader"
  rm -f -- "$archive"
  trap - EXIT
fi

filelist="$downloader_dir/managed-files.txt"
printf '%s\n' 'regex:^OxygenNotIncluded_Data/Managed/.*\.dll$' > "$filelist"

echo "Downloading only ONI's Windows Managed DLLs using DepotDownloader."
echo "DepotDownloader will prompt for your password and Steam Guard authentication if needed."
echo "Enter them directly in this terminal. Do not share its output or session files."
if ! (
  cd "$downloader_dir"
  export HOME="$steam_home"
  ./DepotDownloader -app 457140 -os windows -osarch 64 \
    -dir "$install_dir" -username "$steam_username" -filelist "$filelist" -validate
); then
  echo "DepotDownloader failed. Check the error above, then rerun this script." >&2
  exit 1
fi

references=$(bash "$root/scripts/list-oni-references.sh")
while IFS= read -r reference; do
  if [[ ! -s "$managed_dir/$reference" ]]; then
    echo "DepotDownloader did not download the required ONI Managed assembly: $reference" >&2
    exit 1
  fi
done <<< "$references"

echo "ONI Managed assemblies: $managed_dir"
echo "Builds automatically use these assemblies unless GameManagedDir or ONI_MANAGED_DIR is set."
