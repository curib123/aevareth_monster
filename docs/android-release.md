# Android release 1.0.0

[GitHub release](https://github.com/curib123/aevareth_monster/releases/tag/v1.0.0)

Local artifact: `Builds/Android/Aevareth-1.0.0-arm64.apk` (751,922,395 bytes).
SHA-256: `4ccef23fa47fd73d176d82a724ab3c6d22b1793be1c4a163c7d3dda0878e42a9`.
The APK and `SHA256SUMS.txt` are release assets, excluded from Git source history.

## Configuration

- Unity 6000.5.6f1; non-development IL2CPP, ARM64 only.
- Package `com.curib123.aevarethmonster`, version 1.0.0, version code 1.
- Android 8.0/API 26 minimum; target API 36.
- Portrait orientation; all seven authored game scenes, Bootstrap first.
- Graphics APIs: Vulkan, OpenGLES3.
- One APK, with no expansion file; signed with a retained RSA 4096-bit release key.

## Validation

The isolated Android build succeeded with zero errors and 970 warnings in 2073.4 seconds of the BuildPipeline step. Setup/import time is recorded separately in `run.json`. APK signature verification, certificate matching, ZIP CRC, version/package/ABI/portrait checks, exclusion of test assemblies, zipalign and every native ELF load segment's 16 KB alignment passed.

The 3,884 source/assets from the preceding validation match exactly; that earlier run passed 992 EditMode and 120 standalone Windows tests. No gameplay source changed during Android packaging. No physical Android device was connected. Installation/launch, touch, pause/resume, GPU performance, memory/thermals, cold load and speaker playback are not validated on Android.

Evidence: `Logs/AndroidRelease/2026-10-23/`, including the build/run receipts, Editor log, APK metadata/signature/alignment reports, source comparison, checksums and GitHub upload verification. Logs are local and ignored by Git.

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
