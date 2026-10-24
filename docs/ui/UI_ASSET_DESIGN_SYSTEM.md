# Aevareth UI asset design system

## Visual direction

The new UI vocabulary uses midnight surfaces, antique brass edges, ivory marks, clipped corners and restrained rune geometry. Quiet interiors support the existing painted worlds and detailed creatures. Decoration belongs on panel edges and empty space; controls, state labels and numbers retain a clear reading area.

This is the shared presentation system for the existing native uGUI game. Original monster, character, NPC, map, arena and title-cover art remains in `Assets/_Aevareth_Monster_Realm`. Superseded decorative UI and skill-rune sprites are replaced by original exports under `Assets/_Aevareth_Monster_Realm/Art/UI/Generated`; exact identities are documented in `UI_MIGRATION_REPORT.md`. New inventory/shop/rarity symbols are reusable visual vocabulary, not evidence of gameplay systems that do not exist.

Source and provenance are deterministic: `tools/ui-art/generate_ui_assets.py`, original editable SVG files in `tools/ui-art/sources`, and `tools/ui-art/manifest.json`. The PNG exports and original analytic sound synthesis do not require AI image-generation access or a paid asset pack. Raster contact sheets are asset previews, not Unity gameplay screenshots.

## Tokens and typography

| Token | Value | Use |
| --- | --- | --- |
| Charcoal | `#0C1422` | Deep base, ink on pale surfaces. |
| Midnight / Surface | `#14243A` | Main readable panel interior. |
| Antique gold | `#C9A76A` | Borders, active emphasis, small ornaments. |
| Asset ivory | `#F2E6C9` | Painted/vector highlight and icon marks. |
| Runtime text | `#F3ECDD` | Primary text token in `AevarethUiTheme`. |
| Muted text | `#A3B2C7` | Supporting metadata; never the only indication of availability. |
| Press scale | `0.97` | Short cosmetic press feedback where no existing animation owner exists. |
| Motion duration | `0.14 s` | Default unscaled UI feedback duration. |
| Transition duration | `0.22 s` | Host transition token; existing scene transitions retain their current lifecycle. |
| Spacing / content padding | `8` / `32` reference units | Shared layout vocabulary for new components. |
| Icon size | `56` reference units | Default new control icon/slider-thumb sizing. |
| Body / heading / caption | `28` / `40` / `22` | New settings typography; existing screen text keeps its authored sizing. |
| Reference width | `1080` | Matches the current 1080 × 1920 portrait composition. |
| Minimum touch-target token | `88` reference units | Target for newly authored controls; at a 540-wide rendering this is 44 pixels. This is not a physical-device certification. |

Flat-color contrast calculations for asset ivory give 14.87:1 against charcoal and 12.61:1 against midnight. Gold gives 8.10:1 and 6.86:1 respectively. Ivory on gold is only 1.84:1, so a pale/gold filled control needs dark ink. These are mathematical token comparisons; final textured, alpha-blended and disabled-state contrast must be checked in Unity captures.

Retain the licensed existing Cinzel heading font and current body-font references. Use headings for hierarchy and compact labels for actions; avoid decorative typography for HP, move uses, coins, error messages or long reading text. The new brand artwork uses original vector letterforms and is delivered as unbound reusable assets. The current title keeps its original emblem and game title text.

Do not globally recolor every `Text`. Incoming Codex cards and paddock plaques pair pale faces with dark text. The new skin explicitly recognizes `MonsterCodexCard` and changes its face and labels together to a dark card, ivory text and gold entry number; untouched paddock plaques retain dark ink on a pale face. Existing health, element, error and selection colors retain their presenter ownership. Any future typography resize must be tested with long monster names, error copy, equipped move descriptions, multi-line recovery totals and all ten element names.

## Elemental identity

