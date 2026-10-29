# Gameplay, story and exploration audit

## Offline preflight repair, 2026-10-29

The previously reported marker-capacity and tutorial blockers are repaired in the
main checkout. Starting gameplay SHA remains
`b21845bc10772cf3a9008ac3b5141d4eec16dba2`; the incoming documentation checkpoint
was `246a22f`. No new marker manager or runtime UI construction was needed:
the existing `ExplorationNodeBuilder.Author` already supports this disposable
identity and authors the required pool. The earlier path restriction applies to
other builders, not this author. No authoring guard was changed.

The saved World Map now has eleven reusable prefab-backed markers, covering the
largest existing junction, and the existing two tutorial pages match their source.
The shared feedback panel now measures its current width and reserves enough
height for the complete title/message instead of clipping long guidance at a
quarter-screen cap. Three stale test assumptions were corrected: hidden idle
feedback has no visible footprint, only current/adjacent markers are instantiated,
and the shared field Codex dock remains present while Companions stays retired.
Native route fixtures now settle framing after selecting their destination,
before sending the real pointer events. No travel, combat or save command is
replaced by those fixture changes.

Fresh isolated verification: **1,670/1,670 EditMode**, **2/2 native journey cases**,
zero failures/skips and exit 0. The two native cases cover pointer travel through
dialogue, wild battle, retreat/return, and the still-existing timed wild entry.
The reference scan passes for **8 scenes / 142 prefabs / 31,428 components**.
The structure audit passes; the prior **79/79** tooling receipt is retained because
no tooling source changed. Full PlayMode validation remains a separate pending
gate; the earlier canceled run is not relabeled as complete.

The repair changes these existing files under `Assets/_Aevareth_Monster_Realm/`:

- `Scenes/World Map/World Map.unity`, `Resources/Aevareth/UI/ExplorationNodeStyle.asset`
  and `Resources/Aevareth/UI/StoryDialogueCatalog.asset`: existing author output.
- `Runtime/UI/AdventureFieldView.Gilded.cs`: full feedback measurement.
- `Tests/EditMode/AuditFixesPresentationTests.cs`,
  `Tests/EditMode/ExplorationReviewRegressionTests.cs`,
  `Tests/EditMode/GameplayEnhancementTests.cs`,
  `Tests/EditMode/GildedSigilAcceptanceTests.cs`, and
  `Tests/PlayMode/AdventureFlowTests.cs`: current presentation/route fixtures.

Added: `Prefabs/UI/Components/AevarethExplorationNode.prefab` and its new `.meta`.
Retired files: none. The author replaces the owned one-marker scene template and
removes its already-retired Continue/Explore controls; native reference checks
find no missing references. All **1,303 monster files**, all **2,759 original
metadata files/GUIDs**, original world/node/species/skill IDs, map Data, other
scenes, scene GUIDs/build order, packages, production settings/signing and player
saves remain unchanged. Save versions remain world 13/profile 3/checkpoints v1/v2.

Application copied exactly **11 hash-verified candidate files** with original
backups and zero protected violations. The clone's validation identity and Unity's
Android define-order serialization were excluded. Evidence, complete old failures,
new XML/logs and approved hashes are under `Logs/OfflineMigration/2026-10-29/`,
particularly `m0-final-edit`, `m0-pointer-review-play`, `m0-final-reference-scan`
and `m0-applied/receipt.json`. Eighteen Editor field renders cover ten realms and
multiple sizes; the inspected portrait/wide samples retain known header/dock text
clipping for the later responsive polish phase. They are not device screenshots.
No APK/device/landscape acceptance or full migration completion is claimed.

## Initial offline gameplay migration baseline, 2026-10-29 — blocked at M0

This fresh execution uses the downloaded
`AEVARETH_BULU_STYLE_OFFLINE_MIGRATION_MASTER_SPEC.md`, edition 2.0, as the
migration contract. The generic Bulu specification is reference material only.
Local and remote `main` both resolved to
`b21845bc10772cf3a9008ac3b5141d4eec16dba2`; the incoming worktree was clean.
The results below supersede historical QA claims for this migration gate.
**M1–M8 were not started because the native exploration baseline fails.**

### Preservation and exact file scope

All **5,825 tracked starting files** were copied to the external recovery snapshot
`C:/AevarethOfflineRecovery/2026-10-29-b21845b` and independently copied to
`C:/AevarethOfflineValidation`, with SHA-256 verification of each destination.
The latter uses `CodexValidation/AevarethExplorationValidated`; its Library is a
separate filesystem copy, with no shared cache links. Production player saves
were not opened, copied, migrated or tested. No production Editor was launched,
no active scene was controlled, and no branch or worktree was created.

The pre-report production comparison verifies all 5,825 original file hashes.
Preserved content includes **1,303 canonical monster files / 500 PNGs**, all
**2,759 metadata GUIDs**, **120 skill prefabs**, **50 species**, **10 map assets /
1,337 nodes**, all original content/flags/IDs, Resources keys and seven enabled
scene paths/GUIDs/indices. No duplicate GUIDs were found. All **1,397 LFS objects**
match their actual SHA-256 identities. Save formats remain world **13**, profile
**3**, and battle checkpoints **v1/v2**. No gameplay, combat, capture, economy,
collection, recovery, orientation, package, signing or save rule changed.

