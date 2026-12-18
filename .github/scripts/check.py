#!/usr/bin/env python3
from pathlib import Path
import argparse
import os
import subprocess
import sys
import tempfile

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "scripts"))
from common import ROOT, run_command, run_parallel

def parse_args():
    parser = argparse.ArgumentParser()
    parser.add_argument("--without-game", action="store_true")
    parser.add_argument("--all-tests", action="store_true")
    parser.add_argument("--changed-paths-file")
    return parser.parse_args()


def changed_paths(args):
    if args.changed_paths_file:
        path = Path(args.changed_paths_file)
        if not path.is_file():
            raise ValueError(f"Changed paths file does not exist: {path}")
        return [
            item.decode("utf-8") for item in path.read_bytes().split(b"\0")
            if item
        ]
    if args.all_tests:
        return []
    result = subprocess.run(
        ["git", "-C", str(ROOT), "diff", "--name-only", "-z", "HEAD", "--"],
        check=True, stdout=subprocess.PIPE)
    paths = [item.decode("utf-8") for item in result.stdout.split(b"\0") if item]
    if not paths:
        head = subprocess.run(
            ["git", "-C", str(ROOT), "rev-parse", "--verify", "HEAD^"],
            stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        if head.returncode == 0:
            result = subprocess.run(
                ["git", "-C", str(ROOT), "diff", "--name-only", "-z",
                 "HEAD^", "HEAD", "--"],
                check=True, stdout=subprocess.PIPE)
            paths = [
                item.decode("utf-8") for item in result.stdout.split(b"\0")
                if item
            ]
    return paths


def classify(paths, all_tests, changed_paths_file):
    test_all = all_tests
    test_mods = set()
    package_mods = set()
    format_projects = set()
    checks = {
        "release": False,
        "check": False,
        "oni": False,
        "solution": False,
    }

    if not paths and not changed_paths_file:
        test_all = True
    for path in paths:
        if path in ("Directory.Build.props", "Directory.Build.targets",
                    "global.json") or path.startswith("lib/"):
            test_all = True
        elif path.startswith(".github/scripts/release/") or path.startswith("tests/release/") or \
                path == "scripts/package.py":
            checks["release"] = True
        elif path == "scripts/common.py":
            checks["release"] = True
            checks["check"] = True
        elif path in (".github/scripts/check.py",
                      ".devcontainer/hooks/pre-commit") or \
                path.startswith("tests/check/"):
            checks["check"] = True
        elif path == ".github/scripts/oni_references.py" or \
                path.startswith("tests/oni-references/"):
            checks["oni"] = True
        elif path == "ONIMods.sln":
            checks["solution"] = True
        elif path.startswith("tests/Shared/"):
            for project in ROOT.glob("tests/*.Tests/*.Tests.csproj"):
                if "../Shared/" in project.read_text(encoding="utf-8"):
                    test_mods.add(project.parent.name.removesuffix(".Tests"))
                    format_projects.add(project)
        elif path.startswith("tests/") and path.endswith(".csproj"):
            test_dir = Path(path).parts[1]
            mod = test_dir.removesuffix(".Tests")
            test_mods.add(mod)
            format_projects.add(ROOT / "tests" / test_dir / f"{test_dir}.csproj")
        elif path.startswith("tests/") and ".Tests/" in path:
            test_dir = Path(path).parts[1]
            mod = test_dir.removesuffix(".Tests")
            test_mods.add(mod)
            format_projects.add(ROOT / "tests" / test_dir / f"{test_dir}.csproj")
        else:
            mod = path.split("/", 1)[0]
            if (ROOT / mod / f"{mod}.csproj").is_file():
                test_mods.add(mod)
                package_mods.add(mod)
                format_projects.add(ROOT / mod / f"{mod}.csproj")

    if test_all:
        checks = {key: True for key in checks}
        package_mods = {
            project.parent.name for project in ROOT.glob("*/*.csproj")
        }
        format_projects = {
            ROOT / "scripts/OniBuildInfo/OniBuildInfo.csproj",
            *ROOT.glob("tests/*/*.csproj"),
        }

    return test_all, test_mods, package_mods, format_projects, checks


def solution_projects():
    result = subprocess.run(
        ["dotnet", "sln", str(ROOT / "ONIMods.sln"), "list"],
        check=True, text=True, stdout=subprocess.PIPE)
    return {
        line.strip().replace("\\", "/")
        for line in result.stdout.splitlines()
        if line.strip().endswith(".csproj")
    }


def main():
    args = parse_args()
    paths = changed_paths(args)
    test_all, test_mods, package_mods, format_projects, checks = classify(
        paths, args.all_tests, args.changed_paths_file)

    os.environ["PYTHONDONTWRITEBYTECODE"] = "1"
    if checks["release"]:
        run_command(
            ["python3", "-m", "unittest", "discover", "-s",
             str(ROOT / "tests/release")], "Testing release scripts...")
    if checks["check"] and os.environ.get("ONI_CHECK_SKIP_SELF_TESTS") != "true":
        run_command(
            ["python3", "-m", "unittest", "discover", "-s",
             str(ROOT / "tests/check")], "Testing check scripts...")
    if checks["oni"]:
        run_command(
            ["bash", str(ROOT / "tests/oni-references/check.sh")],
            "Testing ONI reference handling...")

    if not args.without_game and (test_all or package_mods):
        run_command(
            ["python3", str(ROOT / ".github/scripts/oni_references.py"),
             "check", str(ROOT / "lib")],
            "Checking required ONI libraries...")
        os.environ["ONI_MANAGED_DIR"] = str(ROOT / "lib")
        os.environ["GameManagedDir"] = str(ROOT / "lib")

    if test_all and not args.without_game:
        format_projects.update(ROOT.glob("*/*.csproj"))

    for project in sorted(format_projects):
        if project.is_file():
            run_command(
                ["dotnet", "format", str(project), "--verify-no-changes"],
                f"Checking formatting: {project.relative_to(ROOT)}")

    if not args.without_game and checks["solution"]:
        projects = {
            ROOT / "scripts/OniBuildInfo/OniBuildInfo.csproj",
            *ROOT.glob("tests/*/*.csproj"),
            *ROOT.glob("*/*.csproj"),
        }
        listed = solution_projects()
        missing = [
            str(project.relative_to(ROOT)).replace("\\", "/")
            for project in projects
            if str(project.relative_to(ROOT)).replace("\\", "/") not in listed
        ]
        if missing:
            raise ValueError(
                f"Project is missing from ONIMods.sln: {missing[0]}")
        run_command(
            ["dotnet", "format", str(ROOT / "ONIMods.sln"),
             "--verify-no-changes"],
            "Checking solution formatting...")

    test_projects = []
    if test_all:
        test_projects = sorted(ROOT.glob("tests/*/*.csproj"))
    else:
        test_projects = [
            ROOT / "tests" / f"{mod}.Tests" / f"{mod}.Tests.csproj"
            for mod in sorted(test_mods)
            if (ROOT / "tests" / f"{mod}.Tests" / f"{mod}.Tests.csproj").is_file()
        ]
    run_parallel(
        test_projects,
        lambda project: run_command(
            ["dotnet", "test", str(project), "-c", "Release"], capture=True),
        "Tests")

    if not args.without_game and package_mods:
        if test_all:
            print("Building and packaging all mods...")
        else:
            print("Building and packaging changed mods...")
        package_dir = Path(tempfile.mkdtemp(prefix="oni-ci-package-", dir=os.environ.get("TMPDIR")))
        try:
            run_parallel(
                sorted(package_mods),
                lambda mod: run_command(
                    ["python3", str(ROOT / "scripts/package.py"), mod, "",
                     str(package_dir)],
                    capture=True),
                "Packaging")
        finally:
            import shutil
            shutil.rmtree(package_dir)

    print("All checks passed.")


if __name__ == "__main__":
    try:
        main()
    except (OSError, ValueError, subprocess.CalledProcessError) as error:
        print(error, file=os.sys.stderr)
        raise SystemExit(1)