| Display name | Stored enum / lookup rule | New accent |
| --- | --- | --- |
| Land | `MapElement.Grass`; UI asset ID uses `land` | `#A7C780` |
| Water | `MapElement.Water` | `#72C9E8` |
| Fire | `MapElement.Fire` | `#EE855A` |
| Air | `MapElement.Air` | `#A8D9D1` |
| Electric | `MapElement.Electric` | `#F4D876` |
| Ice | `MapElement.Ice` | `#A2E0EF` |
| Light | `MapElement.Light` | `#FFE9A0` |
| Dark | `MapElement.Dark` | `#B5A4DB` |
| Poison | `MapElement.Poison` | `#C2A5DE` |
| Psychic | `MapElement.Psychic` | `#D5A4E4` |

Keep the enum order, numeric values, saved IDs and effectiveness rules unchanged. Use `Elements.DisplayName` for player-facing names. Every element has a distinct symbol as well as an accent color. The existing skill rune, move name and uses remain the primary information on skill cards. Elemental skill frames may be supplied by the theme, but `BattleSkillCardView` still selects the correct move element and interaction state.

The table records muted static-art accents. `AevarethUiTheme.FindElementColor` also centralizes the existing brighter battle-effect palette, with case-insensitive names and the Grass-to-Land alias. It does not recolor or replace the existing skill VFX.

## Asset catalog

All paths below are relative to `Assets/_Aevareth_Monster_Realm/Art/UI/Generated`. The delivery contains **211 PNG exports, 211 original SVG sources, and 17 WAV cues**. The manifest is the exact machine-readable inventory and hash authority.

The current manifest exports 4,592,309 PNG bytes and 831,606 WAV bytes. Sprites total 12,922,624 pixels, or 51,690,496 raw RGBA bytes before packing/compression; this excludes Unity and atlas overhead. Profile the player rather than treating disk size as runtime memory.

| Group | Names | Export size | Slice border |
| --- | --- | --- | --- |
| `Panels` | `panel`, `modal`, `tooltip`, `dialogue`, `card`, `title`, `slot`, `card_inset`, `toast`, `footer` | Respectively 512×320, 512×512, 320×160, 640×240, 320×400, 640×128, 192×192, 256×160, 512×112, 640×144 | 32 px; `tooltip` and `slot` 24 px. |
| `Buttons` | `button_primary`, `button_secondary`, `button_danger`, `button_disabled`, `button_selected`, `button_hover`, `button_pressed`, `button_round` | 384×112; round 128×128 | 32 px for rectangular buttons. |
| `Bars` | `progress_track`, `progress_fill`, `progress_shield`, `progress_tick` | 512×48, 512×32, 512×32, 16×48 | Track left/right 24, bottom/top 20 px; fill/shield left/right 16, bottom/top 14 px; tick unsliced. |
| `Elements` | `element_{land,water,fire,air,electric,ice,light,dark,poison,psychic}` | 160×160 | Unsliced. |
| `Icons/Navigation` | `nav_{home,team,bag,journal,codex,shop,settings,back,close,heal,train,map}` | 128×128 | Unsliced. |
| `Icons/Stats` | `stat_{hp,attack,defense,speed}` | 128×128 | Unsliced. |
| `Icons/Items` | `item_{potion,recovery,prism_orb,currency}` | 128×128 | Unsliced. |
| `Icons/States` | `state_{lock,check,alert,notification,arrow,target,save,loading,focus,sound,mute,pause}` | 128×128 | Unsliced. |
| `Frames` | `frame_{common,uncommon,rare,epic,legendary,selected,locked,equipped}` | 256×256 | 52 px. |
| `Frames` | `skill_frame_{land,water,fire,air,electric,ice,light,dark,poison,psychic}` | 512×256 | 32 px. |
| `Ornaments` | `ornament_{victory,defeat,levelup,evolution,reward}` | 640×240 | Unsliced. |
| `Branding` | `brand_logo`, `brand_emblem` | 768×192, 256×256 | Unsliced. |

