# Unity MCP setup

## Connection recheck on PK workstation, 2026-10-28

The existing Unity package remains **10.3.0**; its archive SHA-256 still matches
the provenance below. Codex retains `unityMCP` at `http://127.0.0.1:8080/mcp`.
Node 24.18.0 is available. This workstation now has `uv` 0.13.6 and an isolated
Python 3.12.16 tool environment containing `mcpforunityserver==10.3.0`.
The user-local runner is `C:/Users/PK/AppData/Roaming/Python/Python314/Scripts/uvx.exe`;
the installed server executable is `C:/Users/PK/.local/bin/mcp-for-unity.exe`.
The older `studi` runner path below belongs to the original installation.

The `6000.5.6f1/Editor` installation failed startup because its Package Manager
executable is missing. Use the existing same-version
`C:/Program Files/Unity/Hub/Editor/6000.5.6f1-x86_64/Editor/Unity.exe` instead.
That installation compiled scripts successfully and completed the initial refresh.
This does not certify builds or the unrelated Unity AI entitlement notices.

[Ponytail](https://github.com/DietrichGebert/ponytail) **5.3.2** was installed using
the official marketplace and plugin commands. All five requested skills exist;
the Full Mode instructions and read-only debt skill were loaded manually, and
the production code/tool scan found no shortcut markers. This is an instruction
check, not proof of host discovery or automatic lifecycle activation. The installed
manifest declares SessionStart, SubagentStart and UserPromptSubmit hook events.
Following the plugin's `INSTALL.md`, review and trust the installed hooks through
Codex `/hooks`, restart the desktop app, and start a new thread. Do not execute
untrusted hook scripts manually or edit trust records to simulate approval.

The standalone HTTP MCP probe initialized successfully and listed tools/resources,
but reported an empty Unity instance list and `no_unity_session` for Editor state.
The current Codex thread also retained its initial failed MCP handshake. The
environment is **partially ready**, not verified end to end. In the running
Editor, open **Window > MCP for Unity**, connect its local HTTP session, then
verify instances, project root, readiness, active scene/hierarchy, prefab/assets,
Console and test discovery from the new Codex thread. Evidence is under
`Logs/UnityMcp/2026-10-28/` (ignored).

No gameplay, scenes, prefabs, packages, saves or monster content were edited.
The referenced original nine-phase master implementation prompt was not included
in the setup request and was not located in the searched project documentation;
obtain that prompt before claiming to execute its phases in order.

Installed 2026-10-21 for Unity 6000.5.6f1.

## Provider and package

This project uses [CoplayDev MCP for Unity](https://github.com/CoplayDev/unity-mcp), version **10.3.0**, with Python server `mcpforunityserver==10.3.0`. It does not require a Unity AI subscription.

`Packages/manifest.json` references `file:com.coplaydev.unity-mcp-10.3.0.tgz`. The archive is included in the repository so Unity can install it without cloning the upstream repository. Unity maintains `Packages/packages-lock.json`.

Upstream release: [`v10.3.0`](https://github.com/CoplayDev/unity-mcp/tree/v10.3.0), commit `aa5fc638d623f56178d50329d9ad8c541a57fe66`.

Every upstream package file retains its original bytes and metadata. Before packaging, all 990 files under the upstream `MCPForUnity` and `Server` directories were checked against their Git blob hashes. The archive adds the upstream MIT license as `LICENSE.md` with a new, deterministic `.meta` GUID.

Archive SHA-256: `72d21069824228032f40230144aa8efeba6e41c56f88958fe4a63eaa69a9b0c7`.

## Local connection

Open **Window > MCP for Unity** in Unity. HTTP Local uses `http://127.0.0.1:8080`; **Auto-Start on Editor Load** is enabled on this machine. The server runs in the background. Its launch log is `Library/MCPForUnity/Logs/server-launch-8080.log`.

Codex's user configuration contains an enabled `unityMCP` server at `http://127.0.0.1:8080/mcp`. Start a new Codex session after changing MCP configuration. Inspect the entry with `codex mcp get unityMCP`.

For another machine, install the Python runner and server, configure the Unity window, and add the Codex entry:

```powershell
python -m pip install --user uv
python -m uv tool install mcpforunityserver==10.3.0
codex mcp add unityMCP --url http://127.0.0.1:8080/mcp
```

If Unity cannot find `uvx`, set its path in the MCP window's advanced settings. On this machine it is `C:/Users/studi/AppData/Roaming/Python/Python312/Scripts/uvx.exe`.

## Validation and project safeguards

The final installation probe initialized an MCP session, listed 49 tools, selected `aevareth_monster@39cf116e0cb9606e`, confirmed Unity package and Python server version 10.3.0, and read the active World Map scene and Console. The scene was loaded and had no unsaved changes. Installation did not invoke Play Mode, builders, scene saves, or player-save operations.

The evidence, original package manifests, configuration backup, asset hash baseline, and read-only `probe.py` are under `Logs/UnityMcp/2026-10-21/` (ignored by Git). Continue to follow `AGENTS.md`: preserve the canonical monster library, run builders/tests in isolation, and protect unsaved scenes and real player saves.
