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
