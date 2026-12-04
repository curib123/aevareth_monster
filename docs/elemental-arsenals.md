# Elemental arsenals

This page records the November starter arsenal release. Current roster counts, family unlocks, effects and saved bindings are in the [published skill inventory](skill-catalog-inventory.csv). Current condition and compatibility rules are in [combat effects](combat-effects-and-prototypes.md).

The November 2026 arsenal update keeps combat, learning, equipment and saves in
their existing C# owners. The 80 saved MonsterDefinition assets own individual
skill progressions, with 7–11 skills per family in the saved draft. Reading a
monster or opening a screen never rerolls its moves.

## Learning and authoring

Every family starts with a native attack and retains a native majority. Explicit
Editor authoring with seed `20261116` adds roughly one foreign move per three
native moves, without repeating foreign elements. A family has at most two
support choices. Different seeds can produce different drafts; the saved asset
is authoritative after authoring.

This follows the revised mixed-element requirement: the monster's own element
has priority, while explicitly assigned foreign skills remain learnable.

Learning retains the level 1, 5, 10, ... 100 milestone grid and four equipped
skill slots. Optional Inspector-authored unlock arrays can leave gaps in that
grid. Unknown, duplicate and unassigned moves cannot become learned equipment.
Native-only queries still filter by element; ordinary eligibility accepts an
explicitly authored foreign move. Skill uses remain counts, with no energy cost.

Attack ordering uses combat utility and unlock tiers, including piercing,
conditions, healing, shield breaking and real multi-hit delivery. Basic attacks
generally begin around 80–100% power with 25 uses; late direct attacks reach
150–200% with fewer uses. Lightning Dash, Skyfang Blitz and Moonclaw Rend now
unlock in the final tier with six uses; Orbitfall Breaker retains five uses.
The authored milestone array determines each family's actual learning level.
Enemy loadouts select one to four eligible moves and retain an attacking option.

## Support roles and presentation readiness

Supports have individual usage limits, application chances, hit budgets and stat
modifiers. The existing resolver owns healing, cleansing, shields, conditions,
replacement rules and hit-counter expiration. Failed debuff application preserves
the target's existing support and shield state. Replacing a defence buff with a
shield removes the old stat modifier immediately.

Seven supports have gameplay implementations and explicit visual production
briefs, with readiness `ReadyForVisualProduction`:

| Skill | Gameplay role |
| --- | --- |
| Eagle Eye | +18 critical points for three outgoing hits |
| Static Interference | -25 critical points for three outgoing hits; 90% application |
| Kiln Heart | +20% offence for four outgoing hits |
| Permafrost Seal | -30% defence for three incoming hits; 90% application |
| Restoring Current | Heal 20% once and +20% defence for two incoming hits |
| Hollow Curse | Healing suppression for three incoming hits; 95% application |
| Lucid Focus | Cleanse self and +25 critical points for two outgoing hits |

These moves use existing authored fallback presentation templates. They have no
claimed finished bespoke artwork, rune, animation or sound. Their readiness must
remain explicit until the production work and strict acceptance checks finish.
The presentation and rune catalogs retain 82 integrated skills.

The catalog contains exactly 30 supports, one Buff, Debuff and Shield per
element. The following values describe the existing resolver's effects.
`out` counts attacks made by the affected monster; `in` counts received hits;
shield budgets count absorbed hits. Healing occurs once when the cast resolves.
Shield percentages refer to maximum HP; reflection percentages refer to absorbed
damage. Critical bonuses are percentage points. Uses are per skill, not duration.

| Element | Buff | Debuff | Shield |
| --- | --- | --- | --- |
| Land | **Grovebark Bulwark:** heal 10%, +40% Defense for 3 in; 3 uses | **Thornbind:** 75% power, -25% Offense for 3 out; 90% application, 5 uses | **Root Aegis:** 40% HP, 4 hits; 4 uses |
| Air | **Eagle Eye:** +18 critical for 3 out; 5 uses | **Vortex Snare:** -30% Offense for 2 out; 95% application, 5 uses | **Zephyr Shell:** 22% HP, 2 hits, 15% reflection; 6 uses |
| Electric | **Capacitor Hum:** +35% Offense for 2 out; 4 uses | **Static Interference:** -25 critical for 3 out; 90% application, 5 uses | **Faraday Lattice:** 30% HP, 2 hits, 30% reflection; 4 uses |
| Fire | **Kiln Heart:** +20% Offense for 4 out; 4 uses | **Smoke Screen Hex:** -20% Offense for 4 out; 90% application, 4 uses | **Ember Mantle:** 25% HP, 2 hits, 40% reflection; 4 uses |
| Ice | **Crystal Poise:** +12 critical for 4 out; 5 uses | **Permafrost Seal:** -30% Defense for 3 in; 90% application, 4 uses | **Glacial Bastion:** 45% HP, 1 hit, 20% reflection; 3 uses |
| Water | **Restoring Current:** heal 20%, +20% Defense for 2 in; 3 uses | **Waterlogged Drag:** 50% power, Soaked for 3 in; 85% application, 4 uses | **Mirrorpool Shield:** 20% HP, 4 hits, 25% reflection; 3 uses |
| Dark | **Nightfall Pact:** +45% Offense for 1 out; 4 uses | **Hollow Curse:** halve received healing for 3 in; 95% application, 4 uses | **Umbral Veil:** 18% HP, 3 hits, 20% reflection; 5 uses |
| Light | **Dawnward Purge:** heal 10%, cleanse, +25% Defense for 2 in; 3 uses | **Blinding Glare:** -40% Offense for 1 out; 95% application, 5 uses | **Sanctum Aegis:** cleanse, 20% HP, 2 hits; 3 uses |
| Poison | **Toxin Gland Surge:** heal 5%, +15% Offense for 5 out; 3 uses | **Venomglass Dart:** 75% power, Poison for 3 in; 90% application, 5 uses | **Thornshell Ward:** 25% HP, 3 hits, 25% reflection; 4 uses |
| Psychic | **Lucid Focus:** cleanse, +25 critical for 2 out; 3 uses | **Thought Siphon:** 60% power, -10% Offense and -12 critical for 2 out, disrupt one opponent use; 85% application, 5 uses | **Prism Mind Ward:** 35% HP, 2 hits, 20% reflection; 3 uses |

