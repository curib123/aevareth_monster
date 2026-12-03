# Claude Code + Unity MCP + Playwright setup

Verified 2026-11-11 on Windows 11, Unity 6000.5.6f1, Claude Code 2.1.322 (VS Code extension). Branch `setup/claude-unity-mcp-integrations`.
No game assets, scenes, prefabs, scripts, gameplay or visuals were changed; the only project changes are the package entries in
`Packages/manifest.json` and `Packages/packages-lock.json` and the helper scripts in `tools/unity/`.

## Status

| Integration | Status | Evidence |
| --- | --- | --- |
| Unity MCP (CoplayDev MCP for Unity 10.3.0) | CONNECTED | 48 tools listed; live Editor: scene load and hierarchy, object and asset search, prefab info, build platform (Android), console read, EditMode test job (2/2 passed) |
| Unity plugin (official, `unity@synced` 0.1.9-beta) | CONNECTED (already installed) | Plugin loaded, 33 `unity:*` skills available. Skills only; it needs no MCP |
| Playwright MCP (Microsoft `@playwright/mcp` 0.0.85, Edge) | CONNECTED | 25 tools; navigated to a page, accessibility snapshot, screenshot saved and viewed |
| GitHub MCP (`github@synced`) | NOT AVAILABLE | No token on this machine; the server answers HTTP 400 "Authorization header is badly formatted". Left untouched |
| Unity EditMode tests | CONNECTED | Batch run 6/6 passed; also runnable through MCP `run_tests` |
| Unity PlayMode tests | CONNECTED | Batch run 2/2 passed |
| Compile and console-error check | CONNECTED | `tools/unity/check_unity_log.py` (0 compile errors; fails on a bad log, verified) |
| Android build validation | CONNECTED | `AndroidPlaytestBuild.Build`: Succeeded, 555 MB APK, `com.DefaultCompany.aevareth_monster`, portrait (`screenOrientation=1`), arm64. Receipt lists 1 "error": the Burst message below |

Not exercised: a physical device install, and any tool that changes a scene, prefab or asset (MCP verification was read-only).

## Current setup (verified 2026-11-20)

The table above is the 2026-11-11 result. Today both assistants use one Unity MCP server, CoplayDev `mcpforunityserver==10.3.0`
over stdio, and both load Ponytail 5.3.3.

- **Claude Code:** `unity-mcp` and `playwright` at local scope (the commands below). The project `.mcp.json`, which registered Unity's
  AI Assistant relay under the same name, was removed so only one Unity server exists. `com.unity.ai.assistant` stays in the manifest.
- **Codex:** `~/.codex/config.toml` pointed `unityMCP` at `http://127.0.0.1:8080/mcp`, which nothing serves. It now runs the same
  stdio command (backup: `~/.codex/config.toml.bak-before-unity-stdio`):
  ```toml
  [mcp_servers.unityMCP]
  command = 'C:\Users\<you>\AppData\Roaming\Python\Python312\Scripts\uvx.exe'
  args = ["--from", "mcpforunityserver==10.3.0", "python", "-c", "import sys; from main import main; sys.exit(main())", "--transport", "stdio"]
  startup_timeout_sec = 60
  ```
  The CLI ships with the VS Code extension: `%USERPROFILE%\.vscode\extensions\openai.chatgpt-*\bin\windows-x86_64\codex.exe`.
- **Ponytail:** Claude Code loads the project plugin from `.claude/settings.json` (marketplace `DietrichGebert/ponytail` pinned to
  `v5.3.3`); re-add with `claude plugin marketplace add "DietrichGebert/ponytail#v5.3.3" --scope project` and
  `claude plugin install ponytail@ponytail --scope project`. Codex has the user plugin `ponytail@ponytail` 5.3.3 with trusted hooks.

