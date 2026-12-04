#!/usr/bin/env python3
import argparse
import json
import os
from pathlib import Path
import re
import subprocess
import sys
import tempfile


ROOT = Path(__file__).resolve().parents[2]


def references():
    projects = sorted(ROOT.glob("*/*.csproj"))
    if not projects:
        raise ValueError("No mod projects found.")
    with tempfile.TemporaryDirectory() as temporary:
        directory = Path(temporary)
        reference_file = directory / "references.txt"
        for project in projects:
            for configuration in ("Debug", "Release"):
                subprocess.run([
                    "dotnet", "msbuild", str(project), "-nologo", "-verbosity:quiet",
                    "-target:WriteOniReferenceFiles", f"-property:Configuration={configuration}",
                    f"-property:GameManagedDir={directory / 'managed'}",
                    f"-property:OniReferenceListFile={reference_file}",
                ], check=True, stdout=sys.stderr)
        if not reference_file.is_file() or not reference_file.stat().st_size:
            raise ValueError("No ONI references found in the mod projects.")
        names = reference_file.read_text(encoding="utf-8").splitlines()
    for name in names:
        if not re.fullmatch(r"[A-Za-z0-9_.-]+\.dll", name):
            raise ValueError(f"Invalid ONI reference filename '{name}'.")
    return sorted(set(names))


def missing_references(directory, names):
    return [name for name in names if not (directory / name).is_file() or not (directory / name).stat().st_size]


def prepare(directory, names):
    github_env = os.environ.get("GITHUB_ENV")
    if not github_env:
        raise ValueError("GITHUB_ENV must be set by the GitHub Actions runner.")
    managed = ROOT / "lib"
    if missing_references(managed, names):
        metadata = json.loads((ROOT / "metadata.json").read_text(encoding="utf-8"))
        oni = metadata.get("oni") if isinstance(metadata, dict) else None
        revision = oni.get("referenceRevision") if isinstance(oni, dict) else None
        if not isinstance(revision, str) or not re.fullmatch(r"[0-9a-f]{40}", revision):
            raise ValueError("Invalid ONI reference revision.")
        managed = directory
        managed.mkdir(parents=True, exist_ok=True)
        with tempfile.TemporaryDirectory(prefix=".oni-references-", dir=managed) as temporary:
            for name in names:
                target = Path(temporary) / name
                url = f"https://raw.githubusercontent.com/peterhaneve/ONIMods/{revision}/Lib/{name}"
                subprocess.run([
                    "curl", "--fail", "--silent", "--show-error", "--location", "--retry", "2",
                    "--connect-timeout", "10", "--max-time", "60", url, "--output", str(target),
                ], check=True)
                if missing_references(target.parent, [name]):
                    raise ValueError(f"Downloaded ONI reference '{name}' is empty.")
                target.replace(managed / name)
        print(f"Downloaded ONI reference assemblies at {revision}.")
    else:
        print("Using tracked ONI references from lib/.")
    with open(github_env, "a", encoding="utf-8") as file:
        file.write(f"ONI_MANAGED_DIR={managed}\n")


def main():
    parser = argparse.ArgumentParser(description="Discover and prepare ONI reference assemblies.")
    parser.add_argument("action", choices=("list", "check", "prepare"))
    parser.add_argument("directory", nargs="?")
    args = parser.parse_args()
    if args.action == "list":
        if args.directory is not None:
            parser.error("list does not take a directory.")
        print("\n".join(references()))
        return
    if not args.directory:
        parser.error("check and prepare require a directory.")
    directory = Path(args.directory)
    names = references()
    if args.action == "check":
        missing = missing_references(directory, names)
        if missing:
            raise ValueError(f"Required ONI Managed assembly is missing or empty: {missing[0]}")
    else:
        prepare(directory, names)


if __name__ == "__main__":
    try:
        main()
    except (OSError, ValueError, subprocess.CalledProcessError) as error:
        print(f"error: {error}", file=sys.stderr)
        sys.exit(1)
