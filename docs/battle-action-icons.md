# Battle action artwork

Retreat and Switch use the painted teal, navy, and warm-gold materials of the Home action icons. The existing Home
inventory bag is shared directly with Battle Items. Exact generation prompts and file hashes are recorded in
`battle-icon-art.json`.

## Canonical sprites

Paths below are relative to `Assets/_Aevareth_Monster_Realm/`.

| Action | Artwork | Existing sprite path |
| --- | --- | --- |
| Retreat | A leftward adventurer boot with a short motion trail | `Art/UI/Battle/battle_action_retreat_icon.png` |
| Switch | Opposing arrows showing an exchange | `Art/UI/Battle/battle_action_switch_icon.png` |
| Items | The exact Home inventory satchel | `Art/UI/Generated/Icons/Navigation/header_inventory.png` |

The two Battle PNGs replace their existing files in place. Their `.meta` files, GUIDs, pivots, and single-sprite
identities remain byte-identical to the base revision. Android import settings remain 256 pixels, ASTC 5x5,
compression quality 70, no mipmaps, and no read access. Exact-path Git attribute exceptions keep only these two new
PNG payloads self-contained; other artwork retains its existing storage policy.

`BattleElementBadgeAuthoring.ArrangeCompactBattleControls` now selects `header_inventory.png`, matching the existing
`UnifyItemBagArtwork` assignment. This closes an older authoring path that could restore `nav_bag.png`. Action handlers,
button geometry, confirmation behavior, battle rules, saved data, and all Home/currency sprites are unchanged.

## Import and verify

Retreat and Switch need ordinary Unity asset import because their existing paths and GUIDs are retained. For a saved
scene still using an older bag, use the existing narrow assignment entry point:

```text
-executeMethod Aevareth.Editor.BattleElementBadgeAuthoring.UnifyItemBagArtwork
```

Run it only in a closed, clean batch Editor with a fresh `AEVARETH_TEST_SESSION`, following
[the Unity setup](claude-unity-setup.md). Inspect and commit any resulting saved-scene change. The broader
`ArrangeCompactBattleControls` method also changes layout and other bindings, so it is not the artwork activation step.

Existing acceptance coverage already checks these bindings:

- `WayfarerNavigationArtworkTests.BattleItemButtonUsesTheSharedInventoryArtwork`.
- `ReferenceBattleHudTests.SharedSkinCannotRestoreBattleContainersAndRepeatedApplicationIsIdempotent`.

Inspect Battle at phone and tall-phone resolutions after import, including pressed/disabled states. Verify Retreat
still opens its existing confirmation, Switch opens the existing party selection, and Items opens the existing bag.

The source implementation environment has no Unity Editor or Android device connection. PNG/alpha inspection,
unchanged metadata, scoped source checks, and syntax parsing are available here; Unity import, saved-scene binding
execution, rendered Battle captures, and device verification remain native validation steps. The connector could not
return the large Battle scene, so its current Image bindings were not independently inspected here.
