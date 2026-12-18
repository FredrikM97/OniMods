import os
from pathlib import Path
import subprocess
import tempfile
import unittest


ROOT = Path(__file__).resolve().parents[2]
CHECK_PYTHON = ROOT / ".github/scripts/check.py"
COMMON_PYTHON = ROOT / "scripts/common.py"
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
        (self.root / "tests/check").mkdir(parents=True)
        (self.root / "tests/check/test_dummy.py").write_text(
            "import unittest\n"
            "class DummyTests(unittest.TestCase):\n"
            "    def test_dummy(self):\n"
            "        pass\n")
        (self.root / "tests/oni-references").mkdir(parents=True)
        (self.root / "tests/oni-references/check.sh").write_text("#!/usr/bin/env bash\nexit 0\n")
        (self.root / "scripts/OniBuildInfo").mkdir(parents=True)
        (self.root / "scripts/OniBuildInfo/OniBuildInfo.csproj").write_text("project\n")
        (self.root / "scripts/package.py").write_text(
            "#!/usr/bin/env python3\n"
            "import os\n"
            "from pathlib import Path\n"
            "import sys\n"
            "import time\n"
            "with open(os.environ['PACKAGE_LOG'], 'a') as file:\n"
            "    file.write(' '.join(sys.argv[1:]) + '\\n')\n"
            "mod = sys.argv[1]\n"
            "Path(os.environ['PACKAGE_MARKERS'], mod).touch()\n"
            "if mod == 'Alpha' and os.environ.get('PACKAGE_REQUIRE_BOTH') == 'true':\n"
            "    for _ in range(100):\n"
            "        if Path(os.environ['PACKAGE_MARKERS'], 'Beta').exists():\n"
            "            break\n"
            "        time.sleep(0.01)\n"
            "    else:\n"
            "        sys.exit(1)\n")
        (self.root / "scripts/package.py").chmod(0o755)
        (self.root / "ONIMods.sln").write_text("solution\n")
        (self.root / ".github/scripts/check.py").write_bytes(CHECK_PYTHON.read_bytes())
        (self.root / "scripts/common.py").write_bytes(COMMON_PYTHON.read_bytes())
        (self.root / ".github/scripts/check.py").write_bytes(CHECK_PYTHON.read_bytes())
        self.bin = self.root / "bin"
        self.bin.mkdir()
        self.log = self.root / "dotnet.log"
        self.package_log = self.root / "package.log"
        self.package_markers = self.root / "package-markers"
        self.package_markers.mkdir()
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
    if [[ -n "${DOTNET_SLN_PROJECTS+x}" ]]; then
        printf '%s' "$DOTNET_SLN_PROJECTS"
    else
        find "$FAKE_ROOT" -name '*.csproj' -printf '%P\\n'
    fi
fi
""")
        fake_dotnet.chmod(0o755)

    def run_check(self, changed_paths, require_both=False, with_game=False,
                  solution_projects=None, check=True,
                  require_both_packages=False, all_tests=False):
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
            "PACKAGE_MARKERS": str(self.package_markers),
            "PACKAGE_REQUIRE_BOTH": str(require_both_packages).lower(),
        })
        if solution_projects is not None:
            env["DOTNET_SLN_PROJECTS"] = solution_projects
        args = ["python3", str(self.root / ".github/scripts/check.py")]
        if not with_game:
            args.append("--without-game")
        if all_tests:
            args.append("--all-tests")
        args.extend(["--changed-paths-file", str(changed_file)])
        result = subprocess.run(
            args,
            cwd=self.root, env=env, check=check)
        if not check:
            return result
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

    def test_shared_test_code_runs_projects_that_link_it(self):
        self.create_test_project("Alpha")
        self.create_test_project("Beta")
        (self.root / "tests/Alpha.Tests/Alpha.Tests.csproj").write_text(
            '<Compile Include="../Shared/UiPreview.cs" />\n')

        calls = self.run_check(["tests/Shared/UiPreview.cs"])

        test_calls = [call for call in calls if call.startswith("test ")]
        self.assertEqual(1, len(test_calls))
        self.assertIn("Alpha.Tests.csproj", test_calls[0])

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

    def test_changed_mod_packages_run_in_parallel(self):
        self.create_test_project("Alpha")
        self.create_test_project("Beta")

        self.run_check(
            ["Alpha/Alpha.csproj", "Beta/Beta.csproj"], with_game=True,
            require_both_packages=True)

        packages = self.package_log.read_text().splitlines()
        self.assertEqual(2, len(packages))
        self.assertTrue(any(line.startswith("Alpha ") for line in packages))
        self.assertTrue(any(line.startswith("Beta ") for line in packages))

    def test_all_mod_packages_run_in_parallel(self):
        self.create_test_project("Alpha")
        self.create_test_project("Beta")

        self.run_check(
            [], with_game=True, all_tests=True,
            require_both_packages=True)

        packages = self.package_log.read_text().splitlines()
        self.assertEqual(2, len(packages))
        self.assertTrue(any(line.startswith("Alpha ") for line in packages))
        self.assertTrue(any(line.startswith("Beta ") for line in packages))

    def test_solution_check_rejects_missing_project(self):
        self.create_test_project("Alpha")

        result = self.run_check(
            ["ONIMods.sln"], with_game=True, solution_projects="",
            check=False)

        self.assertNotEqual(0, result.returncode)


class PreCommitHookTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name)
        (self.root / ".devcontainer/hooks").mkdir(parents=True)
        (self.root / ".github/scripts").mkdir(parents=True)
        (self.root / ".devcontainer/hooks/pre-commit").write_bytes(
            PRE_COMMIT_HOOK.read_bytes())
        (self.root / ".github/scripts/check.py").write_text(
            "#!/usr/bin/env python3\n")
        (self.root / "scripts").mkdir(parents=True)
        (self.root / "scripts/common.py").write_bytes(COMMON_PYTHON.read_bytes())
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
             ".github/scripts/check.py", "ONIMods.sln"],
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