Modified tracked files: this QA record and
`Assets/_Aevareth_Monster_Realm/Docs/UnityProjectContext.md` only. Added/retired
tracked files: **none**. Runtime/editor/test source and serialized production
assets are unchanged; the source diff for gameplay is empty. The local execution
plan remains ignored under `docs/gpt-plans/`; raw evidence/helpers remain ignored
under `Logs/OfflineMigration/2026-10-29/`. No migration code or APK is delivered.

### Fresh tests and reproducible failures

All commands ran against the disposable project, using the complete
`6000.5.6f1-x86_64/Editor/Unity.exe` installation. Exact argument arrays and logs
are retained in the named evidence directories.

| Check | Actual result | Evidence under `Logs/OfflineMigration/2026-10-29/` |
| --- | --- | --- |
| `python tools/project_structure.py --json` | Pass: 2,759 metadata files, four assemblies, seven scenes, zero errors | `baseline-structure/` |
| `python -m unittest discover -s tools/tests -v` | **79 passed**, exit 0; pinned existing tooling dependencies supplied through isolated `PYTHONPATH` | `baseline-python/` |
| Unity `-batchmode --burst-disable-compilation -runTests -testPlatform EditMode` | **1,627 passed / 43 failed / 0 skipped**, exit 2; 1,670 total | `baseline-edit/results.xml`, `receipt.json`, `editor.log` |
| Full Unity PlayMode attempt | **Canceled** after repeated baseline exploration exceptions; no complete XML/count or full-suite pass claimed | `baseline-play/receipt.json`, `editor.log` |
| Focused Unity PlayMode: `StoryDialogueFlowTests` and `AdventureFlowTests.PointerVisitsRestDialogueAndWildEncounterThenReturnsToTheSameMap` | **10 passed / 1 failed / 0 skipped**, exit 2; 11 total | `baseline-play-focused/results.xml`, `receipt.json`, `editor.log` |
| Read-only native scene/prefab reference scan | Pass: **8 scenes, 141 prefabs, 30,887 components**, zero reported missing scripts/references, exit 0; this does not test exploration admission | `native-inventory.json`, `native-inventory-command.json`, `native-inventory-editor-final.log` |
| LFS and production preservation | Pass: 1,397 matching LFS objects; all 5,825 starting hashes unchanged before the two reporting edits | `lfs-hydration.json`, `production-preservation.json`, `baseline.json` |

The extra native inventory helper exists only in the disposable project. Its
first compilation used an obsolete Unity reference-ID API; it was corrected to
the installed Editor's entity-ID API and the final scan completed successfully.
That helper-only compiler error is retained in
`native-inventory-initial-helper-compile-error.log`, separately from the unchanged
game's baseline failures. Editor/package/licensing diagnostics remain in the raw
logs; no zero-warning claim is made. No accepted field screenshot matrix or
player build artifact was produced by this blocked preflight.

**P0 blocker — insufficient authored exploration markers.** Forty-two EditMode
failures and the focused native exploration failure report
`InvalidOperationException: Author enough exploration marker instances for this junction before playing.`
`AdventureFieldView.BuildStops` presents the current node plus mutually connected
neighbors; `EnsureStopCapacity` throws when their count exceeds `_stopRoots`.
The checked-in World Map scene serializes only **one** marker in each bound array.
The base builder starts with one template but already delegates to the existing
pool author; that output had not been applied to the saved scene. Every world needs
**two** markers at arrival, and its largest junction needs **ten**, or **eleven**
in Astral Reverie. This is a checked-in source/scene mismatch, reproduced before
any migration edit; it is not inferred from prior documentation. Exact per-world
counts and stack traces are in `marker-capacity.json` and the native XML/logs.

**Separate baseline inconsistency — tutorial catalog text.**
`TapDialogueAuthoringTests.MigrationRetainsEveryAuthoredPromptPhaseAndResponseVerbatim`
fails at `tutorial/1`: `FirstWorldTutorialView.Pages` starts with “Tap a highlighted
node”, while the authored StoryDialogueCatalog starts with “Press Continue”. The
test expected 170 characters and found 158. This is the remaining one of 43
EditMode failures. Original source, resource and failure evidence are preserved.

### Environment limits and next safe action

Several existing scene/content builders only accept
`C:/Users/studi/aevareth-sigil-validation`; Windows denied creation of
`C:/Users/studi` on this host. Tests use the short external validation path above;
no production authoring guard was weakened. No Unity MCP tools were exposed, and
the available bridge status heartbeat was stale (27 October), so no connected
Editor/MCP claim is made.

Android build tools are installed, but `adb devices -l` returned no connected
phone/emulator and no existing APK was available in this checkout. Production
settings still disable forced Internet permission and default to portrait;
source inspection found no first-party runtime network API calls. These are
static observations, not merged-APK permission or airplane-mode acceptance.
No new APK, installation/upgrade, process-kill recovery, landscape screenshots,
device audio/performance or full-campaign validation was performed.

The next safe prerequisite is a narrowly scoped isolated authoring repair that
provides sufficient serialized marker bindings and reconciles the tutorial
catalog, preserving original scene GUIDs, world graph and story records. Resolve
the builder validation-path restriction before running guarded scene authors.
Rerun M0 native exploration, rendering and compatibility checks before starting
manual Search or any roster/checkpoint migration. The existing baseline failures
remain unresolved; this record does not certify the starting game as playable.

