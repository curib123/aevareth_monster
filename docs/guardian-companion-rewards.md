# Guardian companion rewards

Winning a Boss battle awards every unique defeated Ancient Guardian in that team as a
companion. A newly earned guardian starts at **level 1, Stage 1**, with its species' normal
authored starting stats. This applies to the 24 campaign Guardians and to authored
scenario Boss teams, including guardians outside the leading slot.

## Acquisition and growth

The reward uses the existing collection, monster progress, skill and recovery owners. It
does not copy the opponent's level, allocated stats, difficulty bonuses, temporary battle
effects or skill loadout. Fresh guardians have zero EXP, no allocated stat points, normal
level-1 skill eligibility, and full starting HP. The reward's level is always 1 even if a
definition carries a different acquisition-level override.

`WorldSession` creates the existing form anchor with `stage=1` and `level=1`.
`WorldProgress.GetMonsterStage` then uses companion eligibility. With the default balance
profile and five produced forms, the milestones are:

| Companion level | Stage |
| --- | --- |
| 1–9 | 1 |
| 10–19 | 2 |
| 20–39 | 3 |
| 40–100 | 4 |
| Matching ultimate-evolution relic used on Stage 4 | 5 |

Guardian opponents continue using their authored encounter level and forced Stage 5.
`GetEvolutionStage` and `ResolveEvolutionStage` retain that encounter contract. Explicit
owned forms use `ResolveCompanionEvolutionStage`; player party creation, checkpoints,
artwork, cards and Codex follow the saved companion form. Codex can preview all produced
guardian forms without changing ownership or progression.

## One reward per guardian species

The collection continues to contain one companion per species. The durable
`guardian-monster:<species>` commerce claim makes victory rewards idempotent across repeated
battles and reloads. Releasing a claimed guardian does not create another reward.

An already owned guardian keeps its earned level, stats, skills, HP and form. If an unclaimed
species has retained progress from an earlier release, an actual new victory may restore
ownership while preserving that progress. The level-1 rule applies to fresh rewards; it must
never reset a trained companion. Legacy guardians without a form anchor retain Stage 5.

Before a Boss challenge, capacity checks reserve room for all unclaimed, unique guardian
species against a copied roster, including the existing per-element limit. The victory path
checks again against its candidate state. New ownership, skills, form, recovery, claim and
the battle result commit together through the existing atomic save. A save failure leaves
live progress unchanged and can be retried. A loss, retreat or incomplete team battle grants
nothing. The existing Victory notice lists only companions newly added by a committed result.

Scenario Boss rewards are automatic. `GrantGuardianCompanion` is retained as a hidden legacy
assertion for serialized content; false cannot disable acquisition. An assertion set to true
requires a valid Boss team containing an Ancient Guardian in any slot. Guardian victory does
not require an additional acquisition-method opt-in.

## Earlier completed worlds

Safe adventure initialization reconciles recorded canonical victories when the current maps
and monster catalog are available. It skips active encounters, pending battles and travel.
Historical proof is an existing `HasCompleted(map.Id, node.Id)` record for the map's configured
`CampaignGuardianNodeId`, its `GuardianChallengeNodeId`, or the retained `guardian` node ID.
That current node must define a valid Boss team with an Ancient Guardian whose identity is
also present in the catalog. This preserves entitlement for original canonical bosses later
replaced by the produced guardians.

Existing claims take precedence. Missing capacity defers the reward without consuming a claim;
a later safe initialization can try again after room is available. An unowned species with
retained training is also deferred because historical completion alone cannot distinguish a
missing reward from an intentional release. A later actual victory can restore it without
resetting its progress. Other completed nodes, scenario outcome flags, map visits and arbitrary
monster observations do not prove a historical guardian victory.

## Save compatibility and validation

World schema 20 reuses the schema-19 form fields. The version change protects newly earned
low-form guardians and player checkpoints from older clients that force all guardians to
Stage 5. Readers still accept schemas 1–19; existing forms and battle checkpoints preserve
their legacy behavior until a new reward creates an explicit companion anchor. Portable
saves carry the same canonical world document. Schema 21 records the existing ultimate-form
rules for progression through Stage 4 and relic-driven Stage 5.

Focused EditMode fixtures cover fresh rewards, whole-team rewards, repeat protection,
capacity, transactional rollback, historical reconciliation, owned form growth, player/enemy
checkpoint separation, Codex browsing and legacy scenario assertions. Run these plus the
existing reward, progression and save fixtures in a closed Unity batch Editor with a fresh
`AEVARETH_TEST_SESSION`. Source parsing and review alone do not establish a Unity test pass.

## Campaign Guardian roster

Tap the Guardian artwork within reach on its authored platformer course to open its Boss
challenge. Bosses use Stage 5. A first successful victory awards the Stage 1 companion
through the existing Guardian reward transaction. The 14 new Guardian stops are independent
of the passage and convergence milestone nodes. This roster covers Chapters I–XXIV.
Aevareth Origin Realm continues as the endless chapter.

| World | Guardian | Creature |
| --- | --- | --- |
| Verdant Reach | Oakwarden | Grove stag beetle |
| Terra Crown Badlands | Mesa Bastion | Sandstone elephant |
| Tideglass Coast | Abysswarden | Coral tortoise |
| Emberfall Peaks | Emberwarden | Obsidian salamander |
| Zephyr Heights | Galewarden | Turquoise albatross |
| Cedarheart Grove | Cedar Sentinel | Cedar orangutan |
| Frostveil Expanse | Glacierwarden | Polar bear |
| Stormforge Reach | Stormwarden | Cobalt ram |
| Venomfen Marsh | Thornwarden | Black orchid scorpion |
| Steelcrest Citadel | Iron Redoubt | Steel rhinoceros |
| Clearpane Terraces | Mirror Mantle | Glass praying mantis |
| Sapphire Spires | Geode Aegis | Sapphire pangolin |
| Neonvault Sanctum | Volt Crown | Clockwork peacock |
| Dawnspire Sanctuary | Dawnwarden | Solar lion |
| Umbral Hollow | Duskwarden | Shadow jackal |
| Astral Reverie | Mindwarden | Psychic barn owl |
| Dragonspire Aerie | Garnet Sovereign | Crimson wyvern |
| Mythveil Gardens | Lotus Qilin | Jade qilin |
| Emberfrost Rift | Solstice Pard | Fire-and-frost snow leopard |
| Prismtide Lagoon | Prism Kraken | Prismatic cuttlefish |
| Stormroot Wilds | Thunder Quill | Root-lightning porcupine |
| Twinfold Confluence | Vapor Jaw | Steam-armored river crocodile |
| Psionic Crystal Nexus | Nexus Oracle | Amethyst jumping spider |
| Eclipse Eternum | Eclipse Paladin | Lunar atlas moth |

The built-in image tool produced each five-form sheet. The reviewed source sheets and prompts
are in `tools/artwork/guardian-world-families/`. The ten original Guardian families retain
their species IDs and serialized sprite identities, with their previous 50 PNGs and metadata
in `tools/artwork/monster-batches/archive/20261126-guardians/`. Hybrid Guardians use the
existing ultimate-evolution relic for their own world.

Closed Windows batch validation passed 108 focused EditMode tests. These checked the
saved course bindings, nearby floor support, checkpoints, encounters, reward compatibility
and original sprite identities. Three PlayMode checks covered the Terra Crown Guardian touch
interaction and the shared Codex flows. The saved Battle camera rendered all 545 catalog
forms on both sides and 38 additional portrait frames.
