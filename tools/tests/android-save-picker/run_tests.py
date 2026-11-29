#!/usr/bin/env python3
"""Compile the production picker against small Android adapters and run JVM regressions."""
import argparse
import os
from pathlib import Path
import shutil
import subprocess
import tempfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
SOURCE = ROOT / "Assets/Plugins/Android/AevarethSavePicker.androidlib/src/main/java/com/aevareth/savepicker/SavePickerActivity.java"


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source", type=Path, default=SOURCE, help="Alternate production source for regression comparison")
    args = parser.parse_args()
    java = shutil.which("java")
    if not java and os.environ.get("JAVA_HOME"):
        candidate = Path(os.environ["JAVA_HOME"]) / "bin/java"
        if candidate.is_file():
            java = str(candidate)
    if not java:
        candidates = sorted(Path("/usr/lib/jvm").glob("*/bin/java"))
        java = str(candidates[-1]) if candidates else None
    if not java:
        raise SystemExit("A JDK 17 or newer with the jdk.compiler module is required.")
    with tempfile.TemporaryDirectory(prefix="aevareth-picker-jvm-") as output:
        # The compiler module works even in a configured runtime without a javac launcher.
        subprocess.run([java, "-m", "jdk.compiler/com.sun.tools.javac.Main",
                        "-d", output, str(args.source),
                        *[str(path) for path in sorted((HERE / "src").rglob("*.java"))]], check=True)
        return subprocess.run([java, "-cp", output, "com.aevareth.savepicker.PickerChecks"], timeout=45).returncode


if __name__ == "__main__":
    raise SystemExit(main())
