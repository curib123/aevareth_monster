# Android save-picker source checks

From the repository root, with Python 3 and a JDK 17 or newer:

```sh
python tools/tests/android-save-picker/run_tests.py
```

The runner finds `java` on PATH, in `JAVA_HOME`, or in `/usr/lib/jvm`. It compiles
the actual `SavePickerActivity.java` together with the small Android/Unity host
adapters in `src`, then runs `com.aevareth.savepicker.PickerChecks`. The compiler
invocation uses the JDK module directly, so a separate `javac` launcher is not
required:

```text
java -m jdk.compiler/com.sun.tools.javac.Main -d <temporary-classes> <production-source> <host-sources>
java -cp <temporary-classes> com.aevareth.savepicker.PickerChecks
```

No third-party packages, Android SDK, Gradle build, Unity project import or
network access are used. Compiled classes and test documents live in temporary
directories and are removed after the checks.

The seven scenarios cover byte-preserving import/export, the explicit shared
cache-directory contract, a slow provider open/read without blocking the main
callback queue, cancellation during open/read, oversize and failed-import
cleanup, failed Unity delivery, duplicate results, main-thread completion,
rotation while waiting for SAF versus rotation during copying, and a completed
copy queued behind Activity destruction. The current result is 75 assertions,
zero failed scenarios.

For a before/after comparison, `--source /path/to/SavePickerActivity.java`
compiles a historical source file against the same expectations. Compatibility
methods retained in the adapters permit the earlier synchronous implementation
to compile; they are not another picker implementation.

These are JVM source regressions with adapted Android lifecycle, document
descriptors and Unity delivery. They establish the code's threading, ownership
and completion decisions. They do not establish actual Android framework or
provider behavior, SAF UI behavior, JNI/IL2CPP packaging, device performance or
an ANR measurement. Android APK compilation and on-device checks remain separate
gates. See the companion [C# bridge checks](../save-picker-domain/README.md).
