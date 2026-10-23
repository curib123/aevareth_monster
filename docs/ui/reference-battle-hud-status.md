# Reference battle HUD status

Source baseline: GitHub main `5151ea7adac4a4eb4109c34ab9c319da5faaee71`. Delivery incorporates main `c4c461a03fd5c5e72f054f1448be726a8477d9b6`, including its Capture navigation regressions.

The user supplied a precise approved screenshot and requested implementation. Work proceeds within that scope. Native Unity Editor/MCP and C# compilers are unavailable here. Repository-only validation is used and native verification will remain explicit.

- Source snapshot aligned with current GitHub main in an isolated worktree.
- Existing BattleScreen owns state; BattleStageLayout owns geometry; BattleSkillCardView owns visible skill data. These responsibilities are retained.
- Shared game UI resources, monster content and all arena paintings are preserved.

## Resumed checkpoint, 2026-10-23

Recovered local commit `e2a45c0` on the existing isolated `codex/reference-battle-ui` worktree. The prior general UI migration and subsequent Capture navigation fixes are retained. Tasks 1 and 2 have implementation commits; the final delivery includes the following review fixes and validation.

- Review finding: `BattleScreen.SetControls` refreshes move navigation before re-enabling Capture/Retreat, leaving stale links after an action. A native PlayMode regression now checks navigation after a completed move.
- Review finding: covering the display also enlarges fighter silhouettes, causing horizontal cropping on tall phones and overlap with HP on short tablets and elevated arenas. Native EditMode regressions now exercise every realm, starting/final forms, seven portrait/safe-area/wide-host cases, idle breathing and critical direct-attack/impact camera poses.
- Ruling: retain the approved control layout and original arena-local painted contacts. Try fullscreen cover with bounded pan only when the complete cinematic envelope fits. Otherwise fit the shared arena and retain the existing bright fullscreen outer painting. Extreme compositions can therefore show the inner/outer painting at different scales; keeping a readable fighter, its original contact and unrestricted existing cinematics takes priority over cropping it away. No gameplay, saves, creature art or arena painting files change. This tradeoff needs native visual acceptance.
- Native regression execution is unavailable: no Unity Editor/MCP or C# compiler is exposed in this environment. Record this limitation alongside repository validation.
- Fixed action availability before rebuilding navigation, restored Capture focus after failed attempts, and enabled the authored wild-battle preview without requiring a live session. The four-card row retains exhausted-skill navigation coverage from the newer main branch.
- Responsive layout now invalidates on full-display/safe-area changes as well as logical content size.
- Final repository checks: 45 Python tests pass, all 215 C# files parse without syntax errors, scene references/resources and protected content checks pass, and `git diff --check` is clean. C# parsing does not establish successful compilation. The source-only structure audit has the same 1,242 unavailable LFS/package errors as the baseline and no new errors.
