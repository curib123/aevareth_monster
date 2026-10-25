# Inventory, Shop and UI design review

25 October 2026 · inspected `main` at `47f5fd3`.

**Approved for implementation on25October2026.** The user approved all visual
designs and proposed gameplay/economy rules. Implementation and validation are
now in progress; the images remain design references, not implementation proof.

[Open the twenty-image review gallery](ui/inventory-shop-review-2026-10-25/index.html).
It contains ten screen proposals and ten separate elemental background PNGs.
These are generated design references, not screenshots of implemented features.
Their quantities are illustrative, the balance dash means an unbound example,
and every price/new item effect below is a proposal. Generated monster depictions
are composition references; implementation will keep canonical production sprites.

## Confirmed repository findings

| Area | Confirmed state and source |
|---|---|
| Unity | 6000.5.6f1; URP17.6.0, Input System1.20.0, uGUI2.5.0 and Test Framework1.7.0 in project settings/manifest. Native C# and uGUI, not a web application. |
| Scenes | Seven enabled scenes: Bootstrap, Onboarding, Character Creation, Starter Selection, Home, World Map and Battle. Existing scene GUIDs and indices remain authoritative. |
| Design | Gilded Sigil parchment, ink teal and brass dominates the current Home, onboarding, Codex, atlas, field and battle. The old dark training/Settings treatment remains visible. Shared `GildedLayout`, `MonsterCardPanel`, `SkillCardPanel`, `CelestialHeader` and three-tab navigation are reusable. |
| Elements | Exactly ten: Grass0 displayed as Land, Water1, Fire2, Air3, Electric4, Ice5, Light6, Dark7, Poison8, Psychic9. Verified in `MonsterDefinition.cs`, `Elements.cs` and ten actual map assets. |
| Monsters | Fifty definitions reference existing produced forms; ownership is per species through permanent starter plus captured IDs. Level1 initially; produced forms unlock at10/20/40/80. No shop ownership model exists. |
| Inventory/Shop | No inventory, item-definition domain, item-use API, spending transaction or shop controller was found in first-party runtime code. Existing `nav_bag`, `nav_shop` and potion art do not make those systems functional. |
| Currency | `WorldProgress.Coins` is real, persisted and granted on first node completion. The shared header and `HomeHubScreen` currently show literal zero. Crystal display has no corresponding saved wallet or earning/spending rules. |
| Rewards/quests | Maps contain13 Treasure and10 Boss nodes. Coin rewards are configured on actual nodes and granted once. `CampaignJournal` derives story objectives from completion/story flags; it is not a generic item quest/reward ledger. Story treasures such as the echo pearl are already handled by story flags. |
| Battle | Four equipped moves with finite uses, cooldowns and statuses. Existing wild-only free capture is20% +65% of enemy missing-HP fraction; trainers cannot be captured. An unsuccessful valid capture consumes a turn and permits retaliation. No potion/consumable turn API exists. |
| Effects | Existing Empower raises offence30%; Weaken lowers enemy offence25%. Skills already apply finite status turns. These effects can ground proposed tonics; consumable delivery is still new behavior. |
| Saves | `WorldSession.ProgressData` currently writes world version11. `JourneyProfile` is schema3. World mutations normally copy progress, save through a temporary file/atomic replacement and publish the result only after success. Unknown/future/corrupt saves have existing protections. |
| Home details | Clicking owned artwork/nameplate opens `CompanionTrainingView` directly. It includes Growth, four equipped slots, the120-skill library, learning/equipping and stat allocation. Browsing a non-active monster does not select it. |
| Avatar/Settings | Home avatar opens the existing read-only profile/Settings; field avatar currently routes Home. Home Settings offers mute, UI volume, reduced motion, reduced flashes, help and Title. `GildedSettingsView` on Adventure separately offers four presentation preferences. Character/starter selection remains permanent. |
| Codex | Continuous pooled catalog with discovery concealment, search/filter and produced-form/front/back/skill details. It is read-only. Removing search/filter must not remove access to any of the50 entries or detail information. |

## Proposed screen changes

