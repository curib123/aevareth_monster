# Realm balance and elemental Prisms

The ten realms use one configurable rules authority. Existing world/species IDs,
Grass's numeric value 0 (displayed **Land**), EXP records, stat allocations, skill
seeds, produced forms and canonical monster artwork remain intact. This delivery
adds inventory-backed capture, explicit free rest/catch-up and consistent battle
transactions; it does not introduce ads, real-money purchases or waiting gates.

## Rules and authoring

| Authority | Source / asset |
|---|---|
| Growth, rewards, stat soft caps, capture, campaign ranges | `Runtime/Adventure/GameBalance.cs`; Resources `Aevareth/Adventure/GameBalance` |
| Shared EXP thresholds and reward rounding | `Runtime/Adventure/MonsterGrowth.cs` |
| Effective stats and passive descriptions | `Runtime/Adventure/MonsterStats.cs` |
| Damage, statuses, actual turns and finite uses | `Runtime/Adventure/BattleState.cs` |
| Capture curve and canonical Prism identities | `Runtime/Adventure/PrismRules.cs`, `Runtime/Adventure/ItemDefinition.cs`, `Runtime/Adventure/CommerceCatalog.cs` |
| Saved transaction/checkpoint authority | `Runtime/Adventure/WorldSession.cs`, `Runtime/Adventure/WorldSession.BattleItems.cs`, `Runtime/Adventure/WorldSession.BattleCommands.cs`, `Runtime/Adventure/WorldSession.Prisms.cs` |
| Frozen combat rules and restore validation | `Runtime/Adventure/CombatRuleSnapshot.cs`, `Runtime/Adventure/BattleState.Items.cs` |
| Four-slot native enemy preparation | `Runtime/Adventure/EnemyLoadouts.cs` |
| Explicit rest catch-up | `Runtime/Adventure/WorldSession.CatchUp.cs`, `Runtime/Adventure/WorldSession.SkillUses.cs`; Camp hook in `Runtime/Adventure/WorldSession.Adventure.cs` |
| Authored campaign encounter envelopes | `Runtime/Adventure/CampaignLevels.cs`, `Editor/RealmLevelTuningBuilder.cs` |

Paths above are under `Assets/_Aevareth_Monster_Realm/`. The balance asset is
`Resources/Aevareth/Adventure/GameBalance.asset`; the 13 product catalog is
`Resources/Aevareth/Commerce/CommerceCatalog.asset`. Authoring updates those assets
without replacing their GUIDs. Catalog item prices remain authoritative for shop
transactions; the default Prism price 30 is seeded by GameBalance during catalog
authoring. Each species definition explicitly stores rarity 0–2.

Builders are explicit and never run on import. Author content first, then apply
`RealmLevelTuningBuilder.Build`, then build/inspect UI and run the balance audit.
Rebuilding content resets its original raw levels until the level tuner runs again.
Builders/tests use the disposable validation project and save identity; they do not
overwrite an unsaved main scene or inspect the player's saves.

## Levels, stats and skills

Level 1–100 uses the unchanged cumulative threshold:

```text
EXP(L) = 10 × (L − 1) × (L + 2)
cap EXP = 100,980
next-level span at L = 20 × (L + 1)
```

Base HP grows 4% of its definition per level after 1; offence/defence grow 3%.
These positive integer growth calculations round half up. Default evolution
milestones are 10/20/40/80, capped by each species' actually produced forms.
Evolution adds 5 manual points per reached produced form; each level after 1 adds 1.
No nonexistent fifth form or additional evolution stat multiplier is invented.

Saved allocations are retained. For scaled HP, offence or defence value `s` and
allocated points `p`, the default effective bonus is:

```text
maximum = s × 0.65
integer cap = floor(maximum)
curved = round-half-away(maximum × p / (p + 20))
bonus = 0 when s ≤ 0, p ≤ 0, or integer cap = 0
otherwise bonus = min(integer cap, max(1, curved))
```

The positive first-point floor prevents default low-level offence/defence points
from doing nothing. Later points remain integer-quantized and may show +0 at the
current level; training displays the actual next-point delta. Fractional configured
capacity cannot manufacture a whole stat point. This is not a respec: allocated
points are neither removed nor redistributed.

Critical allocation adds `0.20 × p/(p+20)` to the base chance, with effective stat
chance capped at 50%. Precision adds 10 percentage points and Focus 15; battle chance is
capped at 75%. HP allocation adds only the new maximum's increase to an existing injury.
An actual evolution preserves injured HP proportionally; ordinary level growth
retains its existing maximum-increase behavior.