| Check | Result |
| --- | --- |
| Claude Code, fresh headless session in the repo | Ponytail rules present ("You are a lazy senior developer."); `CLAUDE.md` leads to the shared policy |
| Claude Code MCP on a disposable project | Instance listing, hierarchy, console, GameObject create, camera screenshot, scene save, EditMode `run_tests` 1/1 passed |
| Codex's configured command, driven by a plain MCP client | 48 tools, pilot instance found, hierarchy (3 roots), console read; shared the bridge with Claude at the same time |
| Codex model session | Ponytail SessionStart and UserPromptSubmit hooks ran; the reply stopped at the account usage limit, so no tool call by Codex itself |
| Production project over MCP | Not run: the user's Editor was open without the bridge, and a second Editor cannot open the project |

Traps found in the pilot:

- `run_tests` saves every modified scene that has a path before it runs (`TestRunnerService.SaveDirtyScenesIfNeeded`). A modified
  untitled scene instead blocks the run on a save dialog until `init_timeout` (15 s by default) fails the job.
- `manage_camera screenshot` writes a PNG and `.meta` into `Assets/Screenshots` unless `output_folder` is given;
  `output_folder: "Logs/McpCaptures"` saved outside `Assets` with no asset created.
- Codex warns that `features.rmcp_client` in the user config is ignored; it is a stale setting and harmless.

Disposable pilot project (38 s to create, no network): `Unity.exe -batchmode -nographics -quit -createProject <scratch>/AevarethMcpPilot`,
copy `Library/PackageCache/com.coplaydev.unity-mcp@*` into its `Packages/`, start it with the bridge command below (leave out
`-nographics` for screenshots), call `set_active_instance` with its id, and stop it by matching its command line.

## What is installed and where

- **Unity package** `com.coplaydev.unity-mcp`, pinned to tag `v10.3.0` in `Packages/manifest.json` (not `#main`).
- **Python server** `mcpforunityserver==10.3.0`, run through `uvx` (`uv` 0.13.4, installed with `pip --user`, at
  `%APPDATA%\Python\Python312\Scripts`, not on PATH). Needs Python 3.10+.
- **Claude Code servers**, registered at *local* scope (stored in `~/.claude.json`, nothing machine-specific in the repo, no secrets):
  - `unity-mcp`: stdio, `uvx.exe --from mcpforunityserver==10.3.0 python -c "import sys; from main import main; sys.exit(main())" --transport stdio`
  - `playwright`: `cmd /c npx -y @playwright/mcp@0.0.85 --browser msedge --isolated --output-dir Logs/Playwright` (installed Edge, so no browser download)
- Backup of the user config taken before editing: `~/.claude.json.bak-before-mcp-cleanup`.

Re-create the registrations (Git Bash needs `MSYS_NO_PATHCONV=1` or it rewrites `/c`):

```bash
export MSYS_NO_PATHCONV=1
claude mcp add --scope local unity-mcp -- "C:/Users/<you>/AppData/Roaming/Python/Python312/Scripts/uvx.exe" --from mcpforunityserver==10.3.0 python -c "import sys; from main import main; sys.exit(main())" --transport stdio
claude mcp add --scope local playwright -- cmd /c npx -y @playwright/mcp@0.0.85 --browser msedge --isolated --output-dir Logs/Playwright
claude mcp list
```

The `claude` binary is not on PATH; the VS Code extension bundles it at
`%USERPROFILE%\.vscode\extensions\anthropic.claude-code-*\resources\native-binary\claude.exe`.
New servers appear in a Claude session after it is restarted or reloaded.

## Starting and using Unity MCP

The bridge only exists while an Editor has the project open. One Editor per project: close it before any batch test or build.

- **Without a window (used for verification):** a session-scoped stdio bridge on port 6400, which does not change any Editor preference:
  `Unity.exe -batchmode -nographics -projectPath <project> -executeMethod MCPForUnity.Editor.McpCiBoot.StartStdioForCi -logFile <log>`
  Stop only that process (match its command line); never `taskkill /IM Unity.exe`, which also kills any Editor you have open.
- **In the normal Editor:** open `Window > MCP for Unity`, set the transport to **stdio**, and start the bridge.
  Do **not** use "Configure All Detected Clients" for Claude Code: it registers the `uvx` launcher shim that Windows blocks (below) and would replace
  the working registration. Leave the default HTTP transport off: its auto-start also spawns the blocked shim.

