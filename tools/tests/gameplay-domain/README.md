# Headless gameplay domain checks

Run from the repository root with the .NET 8 SDK:

```sh
dotnet run --project tools/tests/gameplay-domain/GameplayDomain.csproj --no-launch-profile
```

The project compiles the actual `Runtime/Adventure` C# sources, atomic file replacement, and development advertising configuration. It has no NuGet dependencies. Fixtures write to unique temporary directories and delete only their own documents. Build output stays under ignored `bin/` and `obj/` directories.

The checks exercise campaign progression and legacy form migration; collection and party capacity; Divine release and recall; recovery ownership and battle guards; draw eligibility and idempotent payments; Codex claims; fixed-pool EXP and catch-up; legal tactical decisions and frozen RNG; capture odds, receipts and failed-save rollback; old battle checkpoints; deterministic encounter bags; and bounded Endless challenges.

The combat audit regressions cover simultaneous trainer knockouts, checkpoint commit and reload with a forced replacement, party-order-invariant EXP budgets, resolved elemental-condition support and reflected-damage contribution. They exercise the actual battle/session transaction, including accepted legacy rule snapshots, without changing the save schema.

`UnityDataStubs.cs` supplies only the Unity data types, JSON resource reads and a .NET field serializer needed by this domain. It does **not** simulate Unity scene rendering, native asset imports, `JsonUtility` internals, Unity Editor, Android, or the game UI. Passing these checks must not be reported as passing Unity EditMode or PlayMode tests. The native regression cases are in `Assets/_Aevareth_Monster_Realm/Tests/EditMode` and still need a closed batch Editor with `AEVARETH_TEST_SESSION`, as required by `AGENTS.md`.

## Skill catalog measurements

```sh
dotnet run --project tools/tests/gameplay-domain/GameplayDomain.csproj --no-launch-profile -- --skill-study Logs/SkillSystemAudit
python tools/tests/plot_skill_catalog.py Logs/SkillSystemAudit
```

The first command exports the regular skill inventory and resolves a cast for each regular skill against every defense element at fixture levels 15, 50 and 100. Fixtures assign each skill to a family with standardized base stats and no passive, so the matrix compares mechanics at equal strength. Divine signatures use dedicated tests with their owning family and its eligible form. Each normal sample verifies a single charge spent. Critical samples use deterministic seed selection to capture a real critical hit. Healing starts with the caster at half HP. The target starts at full HP without setup conditions or protection. The resulting CSV records first-cast damage, same-round Burn, healing, remaining effects and observed hit count. `nominalUnlock` is the skill definition's design level. Actual unlock levels vary by authored monster progression.

The plot command requires Matplotlib. A full-charge damage ceiling models each charge delivering the measured first cast. It is a comparison of resource budgets before healing, target knockouts, tactical choices and other sustained effects.

`combo-payoffs.csv` compares setup followed by payoff against casting the payoff twice over the same two turns. It matches level-50 stats, seeds and defending elements, and records actual enemy HP lost and caster HP remaining. The defender uses its ordinary response without a shield, cleanse or voluntary switch. These comparisons isolate the cost of a setup turn and the immediate damage benefit. They leave long-run charge efficiency and counterplay to separate scenarios.
