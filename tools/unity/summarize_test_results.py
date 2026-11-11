"""Summarise a Unity Test Runner NUnit XML file.

Usage: python -I tools/unity/summarize_test_results.py <results.xml> [--messages]

Prints the totals and every non-passing test. Compare two runs by test name (diff the lists) rather than expecting
an all-green suite: main carries a known baseline of failing tests (see docs/claude-unity-setup.md).
Exit code 1 when any test failed.
"""
import sys
import xml.etree.ElementTree as ET


def main(argv):
    if len(argv) < 2:
        print(__doc__)
        return 2
    root = ET.parse(argv[1]).getroot()
    print({key: root.get(key) for key in ("total", "passed", "failed", "inconclusive", "skipped")})
    for case in root.iter("test-case"):
        if case.get("result") == "Passed":
            continue
        print(case.get("result"), case.get("fullname"))
        message = case.find(".//message")
        if "--messages" in argv and message is not None:
            print("    ", (message.text or "").strip()[:300].replace("\n", " | "))
    return 1 if int(root.get("failed") or 0) else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
