#!/usr/bin/env python3
from datetime import datetime, timezone
import json
import os
from pathlib import Path
import re
import subprocess
import sys
import uuid
import zipfile


WORKSPACE = Path(os.environ["GITHUB_WORKSPACE"])
SCRIPT_ROOT = Path(__file__).resolve().parents[3]
LEGACY_VERSION = r"[0-9]+\.[0-9]+\.[0-9]+"
VERSION = rf"(?:v[1-9][0-9]*|{LEGACY_VERSION})"
DATED_TAG = r"v[0-9]{4}\.[0-9]{2}\.[0-9]{2}\.[0-9]{6}"
RELEASE_TAG = rf"(?:{DATED_TAG}|v{LEGACY_VERSION})"


def command(*args):
    if args[0] == "gh":
        result = subprocess.run(args, text=True, stdout=subprocess.PIPE, stderr=subprocess.PIPE)
        if result.returncode:
            raise_github_error(args[2], result)
        return result.stdout.strip()
    return subprocess.run(args, check=True, text=True, stdout=subprocess.PIPE).stdout.strip()


def raise_github_error(action, result):
    status = re.search(r"\bHTTP (\d{3})\b", result.stderr)
    detail = f", HTTP {status.group(1)}" if status else ""
    raise ValueError(f"GitHub release {action} failed (exit {result.returncode}{detail}); check GitHub access and permissions.")


def output(**values):
    with open(os.environ["GITHUB_OUTPUT"], "a", encoding="utf-8") as file:
        for name, value in values.items():
            text = value if isinstance(value, str) else json.dumps(value, separators=(",", ":"))
            if "\n" in text:
                delimiter = str(uuid.uuid4())
                file.write(f"{name}<<{delimiter}\n{text}\n{delimiter}\n")
            else:
                file.write(f"{name}={text}\n")


def projects():
    mods = []
    for project in sorted(WORKSPACE.glob("*/*.csproj")):
        name = project.stem
        if name != project.parent.name or not re.fullmatch(r"[A-Za-z0-9][A-Za-z0-9_-]*", name):
            raise ValueError(f"Mod project must be in a matching top-level folder: {project}")
        mods.append(name)
    if not mods:
        raise ValueError("No top-level mod projects were found.")
    return mods


def release_list():
    return json.loads(command("gh", "release", "list", "--limit", "1000", "--json", "tagName,isDraft"))


def package_version(asset, mod):
    match = re.fullmatch(rf"{re.escape(mod)}-(?:[0-9]+-)?({VERSION})\.zip", asset)
    return match.group(1) if match else None


def asset_versions(tag, mods, strict=False):
    versions = {}
    assets = json.loads(command("gh", "release", "view", tag, "--json", "assets"))["assets"]
    for item in assets:
        asset = item["name"]
        if not asset.endswith(".zip"):
            continue
        matches = [(mod, version) for mod in mods if (version := package_version(asset, mod))]
        if len(matches) > 1:
            raise ValueError(f"Package asset '{asset}' matches multiple mods.")
        if not matches:
            if strict or any(asset.startswith(f"{mod}-") for mod in mods):
                raise ValueError(f"Unexpected package asset '{asset}' in release '{tag}'.")
            continue
        mod, version = matches[0]
        if mod in versions:
            raise ValueError(f"Release '{tag}' contains multiple packages for '{mod}'.")
        versions[mod] = version
    return versions


def previous_releases(mods, releases):
    previous = {}
    for item in releases:
        if item["isDraft"]:
            continue
        tag = item["tagName"]
        remaining = [mod for mod in mods if mod not in previous]
        previous.update((mod, (tag, version)) for mod, version in asset_versions(tag, remaining).items())
        if len(previous) == len(mods):
            break
    return previous


def latest_tag():
    tags = [tag for tag in command("git", "tag", "--list", "v*").splitlines()
            if re.fullmatch(RELEASE_TAG, tag)]
    dated = [tag for tag in tags if re.fullmatch(DATED_TAG, tag)]
    if dated:
        return max(dated)
    return max(tags, key=lambda tag: tuple(int(part) for part in tag[1:].split(".")), default="")


def git_changes(revision, *paths):
    return command("git", "log", revision, "--no-merges", "--format=- %s (%h)", "--", *paths)


