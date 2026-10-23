# Android release 1.0.1

This local build includes the [RPG Home hub](rpg-home-hub.md), shared navigation and Sanctuary tab.

Local artifact: `Builds/Android/Aevareth-1.0.1-home-hub-arm64.apk` (746,164,999 bytes).
SHA-256: `481407323dd3690800ee0720dad7ed9b667173b644b864f60bbf202696df6540`.
The APK and `Builds/Android/SHA256SUMS-home-hub.txt` are local artifacts, excluded from Git source history.

## Configuration

- Unity 6000.5.6f1; non-development IL2CPP, ARM64 only.
- Package `com.curib123.aevarethmonster`, version 1.0.1, version code 2.
- Android 8.0/API 26 minimum; target API 36.
- Portrait orientation; all seven authored game scenes, Bootstrap first.
- Graphics APIs: Vulkan, OpenGLES3.
- One APK, with no expansion file; signed with a retained RSA 4096-bit release key.

## Validation

The isolated Android build succeeded with zero errors and 971 warnings in 1784.95 seconds of the BuildPipeline step. Setup/import time is recorded separately in `run.json`. APK signature verification, certificate matching, ZIP CRC, version/package/ABI/portrait checks, exclusion of test and Editor assemblies, zipalign and every native ELF load segment's 16 KB alignment passed. IL2CPP metadata also confirms the new HomeHubScreen is included.

All 20 changed game assets match the validated build candidate. The protection audit passed for 1,444 files, including all 1,278 canonical monster files; the feature changes no monster or associated Data files. Packages remain unchanged. Feature commit `af3a606` was integrated as `bb1ac83`, preserving `93a2172`; all 211 concurrent metadata changes have identical effective import settings because their added platform overrides are disabled. Unity's target-build serialization changes in three disposable rendering assets were reviewed and excluded from source.

The final focused Home/navigation/recovery PlayMode run passed 8/8; full EditMode passed 1,071/1,074 with three matching baseline failures. The [Home delivery record](rpg-home-hub.md) describes the initial native run, corrected failures and remaining capture/rune test limitations. All 35 tooling tests, 12 prefab checks and the merged structure audit passed. Most build warnings concern existing package shaders; CS0108 for the unchanged AevarethSettingsPanel.DestroyObject helper is also present in the feature baseline source.

No physical Android device was connected. Installation/launch, touch, pause/resume, GPU performance, memory/thermals, cold load and speaker playback are not validated on Android.

Evidence: `Logs/AndroidRelease/2026-10-23/home-hub-v1/` and `Logs/HomeHub/2026-10-23/`, including build/run receipts, Editor log, APK metadata/signature/alignment reports, input comparisons and checksums. Logs are local and ignored by Git.

## Previous release

The [published 1.0.0 release](https://github.com/curib123/aevareth_monster/releases/tag/v1.0.0) and local `Builds/Android/Aevareth-1.0.0-arm64.apk` remain available. Its SHA-256 is `4ccef23fa47fd73d176d82a724ab3c6d22b1793be1c4a163c7d3dda0878e42a9`; it uses the same retained signing certificate as 1.0.1.

## Reproduce

Sync `Assets`, `Packages` and `ProjectSettings` into an isolated project copy using the same Unity version. Set only that copy's company/product to `CodexValidation` / `AevarethExplorationValidated`. Close that copy before running the command below. The runner refuses the source project and any open candidate, uses the explicit `AndroidReleaseBuild.Build` entry point, and restores the candidate's original ProjectSettings after Unity exits. It never invokes scene builders or loads player saves.

```powershell
./tools/build-android.ps1 `
  -ValidationProject 'C:/path/to/isolated-copy' `
  -OutputApk 'C:/path/to/output/Aevareth-1.0.1-arm64.apk' `
  -EvidenceDirectory 'C:/path/to/new-evidence-directory' `
  -Version '1.0.1' -VersionCode 2
```

The default Unity path is the installed 6000.5.6f1 editor; override `-UnityExecutable` when necessary. Android SDK 36, NDK, OpenJDK and Android Build Support must be installed. Use fresh output/evidence paths and increment version code for subsequent updates.

## Signing continuity

The signing key is outside the repository at `%LOCALAPPDATA%/Aevareth/Signing/aevareth-release.jks`, alias `aevareth-release`. Its random password is stored alongside it in `aevareth-release.password.dpapi`, encrypted for the current Windows user. The directory is restricted to that user. No key or password is committed, uploaded or logged; the password is supplied through process environment variables and cleared afterward.

Certificate SHA-256: `7fe2b9cf6560807cae2024d2118c22a345ac22ef1e2d0c62e61052ca2784aeb3`.

Preserve this signing identity for updates. The DPAPI file depends on the Windows user profile; before moving machines, securely export/recover the password under the original profile and keep the original keystore. Generating a replacement key will prevent an in-place update of existing installs. Do not publish the key or its password.
