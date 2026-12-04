#!/usr/bin/env python3
import os
from pathlib import Path
import platform
import re
import shutil
import subprocess
import sys
import tempfile


ROOT = Path(__file__).resolve().parent.parent
DATA_DIR = Path("/opt/oni-data")
DOWNLOADER_VERSION = "3.4.0"


def main():
    if len(sys.argv) != 1:
        raise ValueError("Usage: python3 scripts/download_oni_local.py")
    if platform.system() != "Linux":
        raise ValueError("This script must run in the Linux container.")
    architecture = {"x86_64": "x64", "arm64": "arm64", "aarch64": "arm64"}.get(platform.machine())
    if not architecture:
        raise ValueError("DepotDownloader requires an x86-64 or ARM64 environment.")
    if architecture == "x64" and re.search(
        r"^Features[ \t]*:.*[ \t]asimd([ \t]|$)", Path("/proc/cpuinfo").read_text(), re.MULTILINE
    ):
        raise ValueError(
            "This x86-64 container is running on an ARM host under emulation; DepotDownloader can crash. "
            "Rebuild the dev container without cache to use a native ARM64 image."
        )
    for program in ("curl", "unzip"):
        if not shutil.which(program):
            raise ValueError(f"Required command not found: {program}")
    if not sys.stdin.isatty() or not sys.stdout.isatty():
        raise ValueError("Run this script in an interactive terminal for Steam login.")
    try:
        username = input("Steam username: ")
    except EOFError:
        raise ValueError("Could not read the Steam username.") from None
    if not username or username.startswith("-"):
        raise ValueError("Enter a valid Steam username.")

    downloader_dir = DATA_DIR / f"depotdownloader-{DOWNLOADER_VERSION}-linux-{architecture}"
    steam_home = DATA_DIR / "home"
    install_dir = DATA_DIR / "game"
    managed_dir = install_dir / "OxygenNotIncluded_Data/Managed"
    downloader = downloader_dir / "DepotDownloader"
    os.umask(0o077)
    for directory in (downloader_dir, steam_home, install_dir):
        directory.mkdir(parents=True, exist_ok=True)

    if not os.access(downloader, os.X_OK):
        with tempfile.TemporaryDirectory(prefix="depotdownloader-", dir=DATA_DIR) as temporary:
            archive = Path(temporary) / "downloader.zip"
            url = (f"https://github.com/SteamRE/DepotDownloader/releases/download/"
                   f"DepotDownloader_{DOWNLOADER_VERSION}/DepotDownloader-linux-{architecture}.zip")
            subprocess.run(["curl", "--fail", "--silent", "--show-error", "--location", "--retry", "2",
                            url, "--output", str(archive)], check=True)
            subprocess.run(["unzip", "-q", "-o", str(archive), "-d", str(downloader_dir)], check=True)
            downloader.chmod(downloader.stat().st_mode | 0o100)

    filelist = downloader_dir / "managed-files.txt"
    filelist.write_text("regex:^OxygenNotIncluded_Data/Managed/.*\\.dll$\n", encoding="utf-8")
    print("Downloading only ONI's Windows Managed DLLs using DepotDownloader.")
    print("DepotDownloader will prompt for your password and Steam Guard authentication if needed.")
    print("Enter them directly in this terminal. Do not share its output or session files.", flush=True)
    result = subprocess.run(
        [str(downloader), "-app", "457140", "-os", "windows", "-osarch", "64",
         "-dir", str(install_dir), "-username", username, "-filelist", str(filelist), "-validate"],
        cwd=downloader_dir, env={**os.environ, "HOME": str(steam_home)},
    )
    if result.returncode:
        raise ValueError("DepotDownloader failed. Check the error above, then rerun this script.")
    subprocess.run([sys.executable, str(ROOT / ".github/scripts/oni_references.py"), "check", str(managed_dir)],
                   check=True)
    print(f"ONI Managed assemblies: {managed_dir}")
    print("Builds automatically use these assemblies unless GameManagedDir or ONI_MANAGED_DIR is set.")


if __name__ == "__main__":
    try:
        main()
    except subprocess.CalledProcessError as error:
        print(f"error: {Path(error.cmd[0]).name} failed with exit code {error.returncode}.", file=sys.stderr)
        sys.exit(1)
    except (OSError, ValueError) as error:
        print(f"error: {error}", file=sys.stderr)
        sys.exit(1)
