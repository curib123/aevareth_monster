# Buff hit indicators

The published catalog contains 20 Buff skills. One hit-limited Buff is available for each of the 18 individual elements, with budgets from one to five qualifying hits. Dawnpetal Mend and Alloy Reforge are instant recoveries.

The repeated units use each Buff's original status artwork. Restoring Current uses the supplied Water image already bound to its activation. Its separate water ribbon stays active while the Guard is in effect. The unit design is authored in the existing status prefab and reused for each live hit.

Guard consumes its budget on qualifying incoming attacks. Focus and Empower consume theirs on qualifying attacks by the buffed fighter. The row reads the combat frame at contact, including the midpoint of a basic strike. A multi-hit technique consumes one Buff charge at the final published strike. A fighter's row clears before switching out and returns from its own status snapshot on redeployment. Checkpoint restoration uses the existing saved support source ID to select the artwork.

The row fits the bounds of the visible monster sprite and the existing health panels. It pools a mark and two textured fragments per hit. The remaining marks recenter when a charge is spent. Reduced motion keeps the row still, and reduced flash lowers its maximum opacity. The existing HUD still names the effect. Hit-limited Buffs omit the transient role label at contact to keep the row clear. The two instant recoveries use their existing casting presentations.

## Saved asset verification

The explicit Unity Editor command `Aevareth.Editor.SkillBuffHitIndicatorAuthoring.Author` wrote the 18 templates into the existing skill prefabs. A record-by-record comparison found six additive objects or components per prefab, including a small UI shadow on the unit sprite. The three required connections are the only changes to existing records. The original Water PNG is byte-identical, the activation RawImage still points to its Texture2D, and both orbit layers keep their separately authored ribbon texture. The importer enables its existing full-image sprite slice for the charge unit. [Authoring log](../Logs/SkillSystem20261204/buff-indicators-contrast-author.log)

## Inventory

| Element | Existing Buff ID | Status | Hits | Hit unit art relative to Art/VFX | Existing card rune slug |
| --- | --- | --- | ---: | --- | --- |
| Grass | `grass-grovebark-bulwark` | Guard | 3 | GrovebarkBulwark/grovebark-bulwark-atlas.png (grovebark-bulwark-08 to grovebark-bulwark-11) | `rune_grass-grovebark-bulwark` |
| Grass | `grass-dawnpetal-mend` | None | 0 | Instant heal with no indicator template | `rune_grass-dawnpetal-mend` |
| Water | `water-restoring-current` | Guard | 2 | RestoringCurrent/cyan-water-buff-whirlwind.png, full supplied image | `rune_water-restoring-current` |
| Fire | `fire-kiln-heart` | Empower | 4 | KilnHeart/kiln-heart-atlas.png (kiln-heart-08 to kiln-heart-11) | `rune_fire-kiln-heart` |
| Air | `air-eagle-eye` | Focus | 3 | EagleEye/eagle-eye-atlas.png (eagle-eye-08 to eagle-eye-11) | `rune_air-eagle-eye` |
| Electric | `electric-capacitor-hum` | Empower | 2 | CapacitorHum/capacitor-hum-atlas.png (capacitor-hum-08 to capacitor-hum-11) | `rune_electric-capacitor-hum` |
| Ice | `ice-crystal-poise` | Focus | 4 | CrystalPoise/crystal-poise-atlas.png (crystal-poise-08 to crystal-poise-11) | `rune_ice-crystal-poise` |
| Light | `light-dawnward-purge` | Guard | 2 | DawnwardPurge/dawnward-purge-atlas.png (dawnward-purge-08 to dawnward-purge-11) | `rune_light-dawnward-purge` |
| Dark | `dark-nightfall-pact` | Empower | 1 | NightfallPact/nightfall-pact-atlas.png (nightfall-pact-08 to nightfall-pact-11) | `rune_dark-nightfall-pact` |
| Poison | `poison-toxin-gland-surge` | Empower | 5 | ToxinGlandSurge/toxin-gland-surge-atlas.png (toxin-gland-surge-08 to toxin-gland-surge-11) | `rune_poison-toxin-gland-surge` |
| Psychic | `psychic-lucid-focus` | Focus | 2 | LucidFocus/lucid-focus-atlas.png (lucid-focus-08 to lucid-focus-11) | `rune_psychic-lucid-focus` |
| Land | `terra-bedrock-stance` | Guard | 3 | BedrockStance/bedrock-stance-atlas.png (bedrock-stance-08 to bedrock-stance-11) | `rune_terra-bedrock-stance` |
| Dragonic | `dragonic-scale-temper` | Empower | 2 | ScaleTemper/scale-temper-atlas.png (scale-temper-08 to scale-temper-11) | `rune_dragonic-scale-temper` |
| Mythic | `mythic-storyweave` | Focus | 2 | Storyweave/storyweave-atlas.png (storyweave-08 to storyweave-11) | `rune_mythic-storyweave` |
| Metal | `metal-tempered-focus` | Guard | 2 | TemperedFocus/tempered-focus-atlas.png (tempered-focus-08 to tempered-focus-11) | `rune_metal-tempered-focus` |
| Metal | `metal-alloy-reforge` | None | 0 | Instant heal with no indicator template | `rune_metal-alloy-reforge` |
| Crystal | `crystal-facet-alignment` | Focus | 2 | FacetAlignment/facet-alignment-atlas.png (facet-alignment-08 to facet-alignment-11) | `rune_crystal-facet-alignment` |
| Wood | `wood-sapwood-mend` | Guard | 2 | SapwoodMend/sapwood-mend-atlas.png (sapwood-mend-08 to sapwood-mend-11) | `rune_wood-sapwood-mend` |
| Glass | `glass-clear-facet` | Focus | 2 | ClearFacet/clear-facet-atlas.png (clear-facet-08 to clear-facet-11) | `rune_glass-clear-facet` |
| Tech | `tech-clock-sync` | Empower | 3 | ClockSync/clock-sync-atlas.png (clock-sync-08 to clock-sync-11) | `rune_tech-clock-sync` |

