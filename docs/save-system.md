# Save system: autosave, New Game, Load Game and portable saves

GodMon Monsters of the Gods saves offline. Nothing in this system needs a
network or broad Android storage permissions.

## Ownership

| Concern | Owner |
| --- | --- |
| Character, starter, onboarding stage, Home tutorial status/step | `JourneyProfileStore` (`journey-profile.json`, schema 4) via `AppRoot` |
| World, party, monsters, skills, inventory, quests, pending battle | `WorldSession` / `WorldProgress` (`world-progress.json`) |
| Storage location, `AEVARETH_TEST_SESSION` isolation | `JourneySavePaths` |
| Portable export/import, New Game, backups, crash recovery | `PortableJourneySaves` (Core) |
| Native/Editor file dialog | `SaveFilePicker` (`ISaveFileDialog`), `SaveFileFlow` |
| Title UI | `OnboardingScreen` + authored `SaveDialog` in the Onboarding scene |
| Settings UI | `SharedSettingsView` → `SaveDataSection` + authored `SaveDialog` in `CommerceShell.prefab` |

There is no second persistence system. Portable saves copy the two canonical
documents byte-for-byte; the world document's schema is versioned by `WorldSession.CurrentSaveVersion`.

Both GodMon title versions use the original `aevareth_monster` directory for
desktop journey documents and backups. On Windows, a missing presentation setting
is carried forward from the most recent prior Unity preference location that
contains it. Android keeps the `com.DefaultCompany.aevareth_monster` package and
its app data directory.

## Autosave

Every `WorldSession` command that changes progress commits through its
transactional `TrySave` (temporary file, fsync, atomic replace, retained
backup). Profile changes commit through `JourneyProfileStore.Save`. Both run
after a successful state change, never per frame, so there is no extra
background writer and no application-pause flush is required: nothing
important is held only in memory. Settings shows an autosave indicator
("Autosave on - saved Nov 9, 14:03", or a warning if saved data needs
attention). There is deliberately no manual Save button.

## Title screen

* **New Game** – with no save, goes straight to character creation. With any
  save it shows a confirmation; confirming backs up both documents to
  `SaveBackups/before-new-*` and then starts a fresh journey.
* **Load Game** – dialog with **Continue Autosave** (disabled when no save
  exists) and **Load Save File**. Picking a file shows a preview (adventurer,
  world, export date) and asks before replacing progress.
* Escape / Android Back dismisses the dialog (Input System).

## `.aevsave` format (format 1)

A JSON package: `format`, `createdUtc`, `testSession`, `appVersion`,
`profileVersion`, `worldVersion`, `characterName`, `worldId`, base64 `profile`
and `world` documents, and a SHA-256 `digest` over both. Metadata is
informational; the preview shown to players is derived from the validated
documents. New optional fields may be added without changing `format`; a higher
`format` is rejected as "made by a newer version".

Validation order (nothing live is touched until all pass): file exists, size
<= 8 MB, is JSON, supported format, matching environment, base64, checksum,
`JourneyProfileStore` accepts the profile (all legacy versions), `WorldSession`
accepts the world document (versions 1 through `WorldSession.CurrentSaveVersion`).
Failures are classified (`SaveProblem`) with path-free messages.

## Transactions and recovery

Import, New Game and backup restore share one transaction:

1. Copy both live documents to `SaveBackups/<kind>-<time>-<id>` and write a
   `backup.complete` marker.
2. Write `SaveBackups/pending-transaction.json` (backup name + intended digest).
3. Replace both documents atomically one at a time, reload the session.
4. Reload failure or any exception: restore the backup, reload again.
5. Delete the journal.

If the process dies in the middle, `AppRoot.Awake` calls
`RecoverInterruptedTransaction` before anything is read: if the live documents
already equal the intended result the journal is dropped, otherwise the backup is
restored. Backups are never deleted automatically.
`PortableJourneySaves.ListBackups/RestoreBackup` expose them (no UI yet).

## Scenario progress and EXP curve (world schema 17)

`world-progress.json` now includes the scenario quest cursors/statuses, exact completed steps,
choices, counters, player EXP, explicit world milestones, encounter outcomes, achievements,
capture opportunities and exclusive ending selections. Permanent reward source claims continue
to use the existing commerce claim collection. The same transaction commits effects, rewards,
claims and quest progression; failed writes do not publish the candidate state.

The saved `experienceCurve` identifies the coefficients used to interpret cumulative monster
EXP. Existing versions retain their legacy migration path; later curve changes preserve earned
level and fractional progress, including pending growth receipts. Finish a pending battle under
its saved curve before switching profiles. Opening an old document does not overwrite it.
For compatibility with existing fixture writers, an omitted schema-17 `experienceCurve` means
the pinned version-1 coefficients (`34, 7, 1, 168`), regardless of the active balance profile.
The reader migrates from that source if needed; every new write includes the current snapshot.
Explicitly supplied invalid profiles remain rejected.

Disabling exploration content never clears progress. The reader derives permanent reward claims
from surviving pre-17 completion evidence and recognizes the earlier exploration-reset cohort
without inventing erased story choices or paying retired rewards again. See
`docs/scenario-architecture.md` for activation, migration limits and validation requirements.

