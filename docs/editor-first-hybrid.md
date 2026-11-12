# Editor-first hybrid presentation

The existing game keeps C# ownership of combat, inventory transactions, rewards,
progression, navigation and saves. Saved scenes and prefabs own fixed presentation
structures. Runtime presenters bind state and callbacks, calculate responsive
layouts, and instantiate or pool authored templates. Procedural native graphics
still draw their state-dependent meshes; they do not construct screen trees.

## Editable assets

All paths below are under `Assets/_Aevareth_Monster_Realm/`.

| Surface | Authored ownership |
| --- | --- |
| Battle item drawer, product row, selection and effect image | Existing Battle scene; BattleItemView and BattleScreen Inspector fields |
| Skill artwork and fallback status | Resources/Aevareth/UI/SkillArtwork.prefab and SkillStatusFallback.prefab |
| Shared skill VFX, animation, sounds and persistent designs | Existing 120 Prefabs/Skills assets and their existing presentation catalog |
| Inventory, shop and target/detail templates | Prefabs/UI/CommerceShell.prefab and existing scene bindings |
| Journal and camp sheets | Prefabs/UI/AdventureJournalSheet.prefab and AdventureCampSheet.prefab |
| Presentation audio | Resources/Aevareth/UI/PresentationRuntime.prefab: one UI, two music and six SFX voices |
| Dynamic decorative images | Resources/Aevareth/UI/DecorativeImage.prefab |
| Starter arrows, avatar mesh components and input/fade groups | Existing Starter Selection, Home and World Map scenes |

A shared skill presentation is selected by skill ID, independently of which
monster uses that move. No monster-specific copies or new combat rules were
introduced. All original skill prefabs, monster content, world data and audio
content retain their bytes and identities.

Fixed commerce construction helpers compile only in the Editor. Runtime audio
uses serialized voice references; listener-pause policy is stored on the UI audio
component because Unity does not serialize AudioSource.ignoreListenerPause.
Training refreshes update HP, hints, selected tabs and progression without
restyling authored typography or surfaces. Runtime skin installation does not
rebuild or restyle scenes.

Home's saved companion portrait has an authored sleep effect and Sleep/Wake
control. Sleeping companions display the existing back-facing sprite for their
current form; awake companions display the front. Authored visible bounds keep
both the portrait and its animated Zzz aligned to the artwork rather than the
transparent PNG padding. Rest cards and collection rows follow the same state.
The explicit `Author Home Sleep Control`, `Author Home Sleep Effect`, and
`Author Home Sleeping Sprite Bounds` Editor tools add these bindings to the
existing Home scene without rebuilding it. `Author Sleep Recovery Visuals` adds
the HP-driven silhouette reveal, Zzz glyphs, motes and recovery feedback to the
hero and the rest-card template (see `docs/sleep-recovery-visuals.md`).

Sleep presentation starts automatically when HP is below half. A manual choice
is session-local: a companion manually put to sleep stays asleep until woken,
and one manually woken below half stays awake until it recovers to at least half;
a later drop below half triggers sleep again. Battle members do not show as
sleeping. Passive HP and skill-use recovery continue under their existing rules
whether the companion is awake or sleeping, and no save format changes.

Home's Inventory, Rewards and Sleep controls are one authored vertical stack
(`Home Quick Actions`, a `VerticalLayoutGroup` centred between the header and the
companion plaque): three icon-only buttons of one size with even spacing and one
right margin, in that order from the top. Inventory left the header; the header's
`_bagButton` still points at it, so the header keeps opening Inventory, and a bag
that is not a child of its header is positioned by its scene instead of the header.
The header's wallets fill an authored `_walletBand` (compact on Home and its Codex)
and take the bag's old space. The collection heading reads "Party Companion". The
explicit `Author Home Quick Action Stack` Editor tool applies all of it to the Home
scene (idempotent; the older `Fit Home Sleep And Rewards Icons Above Health Panel`
tool now leaves a stacked Home alone).