Icons remain paired with visible words or explicit accessible context. `stat_speed` is available art; it must not create a speed stat where the domain has none. Rarity frames do not assign rarity to species. Bag, potion, shop and purchase assets remain disconnected from gameplay until real domain operations exist.

### Import contract

PNG assets are RGBA, imported as single sprites with sRGB color, bilinear filtering, Clamp wrap on every axis, no mipmaps, 100 pixels per unit and Full Rect geometry. Default compression is uncompressed to keep small linework predictable. Metadata contains deterministic stable GUIDs and declared slice borders. New imports must not rewrite original sprite GUIDs or multiple-sprite subasset IDs.

Slice only the frames and panels declared for slicing; preserve corner proportions. State icons and elemental medallions retain aspect ratio. Screen readers are not implemented by these bitmap assets; labels and navigation still belong to the native controls. A sprite atlas can be created explicitly by the editor asset builder; do not claim an atlas is packed or optimized until Unity imports and profile captures demonstrate it.

## Interaction and layout behavior

`AevarethUiRuntime` automatically loads `Resources/Aevareth/UI/AevarethUiTheme` before the first scene. It applies `AevarethUiSkin` to the six existing visible gameplay screens on scene load. Bootstrap keeps its application role. Missing theme data leaves the original authored screens available.

The skin uses known presentation names and component exclusions. It may change a surface sprite, decoration and button visual feedback; it does not replace `onClick` listeners, values, input modules, navigation rules, game state, gameplay timestamps, transform layout or original art. Known interior decorations may be suppressed when a new complete frame replaces that surface. Changes to choice panels and skill frames remain inside the original presenter so current selection/element state still wins.

| Component | Intended behavior | Boundary |
| --- | --- | --- |
| `AevarethUiTheme` | ScriptableObject palette, sizing/motion tokens, sprite and cue lookup. | Presentation data only. |
| `AevarethButtonFeedback` | Cosmetic pointer/submit feedback and short UI cue; balanced listener lifecycle and unscaled time. | Does not invoke gameplay twice or replace callbacks; skips scale changes where `BattleButtonMotion` already owns them. |
| `AevarethProgressBar` | Clamped normalized value animation for newly authored bars; disabled/reduced-motion state snaps to the target. | A presenter supplies the value. Existing HP/EXP amount and receipt logic remains authoritative. |
| `AevarethModal` | Show/hide of a newly authored modal group, own-focus capture and conditional restore. | Requires a real raycast-blocking graphic; does not own global Cancel, time scale or existing nested modal arbitration. |
| `AevarethSafeArea` | Maps safe screen bounds into a newly authored container. | Do not attach a second layout owner to existing `PortraitFrame`, Onboarding, selection or Home layout roots. |
| `AevarethUiAudio` | One non-spatial source, bounded replacement playback, preferences checked at each cue and refreshed immediately by settings. | No accumulating `PlayOneShot` voices; existing battle audio stays under `BattleSoundMix`/`BattleCinematicPlayer`. |

Existing startup and Home layouts already use safe areas. Existing world/farm/battle layouts own their portrait behavior. New settings/help and reusable prefabs should use the same composition without reparenting the exploration terrain. Preserve the atlas's two-axis manual pan and exploration's guided-camera ownership.

No UI tween changes `Time.timeScale`. Reduced motion removes new press movement and smooth bar travel; existing battle motion respects its existing preference. Reduced flash applies to newly covered local tint/flash effects, not a blanket claim that all skill particle flashes have been redesigned. Modal fade/scale should be brief, cancelable and independent of save success. Successful reward/capture/purchase signals must come from confirmed existing operations, never from a generic button press.

## Sound vocabulary and preferences

