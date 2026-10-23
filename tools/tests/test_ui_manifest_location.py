"""The document generator must follow the docs/ui move without touching assets."""
import json
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import unittest


REPOSITORY = Path(__file__).resolve().parents[2]


class UiManifestLocationTests(unittest.TestCase):
    def test_generation_writes_to_docs_ui_from_another_directory(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            tool = root / "tools/ui-art/build_ui_manifest.py"
            tool.parent.mkdir(parents=True)
            shutil.copyfile(REPOSITORY / "tools/ui-art/build_ui_manifest.py", tool)
            (tool.parent / "manifest.json").write_text(json.dumps({"assets": [], "audio": []}))
            asset = root / "Assets/_Aevareth_Monster_Realm/Art/UI/Generated/owned.txt"
            asset.parent.mkdir(parents=True)
            asset.write_bytes(b"Preserve production inputs\n")
            result = subprocess.run([sys.executable, str(tool)], cwd=temporary, capture_output=True, text=True)
            self.assertEqual(result.returncode, 0, result.stderr)
            self.assertTrue((root / "docs/ui/UI_ASSET_MANIFEST.md").is_file())
            self.assertFalse((root / "UI_ASSET_MANIFEST.md").exists())
            self.assertEqual(asset.read_bytes(), b"Preserve production inputs\n")


if __name__ == "__main__":
    unittest.main()