def changes(mod, revision, previous_tag="", include_tests=False):
    revision = f"{previous_tag}..{revision}" if previous_tag else revision
    paths = [f"{mod}/"]
    if include_tests:
        paths.append(f"tests/{mod}.Tests/")
    mod_commits = set(command("git", "log", revision, "--no-merges", "--format=%H", "--", *paths).splitlines())
    build_commits = set(command(
        "git", "log", revision, "--no-merges", "--format=%H",
        "-G", r'"build"[[:space:]]*:', "--", "metadata.json",
    ).splitlines())
    commits = mod_commits | build_commits
    log = command("git", "log", revision, "--no-merges", "--format=%H%x00- %s (%h)",
                  "--", *paths, "metadata.json")
    return "\n".join(line.split("\0", 1)[1] for line in log.splitlines()
                     if line.split("\0", 1)[0] in commits)


def heading(mod, text):
    return f"### {mod}\n{text}\n"


def workshop_ids():
    metadata = json.loads((SCRIPT_ROOT / "metadata.json").read_text(encoding="utf-8"))
    ids = metadata.get("workshopIds") if isinstance(metadata, dict) else None
    if not isinstance(ids, dict) or not all(isinstance(value, str) for value in ids.values()):
        raise ValueError("Create a valid workshopIds mapping in root metadata.json.")
    return ids


def release_eligible(mod, ids):
    workshop_id = ids.get(mod, "")
    if workshop_id == "n/a":
        return True
    if workshop_id and not re.fullmatch(r"0*[1-9][0-9]*", workshop_id):
        raise ValueError(f"Workshop ID for '{mod}' must be numeric or 'n/a' in metadata.json.")
    if workshop_id:
        return True
    print(f"'{mod}' has no Workshop ID or 'n/a' GitHub-only opt-in.")
    return False


def mod_info(mod, ids):
    folder = WORKSPACE / mod
    metadata = (folder / "mod_info.yaml").read_text(encoding="utf-8")
    current = re.search(rf"^version: ({VERSION})$", metadata, re.MULTILINE)
    if not current:
        raise ValueError(f"No valid version in {mod}/mod_info.yaml.")
    workshop_id = ids.get(mod, "")
    return current.group(1), "" if workshop_id == "n/a" else workshop_id


def next_version(previous):
    counter = re.fullmatch(r"v([1-9][0-9]*)", previous)
    if not counter:
        return "v1"
    if len(counter.group(1)) > 18:
        raise ValueError("Version counter is too large.")
    return f"v{int(counter.group(1)) + 1}"


def prepare():
    mods = projects()
    ids = workshop_ids()
    event = os.environ["EVENT_NAME"]
    manual = event == "workflow_dispatch"
    previous = {}
    versions = {}
    if manual:
        inputs = json.loads(os.environ["RELEASE_INPUTS"])
        if not isinstance(inputs, dict):
            raise ValueError("Release inputs must be a JSON object.")
        action = inputs.get("action")
        if action == "publish_selected":
            if any(not isinstance(value, bool) for name, value in inputs.items() if name.startswith("release_")):
                raise ValueError("Mod selection inputs must be boolean.")
            mods = [mod for mod in mods if inputs.get(
                "release_" + re.sub(r"(?<!^)(?=[A-Z])", "_", mod).lower()) is True]
            if not mods:
                raise ValueError("Select at least one mod.")
        elif action != "publish_all":
            raise ValueError("Expected publish_all or publish_selected.")
        mods = [mod for mod in mods if release_eligible(mod, ids)]
        if mods:
            previous = previous_releases(mods, release_list())
        tag = datetime.now(timezone.utc).strftime("v%Y.%m.%d.%H%M%S")
        ref = os.environ["GITHUB_SHA"]
    else:
        tag = os.environ["RELEASE_TAG"]
        ref = tag
        legacy = re.fullmatch(rf"([A-Za-z0-9][A-Za-z0-9_-]*)-v({LEGACY_VERSION})", tag)
        if re.fullmatch(RELEASE_TAG, tag):
            versions = asset_versions(tag, mods, strict=True)
        elif legacy:
            versions = {legacy.group(1): legacy.group(2)}
        else:
            raise ValueError("Expected a timestamped release tag or a legacy version tag.")
        mods = [mod for mod in mods if mod in versions]
        if not mods:
            raise ValueError(f"No mod packages were found in release '{tag}'.")
        mods = [mod for mod in mods if release_eligible(mod, ids)]

    plan = []
    for mod in mods:
        previous_tag, previous_version = previous.get(mod, ("", ""))
        if manual and not changes(mod, ref, previous_tag):
            print(f"Skipping '{mod}': no unreleased commits.")
            continue
        current_version, workshop_id = mod_info(mod, ids)
        version = next_version(previous_version or current_version) if manual else versions[mod]
        plan.append(dict(name=mod, workshop_id=workshop_id, version=version,
                         previous_tag=previous_tag, tag=tag))

    if manual and plan and tag in command("git", "tag", "--list", tag).splitlines():
        raise ValueError(f"Release tag {tag} already exists.")
    if not plan:
        print("No eligible selected mods have unreleased commits; nothing to publish.")
    output(tag=tag, mods=plan, workshop_mods=[mod for mod in plan if mod["workshop_id"]],
           build=manual and bool(plan))


