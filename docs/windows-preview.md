# Windows preview, October 22, 2026

[Run Aevareth](../Builds/Windows/2026-10-22-preview-v2/Aevareth.exe), or [extract the complete ZIP](../Builds/Windows/Aevareth-Windows-Preview-2026-10-22.zip) and open `Aevareth.exe`. Keep the data folder and bundled libraries beside it. The ZIP is approximately 635 MiB.

The preview starts in a resizable 540 × 960 portrait window. Continue opens character creation, then companion selection and the world map. Home opens Lanternroot Farm. Skill uses carry between battles; the free farm spring restores every owned companion's HP and known skill uses.

The preview saves under `%USERPROFILE%\AppData\LocalLow\CodexPreview\AevarethTenRealms`. It does not load production saves. Its save identity is verified in the built `app.info`, independently of the build script's report.

## Verified

- Unity 6000.5.6f1, Windows x86_64, Mono, non-development player, all seven authored scenes with Bootstrap first. Build succeeded with zero errors.
- **83/83 tests passed inside a standalone Windows test player**, with zero failures and skips. Coverage includes native uGUI input, startup and saved profiles, ten-world layouts, exploration, capture, combat, farm recovery, depletion, save reloads and failed-write recovery. This adds target-player evidence to the existing 604/604 EditMode and 83/83 Editor PlayMode results.
- The separate playable build launched on Windows 11 build 26200 using Direct3D 11. Hardware Return input visibly advanced from the title to character creation; closing the window exited with code 0. This release smoke check did not save a character.
- The playable package excludes the test runner, NUnit and project test assemblies. The x86_64 executable header, required libraries, compressed Unity data archive, file hashes and ZIP CRCs were checked. The archive contains 196 files, including its manifest and instructions.
- All 2,162 first-party build inputs/package files matched the tested candidate. All 1,416 protected files remain unchanged, including 1,278 canonical monster files and 126 Data files. Unity MCP confirms the user's main Editor is idle on Bootstrap. Builders and tests used the isolated project only.

## Evidence and limits

Evidence is under `Logs/WindowsBuild/2026-10-22/`: `standalone-v1-results.xml`, `preview-v2-build.json`, `preview-launch-v4.json`, `preview-visual-review.json`, `verified-inputs.json` and `package-verification.json`. The playable folder includes `preview-manifest.json` with per-file SHA-256 hashes. The ZIP SHA-256 is `514b731e3e1bcb5ac7f1d6d6e398aa1822c9c79839d3c97e4e3c7297b9eee1e6`.

[Release title](../Logs/WindowsBuild/2026-10-22/preview-launch-v4-title.png), [release character creation after Return](../Logs/WindowsBuild/2026-10-22/preview-launch-v4-character.png), [live standalone battle](../Logs/WindowsBuild/2026-10-22/standalone-live-03.png) and [live exploration](../Logs/WindowsBuild/2026-10-22/standalone-live-02.png) are native window captures. Desktop input needed a hardware scan code; virtual-key-only injection did not advance the title. No production input change was needed.

The build reports 485 warnings from bundled Unity AI inference shaders; details are retained in the build report. Player shutdown also logs a ComputeBuffer disposal reminder. The main Editor's existing Burst DLL-load error 4551 remains; validation/build commands disable Burst compilation. Package versions and OS security settings were preserved. Direct3D 12 is configured alongside Direct3D 11 but was not exercised on this host. Physical devices, subjective audio playback and performance benchmarks remain untested.
