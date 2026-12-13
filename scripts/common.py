#!/usr/bin/env python3
from concurrent.futures import ThreadPoolExecutor, as_completed
from pathlib import Path
import os
import re
import subprocess
import sys


ROOT = Path(__file__).resolve().parents[1]
MOD_NAME = re.compile(r"[A-Za-z0-9][A-Za-z0-9_-]*")


def run_command(command, label="", capture=False):
    if capture:
        result = subprocess.run(
            command, check=False, text=True, stdout=subprocess.PIPE,
            stderr=subprocess.STDOUT)
        if result.returncode:
            raise subprocess.CalledProcessError(
                result.returncode, command, output=result.stdout)
        return result.stdout
    if label:
        print(label)
    subprocess.run(command, check=True)


def run_parallel(items, operation, label):
    if not items:
        return
    with ThreadPoolExecutor(max_workers=len(items)) as executor:
        futures = {
            executor.submit(operation, item): item
            for item in items
        }
        failures = []
        for future in as_completed(futures):
            item = futures[future]
            try:
                output = future.result()
                if output:
                    print(output, end="")
            except subprocess.CalledProcessError as error:
                if error.output:
                    print(error.output, end="")
                failures.append((item, error))
            except Exception as error:
                failures.append((item, error))
        if failures:
            for item, error in failures:
                print(f"{label} failed: {item}: {error}", file=sys.stderr)
            raise SystemExit(1)


def mod_projects():
    projects = sorted(ROOT.glob("*/*.csproj"))
    if not projects:
        raise ValueError("No mod projects found in top-level mod folders.")
    mods = []
    for project in projects:
        name = project.stem
        if project.parent.name != name or not MOD_NAME.fullmatch(name):
            raise ValueError(
                f"Mod project must be in a matching top-level folder: {project}")
        mods.append(name)
    return mods