| Reference | Proposal and retained behavior |
|---|---|
| [Inventory](ui/inventory-shop-review-2026-10-25/01-inventory.png) | Header bag opens an art-led owned-item grid. Item selection opens one reusable sheet with effect, quantity, valid actions and close. No empty placeholder products. |
| [Shop items](ui/inventory-shop-review-2026-10-25/02-shop-items.png) | Local Inventory/Shop switch, configured artwork/coin prices, quantity and explicit purchase confirmation. One saved coin wallet; omit unsupported crystal display. No new bottom destination or real-money flow. |
| [Shop monsters](ui/inventory-shop-review-2026-10-25/03-shop-monsters.png) | Configured actual species, proposed restrictions below, clear Owned/Locked state and one confirmation. The pictured Aquafin availability is an illustrative progressed save. |
| [Battle items](ui/inventory-shop-review-2026-10-25/04-battle-items.png) | Items joins retained Capture/Retreat. A lower drawer pauses conflicting input, keeps fighters/HP visible and states target/effect/turn cost. Four existing move actions remain. No Shop during combat. |
| [Avatar identity](ui/inventory-shop-review-2026-10-25/05-avatar-identity.png) | Compact read-only saved identity, name/age when saved, original character portrait and first bond. Close restores owner focus. Gear remains Settings; Home stays accessible through the dock. No reset or reselection. |
| [Monster Growth](ui/inventory-shop-review-2026-10-25/06-monster-growth.png) | Element background above existing stat controls. Keep exact values, free-point budget, allocation effects, produced evolution thresholds and passive. Replace duplicated tutorial paragraphs with concise rows and info access. |
| [Monster Skills](ui/inventory-shop-review-2026-10-25/07-monster-skills.png) | Reusable rune cards with actual name, effect, uses, cooldown and learn/equip state. Keep four saved slots and all120 skills. Training search/filter stays available; the request removes these only from Codex. Existing cross-element learning rules remain. |
| [Settings](ui/inventory-shop-review-2026-10-25/08-settings.png) | Shared presentation of actual toggles/slider. Preserve contextual Help/Title actions through existing owners; returning from a modal restores field/Home focus and state. No new account/graphics/cloud-save features. |
| [Starter](ui/inventory-shop-review-2026-10-25/09-starter-selection.png) | Remove visible back control; keep Leafkit/Aquafin/Flampio and one-time save/confirmation. Do not allow Cancel to reopen a completed identity choice. |
| [Codex](ui/inventory-shop-review-2026-10-25/10-codex.png) | Remove main-view back, search and filters. Art-led scrolling grid, undiscovered black silhouettes and concealed metadata, shared dock as exit. Preserve known detail/form/back/skill inspection; nested detail close remains. |

The shared header, card frame, tab strip, action button, modal and quantity row
would remain separate native components. The background and monster sprite must
be independent layers. Runtime data owns labels, states and amounts; generated
screen images must never become flattened interactive screens. Reuse existing
icons where suitable; proposed hero item artwork needs approval and separate
production assets before import. No canonical monster art is replaced.

## Proposed gameplay and economy — approval required

These are new consumables and products, not established game rules.

| Item | Proposed price | Proposed effect/eligibility |
|---|---:|---|
| Vital Draught |20 coins| Restore25% of trained maximum HP, rounded up and capped at maximum. Owned living monster only; no revival, no use at full HP. Outside battle choose an eligible owned monster; in battle target the active monster and use one player turn. Existing free Home recovery stays free. |
| Capture Sigil |40 coins| Optional capture attempt adds10 percentage points to existing capture chance, capped at95%. Wild opponents only. Keep original free Capture unchanged. A valid attempt consumes the item even if the creature escapes; cancellation, trainer targeting, invalid state or failed save consume nothing. |
| Empower Tonic |30 coins| Apply existing30% offence Empower status for3 turns using current decay semantics, active battler only. Uses one player turn. No stacking; an already active status blocks use and consumption. |
| Weakening Vial |30 coins| Apply existing25% offence reduction Weaken status for3 turns using current decay semantics, enemy only. Uses one player turn. No stacking; already active status blocks use and consumption. |

Proposed monster products cost250 coins per base-form species. Offer only actual
catalog species already seen in an unlocked habitat and not already owned as a
starter or captured species. Grant at level1 through the existing ownership,
health and seeded skill initialization. Do not grant evolved forms, reroll an
existing monster, auto-select the purchase, bypass a world lock, reset training or
change the permanent first bond. This eligibility gate is a new purchase rule,
not an inference that the existing game already uses it.