Four equipped moves use their saved remaining counts. Default maximum uses are 25
for ranged, 15 for direct, 10 for utility and 5 for moves unlocked at 40 or above. Uses are
stored as spent counts, including known unequipped/cross-element moves; unknown
future records are preserved. Zero uses or a cooldown rejects a move without a turn.
Energy is displayed and adjusted but is not an additional skill-use gate. The neutral
basic strike remains available; it does not refill learned moves.

## Damage, sustain and enemy decisions

Default elemental effectiveness is 125% strong, 75% resisted, 100% neutral/same element.
Skills use their own element; basic attacks are neutral. Default damage is:

```text
raw = round-half-up(effectiveOffence × powerPercent × effectivenessPercent / 10,000)
damage = max(1, raw − floor(effectiveDefence × 50 / 100))
```

Piercing halves defence first; Stonehide then reduces incoming damage 10%, retaining
the minimum 1. Critical damage multiplies the result 150%. Shields absorb damage
before HP. Drain heals `floor(actualDamage/5)`, capped by missing HP; shield
absorption and overkill do not count.
Siphon heals `floor((actualDamage + 2)/5)`, also capped by missing HP. Poison deals
`max(1, floor(maxHP/20))` per tick, subject to shields/Stonehide and the existing
round/status ordering.

Effective offence applies Momentum (110% while above half HP), Empower (130%),
Weaken (75%), then Last Stand (120% while strictly below 35% HP), rounding half up
after each step. Effective defence applies Guard (150%) then Sunder (75%) with the
same rounding. Ordinary/cleansing shields hold `floor(maxHP * 30/100)` /
`floor(maxHP * 20/100)` (minimum 1); cleansing also removes Poison, Weaken and
Sunder. Shatter clears the target shield before its hit. Utility durations are
authored per skill and status/cooldowns decay in the existing full-turn order.

Renewal retains its 15% maximum-HP/30 HP limits and now also caps healing at 30% of actual
damage, floored. A hit dealing 1 heals 0. This removes the previous infinite mirror
sustain after finite skills depleted, without weakening defence or adding a gameplay
turn timer. The 30% damage bound and the two retained limits are configurable.

New enemies equip four eligible learned native moves, including at most one
ultimate and a sustainable direct move. Their default training budget is the
nearest-even-rounded value of:

```text
pointBudget(level, actualForms) × min(1.25, 0.85 + clamp(tier, 0, 5) × 0.04)
```

Balanced distribution is 35% offence/25% defence/10% critical/rest HP. Aggressive uses
55% offence; Guardian uses 20% offence/45% defence. Actual stat bonuses use the same soft
curves as owned monsters. Training does not secretly alter species definitions.

Enemy intent is deterministic and visible. Current rules prioritize a valid lethal
hit, then strategy-weighted damage/utility: aggressive pressure, guardian shields,
controller disruption and adaptive shield breaking/cleansing/drain. Every enemy move
obeys finite uses and cooldowns. These profiles are not a guarantee that every
unallocated or extreme build defeats every elemental matchup.

## Campaign EXP and earned free preparation

Only the victorious active participant earns battle EXP; a successful capture is a
victory. Captured initialization is separate and does not duplicate participant EXP.
For encounter level `E` and participant level `P`, default rewards apply two rounds:

```text
base = round-half-away(20 × (clamp(E)+1) × 0.5 × kindMultiplier)
kindMultiplier = 1 wild; 1.5 trainer; 2.5 boss (not stacked)
ratio = clamp((clamp(E)+10)/(clamp(P)+10), 0.30, 1.50)
battle EXP = max(1, round-half-away(base × ratio))
quest EXP = 0 for zero/disabled rewards;
otherwise max(1, round-half-away(authoredRawEXP × 0.08))
```

For a peer at 40, wild/trainer/boss rewards are 410/615/1,025 against an 820 EXPlevel span.
Configured quest 1000 gives 80; quest 120 gives 10. Raw content rewards are scaled once at
the runtime award boundary. Existing earned EXP is never retroactively scaled.

Recommended campaign envelopes are:

| World | Minimum–guardian level |
|---|---:|
| Land |1–12|
| Water |12–22|
| Fire |22–32|
| Air |32–42|
| Electric |42–52|
| Ice |52–62|
| Light |62–72|
| Dark |72–82|
| Poison |82–92|
| Psychic |92–99|

Wild meadow/canopy/ruins use 10%/40%/70% of their interval; sentinels 85%, guardians 100%.
The six finite main trials use 15/25/40/50/65/75%. Sparring/rival use 35/60%. The Root
Warden is 18 during the Water story's earned return to Land. Postgame levels are
separately authored. Original IDs, positions, routes and enum/save values stay stable.