If atomic replacement is unsupported, the world session now refuses the write and retains the
previous document rather than overwriting it with a non-atomic copy. Profile and portable-save
fallback paths retain their earlier behavior and require their existing native regression checks.

## Wild and captured forms (world schema 19)

`monsterForms` saves each new wild companion's captured stage and acquired-level anchor.
`wildEncounterGenerations` saves the resolved-individual count for each world/node. These
collections participate in the existing candidate-state copy, atomic write and portable save
flows. A failed capture/result save publishes neither the form nor the next generation.
Versions 1–18 continue to derive companion forms from level unless a new capture adds an
anchor. Pending battle snapshots add explicit forms under `formVersion = 1`; legacy snapshots
retain level-derived compatibility. See [wild evolution stages](wild-evolution-stages.md) for
generation, progression, validation and the native test gate.

## Three-stage evolution and retired Guardians (world schema 22)

Old Stage 4 and 5 companion anchors and suspended battle forms load as Stage 3. Pending
progression keeps supported evolution and skill reveals and skips the removed forms.
Earned EXP, allocated stat points and the historical training bonuses at levels 40 and 80
carry forward for eligible families. The original save file stays in place until the next
successful save.

The loader drops the [retired evolution relics](ultimate-evolution-relics.md) from old
inventories and retains other items. Prior Guardian ownership, progression and reward claims
stay in saved data for compatibility. The active roster excludes the retired species, so a
party made up entirely of retired Guardians falls back to the starter. If a suspended fight
uses a retired Guardian, the game clears that fight through an atomic save and lets the player
retry the same node with its current opponents. Completed boss nodes and travel checkpoints
retain their saved progress. See [Guardian retirement](guardian-companion-rewards.md).

## Gameplay balance and capture protection (world schema 27)

The loader anchors forms earned under the earlier level-10/20 evolution curve
before new encounters use level 15/40. Captured-form anchors, released companions'
retained records, EXP and allocated or unspent training points survive migration.
An accepted earlier battle carries `legacyCampaignBalance` until it ends, retaining
its saved trainer levels, species order, forms, strategy, skill uses and RNG even
after another schema-27 checkpoint. Inferred legacy wild previews and restoration
use the same stage helper. Old rule snapshots leave the new utility-AI and Divine
capture-protection flags false; newly created battles enable them.

`divineCaptureFailures` stores bounded, unique per-family counters. A Prism attempt
changes the counter in the same transaction as its inventory deduction, receipt
and battle checkpoint. Successful capture clears it, failed writes publish no
change, and retries reuse the accepted receipt. Resume checks the battle's frozen
counter against progress. Invalid counter records protect the source document
from overwrite. Endless challenge identity and already adjusted stats are frozen
in the battle snapshot; restoration never applies the modifier a second time.

The production-source .NET harness exercises these transactions with a field-based
JSON adapter. It does not replace native Unity `JsonUtility`, EditMode, PlayMode or
portable-save validation; see [gameplay balance](gameplay-balance.md).

## Home tutorial progress

The interactive Home tutorial stores `homeTutorialStatus` and `homeTutorialStep` in the journey profile
(schema 4), so it is covered by autosave, New Game, Load Game and `.aevsave` packages without any new file.
Versions 1-3 load unchanged: already-complete journeys become `NotOffered` (Replay only). See
`docs/home-tutorial.md`.

## Test isolation

* `SaveLocation.Default` follows `JourneySavePaths`, so a session started with
  `AEVARETH_TEST_SESSION` reads and writes only `Temp/AevarethTests/<token>`.
* Packages carry `testSession`; production refuses test packages and vice
  versa. Test exports are named `Aevareth_TestSave_*`.
* `AndroidCheatTestBootstrap` is compiled only with `AEVARETH_ANDROID_CHEAT_TEST`
  and a separate application id, so production APKs never receive that data.
* EditMode tests use `SaveLocation` objects on OS temp folders and never touch the
  player's saves.

## Android

`Assets/Plugins/Android/AevarethSavePicker.androidlib` is a Gradle library with
`SavePickerActivity`, using `ACTION_OPEN_DOCUMENT` / `ACTION_CREATE_DOCUMENT`
(Storage Access Framework). No storage permission is declared; selected files
are streamed (8 MB cap) between the document URI and the app's private cache,
which `SaveFileFlow` deletes afterwards. Errors never include file paths.

## Re-authoring

Menu: *Tools > Aevareth > Save Data*. Both commands are explicit, additive and
idempotent, and are meant for a closed batch Editor with
`AEVARETH_TEST_SESSION`:

    Unity -batchmode -nographics -quit -projectPath . \
      -executeMethod Aevareth.Editor.SaveDataUiAuthoring.AuthorAllBatch

## Tests

* EditMode `PortableJourneySavesTests`, `SaveDataUiBindingTests`
* PlayMode `StartupFlowTests.SaveLoad.cs` (title and Settings flows on the real
  saved scenes)

Not covered by automation: the Android Storage Access Framework dialogs
(requires a device), and visual review on physical screens.
