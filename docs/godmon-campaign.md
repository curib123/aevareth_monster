# Godmon: Monsters of the Gods

Capture. Evolve. Ascend beyond the gods.

The gods once bound the elemental realms in a single covenant. When that covenant shattered, divine power took creature form. These Godmon are the gods' living avatars, not reproductions of any modern franchise. A mortal bearer must restore the balance by earning the trust of divine companions, uncovering the truth of the old war, and choosing the terms of a new covenant.

## Canonical narrative direction

The main campaign is **The Shattered Covenant**. A bearer discovers that divine creatures are incarnations of elemental powers, not possessions. The old covenant collapsed because divine factions tried to bind one another without consent. Recover the truth, unite or challenge the factions, and determine how the gods and mortals will coexist. The monsters retain their current art, IDs and gameplay rules; the new deity identities are original mythology-inspired interpretations, not copied franchise stories. Some names represent primordial or legendary divine figures rather than a strict historical deity category.

### Evolution

Stage 1: vessel. Stage 2: awakening. Stage 3: ascension. Stage 4: final natural form. Stage 5: ultimate relic-enabled transcendence. The rebrand does not alter any evolution thresholds, acquisition methods or sprites.

### Proposed campaign content

The entries below are the authored narrative brief for the existing scenario engine, not activated gameplay. The source snapshot contains 25 map assets, but the scenario architecture documents that production quest content is empty and the legacy exploration is disabled. Keep these conditions until actual scene bindings, scenario assets and native tests pass. Follow map prerequisites rather than assuming the old ten-world order.

#### verdant-reach — The First Covenant

A dying grove awakens when the player bonds with a divine avatar. Learn movement, capture, combat and the meaning of a covenant.

Main objective: Recover the seed seal; choose to nurture the grove or claim its power.

#### tideglass-coast — The Broken Tide

Divine currents have become dangerous as the ocean seal fractures. Poseidon's realm holds a clue to the first betrayal.

Main objective: Rescue stranded travelers and reconcile the shore and deep-water factions.

#### emberfall-peaks — The Living Forge

A sacred forge cannot contain the growing fire. The player learns that the seals were forged to restrain divine conflict.

Main objective: Cool endangered refuges and obtain the forge's testimony.

#### zephyr-heights — The Silenced Sky

The winds carry warnings from vanished gods, but mountain settlements are isolated by violent gales.

Main objective: Reconnect the sky routes and decide whether to release or restrain the trapped winds.

#### stormforge-reach — The Oath of Thunder

The storm covenant breaks after rival factions seize divine lightning. Thor and Zeus represent distinct approaches to power.

Main objective: Protect the settlements; settle the dispute over control of the storm seal.

#### frostveil-expanse — The Frozen Memory

Ancient memories lie beneath the frost, preserved since the divine war.

Main objective: Recover a witness from the ice and decide whether a dangerous truth should be revealed.

#### dawnspire-sanctuary — The Crown of Light

Radiance reveals evidence of an ancient betrayal but conceals the role of its own rulers.

Main objective: Expose the hidden testimony; choose justice or reconciliation.

#### umbral-hollow — The Shadow Witness

The shadow court holds the memories erased by the luminous rulers. Hades guards the passage rather than causing the fracture.

Main objective: Free the trapped memories and determine whether to trust the shadow court.

#### venomfen-marsh — The Venom Remedy

A divine blight poisons the marsh. The same venom can restore the wounded seal when used with care.

Main objective: Prepare an antidote and choose how the knowledge should be shared.

#### astral-reverie — The Dream Archive

The dream archive reveals that a covenant made without mortal consent destabilized the realms.

Main objective: Recover the complete memory and decide which truths the next covenant must acknowledge.

#### terra-crown-badlands — The Earth Remembers

Ancient stone records the cost of divine wars. Sandstorms expose ruins and buried promises.

Main objective: Protect the settlements and reconstruct the stone testimony.

#### dragonspire-aerie — The Dragon Oath

Dragonic divine powers guard the oldest surviving promise between the elemental worlds.

Main objective: Earn the draconic court's trust and recover its part of the covenant.

#### mythveil-gardens — The Unwritten Myth

Forgotten stories take living form as the gods struggle to preserve their identities.

Main objective: Choose which memories to restore without erasing the identities of others.

#### emberfrost-rift — The Opposing Flames

Fire and ice must coexist to stabilize their shared seal. Rival keepers mistake each other for the enemy.

Main objective: Reconcile the two currents without sacrificing either elemental identity.

#### steelcrest-citadel — The Divine Smiths

The metal citadel preserves the craft required to repair the covenant's damaged structure.

Main objective: Recover the original forge design; determine who may wield it.

#### sapphire-spires — The Crystal Record

Crystals hold conflicting testimonies of the first divine war.

Main objective: Find the unaltered record and preserve it against competing factions.

#### prismtide-lagoon — The Reflected Ocean