<!-- game-issues-current:begin -->
## Game issue fixes, 2026-10-29

The current bug-fix pass preserves the delivered dialogue system, game rules,
quests, progression, saves, art and world identities. It does not execute the
previous prompt-only exploration feature draft.

| Finding | Correction and evidence |
| --- | --- |
| Inactive dialogue retained controller selection when its return target disappeared | `StoryDialogueView.Close` clears selection only when the disabled dialogue still owns it and no active return target exists. Missing, inactive and destroyed targets are covered; focus already transferred elsewhere is preserved. The new native regression failed before the two-line fix; all 10 presenter cases pass. |
| Revised monster art exceeded old sprite crops | Independent source-alpha inspection found 38/450 active views retaining less than 99% of visible pixels; the worst retained 61%. The explicit isolated author expands 64 affected primary rectangles to include current alpha at the existing threshold of 32. All sprite names, GUIDs, local file IDs and spriteIDs are preserved. Structural comparison confirms crop-coordinate changes only; unrelated pivot/root-ID normalization from an earlier candidate pass was rejected before source application. |
| Cached silhouette bounds still described previous art | Rebaked 26,100 serialized framing bindings for 450 unique sprites across the shared theme, two card prefabs and Home, World Map, Battle and Starter Selection. Current source art drives portrait size and ground alignment; no runtime texture scan or UI generation is added. The cache/crop regressions failed before authoring and passed afterward. |
| Nine asset checks confused active forms with retained production alternatives | Habitat expectations now follow the canonical manifest's 225 active forms. Preservation separately checks all 250 front/back pairs and metadata. No evolution limit, balance, production alternative or gameplay data was changed. |
| New authoring evidence guard could write below production Assets | A real guard invocation reproduced acceptance of the production Assets directory. The guard now rejects both production and validation Assets roots, retaining normal external Logs output. All six final artwork/guard cases pass. |

The final broad Editor run passed **1,654/1,654**, followed by **6/6** focused
artwork/guard cases, zero failures/skips. There are **1,655 distinct passing Editor
cases** across those runs. The initial guard fixture compile error and actual
red/green evidence are retained separately. The complete repository tooling
suite passed **79/79**, including **18/18** Android signing/build checks. The
fresh native inventory reports **8 scenes, 141 prefabs, 30,887
components, 10 worlds and 1,337 nodes**, with no reported missing-script/reference
problems. The configured combat matrix ran **3,672 actual domain battles**,
1,690 wins/1,982 losses, zero stalls/illegal actions, and 1–14 turns. These are
deterministic bot observations, not human difficulty or performance certification.

Twenty-four Unity camera renders cover the actual field, atlas, codex and battle
states at four responsive sizes. Battle portrait/wide and codex portrait renders
were visually inspected. They demonstrate the retained artwork and corrected
framing; they are Editor renders rather than physical Android screenshots.
The complete native gameplay run and new APK verification are still pending.

Guarded application copied **71 validated assets**: 64 crop-only metadata files
and seven authored framing assets. All **500 canonical PNGs** retain their bytes;
all **1,303 canonical monster files** remain present and all original GUIDs and
subasset identities are retained. The other **5,070 protected starting inputs**
retain their hashes, with no deleted originals or duplicate GUIDs. Source and
tested-candidate code/assets match. Production data/settings/packages/build
indices and player saves are unchanged. Candidate-only historical comparison
sheets and Editor probes were preserved; no current source asset references them.

Only ~2.5 GiB was initially free. Transparent NTFS compression of eight old
generated validation-player resource files recovered about 15 GiB while retaining
their paths, logical sizes and SHA-256 hashes. No old APK, production file or
historical worktree was deleted. Raw evidence and backups are under
`Logs/GameIssues/2026-10-29/`; `preservation-final.json`, `application.json`,
`artifact-compression.json` and the original XML/logs retain the checks.
<!-- game-issues-current:end -->

<!-- audit-fixes-delivery:begin -->
## Current delivery — audit fixes and Android 1.0.3, 2026-10-27

The code and tooling findings below are closed in the saved-file candidate validated by the final receipts. Earlier failed runs remain under **Historical audit** and in their original local logs; they are evidence of the reproduced defects, not a current failure list. Validation uses the isolated `CodexValidation/AevarethExplorationValidated` identity and never the player's saves or the unsaved main Battle scene.