Explicit **free Camp/Home rest** fully restores owned HP and actual known move uses.
It also raises lagging owned companions to the earned realm's minimum +2 (default),
with Land remaining 1. Highest earned access comes from canonical preceding guardian
completion/earned-unlock proof. Catch-up is configurable, capped below that realm's
ceiling, never lowers XP and preserves allocations, capture seeds, ownership and
equipped choices. Eligible learned milestones materialize normally. Catch-up grants
no coins/items/quest clears and does not occur on load, shopping, battle victory or
automatic elapsed-time HP recovery. Pending battles block rest and participant edits.

Automatic offline rest remains HP-only: per minute `maxHP × (0.10 + min (level×0.0015,
0.10))`. Battle participants pause; reserves recover. Explicit free preparation,
earned repeat income and Prism resupply provide progression without waiting or ads.

## Ten inventory Prisms

Stable IDs are `prism-land`, `prism-water`, `prism-fire`, `prism-air`, `prism-electric`,
`prism-ice`, `prism-light`, `prism-dark`, `prism-poison`, `prism-psychic`. Every Prism
can capture every eligible wild species. Matching its element helps; combat's
strong/resisted chart does not separately restrict capture.

For positive HP ratio `h`, rarity `r`0–2, resistance `q`bounded 0–3 (default 1), and
legendary flag `g`, the exact default probability is:

```text
x = 0.28 + 0.50 × (1−h) − 0.08 × r − 0.12 × max(0,q−1) − (0.08 if g else 0)
if Prism element matches target: x *= 1.22
p = clamp(x, 0.05, 0.95)
```

| Explicit example profile | HP | Any nonmatching Prism | Matching Prism |
|---|---:|---:|---:|
| Common, resistance 1, regular |100%|28%|34.16%|
| Common, resistance 1, regular |50%|53%|64.66%|
| Common, resistance 1, regular |1%|77.5%|94.55%|
| Rare 2, resistance 1, regular |1%|61.5%|75.03%|
| Rare 2, resistance 1.65, legendary |1%|45.7%|55.754%|

Trainer/guardian/protected or finished battles cannot be captured. The selected
canonical Prism's actual chance and stock are shown before acceptance. A valid
attempt spends exactly one item and one battle turn; failure permits the enemy
response, success adds species ownership once. Rejected/stale/canceled-before-submit
or failed-save actions consume no item, turn or RNG. There is no free capture input.
Already owned captures do not reset their progress, seeds or equipped moves; they
can still fulfill an authored capture investigation without duplicating a species.

Fresh journey initialization gives a one-time three-Prism kit. Legacy
`capture-sigil`stock exchanges 1:1 to Land Prisms; overflowing quantities remain saved
for a later exchange, with no repeated grant. Unknown inventory entries survive.
Free resupply tops a selected Prism up only until the **shared total across all ten
Prisms reaches 3**; it cannot hoard three of each. Outside an accepted battle, a
zero-wallet player can rest/resupply without buying anything. Retreat permits a
fresh free preparation/retry.

Optional shop defaults are 30 coins per Prism and 250 for an eligible discovered,
unowned monster. First-clear authored coins/items remain once-only. Repeat wins
provide 8 wild/15 trainer/25 boss coins. Positive item rewards at a full stack convert
overflow to the trusted catalog's coin value; a saturated wallet simply remains
capped. Full inventory and wallet never strand a completed guardian/quest. Purchases
and accepted commands remain atomic and do not repeat reward claims.

## Saves and checkpoint compatibility

World schema 13 accepts 1–13 and refuses unsupported future 14/corrupt saves without
overwriting them. Profile schema 3 and permanent first-journey choices are unchanged.
The additive `realm-expansion-legacy-cohort`flag is set in memory on 1–12 load so even
the first unrelated schema 13 save retains grandfathered progression. Unknown
items/species/skills/receipts and original world IDs remain round-trippable.

Battle creation and every accepted command follow fork → complete deterministic
resolution → one authoritative save → publish. Checkpoints include HP/status/shield,
cooldowns, actual move uses, RNG seed/cursor, four equipped identities, enemy
profile/stats, participant binding and frozen combat settings. Old field names
`pendingItemBattle`/`hasPendingItemBattle`remain for JSON compatibility. No player
save is used by validation.

Snapshot 1/2 restore old move lists, including eight-move enemies. Combat rules 1 keep
their original Renewal and original AI scores/telegraphs (shield 1000, buff 500,
debuff 450, attack capped 300 plus 40 for ultimate), across subsequent checkpoints.
Rules 2 use the new sustain cap and current AI. Saved enemy level overrides later
authored node level for capture initialization/result EXP. Valid accepted known
player moves restore without rechecking newly changed evolution eligibility;
ordinary new equipment still validates current requirements. Unknown/duplicate
IDs, invalid state, excessive uses and trainer/capture restrictions remain guarded.

