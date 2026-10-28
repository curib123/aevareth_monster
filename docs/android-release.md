# Android release

<!-- complete-execution-release:begin -->
## Current release 1.0.4, complete execution, 2026-10-28

Local APK: `Builds/Android/Aevareth-1.0.4-complete-execution-arm64.apk`
(**811,372,095 bytes**). SHA-256:
`e68e0006398fdd3045bcd3637f4a8f1b915df3cb7bf3f1487102d2a0d23bd492`.
This contains the saved-file nine-phase implementation described in
[the delivery record](ui-refinement.md#complete-execution-delivery-2026-10-28).
The APK and raw evidence are local, ignored artifacts; no upload or store
publication is claimed.

The actual Unity 6000.5.6f1 BuildPipeline invocation **Succeeded**, process exit
**0**, **0 BuildReport errors / 0 BuildReport warnings**, in **1,324.12 seconds**.
No Gradle recovery was needed for this version. The report's totalSize is
2,323,925,189 bytes across build output; the independently measured APK size is
811,372,095 bytes. The complete Editor/Gradle diagnostics are retained separately
from the BuildReport summary; zero report warnings is not a claim that every
external tool emits no diagnostic notices. Earlier failed/recovered 1.0.3
receipts below remain historical and have not been rewritten.

Independent artifact checks passed using the installed Android SDK tools and
binary inspection: package `com.curib123.aevarethmonster`, version **1.0.4 / code
5**, min SDK **26**, target SDK **36**, IL2CPP **arm64-v8a only**, portrait,
non-debuggable, ZIP integrity, apksigner signature verification, zipalign 16 KB
page alignment and every native library's ELF load-segment alignment. The
retained certificate SHA-256 is
`7fe2b9cf6560807cae2024d2118c22a345ac22ef1e2d0c62e61052ca2784aeb3`.
Signing inputs remain outside the repository; the runner verifies continuity
before building and clears the password environment before BuildPipeline.

Build/test isolation: the existing disposable validation project supplied the
verified source and all seven unchanged scene entries, Bootstrap first. Its
validation company/product identity was restored after build exit. Unity also
removed the RenderingDebuggerRuntimeResources reference from the disposable URP
asset's runtime list during the release build. That one-line generated delta was
preserved and the validation asset restored from protected main; its metadata
was unchanged. The APK retains normal release stripping. Main's settings,
packages, player saves and unsaved Editor work were not used for build setup. All 1,278 canonical monster files and retained original metadata remain
preserved. Native validation covers 1,644 logical Editor cases and 205 logical
gameplay cases with passing latest results across full/focused runs; Python
checks passed 79/79. See the delivery record for the original broad failures,
fixture corrections and evidence limits.

Evidence: `Logs/CompleteExecution/2026-10-28/android-release/` contains actual
`run.json`, `build.json`, `editor.log`, `apk-verification.json`, signature,
alignment, manifest and badging reports. The checksum file is
`Builds/Android/SHA256SUMS-complete-execution.txt`. Reproduce with
`tools/build-android.ps1`, the closed existing validation project, retained
signing identity, **fresh output/evidence paths**, `-Version '1.0.4'` and
`-VersionCode 5`.

Physical installation/upgrade, device touch behavior, FPS, thermals, memory,
subjective audio and human full-campaign pacing were not tested. The 151-second
cold Editor World Map load in an earlier native run is retained as host-readiness
evidence, not Android device performance certification.
<!-- complete-execution-release:end -->

<!-- audit-fixes-delivery:begin -->
## Previous release 1.0.3 — audit fixes, 2026-10-27

Local APK: `Builds/Android/Aevareth-1.0.3-audit-fixes-arm64.apk` (**797,564,627 bytes**). SHA-256: `f22bf9e1047c57e495401bdf7a7686d90fb72e9eabe3ef06332d351cc0ff6ebf`. This verified local artifact contains the saved-file audit fixes described in [the current audit delivery](gameplay-story-audit.md#current-delivery--audit-fixes-and-android-103-2026-10-27); APK upload or store publication is outside this local verification.

Package `com.curib123.aevarethmonster`, version **1.0.3**, version code **4**; non-development `IL2CPP`, `arm64-v8a`, portrait, minimum API 26, target API 36. The signed APK was produced by the successful final Gradle recovery stage and independently verified; the original Unity invocation remains failed, as detailed below. APK signature/certificate continuity, ZIP CRC, package/version/ABI/orientation, test/Editor assembly exclusion, zipalign and native ELF 16KB load-segment alignment were verified. Final test counts are derived from the actual receipts: EditMode **1,490/1,490**, PlayMode **172/172**, focused four-case **4/4**, restored-input runtime **2/2**, and Python tooling **79/79**; all passed without skips/inconclusive native cases. A fresh **3,672-trial** configured domain matrix has zero stalls/illegal actions, and the native inventory covers **8 scenes / 139 prefabs / 10 maps** with zero problems after the presentation fallback is prepared. These checks do not certify human balance or pacing. Editor/package notices remain informational and packages are preserved.

The original Unity invocation remains **Failed**, with **3 reported errors / 1 warning(s)** and original process exit 1. Its late Gradle `bundleReleaseLocalLintAar` step could not ZIP `data.unity3d`; that failed receipt was not rewritten as successful. A direct retry of `bundleReleaseLocalLintAar` first recorded `BUILD SUCCESSFUL in 36s`. Direct Gradle **assembleRelease** then reused the same Unity native export with a **2048 MiB JVM heap**, returned **exit 0**, and recorded `BUILD SUCCESSFUL in 1m 54s` at `2026-10-26T23:08:47.5801112Z`. Build system: `Unity native export + Gradle assembleRelease recovery`. The verified receipt's buildResult='Succeeded' and buildErrors=0 describe the final Gradle recovery stage, not the original Unity BuildReport. Player native code was reused from the tested export; the later signing-environment hardening is Editor-only and is checked against the actual Editor source compiled with controlled BuildPipeline stubs on success and packaging failure.

The original failed Unity BuildReport records **1 warning occurrences**, retained as **1 distinct messages**: 1 Unity performance-test package metadata rewrite. External package origins: `com.unity.test-framework.performance`. Gradle/Java diagnostics are reported separately as **10 distinct notice lines** (4 Android SDK metadata notices; 3 Gradle/Android plugin deprecation notices; 2 Java compiler/API notices; 1 other Gradle/Java notices) across the retained original/recovery diagnostics. These are not a Gradle warning-occurrence total and are not added to the Unity BuildReport count. The complete diagnostics remain in `Logs/AuditFixes/2026-10-27/android-release/build.json`, `gradle-lint-retry.log`, `gradle-assemble-retry.log` and the adjacent Editor log. Warning/category counts are not suppressed or represented as zero, and successful recovery does not erase the failed Unity report.

The optional Windows audit build was canceled before completion at the user's request to prioritize this APK. No fresh Windows player BuildReport, final Windows player artifact or Windows native startup/smoke test is claimed; the previous Windows evidence stays historical.

Retained certificate SHA-256: `7fe2b9cf6560807cae2024d2118c22a345ac22ef1e2d0c62e61052ca2784aeb3`. Signing inputs stay outside the repository. The runner now refuses missing/unreadable signing inputs, a non-key alias, wrong certificate or verification-process failure before build setup; it never generates a replacement key. The late Editor-only hardening clears inherited signing-password environment values before `BuildPipeline`, with real-source success/failure fixture coverage. Never publish or log the key or its password.

Evidence: `Logs/AuditFixes/2026-10-27/android-release/apk-verification.json`, the preserved failed Unity `build.json` / `run.json`, actual `gradle-recovery.json` / recovery logs, adjacent signature/alignment/manifest reports, the final native/tooling XML/logs, and `final-preservation-candidate-parity.json`. Artifacts and raw evidence are local and ignored by Git. All protected monsters, associated Data and original metadata remain preserved.

Reproduce from a closed disposable validation copy with its validation save identity, using fresh artifact/evidence paths and the retained signing identity:

```powershell
./tools/build-android.ps1 `
  -ValidationProject 'C:/path/to/isolated-copy' `
  -OutputApk 'C:/path/to/output/Aevareth-1.0.3-audit-fixes-arm64.apk' `
  -EvidenceDirectory 'C:/path/to/new-evidence-directory' `
  -Version '1.0.3' -VersionCode 4
```

For this attempt, the original runner failed during late packaging. Recovery ran `assembleRelease` against `C:/Users/studi/aevareth-gameplay-audit-20261026/Library/Bee/Android/Prj/IL2CPP/Gradle` with the recorded 2048 MiB heap, reusing the same native export, then independently verified the resulting signed APK. Preserve the actual original failure and successful recovery receipts separately; a recovered artifact does not turn the original Unity BuildReport into a success.

The active unsaved main Battle scene was protected; the APK was built from saved files and validated code and excludes those unsaved edits. No physical Android device was connected. Installation/upgrade, launch, touch, pause/resume, GPU/device FPS, memory/thermals, subjective audio and human campaign duration remain unverified. These limits also apply despite the passing desktop/native suites and packaging verification.
<!-- audit-fixes-delivery:end -->

## Historical Android release 1.0.1

The original record below is preserved as observed. Its words “current”, “open”, and “remaining” refer to that historical run and do not override the current delivery above.

This local build includes the [RPG Home hub](rpg-home-hub.md), shared navigation and Sanctuary tab.

Local artifact: `Builds/Android/Aevareth-1.0.1-home-hub-arm64.apk` (746,164,999 bytes).
SHA-256: `481407323dd3690800ee0720dad7ed9b667173b644b864f60bbf202696df6540`.
The APK and `Builds/Android/SHA256SUMS-home-hub.txt` are local artifacts, excluded from Git source history.

### Configuration

- Unity 6000.5.6f1; non-development IL2CPP, ARM64 only.
- Package `com.curib123.aevarethmonster`, version 1.0.1, version code 2.
- Android 8.0/API 26 minimum; target API 36.
- Portrait orientation; all seven authored game scenes, Bootstrap first.
- Graphics APIs: Vulkan, OpenGLES3.
- One APK, with no expansion file; signed with a retained RSA 4096-bit release key.

### Validation

The isolated Android build succeeded with zero errors and 971 warnings in 1784.95 seconds of the BuildPipeline step. Setup/import time is recorded separately in `run.json`. APK signature verification, certificate matching, ZIP CRC, version/package/ABI/portrait checks, exclusion of test and Editor assemblies, zipalign and every native ELF load segment's 16 KB alignment passed. IL2CPP metadata also confirms the new HomeHubScreen is included.

All 20 changed game assets match the validated build candidate. The protection audit passed for 1,444 files, including all 1,278 canonical monster files; the feature changes no monster or associated Data files. Packages remain unchanged. Feature commit `af3a606` was integrated as `bb1ac83`, preserving `93a2172`; all 211 concurrent metadata changes have identical effective import settings because their added platform overrides are disabled. Unity's target-build serialization changes in three disposable rendering assets were reviewed and excluded from source.

The final focused Home/navigation/recovery PlayMode run passed 8/8; full EditMode passed 1,071/1,074 with three matching baseline failures. The [Home delivery record](rpg-home-hub.md) describes the initial native run, corrected failures and remaining capture/rune test limitations. All 35 tooling tests, 12 prefab checks and the merged structure audit passed. Most build warnings concern existing package shaders; CS0108 for the unchanged AevarethSettingsPanel.DestroyObject helper is also present in the feature baseline source.

No physical Android device was connected. Installation/launch, touch, pause/resume, GPU performance, memory/thermals, cold load and speaker playback are not validated on Android.

Evidence: `Logs/AndroidRelease/2026-10-23/home-hub-v1/` and `Logs/HomeHub/2026-10-23/`, including build/run receipts, Editor log, APK metadata/signature/alignment reports, input comparisons and checksums. Logs are local and ignored by Git.

### Previous release

The [published 1.0.0 release](https://github.com/curib123/aevareth_monster/releases/tag/v1.0.0) and local `Builds/Android/Aevareth-1.0.0-arm64.apk` remain available. Its SHA-256 is `4ccef23fa47fd73d176d82a724ab3c6d22b1793be1c4a163c7d3dda0878e42a9`; it uses the same retained signing certificate as 1.0.1.

### Reproduce

Sync `Assets`, `Packages` and `ProjectSettings` into an isolated project copy using the same Unity version. Set only that copy's company/product to `CodexValidation` / `AevarethExplorationValidated`. Close that copy before running the command below. The runner refuses the source project and any open candidate, uses the explicit `AndroidReleaseBuild.Build` entry point, and restores the candidate's original ProjectSettings after Unity exits. It never invokes scene builders or loads player saves.

```powershell
./tools/build-android.ps1 `
  -ValidationProject 'C:/path/to/isolated-copy' `
  -OutputApk 'C:/path/to/output/Aevareth-1.0.1-arm64.apk' `
  -EvidenceDirectory 'C:/path/to/new-evidence-directory' `
  -Version '1.0.1' -VersionCode 2
```

The default Unity path is the installed 6000.5.6f1 editor; override `-UnityExecutable` when necessary. Android SDK 36, NDK, OpenJDK and Android Build Support must be installed. Use fresh output/evidence paths and increment version code for subsequent updates.

### Signing continuity

The signing key is outside the repository at `%LOCALAPPDATA%/Aevareth/Signing/aevareth-release.jks`, alias `aevareth-release`. Its random password is stored alongside it in `aevareth-release.password.dpapi`, encrypted for the current Windows user. The directory is restricted to that user. No key or password is committed, uploaded or logged; the password is supplied through process environment variables and cleared afterward.

Certificate SHA-256: `7fe2b9cf6560807cae2024d2118c22a345ac22ef1e2d0c62e61052ca2784aeb3`.

Preserve this signing identity for updates. The DPAPI file depends on the Windows user profile; before moving machines, securely export/recover the password under the original profile and keep the original keystore. Generating a replacement key will prevent an in-place update of existing installs. Do not publish the key or its password.
