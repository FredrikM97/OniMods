import importlib
from datetime import datetime, timezone
from io import StringIO
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import unittest
from unittest import mock
import zipfile


ROOT = Path(__file__).resolve().parents[2]
SCRIPT = ROOT / ".github/scripts/release/release.py"
with mock.patch.dict(os.environ, {"GITHUB_WORKSPACE": str(ROOT)}), \
     mock.patch.object(sys, "path", [str(SCRIPT.parent), *sys.path]):
    release = importlib.import_module("release")
    workshop = importlib.import_module("workshop")


class ReleaseTests(unittest.TestCase):
    def setUp(self):
        self.output_capture = StringIO()
        self.stdout_patch = mock.patch("sys.stdout", self.output_capture)
        self.stdout_patch.start()
        self.addCleanup(self.stdout_patch.stop)
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name)
        self.workspace = self.root / "workspace"
        self.workspace.mkdir()
        self.runner = self.root / "runner"
        self.runner.mkdir()
        self.metadata = self.root / "metadata.json"
        self.metadata.write_text('{"workshopIds":{"Alpha":"12345","Beta":"n/a"}}')
        self.output = self.root / "output"
        self.environment = mock.patch.dict(os.environ, {
            "GITHUB_WORKSPACE": str(self.workspace), "GITHUB_OUTPUT": str(self.output),
            "RUNNER_TEMP": str(self.runner),
            "EVENT_NAME": "workflow_dispatch", "RELEASE_INPUTS": '{"action":"publish_all"}',
            "GITHUB_SHA": "HEAD", "RELEASE_TAG": "", "REPOSITORY": "example/repo",
            "ONI_BUILD": "123", "TAG": "v2026.11.30.164500",
            "MOD": "Alpha", "VERSION": "v1", "COMMIT": "HEAD",
        })
        self.environment.start()
        self.addCleanup(self.environment.stop)
        self.workspace_patch = mock.patch.object(release, "WORKSPACE", self.workspace)
        self.workspace_patch.start()
        self.addCleanup(self.workspace_patch.stop)
        self.workshop_workspace_patch = mock.patch.object(workshop, "WORKSPACE", self.workspace)
        self.workshop_workspace_patch.start()
        self.addCleanup(self.workshop_workspace_patch.stop)
        self.root_patch = mock.patch.object(release, "SCRIPT_ROOT", self.root)
        self.root_patch.start()
        self.addCleanup(self.root_patch.stop)
        self.clock_patch = mock.patch.object(release, "datetime", wraps=datetime)
        clock = self.clock_patch.start()
        clock.now.return_value = datetime(2026, 11, 30, 16, 45, 0, tzinfo=timezone.utc)
        self.addCleanup(self.clock_patch.stop)
        self.real_command = release.command
        self.command_patch = mock.patch.object(release, "command", side_effect=self.command)
        self.command_patch.start()
        self.addCleanup(self.command_patch.stop)
        self.workshop_command_patch = mock.patch.object(workshop, "command", side_effect=self.command)
        self.workshop_command_patch.start()
        self.addCleanup(self.workshop_command_patch.stop)
        self.releases = []
        self.assets = {}
        self.body = ""
        self.draft_state = "missing"
        self.calls = []
        self.git("init", "-q")
        for mod in ("Alpha", "Beta"):
            folder = self.workspace / mod
            folder.mkdir()
            (folder / f"{mod}.csproj").write_text("project\n")
            (folder / "mod.yaml").write_text("metadata\n")
            (folder / "mod_info.yaml").write_text("version: 1.0.0\n")
            (folder / "README.md").write_text("readme\n")
        self.commit("Initial mods")

    def git(self, *args):
        subprocess.run(["git", "-C", str(self.workspace), "-c", "user.name=test",
                        "-c", "user.email=test@example.com", *args], check=True,
                       stdout=subprocess.DEVNULL)

    def commit(self, message):
        self.git("add", "Alpha", "Beta")
        self.git("commit", "-qm", message)

    def change(self, mod, message):
        with (self.workspace / mod / "README.md").open("a") as file:
            file.write(message + "\n")
        self.commit(message)

    def command(self, *args):
        if args[0] == "git":
            return subprocess.run(args, cwd=self.workspace, check=True, text=True,
                                  stdout=subprocess.PIPE).stdout.strip()
        self.calls.append(args)
        if args[:3] == ("gh", "release", "list"):
            releases = [{"tagName": tag, "isDraft": False} for tag in self.releases]
            if self.draft_state != "missing":
                releases.append({"tagName": "unreleased", "isDraft": self.draft_state == "draft"})
            return json.dumps(releases)
        if args[:3] == ("gh", "release", "view"):
            if "body,assets" in args:
                return json.dumps({"body": self.body,
                                   "assets": [{"name": asset} for asset in self.assets.get(args[3], [])]})
            if "assets" in args:
                return json.dumps({"assets": [{"name": asset} for asset in self.assets[args[3]]]})
            return json.dumps({"body": self.body})
        return ""

    def result(self):
        return dict(line.split("=", 1) for line in self.output.read_text().splitlines())

    def package_file(self, mod="Alpha", version="v1", files=None):
        directory = self.runner / "package"
        directory.mkdir(exist_ok=True)
        path = directory / f"{mod}-123-{version}.zip"
        if files is None:
            files = {f"{mod}/{mod}.dll": b"dll", f"{mod}/mod.yaml": b"metadata",
                     f"{mod}/mod_info.yaml": f"version: {version}\n".encode(),
                     f"{mod}/anim/resource.bin": b"resource"}
        with zipfile.ZipFile(path, "w") as archive:
            for name, content in files.items():
                archive.writestr(name, content)
        return path

    def test_preview_includes_all_mods_without_workshop_opt_in(self):
        self.metadata.write_text('{"workshopIds":{}}')
        release.prepare_preview()
        self.assertEqual(json.loads(self.result()["mods"]), [
            {"name": "Alpha", "version": "1.0.0"},
            {"name": "Beta", "version": "1.0.0"},
        ])

    def test_preview_creates_draft_with_all_packages(self):
        archives = [self.package_file(mod) for mod in ("Alpha", "Beta")]
        os.environ["MODS"] = json.dumps([
            {"name": mod, "version": "v1"} for mod in ("Alpha", "Beta")
        ])
        release.preview()
        create = next(call for call in self.calls if call[:3] == ("gh", "release", "create"))
        self.assertEqual(create[3], "preview")
        self.assertIn("--draft", create)
        self.assertNotIn("--latest", create)
        for archive in archives:
            self.assertIn(str(archive), create)
        notes = (self.runner / "preview-notes.md").read_text()
        self.assertIn("**Commit**: HEAD", notes)
        self.assertIn("**ONI build**: 123", notes)

    def test_preview_updates_draft_and_removes_obsolete_assets(self):
        archive = self.package_file()
        os.environ["MODS"] = '[{"name":"Alpha","version":"v1"}]'
        self.assets["preview"] = [archive.name, "Alpha-122-v1.zip", "Removed-123-v1.zip"]
        with mock.patch.object(release, "release_list", return_value=[
            {"tagName": "preview", "isDraft": True}
        ]):
            release.preview()
        upload = next(call for call in self.calls if call[:3] == ("gh", "release", "upload"))
        self.assertEqual(upload, ("gh", "release", "upload", "preview", str(archive), "--clobber"))
        deletions = [call[4] for call in self.calls if call[:3] == ("gh", "release", "delete-asset")]
        self.assertEqual(deletions, ["Alpha-122-v1.zip", "Removed-123-v1.zip"])
        edit = next(call for call in self.calls if call[:3] == ("gh", "release", "edit"))
        self.assertIn("--draft", edit)

    def test_preview_rejects_missing_package_before_changing_release(self):
        self.package_file()
        os.environ["MODS"] = '[{"name":"Alpha","version":"v1"},{"name":"Beta","version":"v1"}]'
        with self.assertRaisesRegex(ValueError, "missing"):
            release.preview()
        self.assertEqual(self.calls, [])

    def test_preview_refuses_to_change_published_release(self):
        self.package_file()
        os.environ["MODS"] = '[{"name":"Alpha","version":"v1"}]'
        with mock.patch.object(release, "release_list", return_value=[
            {"tagName": "preview", "isDraft": False}
        ]), self.assertRaisesRegex(ValueError, "not a draft"):
            release.preview()
        self.assertEqual(self.calls, [])

    def test_prepare_selects_only_mods_with_unreleased_commits(self):
        self.git("tag", "v1.0.0")
        self.releases = ["v1.0.0"]
        self.assets["v1.0.0"] = ["Alpha-123-v2.zip", "Beta-v1.zip"]
        self.change("Alpha", "Alpha change")
        release.prepare()
        mods = json.loads(self.result()["mods"])
        self.assertEqual(self.result()["build"], "true")
        self.assertEqual([(mod["name"], mod["version"], mod["previous_tag"]) for mod in mods],
                         [("Alpha", "v3", "v1.0.0")])
        self.assertEqual([mod["name"] for mod in json.loads(self.result()["workshop_mods"])], ["Alpha"])
        self.git("tag", "v2026.11.30.164500")
        self.releases.insert(0, "v2026.11.30.164500")
        self.assets["v2026.11.30.164500"] = ["Alpha-123-v3.zip"]
        self.output.unlink()
        release.prepare()
        self.assertEqual(json.loads(self.result()["mods"]), [])
        self.assertEqual(json.loads(self.result()["workshop_mods"]), [])
        self.assertEqual(self.result()["build"], "false")

    def test_prepare_selected_and_first_release(self):
        inputs = {"action": "publish_selected", "release_alpha": False, "release_beta": True}
        os.environ["RELEASE_INPUTS"] = json.dumps(inputs, indent=2)
        release.prepare()
        self.assertEqual(self.result()["build"], "true")
        self.assertEqual([(mod["name"], mod["version"]) for mod in json.loads(self.result()["mods"])],
                         [("Beta", "v1")])
        self.assertEqual(json.loads(self.result()["workshop_mods"]), [])
        inputs["release_beta"] = False
        os.environ["RELEASE_INPUTS"] = json.dumps(inputs)
        with self.assertRaisesRegex(ValueError, "Select at least one mod"):
            release.prepare()
        inputs["release_beta"] = "true"
        os.environ["RELEASE_INPUTS"] = json.dumps(inputs)
        with self.assertRaisesRegex(ValueError, "must be boolean"):
            release.prepare()

    def test_release_eligibility_controls_draft_and_publish(self):
        self.metadata.write_text('{"workshopIds":{"Alpha":"12345","Beta":""}}')
        release.prepare()
        self.assertEqual([mod["name"] for mod in json.loads(self.result()["mods"])], ["Alpha"])
        self.output.unlink()
        release.draft()
        notes = (self.workspace / "release-notes.md").read_text()
        self.assertIn("### Alpha", notes)
        self.assertIn("### Beta (Not releasable)\n", notes)
        self.assertNotIn("**Not publishable:**", notes)
        self.assertNotIn("### Alpha (Not releasable)", notes)

        (self.workspace / "shared.txt").write_text("shared\n")
        self.git("add", "shared.txt")
        self.git("commit", "-qm", "Shared change")
        release.draft()
        notes = (self.workspace / "release-notes.md").read_text()
        self.assertLess(notes.index("### Alpha"), notes.index("### Beta (Not releasable)"))
        self.assertLess(notes.index("### Beta (Not releasable)"),
                        notes.index("### Other changes"))

        os.environ["RELEASE_INPUTS"] = '{"action":"publish_selected","release_beta":true}'
        release.prepare()
        self.assertEqual(json.loads(self.result()["mods"]), [])
        self.assertEqual(self.result()["build"], "false")
        self.output.unlink()

        os.environ.update(EVENT_NAME="release", RELEASE_TAG="v2026.11.30.164500")
        self.assets[os.environ["RELEASE_TAG"]] = ["Beta-v1.zip"]
        release.prepare()
        self.assertEqual(json.loads(self.result()["mods"]), [])
        self.assertEqual(json.loads(self.result()["workshop_mods"]), [])

    def test_github_only_opt_in_and_invalid_workshop_id(self):
        release.prepare()
        self.assertEqual([mod["name"] for mod in json.loads(self.result()["mods"])], ["Alpha", "Beta"])
        self.assertEqual([mod["name"] for mod in json.loads(self.result()["workshop_mods"])], ["Alpha"])
        release.draft()
        notes = (self.workspace / "release-notes.md").read_text()
        self.assertIn("### Beta", notes)
        self.assertNotIn("**Not publishable:**", notes)

        self.metadata.write_text('{"workshopIds":{"Alpha":"12345","Beta":"typo"}}')
        with self.assertRaisesRegex(ValueError, "numeric or 'n/a'"):
            release.prepare()

    def test_draft_includes_unpublishable_mod_changes_since_its_last_release(self):
        self.metadata.write_text('{"workshopIds":{"Alpha":"12345"}}')
        self.git("tag", "v1.0.0")
        self.releases = ["v1.0.0"]
        self.assets["v1.0.0"] = ["Alpha-v1.zip", "Beta-v1.zip"]
        self.change("Beta", "Beta change")

        release.draft()
        notes = (self.workspace / "release-notes.md").read_text()
        self.assertIn("### Beta (Not releasable)\n- Beta change", notes)
        self.assertNotIn("Initial mods", notes)
        self.assertNotIn("### Alpha", notes)
        self.assertTrue(any(call[:3] == ("gh", "release", "create") for call in self.calls))

    def test_previous_releases_only_checks_unresolved_mods(self):
        self.assets["v2.0.0"] = ["Alpha-v2.zip"]
        self.assets["v1.0.0"] = ["Alpha-bad.zip", "Beta-v1.zip"]
        releases = [{"tagName": tag, "isDraft": False} for tag in ("v2.0.0", "v1.0.0")]
        self.assertEqual(release.previous_releases(["Alpha", "Beta"], releases),
                         {"Alpha": ("v2.0.0", "v2"), "Beta": ("v1.0.0", "v1")})

    def test_prepare_rejects_tag_collision_and_invalid_assets(self):
        self.git("tag", "v2026.11.30.164500")
        with self.assertRaisesRegex(ValueError, "already exists"):
            release.prepare()
        self.releases = ["v1.0.0"]
        self.assets["v1.0.0"] = ["Alpha-bad.zip"]
        with self.assertRaisesRegex(ValueError, "Unexpected package"):
            release.prepare()
        self.assets["v1.0.0"] = ["Alpha-v1.zip", "Alpha-123-v1.zip"]
        with self.assertRaisesRegex(ValueError, "multiple packages"):
            release.prepare()

    def test_prepare_published_and_legacy_releases(self):
        os.environ.update(EVENT_NAME="release", RELEASE_TAG="v2026.11.30.164500")
        self.assets[os.environ["RELEASE_TAG"]] = ["Beta-123-v4.zip"]
        release.prepare()
        self.assertEqual(self.result()["build"], "false")
        self.assertEqual([(mod["name"], mod["version"]) for mod in json.loads(self.result()["mods"])],
                         [("Beta", "v4")])
        self.assertEqual(json.loads(self.result()["workshop_mods"]), [])
        self.output.unlink()
        os.environ["RELEASE_TAG"] = "Alpha-v1.2.3"
        release.prepare()
        self.assertEqual(json.loads(self.result()["mods"])[0]["version"], "1.2.3")
        self.metadata.write_text('{"workshopIds":{"Alpha":12345}}')
        with self.assertRaisesRegex(ValueError, "valid workshopIds"):
            release.prepare()

    def test_publish_and_draft_use_per_mod_changes(self):
        self.git("tag", "v1.0.0")
        self.releases = ["v1.0.0"]
        self.assets["v1.0.0"] = ["Alpha-v1.zip", "Beta-v1.zip"]
        self.change("Alpha", "Alpha change")
        self.package_file()
        mods = [{"name": "Alpha", "version": "v1", "previous_tag": "v1.0.0"}]
        os.environ["MODS"] = json.dumps(mods)
        release.publish()
        notes = (self.runner / "release-notes.md").read_text()
        self.assertIn("### Alpha\n- Alpha change", notes)
        self.assertNotIn("### Beta", notes)
        create = next(call for call in self.calls if call[:3] == ("gh", "release", "create"))
        self.assertIn(str(self.runner / "package/Alpha-123-v1.zip"), create)
        release.draft()
        draft = (self.workspace / "release-notes.md").read_text()
        self.assertIn("### Alpha\n- Alpha change", draft)
        self.assertNotIn("### Beta", draft)
        self.git("tag", "v1.0.1")
        mods[0]["previous_tag"] = "v1.0.1"
        os.environ["MODS"] = json.dumps(mods)
        with self.assertRaisesRegex(ValueError, "No commits"):
            release.publish()

    def test_no_draft_is_created_without_changes(self):
        self.git("tag", "v1.0.0")
        self.releases = ["v1.0.0"]
        self.assets["v1.0.0"] = ["Alpha-v1.zip", "Beta-v1.zip"]
        release.draft()
        self.assertFalse(any(call[:3] == ("gh", "release", "create") for call in self.calls))
        self.draft_state = "draft"
        release.draft()
        self.assertTrue(any(call[:3] == ("gh", "release", "edit") for call in self.calls))

    def test_draft_groups_mod_tests_without_releasing_test_only_changes(self):
        self.git("tag", "v1.0.0")
        self.releases = ["v1.0.0"]
        self.assets["v1.0.0"] = ["Alpha-v1.zip", "Beta-v1.zip"]
        tests = self.workspace / "tests/Alpha.Tests"
        tests.mkdir(parents=True)
        (tests / "test.txt").write_text("test\n")
        self.git("add", "tests")
        self.git("commit", "-qm", "Alpha tests")

        release.draft()
        draft = (self.workspace / "release-notes.md").read_text()
        self.assertIn("### Alpha\n- Alpha tests", draft)
        self.assertNotIn("### Other changes", draft)
        release.prepare()
        self.assertEqual(self.result()["build"], "false")

        (self.workspace / "shared.txt").write_text("shared\n")
        self.git("add", "shared.txt")
        self.git("commit", "-qm", "Shared change")
        release.draft()
        draft = (self.workspace / "release-notes.md").read_text()
        self.assertIn("### Alpha\n- Alpha tests", draft)
        self.assertIn("### Other changes\n- Shared change", draft)

    def test_oni_build_change_is_released_and_in_each_mod_changelog(self):
        metadata = self.workspace / "metadata.json"
        metadata.write_text('{\n  "oni": {"build": 123},\n  "workshopIds": {}\n}\n')
        self.git("add", "metadata.json")
        self.git("commit", "-qm", "Initial ONI build")
        self.git("tag", "v1.0.0")
        self.releases = ["v1.0.0"]
        self.assets["v1.0.0"] = ["Alpha-v1.zip", "Beta-v1.zip"]
        metadata.write_text('{\n  "oni": {"build": 124},\n  "workshopIds": {}\n}\n')
        (self.workspace / "Alpha/README.md").write_text("Alpha updated\n")
        self.git("add", "metadata.json", "Alpha/README.md")
        self.git("commit", "-qm", "Update ONI build")

        release.prepare()
        mods = json.loads(self.result()["mods"])
        self.assertEqual([mod["name"] for mod in mods], ["Alpha", "Beta"])
        release.draft()
        draft = (self.workspace / "release-notes.md").read_text()
        for mod in ("Alpha", "Beta"):
            self.assertIn(f"### {mod}\n- Update ONI build", draft)

        for mod in mods:
            self.package_file(mod["name"], mod["version"])
        os.environ["MODS"] = json.dumps(mods)
        release.publish()
        notes = (self.runner / "release-notes.md").read_text()
        for mod in ("Alpha", "Beta"):
            note = workshop.workshop_note(notes, mod, os.environ["TAG"], "v2", "example/repo")
            self.assertEqual(note.count("Update ONI build"), 1)

        self.git("tag", "v1.0.1")
        self.releases.insert(0, "v1.0.1")
        self.assets["v1.0.1"] = ["Alpha-v2.zip"]
        self.output.unlink()
        release.prepare()
        self.assertEqual([mod["name"] for mod in json.loads(self.result()["mods"])], ["Beta"])
        release.draft()
        draft = (self.workspace / "release-notes.md").read_text()
        self.assertNotIn("### Alpha", draft)
        self.assertIn("### Beta\n- Update ONI build", draft)

    def test_other_metadata_changes_do_not_release_mods(self):
        metadata = self.workspace / "metadata.json"
        metadata.write_text('{\n  "oni": {"build": 123},\n  "workshopIds": {}\n}\n')
        self.git("add", "metadata.json")
        self.git("commit", "-qm", "Initial ONI build")
        self.git("tag", "v1.0.0")
        self.releases = ["v1.0.0"]
        self.assets["v1.0.0"] = ["Alpha-v1.zip", "Beta-v1.zip"]
        metadata.write_text('{\n  "oni": {"build": 123},\n  "workshopIds": {"Alpha": "12345"}\n}\n')
        self.git("add", "metadata.json")
        self.git("commit", "-qm", "Update Workshop ID")

        release.prepare()
        self.assertEqual(self.result()["build"], "false")
        release.draft()
        draft = (self.workspace / "release-notes.md").read_text()
        self.assertNotIn("### Alpha", draft)
        self.assertNotIn("### Beta", draft)
        self.assertIn("### Other changes\n- Update Workshop ID", draft)

    def test_github_errors_do_not_expose_command_output(self):
        result = subprocess.CompletedProcess(["gh"], 1, stdout="private output",
                                             stderr="HTTP 403 private credential")
        with mock.patch.object(release.subprocess, "run", return_value=result):
            with self.assertRaises(ValueError) as error:
                self.real_command("gh", "release", "list")
        self.assertIn("HTTP 403", str(error.exception))
        self.assertNotIn("private", str(error.exception))

    def test_workshop_notes_are_scoped_and_skip_empty_historical_release(self):
        self.body = "## Changelog\n### Alpha\n- Alpha change\n\n### Beta\n- Beta change"
        note = workshop.workshop_note(self.body, "Alpha", "v2026.11.30.164500", "v1", "example/repo")
        self.assertIn("- Alpha change", note)
        self.assertNotIn("Beta change", note)
        self.body = "## Changelog\n### Alpha\nNo commits for Alpha since the previous release."
        with mock.patch.object(workshop, "download_workshop") as download:
            workshop.prepare_workshop()
        download.assert_not_called()
        self.assertFalse(self.output.exists())
        self.body = "## Changelog\n### Beta\n- Beta change"
        with self.assertRaisesRegex(ValueError, "no changelog"):
            workshop.workshop_note(self.body, "Alpha", "v2026.11.30.164500", "v1", "example/repo")

    def test_workshop_notes_handle_legacy_and_long_utf8_text(self):
        self.body = '## Changes\n- Historical "change" and path\\name'
        note = workshop.workshop_note(self.body, "Alpha", "v1.0.0", "v1", "example/repo")
        self.assertIn("Historical 'change' and path/name", note)
        self.body = "## Changelog\n### Alpha\n- Short\n- " + "é" * 600
        note = workshop.workshop_note(self.body, "Alpha", "v2026.11.30.164500", "v1", "example/repo")
        self.assertIn("- Short", note)
        self.assertIn("More changes:", note)
        self.assertNotIn("é", note)

    def test_workshop_extracts_package_and_checks_version(self):
        path = self.package_file()
        workshop.extract_workshop(path, "Alpha", "v1", "v1.0.0")
        self.assertEqual((self.workspace / "workshop-upload/anim/resource.bin").read_bytes(), b"resource")
        path = self.package_file("Alpha", "v2", {
            "Alpha/Alpha.dll": b"dll", "Alpha/mod.yaml": b"metadata",
            "Alpha/mod_info.yaml": b"version: v1\n",
        })
        with self.assertRaisesRegex(ValueError, "version does not match"):
            workshop.extract_workshop(path, "Alpha", "v2", "v1.0.0")

    def test_workshop_rejects_unsafe_missing_and_duplicate_entries(self):
        for files, message in (
            ({"Alpha/../escape": b"bad"}, "unsafe path"),
            ({"unexpected": b"bad"}, "unexpected path"),
            ({"Alpha/Alpha.dll": b"dll"}, "missing or contains an empty"),
        ):
            with self.subTest(message=message):
                path = self.package_file(files=files)
                with self.assertRaisesRegex(ValueError, message):
                    workshop.extract_workshop(path, "Alpha", "v1", "v1.0.0")
        path = self.package_file()
        with zipfile.ZipFile(path, "a") as archive:
            archive.writestr("Alpha/mod.yaml", b"duplicate")
        with self.assertRaisesRegex(ValueError, "duplicate path"):
            workshop.extract_workshop(path, "Alpha", "v1", "v1.0.0")

    def test_workshop_rejects_symbolic_links_and_validates_before_writing(self):
        path = self.package_file(files={
            "Alpha/Alpha.dll": b"dll", "Alpha/mod.yaml": b"metadata",
            "Alpha/mod_info.yaml": b"version: v2\n",
        })
        with self.assertRaisesRegex(ValueError, "version does not match"):
            workshop.extract_workshop(path, "Alpha", "v1", "v1.0.0")
        self.assertFalse((self.workspace / "workshop-upload").exists())
        path = self.package_file()
        destination = self.workspace / "workshop-upload"
        destination.mkdir()
        outside = self.root / "outside"
        outside.mkdir()
        (destination / "anim").symlink_to(outside, target_is_directory=True)
        with self.assertRaisesRegex(ValueError, "symbolic links"):
            workshop.extract_workshop(path, "Alpha", "v1", "v1.0.0")
        self.assertFalse((outside / "resource.bin").exists())

    def test_workshop_retries_transient_download(self):
        path = self.package_file()
        fixture = path.read_bytes()
        path.unlink()
        self.assets["v1.0.0"] = [path.name]
        attempts = []

        def download(*args, **kwargs):
            attempts.append(args)
            if len(attempts) == 1:
                return subprocess.CompletedProcess(args, 1, stderr="HTTP 500 transient failure")
            path.write_bytes(fixture)
            return subprocess.CompletedProcess(args, 0, stderr="")

        with mock.patch.object(workshop.subprocess, "run", side_effect=download), \
             mock.patch.object(workshop.time, "sleep"):
            workshop.download_workshop("Alpha", "v1", "v1.0.0", [path.name])
        self.assertEqual(len(attempts), 2)
        self.assertTrue(path.is_file())
        self.assertEqual((self.workspace / "workshop-upload/anim/resource.bin").read_bytes(), b"resource")

    def test_workshop_requires_one_matching_package(self):
        self.assets["v1.0.0"] = ["Alpha-123-v1.zip", "Alpha-v1.zip"]
        with self.assertRaisesRegex(ValueError, "found 2"):
            workshop.download_workshop("Alpha", "v1", "v1.0.0", self.assets["v1.0.0"])

    def test_workshop_uses_the_release_package(self):
        self.body = "## Changelog\n### Alpha\n- Change"
        self.assets["v2026.11.30.164500"] = ["Alpha-123-v1.zip"]
        with mock.patch.object(workshop, "download_workshop") as download:
            workshop.prepare_workshop()
        download.assert_called_once_with("Alpha", "v1", "v2026.11.30.164500", ["Alpha-123-v1.zip"])
        self.assertIn("note<<", self.output.read_text())
        self.assertIn("- Change", self.output.read_text())

    def test_package_and_test_actions_use_selected_mods(self):
        os.environ["MODS"] = json.dumps([{"name": "Alpha", "version": "v1"}])
        project = self.workspace / "tests/Alpha.Tests/Alpha.Tests.csproj"
        project.parent.mkdir(parents=True)
        project.write_text("project")
        self.package_file()
        with mock.patch.object(release.subprocess, "run") as run:
            release.package()
            release.test_mods()
        self.assertEqual(run.call_args_list[0].args[0][:4],
                         ["python3", "scripts/package.py", "Alpha", "v1"])
        self.assertEqual(run.call_args_list[1].args[0], ["dotnet", "test", str(project), "-c", "Release"])

    def test_oni_build_rejects_invalid_tool_output(self):
        os.environ["ONI_MANAGED_DIR"] = "/game/Managed"
        build_file = self.runner / "oni-build.txt"
        build_file.write_text("invalid\n")
        with mock.patch.object(release.subprocess, "run"):
            with self.assertRaisesRegex(ValueError, "Unable to determine"):
                release.oni_build()

    def test_shared_packaging_preserves_archive_and_development_outputs(self):
        project = self.root / "package-project"
        (project / "scripts").mkdir(parents=True)
        (project / "Alpha").mkdir()
        shutil.copy(ROOT / "scripts/package.py", project / "scripts/package.py")
        shutil.copy(ROOT / "scripts/common.py", project / "scripts/common.py")
        shutil.copy(ROOT / "scripts/package.py", project / "scripts/package.py")
        shutil.copy(ROOT / "THIRD-PARTY-NOTICES.txt", project / "THIRD-PARTY-NOTICES.txt")
        (project / "Alpha/Alpha.csproj").write_text("project\n")
        for name in ("mod.yaml", "mod_info.yaml", "README.md"):
            (project / "Alpha" / name).write_text("metadata\n")
        bin_dir = self.root / "bin"
        bin_dir.mkdir()
        dotnet = bin_dir / "dotnet"
        dotnet.write_text("""#!/usr/bin/env python3
import os
from pathlib import Path
import sys
if os.environ.get("DOTNET_FAIL") == "1":
    sys.exit(1)
if sys.argv[1] == "msbuild":
    print("/game/Managed")
elif sys.argv[1] == "run":
    Path(sys.argv[-1]).write_text("123\\n")
else:
    target = next(arg.split("=", 1)[1] for arg in sys.argv if arg.startswith("-p:ModOutputDir="))
    mod = Path(target).name
    Path(target).mkdir(parents=True, exist_ok=True)
    (Path(target) / f"{mod}.dll").write_text("mod\\n")
    (Path(target) / "mod_info.yaml").write_text("version: v1\\n")
    marker_dir = os.environ.get("DOTNET_MARKERS")
    if marker_dir:
        Path(marker_dir, mod).touch()
        if os.environ.get("DOTNET_REQUIRE_BOTH") == "1":
            for _ in range(100):
                if Path(marker_dir, "Alpha").exists() and Path(marker_dir, "Beta").exists():
                    break
                import time
                time.sleep(0.01)
            else:
                sys.exit(1)
""")
        dotnet.chmod(0o755)
        env = dict(os.environ, PATH=f"{bin_dir}:{os.environ['PATH']}")
        script = str(project / "scripts/package.py")
        output = self.root / "package-output"
        subprocess.run(["python3", script, "Alpha", "v1", str(output)], env=env, check=True)
        self.assertTrue((output / "Alpha-123-v1.zip").is_file())
        with zipfile.ZipFile(output / "Alpha-123-v1.zip") as archive:
            self.assertNotIn("Alpha/README.md", archive.namelist())
        unsafe = self.root / "unsafe"
        (unsafe / "Alpha/anim").mkdir(parents=True)
        (unsafe / "Alpha/anim/Assembly-CSharp.DLL").write_text("game")
        result = subprocess.run(["python3", script, "Alpha", "", str(unsafe)], env=env,
                                text=True, capture_output=True)
        self.assertNotEqual(result.returncode, 0)
        self.assertIn("Unexpected DLL", result.stderr)
        subprocess.run(["python3", script, "Alpha"], env=env, check=True)
        self.assertEqual((project / "dist/Alpha/mod_info.yaml").read_text(), "version: dev\n")
        env["DOTNET_FAIL"] = "1"
        result = subprocess.run(["python3", script, "Alpha"], env=env, capture_output=True)
        self.assertNotEqual(result.returncode, 0)
        self.assertFalse((project / "dist/Alpha").exists())

    def test_default_packages_run_in_parallel(self):
        project = self.root / "package-project"
        (project / "scripts").mkdir(parents=True)
        for mod in ("Alpha", "Beta"):
            (project / mod).mkdir()
            (project / mod / f"{mod}.csproj").write_text("project\n")
            for name in ("mod.yaml", "mod_info.yaml", "README.md"):
                (project / mod / name).write_text("metadata\n")
        shutil.copy(ROOT / "scripts/package.py", project / "scripts/package.py")
        shutil.copy(ROOT / "scripts/common.py", project / "scripts/common.py")
        shutil.copy(ROOT / "scripts/package.py", project / "scripts/package.py")
        shutil.copy(ROOT / "THIRD-PARTY-NOTICES.txt", project / "THIRD-PARTY-NOTICES.txt")
        bin_dir = self.root / "bin"
        bin_dir.mkdir()
        dotnet = bin_dir / "dotnet"
        dotnet.write_text("""#!/usr/bin/env python3
import os
from pathlib import Path
import sys
if sys.argv[1] == "msbuild":
    print("/game/Managed")
elif sys.argv[1] == "run":
    Path(sys.argv[-1]).write_text("123\\n")
else:
    target = next(arg.split("=", 1)[1] for arg in sys.argv if arg.startswith("-p:ModOutputDir="))
    mod = Path(target).name
    Path(target).mkdir(parents=True, exist_ok=True)
    (Path(target) / f"{mod}.dll").write_text("mod\\n")
    (Path(target) / "mod_info.yaml").write_text("version: v1\\n")
    marker_dir = Path(os.environ["DOTNET_MARKERS"])
    Path(marker_dir, mod).touch()
    if mod == "Alpha":
        for _ in range(100):
            if Path(marker_dir, "Beta").exists():
                break
            import time
            time.sleep(0.01)
        else:
            sys.exit(1)
""")
        dotnet.chmod(0o755)
        marker_dir = self.root / "markers"
        marker_dir.mkdir()
        env = dict(os.environ, PATH=f"{bin_dir}:{os.environ['PATH']}",
                   DOTNET_MARKERS=str(marker_dir))
        subprocess.run(
            ["python3", str(project / "scripts/package.py")], env=env, check=True)

        self.assertEqual(
            (project / "dist/Alpha/mod_info.yaml").read_text(),
            "version: dev\n")
        self.assertEqual(
            (project / "dist/Beta/mod_info.yaml").read_text(),
            "version: dev\n")


if __name__ == "__main__":
    unittest.main()