Command receipts bind encounter, expected turn and operation. Retries either replay
their committed receipt or reject stale actions without another award. Failed
writes leave live health, stock, uses, turn and RNG untouched. Terminal rewards,
quest updates and progression receipts commit before presentation. Reopening or
skipping animations cannot award them twice.

Pending battles prevent training, equipment/active selection, travel and rest until
resumed or authoritatively retreated. Supported file replacement uses flushed
temporary files and backups; named battle/recovery backups remain bounded while
historical/manual backups are preserved. The existing unsupported-platform copy
fallback is not a separate crash-atomicity certification.

## Measured scope and remaining interpretation

`Editor/RealmBalanceAudit.Run` reads authored resources in the guarded disposable
identity. It records 13,200 seeded actual BattleState fights over all 50 species,
levels 1/10/20/40/80/100, four valid allocation builds, five seeds, peer and starter
guardian comparisons; it also checks 300 stat bounds and 2400 capture probabilities.
The 120-round **audit cap** identifies stalls; gameplay has no added turn timer.

Baseline evidence is under `Logs/RealmExpansion/2026-10-26/BalanceBaseline/`.
The unscaled campaign reached 100 during Ice and produced 132 Renewal mirror stalls.
With implemented tuning, the same matrix records **zero stalls and zero illegal
actions**. Solo guardian entry is 11/22/32/41/51/61/71/80/90/100 against
12/22/32/42/52/62/72/82/92/99. An evenly rotating three-companion arithmetic path
with explicit earned rest ends 96/96/98; without that optional rest it ends 69/62/71.
Catch-up credit is reported separately from earned battle/quest EXP.

Every species' level 100 balanced mirror had at least 3 wins in five sampled seeds;
those small samples do not prove universal viability or optimal play. The separate
`Editor/RealmLoadoutPolicyAudit.Run` records 1,080 additional fights against the Air
and Dark guardians, with zero stalls or illegal actions. It fixes the same five
seeds and tactical bot across three explicitly labelled libraries:

- **Native-generated:** four legal choices from actual seeded automatic native
  knowledge, rather than the default first four slots.
- **Native-trained:** eligible native alternatives explicitly learned through free
  training. This does not claim they were automatically generated.
- **Counter-trained:** eligible counter-element attacks/statuses explicitly learned
  through free training. This does not grant or mutate actual player knowledge.

Balanced-build wins out of 15 (three starters, five seeds each) were:

| Guardian / player band | Automatically known native | Explicit native training | Explicit counter training |
|---|---:|---:|---:|
| Air 42 / equal level 42 |5|6|14|
| Air 42 / solo level 41 |2|4|13|
| Air 42 / rotating party level 37 |0|0|6|
| Dark 82 / equal level 82 |7|5|15|
| Dark 82 / solo level 80 |3|2|12|
| Dark 82 / rotating party level 76 |3|4|11|

Air's rotating-party band remains a difficult milestone: level 37 cannot equip the
level 40 ultimate, and all three starters lost all five native-library samples.
Leafkit's resisted native attacks also lost all five equal-level Air samples.
Electric counter preparation produced Air wins for every starter in every tested
band, but only 1/5 for Leafkit in the lower party band. Against Dark, explicit Light
preparation won 4/5 solo seeds for each starter and 4/5, 4/5, 3/5 in the party band.
These are reproducible preparation options, not a guarantee that an unchanged
native starter or evenly rotating party defeats each guardian on its first attempt.

For example, the tested Air counter loadout at level 41 uses Electric Storm Lance,
Battery Bite, a native shield and Voltage Drain. Dark uses Light Solar Chorus,
Dawn Renewal, a native shield and Dazzle. Exact IDs, equipment, uses, levels, seeds,
HP and outcomes are recorded per row. `WorldSession.TryLearnSkill` validates current
level/stats/actual forms and permits this explicit free cross-element learning;
`TryEquipSkill` still requires learned, eligible, distinct moves. Preparation can
also use owned matchup alternatives and earned items, which this comparison omits.
No extra EXP, purchased healing, skill refills or seed selection were added.

The fixed four-slot heuristic is not exhaustive optimal play: native training even
lowered this bot's Dark win count. These results support useful roles and free
preparation routes for early species; they do not certify every role/build/matchup
or establish a new runtime progression blocker. No additional balance change was
made from this comparison. Both automatic-library and explicit-training results
must remain visible when interpreting its stronger counter-element outcomes.

Evidence files include `realm-balance-audit.json`, `realm-balance-trials.json`,
`realm-balance-settings.json` and `realm-loadout-policy-audit.json` in the same local
evidence directory. Root's delivery receipt owns final fresh QA/build counts.
Reading, puzzle reasoning, optional exploration, human campaign duration, physical
devices and subjective difficulty are not established by these simulations. In
particular, authored world-hour targets are design estimates, not validated playtime.