| Finding | Current closure |
| --- | --- |
| GST-001–004 | Home, Sanctuary, field and Journal share expanded quest guidance; legacy credited landings, finite treasure/return milestones and the required `concord-homecoming` ending use actual saved evidence. No fabricated flags or rewards. |
| GST-005 | Synthetic dotted connectors no longer draw; retained metadata, connections and authored avatar travel paths remain authoritative. |
| GST-006 | `BattleScreen` supplies the missing outer painting through an idempotent runtime/Preview fallback. Ordinary combat and the Items drawer keep the actual world art. The saved/unsaved production scene is not rewritten to obtain this result. |
| GST-007 | Python now checks the approved 2×2 skill cards, live feedback, native bindings/script GUIDs, enabled behavior/active-host state and canonical sprite references. Its retired scene writer is a read-only current-scene no-op and rejects unsupported input without writes. |
| GST-008 | The project C# warning sites use supported APIs and remove the unused field/hidden helper issue. The guarded player-build policy retains its runtime-use checks and installed packages are preserved. Actual Android BuildReport warnings are counted and classified below; no zero-warning or globally warning-free claim is made. |
| GST-009 | **Informational and retained.** Local MCP archive signing and Editor/package-resolution notices remain environment observations. Actual Android warning diagnostics remain visible below; build success does not mean every Editor log is warning-free, and package inputs were not changed. |
| GST-010 | Discovery checks the actual persisted current seen set and preserves earlier sightings. Battle assertions follow the surviving stage image and the approved runtime fallback. |
| GST-011 | Exploration feedback uses the larger readable footer. At 360×640, typography checks cover 14px nominal text, a 12px minimum and full-fit longest authored titles across all 10 realms. Camera framing/occlusion assertions use independently specified screen bounds and retained native input/travel assertions. These are desktop render checks, not physical-phone certification. |
| GST-012 | The navigation fixture provisions a saved veteran through real training/learning/equipment APIs. Its precondition executes **24 actual-domain fights** across all configured route enemies and **3 seeds (0/47/2026)**, longest 1 turns in the final observations; native UI battles still must win and commit real outcomes. The old historical failing RNG state was not recovered. Production mechanics, rewards and encounter balance were not retuned. |
| GST-013 | Controlled scene-open probes isolated a stale pre-open map asset: only the `MapDefinition` became Unity-null; the player definition and BattleArt sprite remained alive. The frame stayed navy until the map was reloaded by asset path. Gilded and Realm capture exporters now reload definitions after `OpenSceneMode.Single`; raster and runtime captures verify the corrected path. No Graphic-invalidation patch was needed or shipped. |
| UI audio priority | The existing bounded UI voice protects higher-priority results from incidental navigation cues, while mute/disable cleanly stop and reset it. Native cue-priority checks pass; subjective speaker/listening quality remains unmeasured. |
| Release signing | Android tooling fails closed when retained signing inputs are missing or invalid and verifies certificate continuity before build setup. The Editor clears inherited signing-password environment values before `BuildPipeline`; its actual source is compiled against controlled success/failure stubs in the final tool suite. This late Editor-only hardening does not change the APK player code reused from the native export. Missing/mismatched key/certificate/process failures are covered by tool fixtures; no replacement key is generated. |

The final full/runtime XML records a separate **180-second functional activation budget** and a **12-second loading-overlay budget**; other input/interaction waits retain their 12-second limits. The earlier 60-second activation run passed 171/172 and retained 1 failure: `ExhaustedSkillsStayVisibleAndRetreatReturnsHome` timed out while the native Editor ultimately completed a **87.15-second cold Battle load**. That reproduction remains in `playmode-activation60.xml` / `.log`. The larger activation-only budget accommodates the observed Editor cold load and host pressure; it is not a performance target or physical-device measurement. The required final complete run and restored-input runtime receipt both pass with the recorded final budget.

| Check | Final result | Receipt |
| --- | --- | --- |
| Full EditMode | **1,490/1,490 passed; zero failed/skipped/inconclusive; 162.94s** | `editmode-all-final.xml` |
| Full PlayMode | **172/172 passed; zero failed/skipped/inconclusive; 1105.45s** | `playmode-all-final.xml` |
| Four-case native follow-up | **4/4 passed; zero failed/skipped/inconclusive; 49.73s** | `gameplay-four-final.xml` |
| Restored-input runtime capture and field route | **2/2 passed; zero failed/skipped/inconclusive; 115.88s** | `runtime-restored-capture.xml` |
| Full Python tooling, including actual-source Editor signing regression | **79/79 passed; 210.19s** | `tooling-credential-handoff-full.log` |
| Fresh configured domain combat matrix | **3,672 trials; 0 stalls / 0 illegal actions**; 1,690 wins / 1,982 losses; 1–14 turns | `combat-audit.json` |
| Fresh native scene/prefab inventory | **8 scenes / 139 prefabs / 27,753 components / 10 maps; zero problems** | `native-inventory.json` |
| Original Unity Android invocation | **Failed; 3 reported errors / 1 warning(s)**; original run exit 1 | `android-release/build.json` and `run.json`, preserved unchanged |
| Final Gradle packaging recovery | **assembleRelease; exit 0**; `BUILD SUCCESSFUL in 1m 54s`; reused native export | `android-release/gradle-recovery.json` and `gradle-assemble-retry.log` |
| Android 1.0.3 / code 4 artifact | **Verified signed APK; final Gradle-stage errors 0**; 797,564,627 bytes; original Unity warning count 1 retained separately | `android-release/apk-verification.json` |
| Windows audit player / native startup | **Build canceled before completion to prioritize the user-requested APK; no fresh Windows player BuildReport, artifact or startup/smoke result** | Earlier Windows build/startup evidence remains historical |

The original Unity invocation remains **Failed**, with **3 reported errors / 1 warning(s)** and original process exit 1. Its late Gradle `bundleReleaseLocalLintAar` step could not ZIP `data.unity3d`; that failed receipt was not rewritten as successful. A direct retry of `bundleReleaseLocalLintAar` first recorded `BUILD SUCCESSFUL in 36s`. Direct Gradle **assembleRelease** then reused the same Unity native export with a **2048 MiB JVM heap**, returned **exit 0**, and recorded `BUILD SUCCESSFUL in 1m 54s` at `2026-10-26T23:08:47.5801112Z`. Build system: `Unity native export + Gradle assembleRelease recovery`. The verified receipt's buildResult='Succeeded' and buildErrors=0 describe the final Gradle recovery stage, not the original Unity BuildReport. Player native code was reused from the tested export; the later signing-environment hardening is Editor-only and is checked against the actual Editor source compiled with controlled BuildPipeline stubs on success and packaging failure.