## Native verification

Unity PlayMode passed all 48 roster checks. Forty covered the 20 published Buffs on both sides, including both instant heals. Six checked actual multi-hit spending, replacement by Burn or a Shield, refresh, interruption, and a real fighter switch. A further case checked 108 placements across three evolution stages and both fighter positions. The final case covered the existing sampling-buffer budget. [Roster results](../Logs/SkillSystem20261204/buff-indicators-roster-play.xml)

The native portraits show Nightfall's one mark expiring, Restoring Current going from two to one, Grovebark from three to two, Kiln Heart from four to three, and Toxin Gland Surge from five to four. Player and enemy rows remain centered after a spend. [Before the spend](../Logs/SkillSystem20261204/buff-indicators-settled-contact-sheet.png) · [After the spend](../Logs/SkillSystem20261204/buff-indicators-after-hit-contact-sheet.png) · [Evolution stages](../Logs/SkillSystem20261204/buff-indicators-roster/stage-matrix/)

The final visual pass adds a small authored shadow to the pooled artwork and removes the duplicate floating name for hit-limited Buffs. The existing status HUD and instant recovery callouts remain available. All 15 focused PlayMode retests passed. The screenshots verify that Grovebark's old floating name clears the row and that Crystal Poise and Restoring Current are easier to count over bright ice and water. Water remains the softer treatment. [Polished retest](../Logs/SkillSystem20261204/buff-indicators-polished-play.xml) · [Before and after contrast](../Logs/SkillSystem20261204/buff-indicators-polish-comparison.png) · [Polished portraits](../Logs/SkillSystem20261204/buff-indicators-polished-contact-sheet.png)

All 113 focused EditMode regressions passed after the visual polish. The catalog and generated skill pipeline checks also passed for all 157 published prefabs. [EditMode results](../Logs/SkillSystem20261204/buff-indicators-polished-edit.xml)

A supplementary native run also passed Light and Dark on both fighter sides after the contrast change. These portraits cover activation, the settled row, and the next qualifying hit in each element's own arena. [PlayMode results](../Logs/SkillSystem20261204/elemental-shields-rebuild-profile.xml) · [Light and Dark portraits](../Logs/SkillSystem20261204/buff-indicators-contrast-light-dark/)

The native measurements and images are desktop Editor evidence. Physical Android performance, touch layouts, and device playback remain unverified.
