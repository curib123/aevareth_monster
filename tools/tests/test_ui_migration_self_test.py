"""Keep the existing migration safety self-test runnable on Windows and Unix."""
from pathlib import Path
import subprocess
import sys
import unittest


class UiMigrationSelfTest(unittest.TestCase):
    def test_migration_safety_fixtures_pass_with_native_platform_newlines(self):
        tool = Path(__file__).resolve().parents[1] / "ui-art/migrate_legacy_ui.py"
        result = subprocess.run([sys.executable, str(tool), "--self-test"], capture_output=True, text=True)
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertIn("modified-legacy-byte protection", result.stdout)


if __name__ == "__main__":
    unittest.main()