The confluence of water and crystal reflects possible futures of the repaired covenant.

Main objective: Discover the cost of competing outcomes and recover the lagoon seal.

#### cedarheart-grove — The Ancient Roots

The oldest living wood links many realms through a shared memory of their creation.

Main objective: Heal severed roots and uncover the first freely chosen divine bond.

#### stormroot-wilds — The Living Storm

Lightning and wood create a fragile living network linking the distant realms.

Main objective: Reconnect the network and stabilize both its living and storm currents.

#### clearpane-terraces — The Shattered Truth

Glass reveals multiple perspectives on the divine war, but none is complete in isolation.

Main objective: Assemble the fragments of the original promise and expose a concealed manipulation.

#### neonvault-sanctum — The Constructed God

Ancient mechanisms imitate divine power, raising questions of identity and the freedom of artificial life.

Main objective: Investigate the vault and decide whether its conscious creations deserve independent choices.

#### twinfold-confluence — The Covenant Reforged

Opposing elemental powers converge. The collected testimonies reveal how a new covenant could hold.

Main objective: Assemble a freely chosen alliance rather than forcing a single faction to prevail.

#### psionic-crystal-nexus — The Final Memory

Psychic and crystal powers reveal the final missing truth: the original covenant attempted to control every divine avatar.

Main objective: Confront the memory of the first betrayal and resolve the player's prior choices.

#### eclipse-eternum — The Eclipse Covenant

Light and darkness meet at the center of the fracture. The player's alliances determine how the final covenant is made.

Main objective: Resolve the central conflict through unity, stewardship or dominion; consequences reflect the player's choices.

#### aevareth-origin-realm — The Origin Beyond

An endless convergence forms after the main conflict, preserving the consequences of the new covenant.

Main objective: Postgame exploration and optional divine trials; no mandatory campaign ending or new monster pool is implied.


### Endings

- **Unity:** a freely chosen alliance renews the covenant. No realm can impose a bond upon another.
- **Stewardship:** the bearer becomes the covenant's temporary steward, with the gods retaining their independent identities.
- **Dominion:** the bearer centralizes divine power; the realms become stable for now, but the concluding chronicle records the cost of that decision.

Choices should affect dialogue, optional allies and the closing chronicle, while routes reconnect at established world passages. Use stable scenario IDs and existing transaction/reward systems. Do not switch on scenario mode until each authored path is validated. Origin Realm is the existing endless epilogue, not an additional mandatory finale.

## Local authoring

```powershell
python tools/godmon/apply_rebrand.py
python tools/godmon/apply_rebrand.py --apply
```

The tool covers 80 existing monster definitions, 400 authored art form names, 25 world descriptions and the Origin Realm display title. All monster IDs, .meta files, references, skills, stats and encounter data remain intact. World descriptions are not quests. It refuses a changed catalog or dirty working tree. The tool makes no Unity runtime or native-test claims.

For the Unity product name and replacement title logo, verify the old Android application ID (the repository's recorded previous APK used `com.DefaultCompany.aevareth_monster`), back up existing saves and preferences, and plan desktop save-path migration. The OS-safe product label uses a hyphen; the player-facing logo and public title use the colon. In a clean checkout with Unity closed:

```powershell
git lfs pull
python tools/godmon/apply_rebrand.py --brand --logo "C:\path\godmon-title.png"
python tools/godmon/apply_rebrand.py --apply --brand --logo "C:\path\godmon-title.png"
```

The replacement PNG must have real alpha transparency. Keep the old logo filename and .meta so existing onboarding and loading prefab bindings remain intact. Review other baked artwork, old scene text, Unity PlayerPrefs/save paths and build profiles locally. Do not release or merge until native EditMode, PlayMode, actual title previews, save compatibility and Android package upgrade checks pass. The previous title asset is an LFS pointer in the connected repository; no binary replacement or native Unity validation has been performed by this branch.

## Branch implementation status

The 80 MonsterDefinition display names and descriptions, 400 art manifest form names/titles, all 25 map subtitles/descriptions and Origin Realm display-name references are now applied directly on this branch. The PlayerSettings product label uses `Godmon - Monsters of the Gods` and explicitly pins the prior documented Android identifier, `com.DefaultCompany.aevareth_monster`. The OS label uses a hyphen to avoid a colon in filesystem names; the artwork/public title remains `Godmon: Monsters of the Gods`.

**Release blockers:** Unity is not available in the connected repository environment. The product name change may affect desktop persistent data and PlayerPrefs paths, and the documented Android identifier must be verified against the installed production APK before release. Export/back up existing saves and test the upgrade in a disposable checkout/device. The existing LFS title PNG still needs local replacement and visual verification. The story brief and in-game descriptions are authored; active scenario quests, NPC dialogue and encounters are not yet implemented or enabled. Do not merge this branch before the remaining authoring and native compatibility checks.