def draft():
    mods = projects()
    ids = workshop_ids()
    eligible_mods = {mod for mod in mods if release_eligible(mod, ids)}
    releases = release_list()
    previous = previous_releases(mods, releases)
    last_tag = latest_tag()
    releasable_sections = []
    unreleasable_sections = []
    for mod in mods:
        previous_tag = previous.get(mod, ("", ""))[0]
        text = changes(mod, "HEAD", previous_tag, include_tests=True)
        if text:
            if mod not in eligible_mods:
                unreleasable_sections.append(heading(f"{mod} (Not releasable)", text))
            else:
                releasable_sections.append(heading(mod, text))
    revision = f"{last_tag}..HEAD" if last_tag else "HEAD"
    excluded = [path for mod in mods for path in (f"{mod}/", f"tests/{mod}.Tests/")]
    other = git_changes(revision, ".", *(f":(exclude,top){path}" for path in excluded))
    sections = releasable_sections + unreleasable_sections
    if other:
        sections.append(heading("Other changes", other))
    repo = os.environ["REPOSITORY"]
    link = (f"**Changes since latest release:** https://github.com/{repo}/compare/{last_tag}...main"
            if last_tag else f"**Commit history:** https://github.com/{repo}/commits/main")
    notes = "## Changelog\n\n" + ("\n".join(sections) if sections else "No unreleased changes.\n") + "\n" + link + "\n"
    path = WORKSPACE / "release-notes.md"
    path.write_text(notes, encoding="utf-8")
    existing = next((item for item in releases if item["tagName"] == "unreleased"), None)
    if existing and not existing["isDraft"]:
        raise ValueError("The unreleased release already exists and is not a draft.")
    if existing:
        command("gh", "release", "edit", "unreleased", "--title", "Unreleased", "--notes-file", str(path), "--target", "main", "--draft")
    elif sections:
        command("gh", "release", "create", "unreleased", "--title", "Unreleased", "--notes-file", str(path), "--target", "main", "--draft")
    else:
        print("No unreleased changes; not creating a draft release.")


def publish():
    mods = selected_mods()
    build = validated_build()
    tag = os.environ["TAG"]
    temp = Path(os.environ["RUNNER_TEMP"])
    archives, included, sections = [], [], []
    for mod in mods:
        name, version = mod["name"], mod["version"]
        archive = package_archive(name, version, build)
        text = changes(name, os.environ["COMMIT"], mod.get("previous_tag", ""))
        if not text:
            raise ValueError(f"No commits for '{name}' since its previous release.")
        archives.append(str(archive))
        included.append(f"- **{name}** - version {version} (ONI build {build})")
        sections.append(heading(name, text))
    notes = temp / "release-notes.md"
    notes.write_text(f"# Release {tag}\n\n## Included mods\n" + "\n".join(included)
                     + "\n\n## Changelog\n" + "\n".join(sections), encoding="utf-8")
    if any(item["tagName"] == tag for item in release_list()):
        command("gh", "release", "upload", tag, *archives, "--clobber")
        command("gh", "release", "edit", tag, "--title", f"Release {tag}", "--notes-file", str(notes), "--draft=false", "--latest")
    else:
        command("gh", "release", "create", tag, *archives, "--title", f"Release {tag}",
                "--notes-file", str(notes), "--target", os.environ["COMMIT"], "--latest")


def prepare_preview():
    ids = workshop_ids()
    output(mods=[dict(name=mod, version=mod_info(mod, ids)[0]) for mod in projects()])