The original failed Unity BuildReport records **1 warning occurrences**, retained as **1 distinct messages**: 1 Unity performance-test package metadata rewrite. External package origins: `com.unity.test-framework.performance`. Gradle/Java diagnostics are reported separately as **10 distinct notice lines** (4 Android SDK metadata notices; 3 Gradle/Android plugin deprecation notices; 2 Java compiler/API notices; 1 other Gradle/Java notices) across the retained original/recovery diagnostics. These are not a Gradle warning-occurrence total and are not added to the Unity BuildReport count. The complete diagnostics remain in `Logs/AuditFixes/2026-10-27/android-release/build.json`, `gradle-lint-retry.log`, `gradle-assemble-retry.log` and the adjacent Editor log. Warning/category counts are not suppressed or represented as zero, and successful recovery does not erase the failed Unity report.

The user prioritized “build APK now,” so the optional Windows audit build was canceled before completion to free the validation copy. There is no fresh Windows player BuildReport, final Windows player artifact or new Windows native startup/smoke result for this delivery. The older Windows build and startup observations remain under Historical audit and must not be represented as a new successful build or launch.

The full suites are complete passing runs rather than a union of selected reruns. The focused four-case and restored-input capture receipts are additional checks. Raw current evidence is under `Logs/AuditFixes/2026-10-27/`; original reproduction evidence remains under `Logs/GameplayStoryAudit/2026-10-26/` and the earlier logs retained alongside the final runs.

The fresh configured combat matrix covers **204 configured encounter targets**, the **3 original starters** (aquafin, flampio, leafkit), **2 allocation policies** (balanced, none) and **3 seeds** (0/47/2026) at equal player/enemy encounter level, using generated native skills and a 120-round cap. Every target has every declared starter/allocation/seed combination; trial rows reconcile with the reported outcomes. Bot losses are observations, not automatic balance bugs. This deterministic domain run does not establish human campaign completion, fairness, pacing, physical-device timing or performance. The fresh native scan checks scenes/prefabs and object-reference integrity after `PreparePresentation` supplies the idempotent Battle fallback in memory; it does not claim those fallback bindings were authored into the saved production scene.

Final preservation covers **3,484 protected baseline files**, including **1,278 canonical monster files**, with no protected-input violation or duplicate GUID. No source scenes, Data, original metadata or monster production content changed in this fix pass. Main settings/packages and world/node IDs, enum/save values, rewards and scene indices remain preserved. The isolated Gilded importer passes are evidenced as **2 imports / 48 preserved subasset identities** across **8 texture metadata inputs**. Their copy-only top-level Sprite-ID metadata differences were restored from source before the final native verification and builds; the final parity receipt admits only the documented validation identity/build-serializer/context differences.

The main Editor's active Battle scene remains unsaved and protected. The APK contains saved files plus the validated code; unsaved scene edits are excluded. No physical Android device was connected for this validation. Android installation/upgrade, touch, device FPS/memory/thermals, subjective audio and a human 63–84-hour campaign remain unverified. Automated reachability, the fresh domain matrix and native journeys do not establish those claims. The earlier combat-matrix run remains preserved separately in the historical audit below.
<!-- audit-fixes-delivery:end -->

## Historical audit — original 26–27 October 2026 findings

The original record below is preserved as observed. Its words “current”, “open”, and “remaining” refer to that historical run and do not override the current delivery above.

### Verified fix checkpoint ? 27 October 2026

This checkpoint supersedes the original open-finding status below. The audited story guidance, dotted routes, Battle fallback, exploration readability, UI cue priority, native test fixtures and signing/tooling fixes are implemented. Original scene edits, monster assets, original metadata, world/save IDs and packages are preserved.

Fresh native verification: **1,490/1,490 EditMode**, **172/172 full PlayMode**, **4/4 focused flow cases**, **2/2 runtime art/route cases**, and **77/77 tooling tests** passed, with zero native failures or skips. The actual configured combat matrix completed **3,672 fights**, with zero stalls or illegal actions. All eight scenes and 139 prefabs have no missing-script/broken-reference findings after supported presentation initialization.

The blank editor preview was traced to a map definition unloaded across a Single scene switch; reloading after scene opening restores the painting. The renderer was unchanged. Runtime captures also confirm terrain behind the open Items drawer. Functional scene activation uses a bounded 180-second test allowance after an observed 87-second cold Editor load; overlay/input checks remain at 12 seconds. These are functional checks, not a load-speed certification.

The retained-certificate Android 1.0.3/code 4 build is in progress. The optional fresh Windows build was canceled on the user's request to build the APK immediately; no successful fresh Windows build is claimed. Bundled shader diagnostics remain under investigation and are not hidden. APK success, signature, manifest, integrity and alignment are not claimed until their receipts exist.