Project rules still apply: structural scene and prefab changes go through the explicit Editor tools (`AGENTS.md`), so use the read-only tools
(`manage_scene get_*`, `find_gameobjects`, `manage_asset search`, `manage_prefabs get_info`, `read_console`, `run_tests`, `manage_build platform`)
for inspection, and ask before using `execute_code`, `manage_gameobject`, `manage_components`, `manage_asset` writes, `manage_build build` or `manage_packages`.

## Unity-native checks (no Playwright, no MCP needed)

```bash
# Use the 6000.5.6f1-x86_64 install if it exists: on 2026-11-21 the sibling 6000.5.6f1 folder lacked UnityPackageManager.exe and exited
# before loading. On 2026-11-30 this machine had only 6000.5.6f1, and it ran tests and the Android build normally.
U="/c/Program Files/Unity/Hub/Editor/6000.5.6f1-x86_64/Editor/Unity.exe"; P=C:/Users/<you>/aevareth_monster
# EditMode (add -nographics); for PlayMode use -testPlatform PlayMode WITHOUT -nographics and wrap it in `timeout 900`:
# with -nographics the run stalled after "RunStarted" on 2026-11-30, and a fixture failure can leave the Editor running until killed.
AEVARETH_TEST_SESSION=<token> "$U" -batchmode -nographics -projectPath $P -runTests -testPlatform EditMode -testFilter "Class;Class.Method" -testResults <xml> -logFile <log>
python -I tools/unity/summarize_test_results.py <xml>     # exit 1 for any nonpass, 2 for a missing or incomplete receipt
python -I tools/unity/check_unity_log.py <log>            # compile errors and exceptions; known environment noise listed separately
# Android build (12 to 30 minutes, 30 on 2026-11-30 for a 768 MB APK; both output paths must not exist; Editor closed)
AEVARETH_TEST_SESSION=<token> AEVARETH_PLAYTEST_APK=<new .apk> AEVARETH_PLAYTEST_RECEIPT=<new .json> "$U" -batchmode -nographics -quit -projectPath $P -buildTarget Android -executeMethod Aevareth.Editor.AndroidPlaytestBuild.Build -logFile <log>
```

Write results and logs outside the repo root. `main` carries a known baseline of failing tests; compare by test name, not by "all green".
Pass `--baseline docs/known-failing-editmode-20261130.txt` to label new and known nonpasses while retaining a nonzero exit status.