def preview():
    mods = selected_mods()
    build = validated_build()
    archives = [str(package_archive(mod["name"], mod["version"], build)) for mod in mods]
    existing = next((item for item in release_list() if item["tagName"] == "preview"), None)
    if existing and not existing["isDraft"]:
        raise ValueError("The preview release already exists and is not a draft.")

    notes = Path(os.environ["RUNNER_TEMP"]) / "preview-notes.md"
    included = "\n".join(f"- **{mod['name']}** - package version {mod['version']}" for mod in mods)
    notes.write_text(
        "# Preview packages\n\n"
        "Development builds for manual testing. Not a stable release. "
        "These packages are not uploaded to Steam Workshop.\n\n"
        f"**Commit**: {os.environ['COMMIT']}\n\n"
        f"**ONI build**: {build}\n\n"
        f"**Built**: {datetime.now(timezone.utc).strftime('%Y-%m-%d %H:%M UTC')}\n\n"
        "Packages keep their configured mod versions; use the commit above to identify this preview.\n\n"
        "Back up your save before testing. Extract a mod's ZIP into the game's local mods folder "
        "and disable its Workshop copy to avoid loading both.\n\n"
        "## Included mods\n\n" + included + "\n",
        encoding="utf-8")
    if existing:
        command("gh", "release", "upload", "preview", *archives, "--clobber")
        assets = json.loads(command("gh", "release", "view", "preview", "--json", "assets"))["assets"]
        expected = {Path(archive).name for archive in archives}
        for asset in assets:
            if asset["name"] not in expected:
                command("gh", "release", "delete-asset", "preview", asset["name"], "--yes")
        command("gh", "release", "edit", "preview", "--title", "Preview packages",
                "--notes-file", str(notes), "--target", os.environ["COMMIT"], "--draft")
    else:
        command("gh", "release", "create", "preview", *archives, "--title", "Preview packages",
                "--notes-file", str(notes), "--target", os.environ["COMMIT"], "--draft")


def selected_mods():
    mods = json.loads(os.environ["MODS"])
    if not isinstance(mods, list) or not mods or not all(
        isinstance(mod, dict) and isinstance(mod.get("name"), str)
        and re.fullmatch(r"[A-Za-z0-9][A-Za-z0-9_-]*", mod["name"])
        and isinstance(mod.get("version"), str) and re.fullmatch(VERSION, mod["version"])
        for mod in mods
    ):
        raise ValueError("MODS must contain mod names and valid versions.")
    return mods


def validated_build():
    build = os.environ["ONI_BUILD"]
    if not re.fullmatch(r"[0-9]+", build):
        raise ValueError("ONI build metadata is invalid.")
    return build


def package_archive(name, version, build):
    archive = Path(os.environ["RUNNER_TEMP"]) / "package" / f"{name}-{build}-{version}.zip"
    if not archive.is_file() or not archive.stat().st_size:
        raise ValueError(f"Package for '{name}' version '{version}' is missing.")
    return archive


def package():
    build = validated_build()
    directory = Path(os.environ["RUNNER_TEMP"]) / "package"
    for mod in selected_mods():
        name, version = mod["name"], mod["version"]
        subprocess.run(["python3", "scripts/package.py", name, version, str(directory)], check=True)
        package_archive(name, version, build)


def test_mods():
    for mod in selected_mods():
        for project in sorted(WORKSPACE.glob(f"tests/{mod['name']}*.Tests/*.csproj")):
            subprocess.run(["dotnet", "test", str(project), "-c", "Release"], check=True)


def oni_build():
    path = Path(os.environ["RUNNER_TEMP"]) / "oni-build.txt"
    assembly = Path(os.environ["ONI_MANAGED_DIR"]) / "Assembly-CSharp.dll"
    subprocess.run(["dotnet", "run", "--project", "scripts/OniBuildInfo/OniBuildInfo.csproj",
                    "--", str(assembly), str(path)], check=True)
    build = path.read_text(encoding="utf-8").strip()
    if not re.fullmatch(r"[0-9]+", build):
        raise ValueError("Unable to determine the ONI build number.")
    output(build=build)


def run(actions):
    try:
        if len(sys.argv) != 2 or sys.argv[1] not in actions:
            raise ValueError(f"Usage: {Path(sys.argv[0]).name} {{{'|'.join(actions)}}}")
        actions[sys.argv[1]]()
    except (ValueError, KeyError, OSError, subprocess.CalledProcessError, zipfile.BadZipFile) as error:
        print(f"::error::{error}", file=sys.stderr)
        sys.exit(1)


if __name__ == "__main__":
    run({"prepare": prepare, "draft": draft, "publish": publish,
         "package": package, "test": test_mods, "oni-build": oni_build,
         "prepare-preview": prepare_preview, "preview": preview})
