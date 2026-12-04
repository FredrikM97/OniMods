#!/usr/bin/env python3
import io
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import time
import zipfile

from release import DATED_TAG, VERSION, WORKSPACE, command, output, package_version, raise_github_error, run


def mod_changelog(body, mod):
    in_changelog = False
    in_mod = False
    lines = []
    for line in body.splitlines():
        if not in_changelog:
            in_changelog = line.rstrip() == "## Changelog"
        elif line.startswith("## "):
            break
        elif line.startswith("### "):
            if in_mod:
                break
            in_mod = line.rstrip() == f"### {mod}"
        elif in_mod:
            lines.append(line)
    return "\n".join(lines).strip()


def workshop_note(body, mod, tag, version, repo):
    if not body:
        raise ValueError(f"Release '{tag}' has no release notes.")
    text = mod_changelog(body, mod)
    if not text:
        if re.fullmatch(DATED_TAG, tag):
            raise ValueError(f"Release '{tag}' has no changelog for '{mod}'.")
        print(f"::warning::Release '{tag}' has no mod-specific changelog; using its complete historical release notes.")
        text = body
    if text == f"No commits for {mod} since the previous release.":
        print(f"::warning::Skipping Workshop update for '{mod}': its release has no commits.")
        return None
    note = f"Release {tag} (mod {version})"
    suffix = f"\nMore changes: https://github.com/{repo}/releases/tag/{tag}"
    for line in text.splitlines():
        candidate = note + "\n" + line
        if len((candidate + suffix).encode("utf-8")) > 950:
            print("::warning::Workshop change note is too long; remaining changes are linked in the GitHub release.")
            note += suffix
            break
        note = candidate
    if '"' in note or "\\" in note:
        print("::warning::Replacing quotes and backslashes in the Workshop change note for VDF compatibility.")
        note = note.replace('"', "'").replace("\\", "/")
    return note


def check_workshop():
    if not os.environ.get("STEAM_USERNAME") or not os.environ.get("STEAM_CONFIG_VDF"):
        raise ValueError("Configure the STEAM_USERNAME and STEAM_CONFIG_VDF secrets.")


def extract_workshop(archive, mod, version, tag):
    destination = WORKSPACE / "workshop-upload"
    with zipfile.ZipFile(archive) as package_zip:
        files = {}
        for entry in package_zip.infolist():
            if not entry.filename.startswith(f"{mod}/"):
                raise ValueError("Release package contains an unexpected path.")
            relative = entry.filename[len(mod) + 1:]
            if not relative:
                continue
            parts = relative.rstrip("/").split("/")
            if ("\\" in relative or "//" in relative or any(character in relative for character in "*?[")
                    or any(part in ("", ".", "..") for part in parts)):
                raise ValueError("Release package contains an unsafe path.")
            if entry.is_dir():
                continue
            if relative in files:
                raise ValueError("Release package contains a duplicate path.")
            files[relative] = entry

        for name in (f"{mod}.dll", "mod.yaml", "mod_info.yaml"):
            if name not in files or not files[name].file_size:
                raise ValueError(f"Release package is missing or contains an empty {name}.")
        with package_zip.open(files["mod_info.yaml"]) as data, io.TextIOWrapper(data, encoding="utf-8") as metadata:
            if not any(line.rstrip("\r\n") == f"version: {version}" for line in metadata):
                raise ValueError(f"Release package version does not match {tag}.")

        if destination.is_symlink():
            raise ValueError("Workshop upload directory must not be a symbolic link.")
        destination.mkdir(parents=True, exist_ok=True)
        for relative, entry in files.items():
            target = destination
            for part in relative.split("/"):
                target /= part
                if target.is_symlink():
                    raise ValueError("Workshop upload path must not contain symbolic links.")
            target.parent.mkdir(parents=True, exist_ok=True)
            with package_zip.open(entry) as source_file, target.open("wb") as target_file:
                shutil.copyfileobj(source_file, target_file)


def download_workshop(mod, version, tag, assets):
    if not re.fullmatch(r"[A-Za-z0-9][A-Za-z0-9_-]*", mod) or not re.fullmatch(VERSION, version):
        raise ValueError("Invalid Workshop mod name or version.")
    directory = Path(os.environ["RUNNER_TEMP"]) / "package"
    repo = os.environ["REPOSITORY"]
    matches = [asset for asset in assets if package_version(asset, mod) == version]
    if len(matches) != 1:
        raise ValueError(f"Expected one release package for '{mod}' version '{version}'; found {len(matches)}.")
    directory.mkdir(parents=True, exist_ok=True)
    archive = directory / matches[0]
    for attempt in range(1, 5):
        result = subprocess.run(
            ["gh", "release", "download", tag, "--repo", repo, "--pattern", matches[0], "--dir", str(directory)],
            text=True, stdout=subprocess.PIPE, stderr=subprocess.PIPE,
        )
        if result.returncode == 0:
            break
        if attempt == 4 or not re.search(r"HTTP (?:408|429|5[0-9][0-9])(?:\s|$)", result.stderr):
            raise_github_error("download", result)
        print(f"::warning::Release asset download failed with a transient HTTP error (attempt {attempt}/4); retrying.")
        time.sleep(2 ** (attempt - 1))
    if not archive.is_file() or not archive.stat().st_size:
        raise ValueError(f"Release package '{matches[0]}' was not found or is empty.")
    extract_workshop(archive, mod, version, tag)


def prepare_workshop():
    mod, tag = os.environ["MOD"], os.environ["TAG"]
    version, repo = os.environ["VERSION"], os.environ["REPOSITORY"]
    release = json.loads(command("gh", "release", "view", tag, "--repo", repo, "--json", "body,assets"))
    note = workshop_note(release["body"] or "", mod, tag, version, repo)
    if note is None:
        return
    download_workshop(mod, version, tag, [asset["name"] for asset in release["assets"]])
    output(note=note)


if __name__ == "__main__":
    run({"prepare": prepare_workshop, "check": check_workshop})
