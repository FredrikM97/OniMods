#!/usr/bin/env bash
set -euo pipefail

if [[ -z "$STEAM_USERNAME" || -z "$STEAM_CONFIG_VDF" ]]; then
  echo "::error::Configure STEAM_USERNAME and STEAM_CONFIG_VDF to download ONI."
  exit 1
fi

steamcmd_dir=$(mktemp -d "$RUNNER_TEMP/oni-steamcmd.XXXXXXXX")
trap 'rm -rf -- "$steamcmd_dir"' EXIT
mkdir -p "$steamcmd_dir/config" "$steamcmd_dir/home/.steam" "$steamcmd_dir/home/.local/share"
ln -s "$steamcmd_dir" "$steamcmd_dir/home/Steam"
ln -s "$steamcmd_dir" "$steamcmd_dir/home/.steam/root"
ln -s "$steamcmd_dir" "$steamcmd_dir/home/.steam/steam"
ln -s "$steamcmd_dir" "$steamcmd_dir/home/.local/share/Steam"
printf '%s' "$STEAM_CONFIG_VDF" > "$steamcmd_dir/config/config.vdf"
chmod 600 "$steamcmd_dir/config/config.vdf"
steam_username=$STEAM_USERNAME
unset STEAM_USERNAME STEAM_CONFIG_VDF

echo "Installing SteamCMD dependencies..."
sudo apt-get update
sudo apt-get install --no-install-recommends -y lib32gcc-s1 lib32stdc++6
mkdir -p "$ONI_INSTALL_DIR"
echo "Downloading and extracting SteamCMD..."
curl -fsSL https://steamcdn-a.akamaihd.net/client/installer/steamcmd_linux.tar.gz \
  -o "$steamcmd_dir/steamcmd_linux.tar.gz"
tar -xzf "$steamcmd_dir/steamcmd_linux.tar.gz" -C "$steamcmd_dir"

echo "Starting SteamCMD login and ONI download; raw SteamCMD output is kept private."
log="$steamcmd_dir/steamcmd-output.log"
if (
  cd "$steamcmd_dir" || exit 1
  export HOME="$steamcmd_dir/home"
  ./steamcmd.sh +@sSteamCmdForcePlatformType windows \
    +force_install_dir "$ONI_INSTALL_DIR" \
    +login "$steam_username" +app_update 457140 validate +quit </dev/null
) 2>&1 | tee "$log" | stdbuf -o0 tr '\r' '\n' | LC_ALL=C awk '
  BEGIN { last = -1 }
  match($0, /downloading, progress: [0-9]+([.][0-9]+)?/) {
    progress = substr($0, RSTART, RLENGTH)
    sub(/^.*progress: /, "", progress)
    progress = int(progress)
    if (progress >= 0 && progress <= 100 && progress > last) {
      printf "ONI download progress: %d%%\n", progress
      fflush()
      last = progress
    }
  }
'; then
  :
else
  status=$?
  if grep -Fqi 'Invalid Password' "$log"; then
    echo "::error::SteamCMD authentication failed. Verify STEAM_USERNAME and refresh the STEAM_CONFIG_VDF login configuration if needed."
  elif grep -Fqi 'No subscription' "$log"; then
    echo "::error::The Steam account does not have access to ONI."
  elif grep -Fqi 'Not logged on' "$log"; then
    echo "::error::SteamCMD was not logged in. Refresh the SteamCMD login configuration."
  elif grep -Eqi '(enter|provide).*steam guard code|(enter|provide).*two.factor' "$log"; then
    echo "::error::SteamCMD reported a Steam Guard or two-factor authentication issue. Refresh the SteamCMD login configuration."
  elif grep -Fqi 'Steamcmd needs to be online to update' "$log"; then
    echo "::error::SteamCMD could not connect to update itself. Check network connectivity and runner compatibility."
  else
    echo "::error::SteamCMD failed to download ONI (exit code $status). Reproduce the login locally to diagnose the failure."
  fi
  echo "::notice::SteamCMD output is not published because it may contain credentials."
  exit 1
fi

echo "Checking downloaded ONI assemblies..."
managed_dir="$ONI_INSTALL_DIR/OxygenNotIncluded_Data/Managed"
if [[ ! -s "$managed_dir/Assembly-CSharp.dll" ||
      ! -s "$managed_dir/Assembly-CSharp-firstpass.dll" ]]; then
  echo "::error::SteamCMD did not install ONI Managed assemblies."
  exit 1
fi
echo "ONI_MANAGED_DIR=$managed_dir" >> "$GITHUB_ENV"
echo "ONI assemblies are ready."