The Codex Captured / Equipped tab lists the saved party first, in slot order, then
every other captured monster in its usual order (`MonsterCodexIndex.PartyFirst`).
The view rebuilds the list from the saved party after every equip, unequip, wake or
removal, so the order and the EQUIPPED / RESERVE labels always match the save.

Commerce reuses its saved detail sheet and pools authored product and target
rows between refreshes. Battle message refreshes and header avatar/layout
refreshes preserve Inspector typography and colors. Explicit Editor builders
author their default styles. A commerce-bound header owns its settings action;
Home and World Map retain their existing modal and gameplay owners.

## Authoring tool

`Tools/Aevareth/Author Editor-First Hybrid (Validation Only)` invokes
`Aevareth.Editor.EditorFirstHybridAuthoring.Author`. It adds missing bindings in
the disposable `C:/AevarethCleanupValidation-20261029` project with identity
`CodexValidation/AevarethExplorationValidated`. It rejects the main project and
unsaved loaded scenes. It does not run during import or Play Mode entry.

Static skin baking uses the enabled scene hierarchy, preserving ancestor-based
Gilded exclusions. It does not apply an unrelated skin to standalone prefab
assets. Existing authoring markers and training style flags prevent repeated
runs from resetting designer tuning. Existing explicit carousel, commerce and
battle builders also author the newly required controls and voice bindings.

Legacy settings test assets are under Tests/Fixtures, outside shipping Resources.
Original scene indices, asset GUIDs, save formats and production settings remain
unchanged. No main Editor scene was opened or saved by the migration tools.

## Verification

Validation used Unity 6000.5.6f1-x86_64 with graphics in the isolated identity.
Final Windows player-script compilation succeeded: 24 assemblies, zero C# errors,
Unity exit 0. This is script compilation, not a new release executable or APK.

The broad EditMode run covered 1,691 cases: 1,685 passed and six failed. The two
introduced ownership/palette failures subsequently passed in the 55/55 focused
recheck. Across current test identities, 1,687 cases have passing latest results;
four pre-existing UnusedInferenceShaderBuildPolicyTests still require the absent
optional inference package. No tests were disabled or skipped.

The selected native PlayMode run covered 60 cases: 55 initially passed. The five
failures exposed first-cast audio gain initialization and stale synthetic mesh/
input-readiness fixtures. Their 11/11 focused recheck passed after repair; all 60
distinct selected native cases now have passing latest results, zero skips.
These cover commerce, item cancellation, journal/rest, training/save commands,
starter arrows, avatar silhouettes, audio policy, shared skills and status pools.
This was focused native coverage, not the entire PlayMode suite.

The native journal-evidence journey also passed with five camera render-target
captures at 360x640, 1080x1920, 1080x2400, 1536x2048 and 1920x1080. All five were
visually inspected: readable text, complete parchment panels and retained close/
back controls. Batch framebuffer ScreenCapture produced geometry receipts only;
the PNGs are actual camera renders, not physical-device screenshots. A stale test
capture helper now calls RealmPanel.ApplyLayout instead of reflecting an obsolete
zero-argument Fit signature. The portrait composition in wide captures is retained.

All 3,707 protected inputs match source and candidate SHA-256 hashes, including
all 1,303 monster files and 120 skill prefabs. Original metadata GUIDs, domain/Core
sources, world data, art/audio content, packages and production ProjectSettings
are unchanged. Twenty-two candidate presentation files were hash-verified before
application to main. No player saves or active main scenes were used for tests.

Raw authoring logs, protected hashes, test XML, applied-file receipts and captures
are local under `Logs/EditorFirstHybrid/`. No main Editor post-copy reload, device
input, subjective audio audition, release packaging or performance certification
is claimed.

## Main checkout UI namespace refresh, 2026-10-29

