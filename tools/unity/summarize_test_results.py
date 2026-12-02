"""Summarise a Unity Test Runner NUnit XML file.

Usage: python -I tools/unity/summarize_test_results.py <results.xml> [--messages] [--baseline KNOWN.txt]

Prints the totals and every non-passing test. The optional baseline is a list of
non-passing full names, one per line, with '#' comments. It labels previously
recorded failures without exempting them from validation.
Exit code 1 when any case did not pass, or 2 if the receipt is missing or incomplete.
"""
import argparse
from pathlib import Path
import sys
import xml.etree.ElementTree as ET


def main():
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("results", type=Path)
    parser.add_argument("--messages", action="store_true")
    parser.add_argument("--baseline", type=Path)
    args = parser.parse_args()
    try:
        root = ET.parse(args.results).getroot()
        cases = list(root.iter("test-case"))
        total = int(root.attrib["total"])
        passed = int(root.attrib["passed"])
        if root.tag != "test-run" or total == 0 or total != len(cases):
            raise ValueError(f"expected a completed, nonempty Unity test run (total {total}, found {len(cases)})")
        if passed != sum(case.get("result") == "Passed" for case in cases):
            raise ValueError("passed count does not match individual case results")
        known = set()
        if args.baseline:
            known = {line for line in args.baseline.read_text(encoding="utf-8-sig").splitlines()
                     if line.strip() and not line.lstrip().startswith("#")}
    except (OSError, ET.ParseError, ValueError, KeyError) as error:
        print(f"Could not validate {args.results}: {error}", file=sys.stderr)
        return 2

    print({key: root.get(key) for key in ("total", "passed", "failed", "inconclusive", "skipped")})
    for case in cases:
        if case.get("result") == "Passed":
            continue
        name = case.get("fullname")
        status = "known" if name in known else "new"
        comparison = f" [{status}]" if args.baseline else ""
        print(f"{case.get('result')} {name}{comparison}")
        message = case.find(".//message")
        if args.messages and message is not None:
            print("    ", (message.text or "").strip()[:300].replace("\n", " | "))
    return int(passed != total or root.get("result") != "Passed")


if __name__ == "__main__":
    sys.exit(main())
