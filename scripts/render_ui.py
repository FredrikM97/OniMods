#!/usr/bin/env python3
"""Render UI previews from test projects that have tests marked Category=UiPreview."""

import argparse
import os
import subprocess
import sys

from common import ROOT

OUTPUT = ROOT / "dist/ui-previews"
# Game sprites exported from your own ONI install, named like icon_priority_up.png. Never commit them.
SPRITES = ROOT / "dist/ui-sprites"


def preview_projects():
    for project in sorted(ROOT.glob("tests/*.Tests/*.Tests.csproj")):
        if any('"UiPreview")]' in source.read_text(encoding="utf-8")
               for source in project.parent.glob("*.cs")):
            yield project.parent.name.removesuffix(".Tests"), project


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("mods", nargs="*", help="Mods to render; all supported mods by default.")
    args = parser.parse_args()
    projects = dict(preview_projects())
    unknown = sorted(set(args.mods) - set(projects))
    if unknown:
        parser.error(f"No UI previews for {', '.join(unknown)}. Supported: {', '.join(projects)}")
    env = dict(os.environ, UI_PREVIEW_DIR=str(OUTPUT))
    if SPRITES.is_dir():
        env.setdefault("UI_PREVIEW_SPRITES", str(SPRITES))
    for mod in args.mods or projects:
        print(f"Rendering {mod}...", flush=True)
        subprocess.run(
            ["dotnet", "test", str(projects[mod]), "--nologo", "-v", "q",
             "--filter", "Category=UiPreview"],
            check=True, env=env)
        for image in sorted((OUTPUT / mod).glob("*.*")):
            print(image.relative_to(ROOT))


if __name__ == "__main__":
    try:
        main()
    except subprocess.CalledProcessError as error:
        sys.exit(error.returncode)
