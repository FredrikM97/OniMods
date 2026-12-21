#!/usr/bin/env python3
"""Render UI previews from test projects that have tests marked Category=UiPreview."""

import argparse
import os
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

from common import ROOT

OUTPUT = ROOT / "dist/ui-previews"
# Game sprites exported from your own ONI install, named like icon_priority_up.png. Never commit them.
SPRITES = ROOT / "dist/ui-sprites"


def preview_projects():
    for project in sorted(ROOT.glob("tests/*.Tests/*.Tests.csproj")):
        if any('"UiPreview")]' in source.read_text(encoding="utf-8")
               for source in project.parent.glob("*.cs")):
            yield project.parent.name.removesuffix(".Tests"), project


def publish_previews(source, destination):
    images = [path for path in source.iterdir() if path.is_file() and path.suffix in (".svg", ".png")]
    if not any(path.suffix == ".svg" for path in images):
        raise RuntimeError(f"No SVG previews generated in {source}")
    destination.mkdir(parents=True, exist_ok=True)
    names = {path.name for path in images}
    for path in images:
        shutil.copy2(path, destination / path.name)
    for path in destination.iterdir():
        if path.is_file() and path.suffix in (".svg", ".png") and path.name not in names:
            path.unlink()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("mods", nargs="*", help="Mods to render; all supported mods by default.")
    args = parser.parse_args()
    projects = dict(preview_projects())
    unknown = sorted(set(args.mods) - set(projects))
    if unknown:
        parser.error(f"No UI previews for {', '.join(unknown)}. Supported: {', '.join(projects)}")
    env = dict(os.environ)
    if SPRITES.is_dir():
        env.setdefault("UI_PREVIEW_SPRITES", str(SPRITES))
    for mod in args.mods or projects:
        print(f"Rendering {mod}...", flush=True)
        with tempfile.TemporaryDirectory(prefix="oni-ui-preview-") as directory:
            preview_env = dict(env, UI_PREVIEW_DIR=directory)
            subprocess.run(
                ["dotnet", "test", str(projects[mod]), "--nologo", "-v", "q",
                 "--filter", "Category=UiPreview"],
                check=True, env=preview_env)
            publish_previews(Path(directory) / mod, OUTPUT / mod)
        for image in sorted((OUTPUT / mod).glob("*.*")):
            print(image.relative_to(ROOT))


if __name__ == "__main__":
    try:
        main()
    except subprocess.CalledProcessError as error:
        sys.exit(error.returncode)