Elemental resistance multiplies debuff application chance by 75%; shields block
application. Waterlogged Drag's Soaked condition increases Electric damage by
30% and reduces Fire damage by 20%. Thought Siphon only disrupts a move with
more than one remaining use. The one-active-support rule applies across buffs,
debuffs and shields; successful replacement and qualifying hits control expiry.

## Compatibility and asset removal

Retired save IDs migrate through the existing compatibility boundary:

| Retired ID | Retained replacement |
| --- | --- |
| `grass-grove-focus` | `grass-grovebark-bulwark` |
| `grass-monolith-ward` | `grass-root-aegis` |
| `water-brine-veil` | `water-waterlogged-drag` |

Pending equipment, battle moves and support source IDs use these aliases. The
pre-arsenal usage-cap table preserves spent casts when limits shrink or IDs merge.
Waterlogged Drag retains the cross-element Soaked combination.

`ElementalArsenalMaintenance.CleanRetiredPresentations` is an explicit batch
Editor operation, guarded by a test-session token and clean scenes. It rebinds
saved artwork sockets and catalogs, audits retained serialized dependencies, and
removes exclusively unused retired support assets. Shared helpers, active
dependencies and all monster artwork remain. Its local removal receipt records
paths, GUIDs and replacements in `Logs/ElementalArsenal/retired-assets.json`.
The cumulative receipt contains 39 removed assets.

The existing Electric passive indicator references recovery audio GUID
`4fa103d68a84c7946b45f56c5495d434`; the recovered file and metadata complete that
saved binding without changing the prefab reference. The WAV matches its original
Git LFS SHA-256 (`5369b84bb64c87b07d4c4e7903da5503a5bd887a5b40e561fac5f2fbd8e2097b`),
and its metadata matches Git history byte-for-byte.

## Validation

The initial November 16 native results reported 300/300 EditMode checks passed
(`final-edit-2.xml`) and 51/60 PlayMode checks passed (`final-play-1.xml`).
The follow-up PlayMode run passes 141/141 (`fix-play-2.xml`). This covers the
same suites, with the production audio loop separated into 82 independent
skill cases so the expanded catalog does not exceed one test's timeout.

The nine original failures were resolved as follows:

| Failing check | Cause and correction |
| --- | --- |
| Authored attack opponent world pose | Shared camera windup moved the waiting opponent; shared framing now waits for attack contact. |
| Authored buff/shield opponent pose | Old learnset indices selected the wrong role; fixtures now select explicit skill IDs, and support casts keep shared framing still. |
| First-cast cue preload | The unrelated Ember Shot clip was removed; use an existing Emberfist Flurry clip to verify selective loading. |
| Critical directional recoil | Additive shake exceeded the bound; rebalance fallback recoil so critical reactions remain stronger in both directions within the existing limit. |
| Direct strike reaches defender | A reordered learnset selected a debuff; use the explicit Lightning Dash fixture. |
| Direct strike silhouette separation | The same stale fixture never approached; exercise the actual direct skill. |
| Authored visible bounds and existing overlap | A forced minimum dash ignored silhouette clearance; reserve clearance instead of pushing touching monsters farther together. |
| Direct strike depth and recovery | Replace the stale learnset index with the explicit direct-skill fixture. |
| Production cue timing and audible tails | Zero-power debuffs do not duck music; assert that behavior, test completed presentations only, and run each skill independently. |

Deferred-support cast/persistence and production rune resource checks also pass.
These are native batch results, not device or visual camera-preview evidence.

The broader follow-up EditMode probe (`fix-edit.xml`) also exposed four
additional `ReferenceBattleHudTests` failures outside these cinematic fixes:
`BuffDebuffShieldTextHasDedicatedHudPositionAboveRetreatAndSwitch`,
`EveryKnownSkillResolvesItsCanonicalSharedRune`,
`OnlyDamagingSkillsShowMatchupIconsAndAllUseTheSkillElement`, and
`ReadyBattleCardsMatchMonsterViewWithEffectivenessAtRight`. They remain open.
Five saved-camera-rig cases were inconclusive because their optional authored
rigs are absent; no structural authoring was run to change those assets.
After correcting the stale eight-skill assertion to the six retained IDs,
the focused camera/strike EditMode rerun (`fix-edit-2.xml`) reports seven
passes, zero failures and the same five inconclusive saved-rig cases.
Raw XML and logs live locally in `Logs/ElementalArsenal/`. Batch runs use fresh
`AEVARETH_TEST_SESSION` values, which scope test documents and preferences away
from real player saves.