Proposed acquisition adds one Vital Draught on the first successful completion of
each of the13 existing Treasure nodes, one Capture Sigil per first guardian/Boss
completion, and one Empower Tonic plus one Weakening Vial when the existing
`lanterns-beacon-restored` campaign milestone is first committed. Preserve all
existing story/quest flag effects and coin rewards. Use stable source IDs and
durable claim records, with no repeated claim on replay/restart. Existing
completed nodes/flags migrate as already claimed: no starting inventory,
retrospective grants or invented currency balances. These bonus rewards also
require approval; alternatives can change the configured reward table.

## Integration and quality findings

The existing session/save authority should gain a small configured item catalog,
owned-item counts and durable reward/transaction receipts. Inventory, purchases
and rewards must use that same save authority, not a second JSON wallet or UI-side
balances. Keep version11 saves, unknown future entries and protected invalid-save
behavior compatible. Do not attach new data to the canonical monster library.

For purchases, validate the authoritative balance, product, quantity, eligibility
and ownership at confirmation; grant product and deduct coins in one committed
progress transaction. Repeat input and retried receipts must not double-charge or
double-grant. Reject overflow, negative quantity, insufficient funds and missing
definitions without a write. Publish header/list refreshes after successful saves.

Battle item integration needs a prevalidated accepted-action path through the
existing turn owner, plus durable pending-use reconciliation for interruption or
save failure. Quantity, effect, health, finite move uses and any capture grant must
not diverge. Do not save-decrement an item and later discover it cannot be applied.
Cancellation must restore focus without resolving a turn or consuming RNG/items.
Capture failure is a valid completed attempt, explicitly different from rejecting
an item use. Exact lifecycle design and failure tests belong in the approved
implementation plan; no reliability claim is made for code that does not exist.

Prepare reward APIs around configured source IDs and committed receipts, so a
future rewarded-ad provider could supply a validated grant source. Do not install
an ad SDK, create an ad button, integrate real payments or trust UI callbacks as
authoritative grants in this phase.

Confirmed maintenance targets are duplicated Settings presentation, literal
header balances and large host controllers: AdventureFieldView1063 lines,
WorldMapScreen1057, WorldSession1036, BattleScreen823 and Settings548. Existing
partial WorldSession files already offer a local extension convention. Prefer
small commerce partials/presenters and shared item/detail components; avoid
rewriting unrelated battle, exploration or save systems. File length alone is
not a demonstrated bug. No source/asset removal is proposed.

## Baseline verification and release inspection

Fresh isolated EditMode baseline: **1,267/1,267 passed**, zero failures/skips,
Unity exit0. Six current native portrait captures were produced in the disposable
validation identity. A temporary inspection helper initially had a wrong API
argument type, corrected only in that disposable copy; the capture rerun exited0.
The Settings offscreen capture has a preview-layout alignment limitation and is
not evidence of a reproduced runtime defect. No player save or active main scene
was a test target. Existing obsolete-API warnings remain; they were not cleaned
up incidentally. Unity MCP is installed as a package but no connected Unity tool
was available in this session; native isolated CLI and repository inspection were
used instead.

Current layout is portrait, default540×960; existing logical1080×1920 responsive
composition supports tall/tablet/wide hosts and mouse/touch/keyboard/controller.
There is an untracked existing WebGL mobile Development profile, preserved as
unrelated work. Prior Windows previews exist, but no new release target is chosen
by this request. Project identity still includes DefaultCompany and the default
Standalone application identifier; version is1.0. Release identity/target,
platform signing and store requirements need explicit configuration decisions
before declaring a release ready. No credentials/signing data were invented,
no release build was generated, and nothing was published.

This phase does not implement or test acquisitions, purchases or item use. After
approval those flows need domain/save-failure tests, native journeys, navigation
and safe-area checks, interruption/restart coverage, meaningful build validation
and separate verified commits/pushes on main. No runtime bug fix or release
readiness is claimed from static proposals.

The inspection baseline was `47f5fd3`. At the design handoff all production inputs
and the saved main scene setup were unchanged;
the unrelated Build Profiles files are preserved. Evidence, XML, original capture
helper and artifact hashes are local under `Logs/InventoryShopDesign/2026-10-25/`.
Prompts and art provenance are in
[`docs/art/inventory-shop-design-proposals.md`](art/inventory-shop-design-proposals.md).
The active session model was not switched; no switch is claimed.

## Approval received

The user approved the ten screen designs and ten backgrounds, all four item
effects/prices,250-coin monster products/eligibility and first-completion reward
rules above, and instructed implementation of the complete proposal. No further
design approval is required within this scope. Later delivery records will report
actual implementation, verification and commit/build results.
