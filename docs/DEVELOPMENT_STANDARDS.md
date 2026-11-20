# Development standards

Shared policy for Claude Code (`CLAUDE.md`) and Codex (`AGENTS.md`). `AGENTS.md` holds the project's architecture and
safety rules and takes precedence on any conflict. For skill work, `docs/strict.md` is a mandatory contract and wins over
this file. Aevareth is a game, not a dashboard: beautiful is not complicated, more code is not better code, and more
effects are not better visuals.

Applies to every `/add`, `/revise`, `/redesign`, `/fix`, `/optimize`, `/audit` and ordinary request.

## Workflow

Understand, Inspect, Simplify, Implement, Validate, Report.

1. **Understand** the exact behavior and scope requested.
2. **Inspect** the code, prefab, scene and asset involved, and what already exists. Read before searching broadly; use
   Unity MCP only when the live Editor adds accuracy.
3. **Simplify** with the Ponytail checks below before writing anything.
4. **Implement** the smallest change that fully works. Do not touch unrelated gameplay, monsters, quests, assets or saves.
5. **Validate** with the narrowest relevant check (see Validation), plus a camera or Game View capture for visual work.
6. **Report** what changed, what ran, the actual results, and anything unverified. Never claim a check that did not run.

## Minimal code (Ponytail)

Adapted from Ponytail 5.3.3 (MIT, github.com/DietrichGebert/ponytail), vendored here as text. Its plugin and hooks are
not installed; see Tooling. Before coding, ask:

1. Does it already exist? Reuse the helper, component, prefab or pattern the surrounding code uses.
2. Can an existing component, ScriptableObject or authored prefab carry it?
3. Is every new class, interface, wrapper, manager, option or dependency necessary? If not, drop it.
4. Is there a simpler way with the same behavior?
5. Does the change reach anything unrelated?

Rules: take the smallest complete change; no speculative refactor or "for later" code; no new dependency when existing
functionality suffices; delete code your own change made obsolete; comment only a non-obvious why. Be lazy about the
solution, never about the change: update every caller, test and fixture it breaks. New non-trivial logic gets one small
test. Never cut validation at trust boundaries, data-loss handling, security or accessibility. Partial classes stay
together and existing owners are extended (`docs/project-organization.md`).

## Game UI

- Reuse `AevarethUiTheme`, existing prefabs, icons, colors, typography and spacing. For modal presentation, match the
  Victory card (post-battle progression, `PostBattleProgressionBuilder`).
- Add the fewest elements that communicate the screen. No nested cards, extra borders, shadows, gradients, glows or
  decoration for their own sake. One primary action, immediately recognizable.
- Prefer icons, monster art, elemental symbols and progress indicators over words. If an icon or state already says it,
  add no text. Keep short labels only where an icon is ambiguous. Keep essential stats, skill effects, costs, rewards,
  quest objectives, tutorials, story dialogue and confirmations.
- Comfortable touch targets, no overlapping controls, no avoidable scrolling or modal stacking, and safe-area behavior.
- Screens stay editor-first as `AGENTS.md` requires: authored in scenes and prefabs, bound at runtime.

**Quality gate before finishing visual work:** every element necessary; redundant text removed; icons understandable;
matches the game and the Victory card; colors, type, spacing and buttons consistent; animation purposeful and
restrained; VFX clear without clutter; SFX in sync and balanced; usable on Android; unrelated behavior preserved;
could it be simpler. If not, simplify first.

## Animation, VFX and shaders

Use existing presentation systems and native Unity: Particle Systems, URP shaders and Shader Graph (HLSL only when
needed), sprite animation, Animator or clips, procedural motion with curves and coroutines, reusable effect prefabs.
Prefer restrained, readable, Android-friendly effects; particle count, glow and motion are not quality.

Monsters: keep designs, colors, proportions, evolution stages, sprite identities and ground alignment. Idle is the
16-frame transparent sheet, reused in battle, exploration and UI. Do not create attack, hurt, movement or faint sheets
unless asked. Skill work follows `docs/strict.md`, including its direct and ranged rules.

## SFX

Extend the existing audio path (`AevarethAudioDirector`, `GameAudioImportPolicy`); no second sound manager. When asked,
author original sounds with distinct elemental identity, correct sync, balanced level, no clipping, little layering and
no repetition fatigue.

## Android

Optimize only on evidence: CPU and GPU frame time, particle count and transparent overdraw, draw calls, shader variants,
atlases and texture memory, animation allocations, canvas rebuilds, load and scene-transition time, audio memory.
Existing receipts and methods: `docs/android-apk-size.md`, `docs/adventure-android-performance.md`.

## Tooling

Use only what the task needs. No new repository, package or MCP server without a demonstrated benefit.

| Tool | Use |
| --- | --- |
| This file and Ponytail rules | Implementation simplicity |
| Claude Code or Codex | Read and edit source |
| Unity MCP | Live Editor inspection: hierarchy, prefabs, console, screenshots, targeted tests. Read-only first |
| Unity Test Framework (batch) | Gameplay and regression validation |
| Unity Profiler | Performance evidence |
| Gameplay MCP | Not adopted; revisit only if automated play-through of battle or UI flows would catch bugs the tests miss |

One Unity MCP server only. Commands, safeguards and current status are in `docs/claude-unity-setup.md`. Structural scene
and prefab changes still go through explicit Editor tools, never MCP writes done ad hoc. The Ponytail plugin (hooks that
run on session start and every prompt, a local task ledger, a statusline) is optional and user-installed:
`/plugin marketplace add DietrichGebert/ponytail`, then `/plugin install ponytail@ponytail` as a separate prompt in
Claude Code; `codex plugin marketplace add DietrichGebert/ponytail` and `codex plugin add ponytail@ponytail`, then trust
its hooks in `/hooks`, for Codex. Needs `node` on PATH. Its install tracks `main`, so review updates.

## Validation

Use the batch Editor commands in `docs/claude-unity-setup.md`. Run the narrowest relevant EditMode or PlayMode filter,
`tools/unity/check_unity_log.py` for compile errors, and broader runs only for high-risk changes. Compare failures by
name against the known baseline in that document. Distinguish source inspection, EditMode, PlayMode, camera or Game View
capture and device evidence. Report failures and unavailable tools plainly.
