# Recovery and exploration asset fixes

This is the additional gameplay/assets/recovery change set of 2026-12-02. The preceding progression, balancing and
Unity Ads changes remain separate.

## Behavior and ownership

- WorldProgress and WorldSession retain recovery and battle authority. Rest recovers HP and known skill charges in
  parallel, including full HP with depleted skills. HP rates are unchanged; each learned skill gains one charge per
  20 seconds. Voluntary rest can end early; fainted companions keep the full-recovery lock until both resources
  are full. Rest completes automatically, including after restarting the game.
- The existing recovery record gains an optional skillFraction with a zero default for older saves. Save version,
  companion IDs, party, inventory, statistics, skill effects, growth and world progression are preserved. Failed
  writes retain the previous state and elapsed time for retry; repeated timestamps cannot award charges twice.
- Battle selection and roster filtering share one readiness predicate: an equipped, awake companion needs positive
  HP and at least one equipped skill with charges. Exhausted companions stay in the collection and equipped party.
  Encounter guidance offers Recovery / Stay and opens the shared monster details at Home.
- Inventory growth, reset, healing, revival and skill-renewal targeting reuse the existing transactions and authored
  row template. Rows bind current-stage artwork, form name, level, stage, HP, skill charges and the relevant item
  result or eligibility reason. Recovery settling during item confirmation cannot waste a renewal item.
- Recovery uses the shared Home/Codex details and existing Home controls. HP, Skills and the short recovery timer
  remain separate. The small Home card uses its existing sleep indicator and a single-line level/timer caption.
  Fully restored companions have no unnecessary recovery action. Items and existing rewarded boosts are optional.
- Trainer characters are resolved during explicit authoring, preferring the configured character portrait's body,
  then the existing world cast and role, then the existing shared character art. Current and future campaign,
  elemental and Verdant course builders share that resolver. Saved trainer bodies retain their ground contact,
  use consistent sizing/facing, and keep captions and shadows aligned. Battle teams and triggers are untouched.

## Saved presentation

Fixed artwork sockets and recovery readouts are authored in CommerceShell, Home and World Map. Runtime presenters
bind state, callbacks and responsive layouts; they do not construct fixed screen trees. References, typography and
spacing remain exposed in the Inspector. Existing templates are pooled for variable inventory rows.

The explicit operations are:

- Tools/Aevareth/Project/Author HP And Skill Recovery Views
- Tools/Aevareth/Commerce/Author Companion Item Artwork
- Tools/Aevareth/Platformer/Refresh Saved Trainer Characters

Each requires a closed, clean batch Editor with a scoped AEVARETH_TEST_SESSION. Existing bindings and later Inspector
styling are retained. No import, startup or Play Mode authoring hook was added.

The UI migration adds 28 serialized objects across the three presentation assets, removes none, and retains every
original object and unrelated field. All 25 course scenes retain every original serialized object; their differences
are trainer sprite, pose and caption alignment fields only. All monster/world/skill data and original artwork files
remain unchanged. All new Asset scripts have metadata.

## Validation

Unity 6000.5.6f1 ran in this checkout with a fresh scoped test session for each batch and the interactive Editor
closed. Production save documents and preferences were not used.

| Check | Observed result |
| --- | --- |
| Focused broad native EditMode run | 431 cases: 413 passed, 18 failed, no skips; every failure matches the existing 2026-11-30 baseline, zero new failure names |
| Recovery domain within that run | All 138 MonsterRecoveryTests passed, including full-HP skill depletion, partial resources, offline/restart fractions, failed writes, healthy equipped reserves and recovery finishing during item confirmation |
| Saved trainer presentation | All 25 world cases passed; 157 trainer actors use character art with valid size, ground and caption alignment |
| Targeted native PlayMode flows | All 10 distinct flows have passing latest results across the final follow-up runs |
| Final recovery/timer follow-up | 3/3 passed, including card text fitting its rectangle and evolved labels remaining inside the card |
| Final tutorial follow-up | 2/2 passed; Recover does not invoke Wake guidance, empty skills delay that guidance, and the existing useful Wake tutorial remains available |
| Android player script compilation | Release and Development succeeded, 30 assemblies each, batch exit 0 |
| Source and asset preservation | No monster/world/skill data or original artwork changes; retained scene object IDs preserved; git diff checks passed |

Runtime coverage includes actual Inventory growth and evolution, healing/revival selection and debit, art for early
and evolved forms, no-cost skill-only recovery, automatic faint recovery, live detail counters, recovery after
reopening saves, an exhausted encounter returning directly to Recovery, and existing sleep/reveal behavior.

The final live-state camera captures were inspected at 540x960, 1080x1920 and 1080x2400 for recovery details, plus
Home cards and the Inventory picker. The early and evolved Inventory thumbnails remain readable without changing
stage artwork. Saved-course camera previews were inspected for Verdant Reach, Tideglass Coast and Origin Realm.
These are batch Editor camera renders with the full render target as safe area, not physical device evidence.

The broader run's 18 failures are listed in the existing
[known baseline](known-failing-editmode-20261130.txt). They concern superseded catalog/world counts, one reward
expectation, retained per-screen bounds, existing approach-coverage assertions, a retired-family reveal fixture and
the pre-existing serialized-reference audit. The baseline list was not changed. The raw comparison records every
name; no new failing name was added. This change does not claim the whole repository suite is green.

The combined 431-case batch wrote its complete XML, then exited with Windows access violation -1073741819 during
shutdown. Subsequent targeted PlayMode runs, course previews and Android script compilation exited normally with
code 0. Log checks report no compile errors or unexpected managed exceptions in the successful final runs. The
existing licensing-client 404 and Windows Application Control Burst JIT 4551 messages remain environmental findings.
Earlier diagnostic failures, the corrected missing import and all final receipts are retained locally rather than
hidden or overwritten.

Evidence is under the ignored Logs/RecoveryAssets-20261202 directory:

- regression-editmode.xml and regression-baseline-comparison.json
- ui-playmode-final.xml, ui-followup.xml, ui-camera-final.xml, wake-guide-checked.xml and playmode-latest-results.json
- ui-preservation.json, trainer-preservation.json and the explicit authoring logs
- runtime/, trainers/ and trainers-origin/ camera frames
- android-players.log (compiled assemblies under Logs/AdsValidation/PlayerAssemblies)

No physical Android play-through, APK packaging or device performance/audio certification was performed. The
previous advertisement implementation and its configured production IDs were not changed by this additional set.
