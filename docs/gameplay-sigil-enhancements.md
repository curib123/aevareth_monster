# Adventure, exploration and battle Gilded Sigil enhancements

Delivered 25 October 2026, following onboarding commit `95a9935`, synchronized to
`origin/main` before this work. This delivery enhances the approved parchment,
ink teal and brass presentation using existing assets. It adds no packages or art.

## Discovery and world appearance

Unknown Adventure and Codex monsters show a solid black base-form silhouette.
Names, form details and other undiscovered information remain concealed. Pooled
cards restore produced evolution art and its normal tint when already discovered,
and reset correctly when reused for unknown or empty entries. Field-visible wild
discovery continues through the existing session authority.

Only locked world medallions are black, with a gold lock. Available and completed
world markers keep their elemental colors. Unlock animation now illuminates the
actual visible elemental glyph and face. This does not change access rules or
black out the existing atlas landscape painting.

## Exploration

The field reuses the shared header and three-tab Home/Adventure/Codex dock, with
the current travel/action control above it. Journal, guide, stop captions, minimap
and dialogs use the existing shared surfaces. Settings pauses the field and
restores its input and selected control without moving the hero or writing saves.

Travel framing retains both the hero and landing point, including outward road
curves while zoom eases. Temporary disable/re-enable retains the camera target.
Explicit initial focus centers the playable pair in the safe viewport. Arrival
refresh reads the committed session node before rebuilding markers and camera.
Existing roads, movement duration, legal branches, encounters and save-on-arrival
remain authoritative.

## Battle

Health plates, action buttons, a readable turn-feedback strip and results use the
same modular Gilded surfaces. Original arenas, actors, four skill controls,
capture, retreat, animation, VFX, SFX and reward/progression presenters remain.
The feedback strip stays visible during and after accepted non-terminal turns;
the result overlay renders above it. Reapplying the skin preserves readable result
labels and the shared button treatment.

`GildedBattleView` owns presentation only. The focused
`GildedSceneBuilder.EnhanceGameplayAndRender` authors only the existing World Map
and Battle scenes and renders six states in four shapes. It requires the isolated
validation identity and an external `AEVARETH_PREVIEW_DIR`, rejects dirty loaded
scenes and restores the scene setup. Do not run broad builders to refresh this UI.

## Verification and preservation

Final isolated verification: **1267/1267 EditMode tests**, **33/33 final native gameplay checks**, **11/11 native camera/guided-travel checks**, and the focused battle-feedback regression **1/1**, all zero failures/skips and Unity exit 0. There are **44 distinct native test cases** across those runs; the focused feedback test is also included in the final gameplay run.

The final gameplay filter covers Gilded navigation and direct training, Codex browsing/pool reuse, world unlock interruption/reveal, native trail encounters, trainer/wild battles, capture/retreat, committed progression and evolution interruption, audio/reduced-motion VFX, unskippable story, saved tutorial pages, starter durability and returning-save routing. The complete native suite was not rerun: three older CompanionTraining launcher tests still target the intentionally removed Companions page. The preceding native batch passed31/33; its two older navigation fixtures searched inactive objects and found both reusable header Settings buttons. Their lookup now requires the visible active-scene control, without changing product behavior or assertions. No new skip was introduced. The full EditMode run retains all-world/form/contact bounds checks; its preview-canvas fixture now initializes a valid WorldSpace canvas instead of measuring the serialized zero-scale inactive ScreenSpace transform. Unknown-card expectations follow the new silhouette requirement, and the original five-argument silhouette fitting API remains available. New regressions were observed failing before their fixes, including camera pause/curve framing, saved arrival, unknown tint, visible locked glyph, result overlay order/contrast and turn-feedback visibility. One independent bounded review identified the feedback lifecycle issue; its red/green regression and follow-up resolved the finding. Final native authoring exited 0 and produced 24 renders (six states across four shapes).

All tests and native rendering ran in the disposable
`CodexValidation/AevarethExplorationValidated` project. The player's saves and open
main Bootstrap scene were not used for testing. The guarded delivery backs up
overwritten files and verifies candidate hashes, all 1,278 canonical monster
files, original GUIDs, other original scenes, data, prefabs, packages, settings,
seven build indices and unchanged main Editor scene setup. Existing enum/save
identities and schemas remain unchanged. Unrelated untracked Build Profiles were
preserved and excluded.

Six portrait previews are in [the delivery gallery](ui/gameplay-sigil-2026-10-25/).
All 24 portrait, tall, tablet and wide native renders, before renders, test XML,
Unity logs and the application receipt are retained locally under
`Logs/GameplayEnhancement/2026-10-25/`. Planning/review working files remain ignored
under `docs/gpt-plans/`.

Validation demonstrates isolated Editor compilation and the exercised native
flows. Main Editor post-copy compilation, a new standalone release build,
physical touch devices, subjective audio audition and performance benchmarks
were not performed for this delivery. Earlier packaged Windows previews predate
these enhancements.