| Cue IDs in `Audio` | Intended semantic use |
| --- | --- |
| `ui_click`, `ui_confirm`, `ui_cancel` | Navigation press, explicit confirmation, cancellation. |
| `ui_open`, `ui_close` | New surface lifecycle. |
| `ui_notification`, `ui_error`, `ui_locked` | Informational, failure or unavailable feedback with visible text. |
| `ui_skill`, `ui_item` | Optional action presentation; must be called by an actual supported action owner. |
| `ui_levelup`, `ui_quest`, `ui_purchase` | Optional committed outcome vocabulary. Purchase is not connected to a nonexistent shop. |
| `ui_capture_success`, `ui_capture_failure`, `ui_victory`, `ui_defeat` | Optional outcome vocabulary; do not replace or duplicate existing combat outcome/audio authority. |

Every cue is original mono 44,100 Hz signed PCM16 synthesis, with 5 ms end fades and a peak no higher than 0.68. Static waveform checks do not establish pleasantness, loudness matching or audibility on a phone speaker. Subjective listening and in-game mixing remain acceptance work.

`AevarethUiPreferences` preserves the existing keys `Aevareth.Presentation.Muted` and `Aevareth.Presentation.ReducedMotion`. New presentation-only keys are `Aevareth.Presentation.ReducedFlash` and `Aevareth.Presentation.UiVolume`. Defaults are false, false, false and 1.0. They use PlayerPrefs, never the journey save schema. UI volume controls the new UI cues; do not label it as a universal music or combat-volume control. The existing mute control remains shared.

Settings and Help are reachable from Home through `AevarethSettingsPanel` and must participate in `HomeScreen.IsCollectionOpen` so hidden farm controls do not receive focus or movement. The flash preference is labeled "Reduced UI flashes" with its local celebration/hit-tint scope explained. Help describes existing exploration, farm/companions, battle and native controls. It must not advertise inventories, shops, timed healing, paid recovery, manual reward claims or other absent systems.

## Validation boundary

Check visual hierarchy at 540×960, 1080×1920, a tall phone ratio, tablet and wide desktop host while preserving the portrait game frame. Exercise safe-area cutouts, mouse hover, keyboard/controller focus, touch, disabled states, long labels, nested modal cancel, sound off, zero UI volume, reduced motion and reduced flash. Inspect actual screen captures and audio in an isolated Unity project with a disposable save identity.

Source/asset static checks and contact sheets can be completed here. Unity compilation, actual imports/sprite slicing, prefab deserialization, in-game rendering, audio audition, touch-device behavior, memory and frame-time checks are not certified by this document. See `UI_IMPLEMENTATION_RECORD.md` for file ownership and acceptance work.

## Responsive portrait contract

`PortraitResponsiveLayout` calculates safe canvas bounds and uniform logical coordinates. Portrait scale is the smaller of safe width/1080 and safe height/1760. Content fills the entire safe area: ordinary tall phones keep 1080 logical width and gain height, while short/tablet portraits gain width. Layouts must use the computed width/height rather than assume 1920. A wide desktop host gets a centered 1080×1920 portrait frame. Backgrounds use aspect-preserving cover against full canvas bounds.

Only the outer content owner applies the physical safe-area inset; nested collection/training/modal panels use their parent's already-safe logical bounds. Fixed headers and action docks stay separated; lists expand between them. Graphics never stretch nonuniformly. Existing modal guards own input. RenderTexture previews use target dimensions rather than host Screen.safeArea.

The 120 ability runes each combine a distinct central glyph, a shared elemental sigil and a role crest. Rune IDs retain exact existing skill IDs, including grass-prefixed saved/content IDs. The tintable white `state_node` remains compatible with circle masks and state tinting. `readability_gradient` has a transparent upper edge and darker lower edge; existing rotations/alpha are retained.

Battle preserves an internal 1080×1920 arena coordinate space for original painted ground contacts and skill choreography. A uniform arena transform fits the presentation envelope between the responsive HUD and bottom controls; the outer backdrop covers the display. Capture and damage overlays project arena points into their own parent space. Short/tablet portraits can expose ambient margins around the fitted arena; native visual review remains required.
