# Buff hit indicators

The published catalog contains 20 Buff skills. One hit-limited Buff is available for each of the 18 individual elements, with budgets from one to five qualifying hits. Dawnpetal Mend and Alloy Reforge are instant recoveries.

The repeated units use each Buff's original status artwork. Restoring Current uses the supplied Water image already bound to its activation. Its separate water ribbon stays active while the Guard is in effect. The unit design is authored in the existing status prefab and reused for each live hit.

Guard consumes its budget on qualifying incoming attacks. Focus and Empower consume theirs on qualifying attacks by the buffed fighter. The row reads the combat state published at the presentation contact. A multi-hit technique consumes a single Buff charge at the attack's final published strike. Replacement, expiry and fighter switches use the existing status controller and the new fighter's confirmed state.

The holder follows the bounds of the visible monster sprite. Its units recenter as the count changes, and the consumed unit fades and releases restrained fragments. Reduced motion still shows each charge without floating or drifting. The existing HUD still names the effect. Hit-limited Buffs omit the transient role label at contact so it does not overlap the new row. The two instant recoveries use their existing casting presentations.

## Saved asset verification

The closed Unity Editor authored the 18 templates in the existing skill prefabs. A record-by-record comparison found six additive objects or components per prefab, including a small UI shadow on the unit sprite. The three required connections are the only changes to existing records. The original Water PNG is byte-identical, the activation RawImage still points to its Texture2D, and both orbit layers keep their separately authored ribbon texture. The importer enables its existing full-image sprite slice for the charge unit. [Authoring log](../Logs/SkillSystem20261204/buff-indicators-contrast-author.log)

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

The roster run passed 48 PlayMode cases. It covered all 20 Buff casts from both sides, a real qualifying attack for each persistent Buff and side, the two instant recoveries, and event-by-event multi-hit consumption. It also checked same-skill refresh, interruption, switch and return, and replacement by a Shield or Burn. The stage matrix checked 108 combinations across all 18 persistent Buffs, three evolution stages, and both sides with reduced motion and flash. [Roster results](../Logs/SkillSystem20261204/buff-indicators-roster-play.xml) · [Native portrait captures](../Logs/SkillSystem20261204/buff-indicators-roster/)

The existing Water Buff and replacement tests also passed. They check the Water spiral, actual heal and finite hit budget, both depth layers on the enemy, and clean transitions when a Shield or Buff replaces the other. [Neighbor regression results](../Logs/SkillSystem20261204/buff-indicators-final-play.xml)

The final contrast rerun passed 15 PlayMode cases, including eight live roster casts, the complete stage matrix, Water and replacement regressions. The shadow improved the count in the live Ice and Water portraits on both fighter sides. The supplied Water effect remains softer against bright water and blue stone. [Contrast results](../Logs/SkillSystem20261204/buff-indicators-polished-play.xml) · [Contrast portrait captures](../Logs/SkillSystem20261204/buff-indicators-polished/)

## Battle behavior

Guard spends its budget on qualifying incoming attacks. Empower and Focus spend it on qualifying outgoing attacks. The presentation reads the published frame at each contact, including the visible midpoint of a basic attack. An authored multi-hit skill spends one count on its final recorded strike. A support replacement or condition drops the old count when the resolver publishes it.

One shared component pools a mark and two reusable textured fragments per hit. The row fits the monster's painted silhouette against the existing portrait and health-panel bounds. The remaining marks move toward the center after a spend. Reduced motion keeps the layout still, and reduced flash reduces the maximum opacity.

At deployment, the outgoing fighter's row clears before the sprite is replaced. A returning fighter gets its own row from its confirmed status snapshot before the opposing reply. The existing saved support source ID supplies the exact prefab artwork on restoration. Instant recovery still uses its original cast and audio.

The explicit Editor authoring command is `Aevareth.Editor.SkillBuffHitIndicatorAuthoring.Author`. It wrote a reusable inactive Image on each of the 18 persistent Buff status prefabs. The Water importer added a Sprite subasset backed by the same original Texture2D identity. Existing Buff and Shield PNG pixels were preserved. [Authoring log](../Logs/SkillSystem20261204/buff-hit-indicators-author.log)

## Native verification

Unity PlayMode passed all 48 roster checks. Forty covered the 20 published Buffs on both sides, including both instant heals. Six checked actual multi-hit spending, replacement by Burn or a Shield, refresh, interruption, and a real fighter switch. A further case checked 108 placements across three evolution stages and both fighter positions. The final case covered the existing sampling-buffer budget. [Roster results](../Logs/SkillSystem20261204/buff-indicators-roster-play.xml)

The native portraits show Nightfall's one mark expiring, Restoring Current going from two to one, Grovebark from three to two, Kiln Heart from four to three, and Toxin Gland Surge from five to four. Player and enemy rows remain centered after a spend. [Before the spend](../Logs/SkillSystem20261204/buff-indicators-settled-contact-sheet.png) · [After the spend](../Logs/SkillSystem20261204/buff-indicators-after-hit-contact-sheet.png) · [Evolution stages](../Logs/SkillSystem20261204/buff-indicators-roster/stage-matrix/)

The final visual pass adds a small authored shadow to the pooled artwork and removes the duplicate floating name for hit-limited Buffs. The existing status HUD and instant recovery callouts remain available. All 15 focused PlayMode retests passed. The screenshots verify that Grovebark's old floating name clears the row and that Crystal Poise and Restoring Current are easier to count over bright ice and water. Water remains the softer treatment. [Polished retest](../Logs/SkillSystem20261204/buff-indicators-polished-play.xml) · [Before and after contrast](../Logs/SkillSystem20261204/buff-indicators-polish-comparison.png) · [Polished portraits](../Logs/SkillSystem20261204/buff-indicators-polished-contact-sheet.png)

All 113 focused EditMode regressions passed after the visual polish. The catalog and generated skill pipeline checks also passed for all 157 published prefabs. [EditMode results](../Logs/SkillSystem20261204/buff-indicators-polished-edit.xml)

The native measurements and images are desktop Editor evidence. Physical Android performance, touch layouts, and device playback remain unverified.
