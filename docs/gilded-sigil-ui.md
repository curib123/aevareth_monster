# Gilded Sigil UI

The seven approved concepts in `docs/ui/sigil-review-2026-10-24/` define the
parchment, ink-teal and antique-brass presentation for Onboarding, Character
Selection, Starter Selection, Loading, Home, Codex and the Adventure atlas.
This delivery supersedes the visible four-tab Celestial Crest composition.

The game uses native uGUI controls. Text, identity inputs, monster sprites,
HP/recovery, selection, discovery, filters, world locks and navigation remain
independent from painted backgrounds and ornaments. Header and dock share the
same builders and components across Home, Codex and Adventure. The dock contains
Home, Adventure and Codex. Currency remains display-only zero; the bag has no
inventory action.

The dedicated Companions page has no visible launcher. Home's collection card
body selects the active monster; its artwork opens that owned monster's existing
training interface. The large active-monster nameplate also opens training.
Training preserves stat spending, learning, equipment and finite skill-use rules.
Opening a non-active monster for training does not select it. Retained collection
APIs and original content remain available for compatibility.

`GildedLayout` stores reference-space rectangles at 941 × 1672. Its logical
portrait is fitted to the safe area and centered on tall, tablet and wide hosts.
It also observes parent-canvas changes before rendering. `MonsterCardPanel`
supports full and compact Gilded variants, while keeping live presentation state
in the existing owner. Unknown Codex entries use a neutral question-mark sigil,
concealed metadata and the existing discovery rules. Detail actions, produced
forms, front/back artwork and all 120 read-only skill entries remain accessible.

Adventure uses the existing ten-world geography, panning, travel and unlock rules.
Its Codex opens locally, restoring inspected world and camera on return; it does
not travel through Home. Field Codex and settings participate in the owning
presenter's navigation and modal gating. Atlas settings use existing presentation
preference keys. Header/dock hide during the retained travel cinematic.

`GildedLoadingScreen` is a reusable Resources prefab over existing asynchronous
transitions, with no new scene, artificial delay or progress claims. It cleans up
on completion/failure and respects reduced motion. The seven scene indices and
original scene GUIDs remain intact.

## Editing the presentation

Shared artwork and sprite regions live in `Art/UI/Sigil/`; colors, typography and
surface composition are centralized in `GildedArtBuilder`. `GildedChromeBuilder`
authors reusable header/dock treatments. The `GildedSceneBuilder` partials author
setup, Home/Codex and atlas composition. Serialized references and placement arrays
can be adjusted without changing gameplay definitions or save schemas. The
Gilded rest-card and loading prefabs are independent reusable assets.

Explicit authoring uses `Aevareth.Editor.GildedSceneBuilder.BuildAndRender` in the
disposable CodexValidation/AevarethExplorationValidated project, with
`AEVARETH_PREVIEW_DIR` outside Assets. It refuses modified loaded scenes and does
not run on import. Older full-scene builders describe historical presentations;
running one will intentionally recreate its own older composition.

## Evidence

Native Unity render sets and test XML/logs live in `Logs/Sigil/2026-10-24/`.
The seven delivered portrait renders are in `docs/ui/sigil-implemented-2026-10-24/`.

| Screen | Implemented Unity render |
| --- | --- |
| Onboarding | [View](ui/sigil-implemented-2026-10-24/01-onboarding.png) |
| Character selection | [View](ui/sigil-implemented-2026-10-24/02-character.png) |
| Starter selection | [View](ui/sigil-implemented-2026-10-24/03-starter.png) |
| Loading | [View](ui/sigil-implemented-2026-10-24/04-loading.png) |
| Home | [View](ui/sigil-implemented-2026-10-24/05-home.png) |
| Codex | [View](ui/sigil-implemented-2026-10-24/06-codex.png) |
| Adventure | [View](ui/sigil-implemented-2026-10-24/07-adventure.png) |

`Previews` contains the seven screens plus Codex detail/unknown states at
1080 × 1920, 1080 × 2400, 1536 × 2048 and 1920 × 1080. `NativeCaptures` records
settled input journeys; each JSON records whether its optional framebuffer image
was available in batch mode. The guarded application receipt records the exact file
manifest, original-input preservation, backups and GUID checks.

Validation uses an isolated save identity. Main Editor scene setup and player
saves are preserved. No physical-device, release APK or device-performance claim
is implied by editor rendering and native input tests. The images are faithful
native interpretations with live content, not a claim of mathematical pixel
identity across all devices.

Final isolated verification, 25 October 2026: explicit authoring exited 0 with
zero C# compiler errors and 36 rendered screen/state/host PNGs. The full EditMode
suite passed 1,228 of 1,239 cases, with zero skips; all 11 failures match the
established ReferenceBattleHud baseline. All ten new Gilded acceptance checks
passed. The full suite is not claimed green.

Thirty-five affected native input journeys have passing results across the final
runs: 34 passed in `play-final2.xml`, its sole field journey passed after its
camera-settlement fixture correction, and all nine cases affected by the final
layout work passed again in `play-ui-final.xml`. These cover pointer and keyboard
training, active evolution, rest recovery, startup identity/back/confirm/reload,
settings/title return, read-only Codex/filter/form/skills, atlas/field Codex and
modal focus/camera/save preservation. Failed intermediate evidence is retained.

Independent review corrections include loading's initial fit, navigation links,
unknown-entry concealment, detail contrast, artwork/nameplate hit targets, field
launcher activation and tablet card containment. The bounded follow-up has no
remaining actionable finding. Guarded delivery includes backups, all 1,278
canonical monster files preserved, original GUIDs and seven scene indices intact,
and exact verification in `Logs/Sigil/2026-10-24/verification.json`.