For a session that prohibits ADB, turn off **Kill ADB server on exit** and **Kill external ADB instances** in
Unity Preferences → External Tools → Android before launching the batch Editor. Keep those settings off through shutdown
and restore their previous values after the run. The Unity 6000.5.6f1 Android module skips its ADB discovery path in batch mode. The Editor can still log its generic USB scan.
The Android module registers a separate shutdown callback even during desktop tests. Use build-only options for APK packaging.
The Android device selection step returns before any device access when both `AutoRunPlayer` and `PatchPackage` are off.
[Unity Android External Tools reference](https://docs.unity.com/en-us/engine/6000.5/manual/platform-specific/android/getting-started/sdksetup/external-tools-reference)
The EditMode baseline (2026-11-30: 4,234 tests, 407 failed, 8 inconclusive) is listed by name in
[known-failing-editmode-20261130.txt](known-failing-editmode-20261130.txt). The failures are old tests pinned to superseded content:
the exploration reset ([exploration-reset.md](exploration-reset.md)), the promoted-only skill catalog (`BattleSkills.All` is 107, the
Land, Dragonic and Mythic skills wait for art; `grass-grove-focus` is retired and maps to `grass-grovebark-bulwark`), and balance
numbers. Five more only need a graphics device. Refresh the list after each cleanup, and never add a name to it silently.

## Source-level validation

Run the same source checks locally and in CI with Python 3.11+, the .NET 8 SDK and JDK 17+ on `PATH`.

```sh
python -I tools/tests/run_validation.py              # all ten CI checks
python -I tools/tests/run_validation.py smoke        # production gameplay and campaign data
python -I tools/tests/run_validation.py adventure    # gameplay, dependent saves/receipts, skills and campaign data
python -I tools/tests/run_validation.py persistence  # saves, reward receipts and both picker harnesses
python -I tools/tests/run_validation.py ads skill-catalog
```

`--help` lists the individual checks. Independent checks run in up to three workers and each prints its
own result and elapsed time. `--jobs 1` runs the same checks serially for comparison. The .NET projects have
separate build directories, temporary test documents are scoped by each harness, and the authored-data
commands run in read-only mode. A failed check leaves the other checks running and gives the command a failing exit status.

On Windows, when application control prevents execution of generated .NET launchers, use the installed .NET 8 host directly.
The Unity Editor's `Editor/Data/DotNetSdk` directory can supply the SDK and `AndroidPlayer/OpenJDK/bin` can supply Java.
Put those directories on the session's `PATH` and set `$env:UseAppHost = 'false'` before starting the Python runner.

The four Python/JVM checks took a median 6.16 seconds serial and 2.64 seconds with three workers over
three matched local runs on Windows (Python 3.12.6, JDK 17, warm project files, concurrent Editor activity).
Those timings cover the Java picker, skill generation, campaign data and asset preflight fixtures. The
full source suite, Unity EditMode, Unity PlayMode, player builds and Android device checks have separate evidence.
Keep source timing output under ignored `Logs/` with the commit, tool versions, selected checks, worker
count and cache state. Keep the native comparison's XML and Editor log together outside the checkout.

## Playwright notes

- Use it for web-based tools and pages only; gameplay is verified with the Unity-native tests above.
- An explicit `filename` for `browser_take_screenshot` is resolved against the working directory, not `--output-dir`: it landed in the repo root.
  Give `Logs/Playwright/<name>.png`, or omit the name so it is auto-named inside the output folder (`Logs/` is git-ignored).
- Playwright states it is not a security boundary: `browser_run_code_unsafe` is arbitrary code execution. Do not use it on untrusted pages.

## GitHub (manual step)

Create a fine-grained personal access token yourself, set it as the user environment variable `GITHUB_PERSONAL_ACCESS_TOKEN` (never in a repo file or
in chat), restart Claude Code and run `claude mcp list`: `plugin:github:github` should then connect. `gh` is not installed; pull requests from this machine
still use compare links.

## Troubleshooting

- **`An Application Control policy has blocked this file (os error 4551)`**: Windows blocks unsigned launcher executables such as the
  `mcp-for-unity.exe` shim that `uvx` generates. That is why the registration runs the server through `python.exe` instead. Do not try to bypass the policy.
- **Burst error 4551 in the Unity console and build receipt**: the same policy blocks Burst's generated JIT DLL (`Library/BurstCache/JIT`).
  With the package present it appears in every run here (2 occurrences each); a baseline run without the package and with a cold Burst cache showed none,
  so treat the package as the trigger, not as the cause of the block. It did not fail compilation, tests or the Android build.
  To remove it, allow the project's `Library\BurstCache` folder in Windows Security or turn off `Jobs > Burst > Enable Compilation` in the Editor (a user setting).
- **`playwright` "connection timed out" on first run**: `npx` is downloading the package; run the `claude mcp add` command's `npx` part once by hand, then `claude mcp list`.
  If `npx` reports `ENOENT ... _npx\<hash>\package.json`, delete that cache folder and retry.
- **`cmd C:/ npx` in a registration**: Git Bash rewrote `/c`; remove it and add again with `MSYS_NO_PATHCONV=1`.
- **Two local-scope entries for one project**: the CLI keys by the working-directory spelling (`C:/...` versus `c:/...`); the VS Code extension uses the lower-case form.
- **Unity MCP connected but tools fail**: no Editor has the bridge running. Start it as above and check `StdioBridgeHost started on port 6400` in the Editor log.

## Overlaps, deliberately left alone

- `com.unity.ai.assistant` (already in the manifest) has Unity's own agent and MCP relay. Its relay is no longer registered as an MCP server
  (2026-11-20); the package itself was not changed.
- The official Unity plugin prefers its own `unity` CLI with the `com.unity.pipeline` package when a shell is available, and positions MCP for clients without one.
  That CLI is not installed here; installing it too would duplicate the Editor control that Unity MCP already provides.