Evidence: `Logs/AuditFixes/2026-10-27/`. The historical audit and failed intermediate runs are retained. Device installation/touch/performance, subjective audio, human campaign pacing and unsaved Editor scene edits remain outside this validation candidate.

### Original audit record ? historical

This is the completed QA evidence record for the current `main` checkout based on `9c067d2`, including the scene/settings edits already present when the audit began. **Open findings remain; the checkout is not certified issue-free.** A passing build or a later passing repetition does not erase the failures retained below.

The requested Adventure map dotted travel/path lines are removed. Four confirmed story/guidance defects are corrected. Original monster content, world IDs, enum/save values, map connections, authored travel paths, rewards and scene indices remain unchanged.

### Findings

| ID | Severity / confidence | Finding and impact | Result |
| --- | --- | --- | --- |
| GST-001 | Medium; reproduced | Home and the exploration header used the older `CampaignJournal.Objective`, while the Journal used expanded quest state. A player could receive contradictory directions, and the expanded chapter/action separator was not handled by the Home card. | **Fixed.** Home, retained Sanctuary and field now read `WorldSession.GetQuestObjective`; the title/action views handle both separators. Three real UI fixtures failed before the fix and pass afterward. |
| GST-002 | Medium; reproduced | A landing completed by an older save could host a new unfinished investigation, but `HasNodeEvent` treated it as already explored. The footer offered Recenter and NEXT STOP could omit the investigation even though direct location dispatch could open it. | **Fixed.** Event availability recognizes the authored activity independently of old landing credit. Guidance checks activity/choice evidence, so an unavailable activity does not trap the player at the current stop. |
| GST-003 | Medium; reproduced | NEXT STOP skipped credited treasures and replayable return passages whose own story milestone was still missing. Existing interaction code could repair these records, but guidance did not direct the player back to it. | **Fixed.** The finite repair remains actionable until its flag exists. Reading guidance neither grants the flag nor repeats rewards. Treasure and portal regression cases pass. |
| GST-004 | Medium; reproduced | The old journal announced “story complete” from a completed Astral return node even when `concord-homecoming` was absent. Strict postgame rules correctly remained locked, contradicting the completion message. | **Fixed.** The final message requires the actual homecoming flag. The old record remains intact and can repair its milestone through the existing return interaction. No migration fabricates a choice or reward. |
| GST-005 | Low; requested presentation change | Synthetic dotted connectors covered the painted exploration paths and atlas. | **Changed.** The field/legacy map stop creating connectors; future atlas authoring omits them. Retained serialized connector components emit no mesh, so existing scenes also lose the dots. Original route metadata, adjacency and avatar path resolution are preserved. |
| GST-006 | Medium presentation defect; confirmed runtime fallback loss | Existing user-owned Battle scene edits removed the outer `Battle Environment` and `Atmospheric Shade`, clearing two outer-background bindings. Eight EditMode presentation/binding cases fail. Actual PlayMode captures confirm the inner painting renders in ordinary combat, but opening Items disables it while the outer fallback is absent; the backdrop becomes navy behind the fighters. Margins also lack the former outer fill. | **Open.** A narrow validation-only restoration clears all eight binding failures, proving their cause. It has **not** been applied to the active unsaved main scene. A review patch is retained as `battle-arena-repair.patch`; no inner-mesh fix is needed based on the runtime probe. |
| GST-007 | Medium; reproduced tooling failure | Five Python Battle HUD checks require obsolete object IDs, source hashes, a single skill row and older visibility rules. Their legacy migration fixture also fails on the present scene. | **Open.** 40/45 tooling checks pass. Do not run the legacy scene writer against production. Refresh its contract against the approved current presentation and guard its supported input before using it again. |
| GST-008 | Low; confirmed compiler warnings | Eleven distinct existing C# warnings cover deprecated object searches, the obsolete spritesheet importer API, a hidden `DestroyObject` method and an unused onboarding field. | **Open; pre-existing.** No warning suppression, package update or incidental API migration was performed. Exact sources are listed below. |
| GST-009 | Informational; observed environment warnings | The pinned local MCP archive is unsigned. Unity package resolution overrides requested versions, including requested URP 17.6.0 with the Editor's built-in 17.5.0 and several minimum dependency versions. | Recorded in the validation logs. Preserve the package inputs; these messages are not evidence of a gameplay failure. |
| GST-010 | Low; reproduced native test assumptions | The discovery/retreat test reused its pre-return seen-species set after revisiting a field that legitimately records more visible native creatures. A separate earlier unchanged-code run failed identically. Another functional flow demanded the retired outer Image instead of the surviving stage Image. | **Test contracts corrected and both rechecked passing.** Discovery now checks persisted current knowledge, retains every earlier sighting and rejects foreign additions. The flow still checks that the actual stage references the encounter's world art. GST-006 remains open. |
| GST-011 | Low; observed small-screen readability risk | At 360×640, exploration location/secondary feedback captions are difficult to read in the native camera renders. Main navigation and the recenter action remain distinguishable. | **Open.** Evidence: the ten `*-360x640.png` map captures. Font/zoom/placement changes need dedicated readability verification; physical-phone readability is not certified. |
| GST-012 | Medium test reliability risk; intermittent failure reproduced | `FieldStopsStayFixedWhileTheStorySkipsOptionalTrainerBranches` passes in the complete run, fails in the six-case follow-up with the sample-victory assertion, then passes on the final repeat. Its bot greedily selects damage for at most 12 turns and assumes victory in a legacy route fixture with varying encounter/skill state. Three other earlier same-HEAD transition/onboarding failures pass in both current runs. | **Open.** The observed variability is confirmed; a deterministic failing encounter state/root cause is not isolated. The failure message now records map/node, levels, turns, HP and equipped skills for the next failure. Do not retune gameplay or weaken victory assertions merely to obtain a green result. |
| GST-013 | Low QA tooling defect; reproduced preview/runtime disagreement | Direct edit-mode `PreviewBattle` captures omit the inner painting across the ten realms. Actual PlayMode captures show it correctly, with 1,075 custom-mesh vertices, an unculled renderer, the expected texture and opaque colors; disabling the mesh also renders the stock Image correctly. | **Open preview issue; not an ordinary-combat rendering defect.** Use actual PlayMode captures for visual closure. The exact edit-preview lifecycle cause remains unresolved. |

