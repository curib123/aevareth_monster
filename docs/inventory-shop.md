# Inventory, Shop and Gilded UI delivery

Current implementation: [ten-realm adventure](realm-adventure.md), [balance and Prisms](realm-balance-and-prisms.md), and [verification](realm-adventure-verification.md) supersede older capture, EXP, layout and navigation details in this recorded snapshot.

The approved [design and economy](inventory-shop-design-review.md) are implemented
through the existing `WorldSession` and `WorldProgress` save authority. This
delivery adds native Inventory, item and monster shopping, consumable battle turns,
readonly identity, shared preferences, and revised Growth, Skills, Starter and
Codex presentation. It retains the Home / Adventure / Codex dock and one real
coin balance. Existing permanent character/starter and first-journey checkpoints
remain authoritative.

## Configuration and presentation

`Resources/Aevareth/Commerce/CommerceCatalog.asset` owns the four approved item
definitions, icons, prices, effects and monster price. `CommerceUiTheme.asset`
owns shared surfaces, fonts, circular portraits, glyphs, ten independent element
backgrounds and baked original-sprite visible bounds. `CommerceUi`, `CommerceHost`,
`InventoryShopView`, `SharedSettingsView` and `BattleItemView` compose native uGUI
controls; no reference screen is used as a flattened interactive image.

Growth uses current trained stats, allocations, HP and produced evolution
milestones; Skills retains all 120 moves, learning and four equipped slots.
Starter has no visible Back and rejects returning to completed identity selection.
Codex keeps all 50 species in two columns, conceals unknown species and preserves
known detail, front/back, forms and skills. Its main search/filter/back controls
are retired. Shared chrome remains reachable by directional input, including
after detail/tab rebuilds. Ordinary modal close restores the underlying page;
destination actions close owned pages before asking the scene owner to navigate.

## Persistence and gameplay

World schema 12 extends schema 11 with owned item counts, transaction fingerprints,
reward claims and an optional committed item-battle checkpoint. Profile schema 3
is unchanged. Legacy saves begin with no new items; previously completed nodes
and story flags receive no retrospective grants. Unknown inventory and receipt
records survive save copies. Malformed and unsupported future saves keep their
existing overwrite protection.

Purchases validate and atomically save cost, product and receipt before UI refresh.
Monster products require discovery, an unlocked habitat and no existing ownership;
they initialize a level-one monster with existing seeded skills and health, without
changing the active companion or first bond. Repeated confirmations and reward
claims cannot grant twice. No new starting currency, ads SDK or payments are added.

Vital Draught heals an eligible living, injured owned monster by ceil(25% of
trained maximum HP). Capture Sigil adds ten percentage points, capped at 95%, to
an optional wild capture attempt. Empower Tonic and Weakening Vial use the existing
30% Empower / 25% Weaken statuses for three turns with existing decay semantics.
They cannot stack. Free Capture and free existing recovery remain available.

An accepted battle item simulates the complete turn on a private state copy with
the same seeded random sequence, then commits before publishing it. Failed saves
leave the item, HP, effects, RNG cursor and turn unchanged. Valid failed captures
consume the item and turn. Pending item battles resume through World Map before
ordinary exploration/recovery; subsequent commands checkpoint too, and terminal
results commit with rewards before presentation. Existing animations, VFX, SFX
and result presentation are reused.

First Treasure completions grant one Vital Draught, first guardians grant one
Capture Sigil, and the first new `lanterns-beacon-restored` milestone grants one
Empower Tonic and one Weakening Vial. Existing coin and story rewards are retained.

## Authoring and validation

`CommerceCatalogBuilder.Build` and `CommerceSceneBuilder.BuildAndRender` are explicit
tools restricted to the disposable `C:/Users/studi/aevareth-sigil-validation`
project and `CodexValidation/AevarethExplorationValidated` identity. They refuse
modified loaded scenes. The UI builder authors only Home, World Map, Battle and
Starter, restores scene setup and captures ten states at portrait, tall, tablet
and wide sizes. All seven original build indices and original scene metadata
are retained. Main active scene setup and actual player saves are not test targets.

Native evidence, XML, capture images, source backups and guarded delivery receipts
are kept locally under `Logs/CommerceImplementation/2026-10-25/`. Production art
provenance is recorded in [the art record](art/inventory-shop-design-proposals.md).
The [durable verification receipt](ui/inventory-shop-implementation-2026-10-26/verification.json)
records exact input/output hashes and results. The local native gallery is
`Logs/CommerceImplementation/2026-10-25/Previews/index.html`.

## Final verification, 25–26 October 2026

- Unity6000.5.6f1: **1,317/1,317 EditMode**, zero failures/skips.
- **80/80 selected native PlayMode** checks, zero failures/skips: permanent startup,
  full unskippable introduction/tutorial/restarts, keyboard/controller/touch startup,
  purchases/healing/ownership, failed-save and battle resume, chrome routes/focus,
  ten-world battle grounding, VFX, exploration cameras and unknown concealment.
- **40 native renders**: ten approved states × portrait1080×1920, tall1080×2400,
  tablet1536×2048 and wide1920×1080. Native captures were inspected and refined.
- **Windows64 Mono, nondevelopment** build succeeded:0errors,487warnings,
  882,185,145bytes of output. Runtime startup smoke stayed alive until explicitly
  stopped, with no errors/exceptions in its log. Gameplay input verification was
  performed in the native Editor tests, not repeated end-to-end in that player.
- One independent broad review found three important navigation/route issues and
  one minor stale-feedback issue. All were reproduced and fixed in one pass;
  dedicated native checks changed0/4→4/4 and the affordability check0/1→1/1,
  followed by the green complete EditMode and selected native suites above.
- Guarded application preserved all1,278canonical monster files/metas, original
  metadata, world IDs/data, seven scene indices, main saved scene setup, packages
  and project settings. Asset references resolve through Assets or locked packages;
  no duplicate Asset GUIDs were found. The unrelated Build Profiles remain untracked.

Warnings come from retained code and bundled inference shaders. An equivalent
pre-change Windows build was not rerun, so the warning-count delta is unknown.
Unity-authored empty YAML fields retain their normal whitespace; two new fixture
EOFs were normalized without changing compiled statements. No warnings/tests were
disabled to obtain these results. The capture builder now checks every fixture
transaction and retries the same receipt on brief Windows indexing locks.

This is a verified feature delivery with platform limits. Physical mobile devices,
store identity/signing, performance budgets, non-Windows filesystem crash behavior
and the remaining PlayMode scenarios outside the selected80 are unverified.
The Windows build uses only the disposable validation save identity and is not a
signed store release. Shipping settings and actual player saves are preserved.

The implementation proceeded under existing approval, directly on main, with one
broad final review. The minor feedback fix was included in the approved polish
scope. Approved balance rules were retained. Unsupported out-of-band object
mutation has no new editing contract; malformed-save, failure and supported
restart behavior are tested. These decisions cost additional focused QA rather
than changes to existing gameplay; platform and unsupported-mutation risks remain
within the limits stated above.
