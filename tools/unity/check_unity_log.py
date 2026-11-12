"""Scan a Unity -logFile for compile errors, exceptions and known environment noise.

Usage: python -I tools/unity/check_unity_log.py <log> [--strict]

Exit code 0: no compile errors and no unexpected exceptions.
Exit code 1: compile errors (error CSxxxx) or unexpected exceptions were found.
Known environment messages (listed in KNOWN_ENVIRONMENT) are reported separately and do not fail the check,
unless --strict is given.
"""
import re
import sys

KNOWN_ENVIRONMENT = (
    # Windows Application Control blocks Burst's freshly generated JIT DLLs (os error 4551). Not a project error.
    (re.compile(r"Burst compilation.*error code 4551|Unable to load the unmanaged library .*BurstCache.*4551"),
     "Burst JIT DLL blocked by Windows Application Control (error 4551)"),
    (re.compile(r"\[Licensing::Client\] Error: Code 404"), "Unity licensing client 404 in batch mode"),
)
COMPILE = re.compile(r"error CS\d{4}")
EXCEPTION = re.compile(r"^\s*\w[\w.]*Exception\b|Unhandled Exception|NullReferenceException")


def main(argv):
    if len(argv) < 2:
        print(__doc__)
        return 2
    strict = "--strict" in argv
    compile_errors, exceptions, environment = [], [], {}
    with open(argv[1], encoding="utf-8", errors="replace") as handle:
        for number, line in enumerate(handle, 1):
            known = next((label for pattern, label in KNOWN_ENVIRONMENT if pattern.search(line)), None)
            if known:
                environment[known] = environment.get(known, 0) + 1
            elif COMPILE.search(line):
                compile_errors.append((number, line.strip()[:200]))
            elif EXCEPTION.search(line):
                exceptions.append((number, line.strip()[:200]))
    print(f"compile errors: {len(compile_errors)}")
    for number, text in compile_errors[:10]:
        print(f"  {number}: {text}")
    print(f"unexpected exceptions: {len(exceptions)}")
    for number, text in exceptions[:10]:
        print(f"  {number}: {text}")
    for label, count in environment.items():
        print(f"environment: {label} x{count}")
    failed = bool(compile_errors or exceptions or (strict and environment))
    print("RESULT:", "FAIL" if failed else "OK")
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
