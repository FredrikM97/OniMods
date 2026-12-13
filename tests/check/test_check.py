import os
from pathlib import Path
import subprocess
import tempfile
import unittest


ROOT = Path(__file__).resolve().parents[2]
CHECK_SCRIPT = ROOT / ".github/scripts/check.sh"
PRE_COMMIT_HOOK = ROOT / ".devcontainer/hooks/pre-commit"


class CheckScriptTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name)
        (self.root / ".github/scripts").mkdir(parents=True)
        (self.root / ".github/scripts/oni_references.py").write_text("exit(0)\n")
        (self.root / "tests/release").mkdir(parents=True)
        (self.root / "tests/release/test_dummy.py").write_text(
            "import unittest\n"
            "class DummyTests(unittest.TestCase):\n"
            "    def test_dummy(self):\n"
            "        pass\n")
        (self.root / "tests/oni-references").mkdir(parents=True)
        (self.root / "tests/oni-references/check.sh").write_text("#!/usr/bin/env bash\nexit 0\n")
        (self.root / "scripts/OniBuildInfo").mkdir(parents=True)
        (self.root / "scripts/OniBuildInfo/OniBuildInfo.csproj").write_text("project\n")
        (self.root / "scripts/package.sh").write_text(
            "#!/usr/bin/env bash\n"
            "printf '%s\\n' \"$*\" >> \"$PACKAGE_LOG\"\n")
        (self.root / "scripts/package.sh").chmod(0o755)
        (self.root / "ONIMods.sln").write_text("solution\n")
        (self.root / ".github/scripts/check.sh").write_bytes(CHECK_SCRIPT.read_bytes())
        self.bin = self.root / "bin"
        self.bin.mkdir()
        self.log = self.root / "dotnet.log"
        self.package_log = self.root / "package.log"
        self.markers = self.root / "markers"
        self.markers.mkdir()
        fake_dotnet = self.bin / "dotnet"
        fake_dotnet.write_text(
            """#!/usr/bin/env bash
set -euo pipefail
printf '%s\\n' "$*" >> "$DOTNET_LOG"
if [[ "$1" == test ]]; then
    project=$2
    name=$(basename "$(dirname "$project")")
    touch "$DOTNET_MARKERS/$name"
    if [[ "${DOTNET_REQUIRE_BOTH:-false}" == true ]]; then
        for _ in $(seq 1 100); do
            if [[ -f "$DOTNET_MARKERS/Alpha.Tests" &&
                  -f "$DOTNET_MARKERS/Beta.Tests" ]]; then
                exit 0
            fi
            sleep 0.01
        done
        exit 1
    fi
fi
if [[ "$1" == sln ]]; then
    find "$FAKE_ROOT" -name '*.csproj' -print
fi
""")
        fake_dotnet.chmod(0o755)

    def run_check(self, changed_paths, require_both=False, with_game=False):
        changed_file = self.root / "changed-paths"
        changed_file.write_bytes(b"".join(
            path.encode() + b"\0" for path in changed_paths))
        env = os.environ.copy()
        env.update({
            "PATH": f"{self.bin}:{env['PATH']}",
            "DOTNET_LOG": str(self.log),
            "DOTNET_MARKERS": str(self.markers),
            "DOTNET_REQUIRE_BOTH": str(require_both).lower(),
            "FAKE_ROOT": str(self.root),
            "PACKAGE_LOG": str(self.package_log),
        })
        args = ["bash", str(self.root / ".github/scripts/check.sh")]
        if not with_game:
            args.append("--without-game")
        args.extend(["--changed-paths-file", str(changed_file)])
        subprocess.run(
            args,
            cwd=self.root, env=env, check=True)
        return self.log.read_text().splitlines() if self.log.exists() else []

    def create_test_project(self, mod):
        project = self.root / f"tests/{mod}.Tests/{mod}.Tests.csproj"
        project.parent.mkdir(parents=True)
        project.write_text("project\n")
        mod_project = self.root / f"{mod}/{mod}.csproj"
        mod_project.parent.mkdir(parents=True)
        mod_project.write_text("project\n")

    def test_changed_mod_runs_only_its_test_project(self):
        self.create_test_project("Alpha")
        self.create_test_project("Beta")

        calls = self.run_check(["Alpha/Alpha.csproj"])

        test_calls = [call for call in calls if call.startswith("test ")]
        self.assertEqual(1, len(test_calls))
        self.assertIn("Alpha.Tests.csproj", test_calls[0])
        self.assertNotIn("Beta.Tests.csproj", test_calls[0])

    def test_test_projects_run_in_parallel(self):
        self.create_test_project("Alpha")
        self.create_test_project("Beta")

        calls = self.run_check(
            ["Alpha/Alpha.csproj", "Beta/Beta.csproj"], require_both=True)

        test_calls = [call for call in calls if call.startswith("test ")]
        self.assertEqual(2, len(test_calls))
        self.assertTrue(any("Alpha.Tests.csproj" in call for call in test_calls))
        self.assertTrue(any("Beta.Tests.csproj" in call for call in test_calls))

    def test_agent_change_runs_no_mod_checks(self):
        self.create_test_project("Alpha")

        calls = self.run_check(["AGENTS.md"], with_game=True)

        self.assertFalse(any(call.startswith("test ") for call in calls))
        self.assertFalse(any(call.startswith("format ") for call in calls))
        self.assertFalse(self.package_log.exists())

    def test_empty_staged_path_file_runs_no_checks(self):
        self.create_test_project("Alpha")

        calls = self.run_check([], with_game=True)

        self.assertFalse(any(call.startswith("test ") for call in calls))
        self.assertFalse(any(call.startswith("format ") for call in calls))
        self.assertFalse(self.package_log.exists())

    def test_test_only_change_does_not_package_mod(self):
        self.create_test_project("Alpha")

        calls = self.run_check(
            ["tests/Alpha.Tests/Alpha.Tests.csproj"], with_game=True)

        test_calls = [call for call in calls if call.startswith("test ")]
        self.assertEqual(1, len(test_calls))
        self.assertFalse(self.package_log.exists())

    def test_changed_mod_packages_only_that_mod(self):
        self.create_test_project("Alpha")
        self.create_test_project("Beta")

        self.run_check(["Alpha/Alpha.csproj"], with_game=True)

        packages = self.package_log.read_text().splitlines()
        self.assertEqual(1, len(packages))
        self.assertTrue(packages[0].startswith("Alpha "))
        self.assertNotIn("Beta", packages[0])


class PreCommitHookTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name)
        (self.root / ".devcontainer/hooks").mkdir(parents=True)
        (self.root / ".github/scripts").mkdir(parents=True)
        (self.root / ".devcontainer/hooks/pre-commit").write_bytes(
            PRE_COMMIT_HOOK.read_bytes())
        (self.root / ".github/scripts/check.sh").write_text(
            "#!/usr/bin/env bash\nexit 0\n")
        (self.root / "ONIMods.sln").write_text("solution\n")
        self.bin = self.root / "bin"
        self.bin.mkdir()
        self.log = self.root / "dotnet.log"
        fake_dotnet = self.bin / "dotnet"
        fake_dotnet.write_text(
            """#!/usr/bin/env bash
set -euo pipefail
printf '%s\\n' "$*" >> "$DOTNET_LOG"
""")
        fake_dotnet.chmod(0o755)
        subprocess.run(["git", "init", "-q"], cwd=self.root, check=True)
        subprocess.run(
            ["git", "-C", str(self.root), "config", "user.name", "test"],
            check=True)
        subprocess.run(
            ["git", "-C", str(self.root), "config", "user.email",
             "test@example.com"],
            check=True)

    def test_formats_changed_directories_instead_of_individual_files(self):
        source = self.root / "Mod/Source"
        source.mkdir(parents=True)
        (source / "First.cs").write_text("first\n")
        (source / "Second.cs").write_text("second\n")
        (self.root / "Mod/Other.cs").write_text("other\n")
        subprocess.run(
            ["git", "-C", str(self.root), "add", "Mod"],
            check=True)
        subprocess.run(
            ["git", "-C", str(self.root), "add",
             ".github/scripts/check.sh", "ONIMods.sln"],
            check=True)

        env = os.environ.copy()
        env.update({
            "PATH": f"{self.bin}:{env['PATH']}",
            "DOTNET_LOG": str(self.log),
        })
        subprocess.run(
            ["bash", str(self.root / ".devcontainer/hooks/pre-commit")],
            cwd=self.root, env=env, check=True)

        calls = self.log.read_text().splitlines()
        self.assertEqual(1, len(calls))
        self.assertIn("--include", calls[0])
        self.assertIn("Mod", calls[0])
        self.assertIn("Mod/Source", calls[0])
        self.assertNotIn("--include Mod/Source/First.cs", calls[0])
        self.assertNotIn("--include Mod/Source/Second.cs", calls[0])


if __name__ == "__main__":
    unittest.main()
