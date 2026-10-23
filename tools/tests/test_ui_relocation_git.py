"""Preservation audits must see both paths even after Git stages a rename."""
import importlib
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest


REPOSITORY = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(REPOSITORY / "tools/ui-art"))


class UiRelocationGitTests(unittest.TestCase):
    def test_staged_rename_reports_deleted_source_and_new_destination(self):
        validation = importlib.import_module("validate_ui_integration")
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            def git(*arguments):
                return subprocess.run(["git", *arguments], cwd=root, check=True,
                                      capture_output=True, text=True)
            git("init", "--quiet")
            source = root / "old.prefab"
            source.write_text("original serialized data\n" * 20)
            git("add", "old.prefab")
            git("-c", "user.name=Fixture", "-c", "user.email=fixture@example.invalid", "commit", "--quiet", "-m", "fixture")
            source.rename(root / "merged.prefab")
            (root / "merged.prefab").write_text("original serialized data\n" * 19 + "changed asset\n")
            git("add", "-A")
            self.assertEqual(set(validation.git_diff_paths(root, "HEAD")), {"old.prefab", "merged.prefab"})
            self.assertEqual(validation.git_diff_paths(root, "HEAD", deleted_only=True), ["old.prefab"])


if __name__ == "__main__":
    unittest.main()