### Test evidence

Validation uses the separate filesystem project `C:/Users/studi/aevareth-gameplay-audit-20261026`, with the `CodexValidation/AevarethExplorationValidated` save identity. No production player save or historical detached worktree is a test target. No builder was run against the main project. Unity is 6000.5.6f1.

The copy contains saved files from disk. Additional unsaved edits in the active main Editor scene are preserved and are not included in this test candidate.

| Check | Result | Evidence / limit |
| --- | --- | --- |
| Full EditMode baseline | **1,441/1,449 passed; eight failed; zero skipped** | `editmode-baseline.xml`; 186.24 seconds. The eight failures are all GST-006. |
| Regression reproduction | **Nine failures / 11 cases; two passed** | `regressions-red.xml`. This includes the revised serialized connector expectation. |
| Targeted fixes and arena cause probe | **19/19 passed; zero skipped** | `regressions-green.xml`; 26.91 seconds. Eleven story/connector cases plus eight Battle cases with the arena repair present **only in validation**. The original audited Battle input was restored afterward. |
| Full EditMode after source fixes, original Battle input | **1,450/1,458 passed; the same eight failed; zero skipped** | `editmode-final.xml`; 172.33 seconds. No new failing case. |
| Full Python tooling | **40/45 passed; five failed** | `tooling-final.log`. The first run lacked PyYAML; rerunning with an isolated tool dependency produced the five concrete failures in GST-007. |
| Complete PlayMode | **169/171 passed; two failed; zero skipped** | `playmode-final.xml`; 1,161.73 seconds. The two original failures are the corrected assumptions in GST-010. |
| Six-case native follow-up | **5/6 passed; one failed; zero skipped** | `playmode-followup.xml`; 233.04 seconds. Both corrected cases and three earlier timing-sensitive cases pass; the field-route sample-victory case fails. |
| Final runtime diagnostics | **2/2 passed; zero skipped** | `runtime-diagnostics.xml`: the field-route case passes again, and a separate validation-only diagnostic captures real ordinary/custom-mesh, ordinary/stock-Image and item-drawer rendering. It does not erase GST-012's intermittent failure. |
| Native scene/prefab audit | **Eight scenes, 139 prefabs, 27,750 components inspected** | `native-inventory.json`; no missing-script/nonzero broken-reference findings. Two unassigned legacy outer-background bindings are recorded separately. Ten maps, 1,337 nodes, 785 activities, 95 quests, 225 puzzles, 51 challenges. |
| Actual configured combat matrix | **3,672 seeded fights; zero stalls or illegal actions** | `combat-audit.json`; 1,690 bot wins, 1,982 losses, 1–14 turns. Three original starters, generated native skills, none/balanced allocation, seeds 0/47/2026, equal encounter level, all configured target entries, 120-round cap. Losses are observations, not automatically bugs; this is not a human campaign or training-policy certification. |
| Map/Battle/Home visual captures | **44 native camera renders collected** | 37 map/arena/atlas/drawer editor previews, four Home objective host shapes, and three actual runtime Battle frames. The ten field previews show no synthetic dotted connectors. Editor previews are distinguished from real PlayMode states. |
| Windows64 Mono nondevelopment build | **Succeeded; zero errors, 487 warnings** | `build-receipt.json`; seven scenes, 795.58 seconds, 879,140,320 bytes. A successful build does not cancel failed presentation checks. |
| Built-player startup | **Alive at 30.41 seconds; no matched errors/exceptions** | `player-smoke.json` and `player-startup.log`. Startup survival only; no Android/device or complete Windows player campaign is claimed. |

Raw evidence is local under `Logs/GameplayStoryAudit/2026-10-26/`. The initial temporary audit helper used an API made obsolete-as-error by this Unity version; it was corrected to the locally reflected `objectReferenceEntityIdValue` before the successful native regression run. That helper exists only in the validation copy, not in production Assets.

The complete EditMode run includes both `RealmCampaignAuthorityReachabilityTests` route variants: actual activity/travel APIs reach all ten original guardians and the strict nine-flag ending. The oracle supplies battle victories. It does not demonstrate that a human played every encounter, optional branch or advertised duration.

### Remaining failure names

The eight current native EditMode failures are:

