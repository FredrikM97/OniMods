#!/usr/bin/env python3
from pathlib import Path
import argparse
import os
import re
import shutil
import subprocess
import sys
import tempfile
import zipfile

from common import ROOT, MOD_NAME, mod_projects, run_parallel


VERSION = re.compile(r"(?:v[1-9][0-9]*|[0-9]+\.[0-9]+\.[0-9]+)")


def parse_args():
    parser = argparse.ArgumentParser(
        usage="package.py [MOD_NAME|--all [VERSION [OUTPUT_DIRECTORY]]]")
    arguments = sys.argv[1:]
    all_mods = not arguments or arguments[0] == "--all"
    if arguments and arguments[0] == "--all":
        arguments = arguments[1:]
        if len(arguments) > 2:
            parser.error("Too many arguments.")
        version = arguments[0] if arguments else ""
        output_directory = arguments[1] if len(arguments) > 1 else str(ROOT / "dist")
        mod_name = ""
    else:
        if len(arguments) > 3:
            parser.error("Too many arguments.")
        mod_name = arguments[0] if arguments else ""
        version = arguments[1] if len(arguments) > 1 else ""
        output_directory = arguments[2] if len(arguments) > 2 else str(ROOT / "dist")
    args = argparse.Namespace(
        all=all_mods, mod_name=mod_name, version=version,
        output_directory=output_directory)
    if args.version and not VERSION.fullmatch(args.version):
        parser.error("Version must use vN or legacy MAJOR.MINOR.PATCH format.")
    return args


def package_mod(mod, version, output_root, directory_output):
    source_dir = ROOT / mod
    project = source_dir / f"{mod}.csproj"
    staging_dir = None
    temporary_archive = None
    build_info = None
    try:
        package_root = output_root
        if directory_output:
            staging_dir = Path(tempfile.mkdtemp(prefix="oni-package-", dir=os.environ.get("TMPDIR")))
            package_root = staging_dir
        mod_dir = package_root / mod

        for name in ("mod.yaml", "mod_info.yaml", "README.md"):
            if not (source_dir / name).is_file() or not (source_dir / name).stat().st_size:
                raise ValueError(f"Mod '{mod}' is missing {source_dir / name}.")

        subprocess.run(
            ["dotnet", "build", str(project), "-c", "Release",
             f"-p:ModOutputDir={mod_dir}"], check=True)
        if not (mod_dir / f"{mod}.dll").is_file():
            raise ValueError(f"Build did not create the expected output for '{mod}'.")

        notices = ROOT / "THIRD-PARTY-NOTICES.txt"
        if not notices.is_file() or not notices.stat().st_size:
            raise ValueError("Third-party notices are missing.")
        shutil.copy2(notices, mod_dir)
        (mod_dir / "oni-build.txt").unlink(missing_ok=True)

        managed = subprocess.run(
            ["dotnet", "msbuild", str(project), "-nologo",
             "-getProperty:GameManagedDir", "-p:Configuration=Release"],
            check=True, text=True, stdout=subprocess.PIPE).stdout.strip()
        managed_dir = Path(managed)
        if not managed_dir.is_absolute():
            managed_dir = source_dir / managed_dir

        build_fd, build_path = tempfile.mkstemp(
            prefix="oni-build-", dir=os.environ.get("TMPDIR"))
        os.close(build_fd)
        build_info = Path(build_path)
        subprocess.run(
            ["dotnet", "run", "--project", str(ROOT / "scripts/OniBuildInfo/OniBuildInfo.csproj"),
             "--", str(managed_dir / "Assembly-CSharp.dll"), str(build_info)],
            check=True)
        oni_build = build_info.read_text(encoding="utf-8").strip()
        build_info.unlink()
        build_info = None
        if not oni_build.isdigit():
            raise ValueError(f"Unable to determine the ONI build for '{mod}'.")
        expected_build = os.environ.get("ONI_BUILD")
        if expected_build and oni_build != expected_build:
            raise ValueError(
                f"ONI build for '{mod}' does not match the release build.")

        unexpected = next(
            (path for path in mod_dir.rglob("*")
             if path.is_file() and path.name.lower().endswith(".dll")
             and path.name.lower() != f"{mod}.dll".lower()), None)
        if unexpected:
            raise ValueError(
                f"Unexpected DLL in '{mod}' package: {unexpected}")

        package_version = version
        if not package_version and directory_output:
            package_version = "dev"
        if package_version:
            info = mod_dir / "mod_info.yaml"
            info.write_text(
                re.sub(r"(?m)^version: .*", f"version: {package_version}",
                       info.read_text(encoding="utf-8")),
                encoding="utf-8")
            if f"version: {package_version}" not in info.read_text(encoding="utf-8"):
                raise ValueError(f"Failed to update version for '{mod}'.")

        if directory_output:
            package_path = output_root / mod
            shutil.move(str(mod_dir), str(package_path))
            shutil.rmtree(staging_dir)
            staging_dir = None
        else:
            package_name = f"{mod}-{oni_build}"
            if version:
                package_name += f"-{version}"
            package_path = output_root / f"{package_name}.zip"
            archive_fd, archive_path = tempfile.mkstemp(
                prefix=f".{mod}.", suffix=".zip", dir=output_root)
            os.close(archive_fd)
            temporary_archive = Path(archive_path)
            temporary_archive.unlink()
            with zipfile.ZipFile(temporary_archive, "w", zipfile.ZIP_DEFLATED) as archive:
                for path in mod_dir.rglob("*"):
                    if path.is_file() and path.name != "README.md":
                        archive.write(path, path.relative_to(package_root))
            temporary_archive.replace(package_path)
            temporary_archive = None
        print(f"Package created: {package_path}")
    finally:
        if temporary_archive and temporary_archive.exists():
            temporary_archive.unlink()
        if staging_dir and staging_dir.exists():
            shutil.rmtree(staging_dir)
        if build_info and build_info.exists():
            build_info.unlink()


def main():
    args = parse_args()
    mods = mod_projects()
    if args.mod_name and not args.all:
        if not MOD_NAME.fullmatch(args.mod_name):
            raise ValueError(f"Invalid mod name '{args.mod_name}'.")
        if args.mod_name not in mods:
            raise ValueError(
                f"Unknown mod '{args.mod_name}'. Available mods: {', '.join(mods)}")
        mods = [args.mod_name]

    output_root = Path(args.output_directory).resolve()
    output_root.mkdir(parents=True, exist_ok=True)
    directory_output = output_root == (ROOT / "dist").resolve()
    if directory_output:
        shutil.rmtree(output_root)
        output_root.mkdir(parents=True)

    if args.all or not args.mod_name:
        run_parallel(
            mods,
            lambda mod: package_mod(
                mod, args.version, output_root, directory_output),
            "Packaging")
    else:
        package_mod(mods[0], args.version, output_root, directory_output)


if __name__ == "__main__":
    try:
        main()
    except (OSError, ValueError, subprocess.CalledProcessError,
            zipfile.BadZipFile) as error:
        print(error, file=os.sys.stderr)
        raise SystemExit(1)
