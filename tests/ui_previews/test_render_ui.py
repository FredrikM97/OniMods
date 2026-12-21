import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "scripts"))
from render_ui import publish_previews


class PublishPreviewsTests(unittest.TestCase):
    def test_removes_obsolete_images_but_keeps_unrelated_files(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            source, destination = root / "new", root / "old"
            source.mkdir()
            destination.mkdir()
            (source / "current.svg").write_text("new", encoding="utf-8")
            for name in ("current.svg", "current.png", "obsolete.svg", "obsolete.png", "notes.txt"):
                (destination / name).write_text("old", encoding="utf-8")

            publish_previews(source, destination)

            self.assertEqual({"current.svg", "notes.txt"}, {path.name for path in destination.iterdir()})
            self.assertEqual("new", (destination / "current.svg").read_text(encoding="utf-8"))

    def test_missing_output_does_not_remove_previous_previews(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            source, destination = root / "new", root / "old"
            source.mkdir()
            destination.mkdir()
            (destination / "previous.svg").write_text("old", encoding="utf-8")

            with self.assertRaises(RuntimeError):
                publish_previews(source, destination)

            self.assertTrue((destination / "previous.svg").is_file())