- `BattleExperienceTests.AuthoredManagedBindingsResolveToEveryVisibleCardAndBattleHeader`.
- `ReferenceBattleHudTests.VisibleFightersClearScreenEdgesAndHealthLabelsInEveryRealm` at the seven configured display/safe-area combinations: 1080×1760, 1080×1920, 1080×2400, 1080×2800, 1320×1760, 1080×2240 with 90/130 insets, and 1080×1920 with a 3840-wide display.

The five current Python failures are:

- `test_all_original_game_objects_and_gameplay_bindings_survive`.
- `test_arena_monster_and_combat_sources_are_unchanged`.
- `test_four_cards_share_one_row_with_equal_sizes_and_clear_gaps`.
- `test_old_containers_and_settings_are_not_visible`.
- `test_scene_migration_is_idempotent`.

### Compiler warnings

All eleven were present in the fresh baseline import before these fixes:

| Warning | Sources |
| --- | --- |
| CS0618: obsolete `FindFirstObjectByType` | `Editor/AdventureSceneBuilder.cs:766`, `Editor/BattleSceneBuilder.cs:272`, `Editor/MapSceneBuilder.cs:269`, `Tests/EditMode/CelestialHomeStarterTests.cs:53`, `Tests/PlayMode/AdventureFlowTests.Codex.cs:48` and `:90`, `Tests/PlayMode/AdventureFlowTests.HomeHub.cs:23` and `:50` |
| CS0618: obsolete `TextureImporter.spritesheet` | `Editor/GildedArtBuilder.cs:69` |
| CS0108: method hides inherited `DestroyObject` | `Runtime/UI/Theme/AevarethSettingsPanel.cs:534` |
| CS0414: assigned field is unused | `Runtime/UI/OnboardingScreen.cs:15` |

Paths above are relative to `Assets/_Aevareth_Monster_Realm`. The current player build reports 487 warning occurrences: the two retained runtime C# warnings and bundled inference shader variants. Its 42 distinct messages include integer division/modulus performance warnings, signed/unsigned mismatch, loop-variable shadowing, and unsupported `TRANSPOSE_OUTPUT`/`NON_UNIFORM_CONVGROUP_PER_OC` combinations. The shader messages come from the installed inference package (`Hidden/Sentis` and `ConvGeneric`); no package shader was edited or warning suppressed. The exact messages are retained in `build-receipt.json`.

### Additional source risks and unverified areas

- **Release signing risk, source-confirmed:** `tools/build-android.ps1:64–66` can generate a replacement key when the retained key is missing. For the established application, release tooling should fail closed and verify certificate continuity. This audit did not invoke signing, read passwords, replace keys or build an APK. The separate [production audit](production-audit.md) also tracks this hazard.
- **UI audio priority, possible user impact:** `AevarethUiAudio.Play` stops its single voice before each cue. A new incidental cue can replace a result cue. This is explicit current behavior; subjective impact and a priority/concurrency change require listening/runtime evidence. It was not altered here.
- **Human pacing and story quality:** the documented realm-hour targets remain unmeasured. Prompt counts, graph reachability and automated victories cannot prove a smooth 63–84-hour human campaign. First-play sessions must assess clue clarity, chosen witnesses, revisits, repetition and emotional continuity.
- **Physical/mobile performance and touch:** not certified by desktop Editor tests or a Windows build. No Android install/upgrade, store release, device FPS/memory/thermal, subjective audio or complete human completionist playthrough is claimed.
- **Coverage boundary:** revised native movement tests independently observe travel/save timing, but sample the production path resolver for the expected trace. Existing path unit tests assert authored bends and reverse traversal separately; visual alignment with paintings is checked through captures, not inferred from the shared resolver.

The four earlier cases referred to by GST-012 are `FieldStopsStayFixedWhileTheStorySkipsOptionalTrainerBranches`, `PointerAttackAndSkillDefeatTrainerAndSaveCompletionWithoutAllowingCapture`, `StarterSaveIsPermanentAndOwnershipIsDeduplicatedAcrossRestart`, and `TutorialPersistsEachPageAndCompletedJourneysNeverReplayIt`. Their earlier raw failures remain in `Logs/ProductionUpgrade/2026-10-26/playmode.xml`. Only the first reappears during this audit's scoped recheck; the other three are not reproduced.

### Preservation and review

The baseline hashes include 4,861 Unity project inputs, all **1,278 monster files**, and **2,594 original metadata files**. The current preservation check reports no change to protected input content: original monsters/metas, Data, Resources assets, scenes, prefabs, packages and Project Settings. Existing user edits are compared against their starting bytes, not reverted to Git HEAD. One new regression script has its own new metadata/GUID.

The gameplay C#, scenes, art, Data and original metadata in the validation copy match the delivered files. Expected copy differences are its separate save identity and Unity's nondevelopment-build serialization removing `RenderingDebuggerRuntimeResources` from the URP runtime-settings list. The original main URP asset remains byte-identical to the audit baseline. The context document now includes this delivery record; temporary audit/diagnostic helper scripts exist only in validation and local evidence.

All development remains on `main`. No worktree, branch change, commit, push or release was created for this audit. The main Editor's Battle scene was unsaved at baseline and remains outside the validation/authoring targets.

Independent read-only review found no confirmed actionable C# regression in the fixes. It specifically checked legacy credited nodes, activity/choice gates, chosen witness branches, finite milestone repair, finale requirements and retained travel/save behavior. The prepared arena patch remains a review artifact, not an applied production change.
