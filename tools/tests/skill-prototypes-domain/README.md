# Headless skill preparation checks

From the repository root, with .NET 8:

```sh
dotnet run --project tools/tests/skill-prototypes-domain/SkillPrototypesDomain.csproj --no-launch-profile
python3 tools/skills/skill_pipeline.py --check
```

This project compiles the actual `SkillPrototypeCatalog`, `BattleLab`, battle resolver and production catalog with `UNITY_EDITOR` defined. It reuses the gameplay-domain data adapters and supplies the application directory properties used by the lab loader and scoped save-path code. It has no NuGet dependencies and does not write player saves or authored assets.

The checks parse all 100 lab records, retain the 94-record existing scope and production catalog counts, verify that six wave-four signatures remain `LogicOnly`, reject their use in normal battles and production resume, and inspect the actual active monster/resource data for unintended admission. Focused real-resolver probes check defence piercing, two-attack critical support, bounded recovery, shield bypass, damage-based drain and one-use disruption with the final use protected. The companion generator check proves the production outputs are current without promoting the preparation records.

These are source-domain checks. The field serializer is a .NET adapter, and no Unity Editor, asset import, native `JsonUtility`, rendering, audio or Android behavior is simulated. The existing native `SkillPrototypeCatalogTests` still require a closed batch Editor with `AEVARETH_TEST_SESSION`.
