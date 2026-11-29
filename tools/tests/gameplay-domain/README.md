# Headless gameplay domain checks

Run from the repository root with the .NET 8 SDK:

```sh
dotnet run --project tools/tests/gameplay-domain/GameplayDomain.csproj --no-launch-profile
```

The project compiles the actual `Runtime/Adventure` C# sources, atomic file replacement, and development advertising configuration. It has no NuGet dependencies. Fixtures write to unique temporary directories and delete only their own documents. Build output stays under ignored `bin/` and `obj/` directories.

The checks exercise campaign progression and legacy form migration; collection and party capacity; Divine release and recall; recovery ownership and battle guards; draw eligibility and idempotent payments; Codex claims; fixed-pool EXP and catch-up; legal tactical decisions and frozen RNG; capture odds, receipts and failed-save rollback; old battle checkpoints; deterministic encounter bags; and bounded Endless challenges.

The combat audit regressions cover simultaneous trainer knockouts, checkpoint commit and reload with a forced replacement, party-order-invariant EXP budgets, resolved elemental-condition support and reflected-damage contribution. They exercise the actual battle/session transaction, including accepted legacy rule snapshots, without changing the save schema.

`UnityDataStubs.cs` supplies only the Unity data types, JSON resource reads and a .NET field serializer needed by this domain. It does **not** simulate Unity scene rendering, native asset imports, `JsonUtility` internals, Unity Editor, Android, or the game UI. Passing these checks must not be reported as passing Unity EditMode or PlayMode tests. The native regression cases are in `Assets/_Aevareth_Monster_Realm/Tests/EditMode` and still need a closed batch Editor with `AEVARETH_TEST_SESSION`, as required by `AGENTS.md`.