The main checkout still lacked compiled uGUI, Input System and TextMeshPro
assemblies and had stale generated C# projects, despite the isolated validation
copy compiling. The source `using UnityEngine.UI` and
`using UnityEngine.EventSystems` directives remain necessary and unchanged.

Restored the previous `com.unity.ide.visualstudio` 2.0.26 integration pin, which
supports Unity project generation for the installed VS Code Unity extension.
The existing runtime package versions remain unchanged. A fresh main-project
batch import and `UnityEditor.SyncVS.SyncSolution` completed with zero C# errors
and exit 0. No builders, Play Mode or player saves were used. All 5,192 source
and production-settings inputs match their hashes from before this import.

The regenerated runtime IDE project builds with zero errors and one existing
JSON-serialization field warning. The full regenerated solution also builds
with zero errors and 26 existing warnings, recorded in
`Logs/UiNamespaceRepair/ide-solution-build.log`. Isolated native Windows player
script compilation again passed for 24 assemblies, exit 0.

Removed the unreferenced orphan `Assets/_Aevareth_Monster_Realm/Docs.meta` whose
folder had already been deleted. Moved CampaignLevels.cs and its original
metadata from Runtime/Adventure to Editor with byte-for-byte preservation; its
only consumer is RealmLevelTuningBuilder. No levels or game rules were changed.
The remaining runtime candidate SanctuaryPresentation is retained because an
explicit scene builder still authors that runtime ambience component.

The two obsolete local Assembly-CSharp generated projects were removed. The
current `aevareth_monster.slnx` remains on disk and is regenerated by Unity, but
is now ignored and untracked alongside the other generated project files. This
keeps stale machine-generated project references out of repository history.
Raw source hashes and import/compilation receipts are in `Logs/UiNamespaceRepair/`.


## Shared Home and Codex monster details

The Home companion nameplate and monster taps use `HomeScreen.OpenMonsterDetails`, which opens the existing `MonsterCodexView.OpenDetail`. Codex cards enter the same detail hierarchy through `OpenEntry`. These are one shared implementation and, within Home, the same component and detail object. No duplicate monster-details screen was added.

The common layout now gives the monster name greater emphasis, places the front/back action below the visible artwork, and groups evolution, current/reference stats, field notes, training, equipped skills and the monster's skill progression in reading order. Both callers retain their return behavior: direct Home details close to the tapped companion; Codex details return to the selected card and list position. Read-only browsing retains unknown and locked-form silhouettes and cannot grant sightings, ownership, stats, skills or save writes.

Each MonsterDefinition owns an Inspector-editable list of 21 existing skill IDs. Its first entry unlocks at level 1 and the remaining entries at levels 5 through 100 in steps of five. SkillLearning derives the available moves from that list and the monster's level; saved legacy choices remain in the save data but cannot grant moves outside the progression. Equipment retains four slots, with unused slots empty until skills are available. The explicit `Tools/Aevareth/Project/Author Monster Skill Progressions` operation populates the initial catalog and refuses to replace a different authored list.

Verification on 2026-10-29 used the disposable `C:/AevarethCleanupValidation-20261029` project with its validation save identity. The 36 selected EditMode identities have passing latest results (35/36 initial, 7/7 focused recheck after correcting a new assertion to exclude transparent sprite padding). All three selected native PlayMode cases passed, including actual Home/Codex taps reusing the same component and detail object, front/back previews, caller-specific focus restoration, locked forms and byte-identical world/profile saves. Runtime C# compilation passed with zero errors and one existing serialized-field warning.

Camera previews were visually inspected at 540x960, 768x1024 and 1280x720, plus a locked Essence preview; 540x1200 was also rendered. Existing portrait framing in landscape is retained. All 3,108 protected monster/art/data/audio/prefab inputs matched the preceding SHA-256 baseline. No scene, prefab, metadata, save format or gameplay changes were needed. Raw receipts and before/after camera renders are local under `Logs/MonsterViewRefresh/`. This is focused native and camera-render evidence, not physical-device validation.
