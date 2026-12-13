import os
from pathlib import Path
import subprocess
import tempfile
import unittest


ROOT = Path(__file__).resolve().parents[2]
CHECK_SCRIPT = ROOT / ".github/scripts/check.sh"


class CheckScriptTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name)
        (self.root / ".github/scripts").mkdir(parents=True)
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
        (self.root / ".github/scripts/check.sh").write_bytes(CHECK_SCRIPT.read_bytes())
        self.bin = self.root / "bin"
        self.bin.mkdir()
        self.log = self.root / "dotnet.log"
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
""")
        fake_dotnet.chmod(0o755)

    def run_check(self, changed_paths, require_both=False):
        changed_file = self.root / "changed-paths"
        changed_file.write_bytes(b"".join(
            path.encode() + b"\0" for path in changed_paths))
        env = os.environ.copy()
        env.update({
            "PATH": f"{self.bin}:{env['PATH']}",
            "DOTNET_LOG": str(self.log),
            "DOTNET_MARKERS": str(self.markers),
            "DOTNET_REQUIRE_BOTH": str(require_both).lower(),
            "ONI_CHECK_SKIP_SELF_TESTS": "true",
        })
        subprocess.run(
            ["bash", str(self.root / ".github/scripts/check.sh"),
             "--without-game", "--changed-paths-file", str(changed_file)],
            cwd=self.root, env=env, check=True)
        return self.log.read_text().splitlines()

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


if __name__ == "__main__":
    unittest.main()
