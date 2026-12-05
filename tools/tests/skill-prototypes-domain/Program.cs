using System;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using Aevareth.Adventure;
using UnityEngine;

internal static class Program
{
    private static int _checks;

    public static void Main(string[] args)
    {
        string repository = Path.GetFullPath(args.Length == 0 ? Directory.GetCurrentDirectory() : args[0]);
        Application.dataPath = Path.Combine(repository, "Assets");
        Resources.Root = Path.Combine(Application.dataPath, "_Aevareth_Monster_Realm", "Resources");
        var catalog = SkillPrototypeCatalog.Load();
        var prepared = catalog.Where(p => p.Record.wave == 4).ToArray();
        string[] expected = { "proto-metal-seam-wedge", "proto-crystal-facet-alignment", "proto-wood-sapwood-mend",
            "proto-glass-razor-refract", "proto-hybrid-graft-draw", "proto-tech-pulse-jammer" };
        Check(catalog.Count == 145 && catalog.Count(p => p.Record.wave < 4) == 94 && catalog.Count(p => p.Record.wave == 5) == 15,
            "the original records plus the regular expansions");
        Check(catalog.Count(p => p.Record.wave == 1) == 75 && catalog.Count(p => p.Record.wave == 3) == 18, "existing wave sizes preserved");
        Check(prepared.Select(p => p.Skill.Id).SequenceEqual(expected), "exact six-element preparation scope");
        Check(prepared.Select(p => p.Skill.Element).Distinct().Count() == 6, "one preparation per missing element");
        var starterElements = new[] { MapElement.Wood, MapElement.Metal, MapElement.Glass, MapElement.Crystal, MapElement.Tech };
        var newPrototypes = catalog.Where(p => p.Record.wave == 7 || p.Record.wave is 4 or 5 && starterElements.Contains(p.Skill.Element)).ToArray();
        foreach (var prototype in newPrototypes)
        {
            string id = prototype.Record.id.Substring(SkillPrototypeCatalog.IdPrefix.Length);
            var definition = BattleSkillPipeline.Find(id);
            Check(definition != null && BattleSkillPipeline.PrototypeIdOf(id) == prototype.Record.id &&
                definition.Kind == prototype.Skill.Kind, id + " retains its corresponding lab definition");
            if (definition.IsRetiredSupport)
                Check(!BattleSkills.IsAvailable(id) && !BattleSkillPipeline.All.Contains(definition) &&
                    BattleSkills.IsAvailable(BattleSkills.MigrateRetiredId(id)), id + " has a playable replacement and stays out of release");
        }
        var expansionIds = new[] { "wood-timberfall", "wood-bark-palisade", "grass-dawnpetal-mend", "metal-ferric-salvo",
            "crystal-geode-eruption", "glass-shatter-bloom", "tech-grid-shear", "water-undertow-collapse",
            "dragonic-wyrmcoil-judgment", "metal-alloy-reforge", "wood-heartwood-cadence", "glass-clearvault-ward",
            "electric-thunderhead-verdict", "air-hurricane-eye", "air-spirewind-tornado", "fire-molten-fault", "dark-gravewake-phantom",
            "water-breakwater-tsunami", "ice-iceberg-rise", "ice-whitecrag-avalanche", "ice-needlestorm-rain", "mythic-meteor-crown" };
        Check(newPrototypes.Length == 28 && BattleSkillPipeline.All.Count == 111 &&
            BattleSkillPipeline.All.All(s => s.Type is SkillType.Attack or SkillType.Shield) &&
            BattleSkillPipeline.Promoted.All(id => BattleSkills.Find(id) == BattleSkillPipeline.Find(id)),
            "the attack and shield catalog and production boundary remain intact");
        foreach (string id in expansionIds)
        {
            var prototype = catalog.Single(move => move.Record.id == "proto-" + id);
            var definition = BattleSkillPipeline.Find(id);
            Check(definition != null && prototype.Skill.DeliveryMethod == definition.DeliveryMethod &&
                prototype.Skill.EffectComponents == definition.EffectComponents &&
                BattleSkills.IsAvailable(id) == BattleSkillPipeline.IsPromoted(id), id + " shares lab and release rules");
        }
        foreach (var element in starterElements)
        {
            var expectedKinds = Enum.GetValues<SkillKind>();
            if (element is MapElement.Metal or MapElement.Tech)
                expectedKinds[(int)SkillKind.Debuff] = SkillKind.Ranged;
            Check(newPrototypes.Where(p => p.Skill.Element == element).Select(p => p.Skill.Kind).OrderBy(k => k)
                .SequenceEqual(expectedKinds.OrderBy(k => k)), element + " has its authored starter lineup");
        }
        Check(catalog.Select(p => p.Record.animation).Distinct().Count() == catalog.Count, "all original animation designs stay distinct");

        foreach (var prototype in prepared)
        {
            string productionId = prototype.Skill.Id.Substring(SkillPrototypeCatalog.IdPrefix.Length);
            bool builtCandidate = prototype.Skill.Element != MapElement.Hybrid;
            bool promoted = BattleSkillPipeline.IsPromoted(productionId);
            Check(builtCandidate ? prototype.Readiness is SkillReadiness.ReadyForVisualProduction or SkillReadiness.Tested
                    : prototype.Readiness == SkillReadiness.LogicOnly,
                prototype.Skill.Id + " has the expected candidate readiness");
            Check(prototype.Record.animation.StartsWith("Design (~", StringComparison.Ordinal) &&
                prototype.Record.animation.Contains("Signature:") && prototype.Record.animation.Contains("Finish:"), "explicit original movement design");
            Check(prototype.Record.sfx.Contains("Five original phases"), "original audio brief");
            Check(BattleSkills.Find(prototype.Skill.Id) == null && (BattleSkills.Find(productionId) != null) == promoted &&
                (BattleSkillPipeline.Find(productionId) != null) == builtCandidate, "only the promoted production identity is playable");
            Check(BattleSkills.NativeLearnset(prototype.Skill.Element).Any(s => s.Id == productionId) == promoted,
                "only the registered production move contributes to the native arsenal");
            var hero = Monster("lab-hero", prototype.Skill.Element); var enemy = Monster("lab-enemy", MapElement.Grass);
            hero.SkillProgression = new[] { prototype.Skill.Id, productionId };
            var stats = new MonsterStats(1000, 100, 0, 0);
            Check(!SkillLearning.Eligible(prototype.Skill, hero, 100, stats), "prototypes cannot become learned moves");
            ThrowsArgument(() => new BattleState(hero, enemy, false, 0, 100, 100, playerStats: stats,
                equippedSkills: new[] { prototype.Skill }, enemyEquipment: new[] { BattleSkills.Find("grass-leaf-dart") }),
                "normal battle rejects the prototype");
            var battle = BattleLab.Create(hero, enemy, 3, 30, 30, new[] { prototype.Skill }, new[] { BattleSkills.Find("grass-leaf-dart") },
                playerStats: stats, enemyStats: new MonsterStats(10000, 1, 0, 0));
            Check(battle.TryUseSkill(0), prototype.Skill.Id + " resolves through the real lab and battle engine");
            Check(battle.GetSkillUses(0) == prototype.Skill.MaxUses - 1, "exactly one usage spent");
            Check(battle.LastPlayerHits == (prototype.Skill.DealsDamage ? 1 : 0), "exactly the designed number of hits");
            Check(battle.PlayerHp > 0 && battle.PlayerHp <= battle.PlayerMaxHp && battle.EnemyHp > 0 && battle.EnemyHp <= battle.EnemyMaxHp,
                "resolved HP stays bounded");
            Check(battle.CaptureSnapshot().IsValid, "lab turn produces structurally valid combat state");
            string playableId = BattleSkills.MigrateRetiredId(productionId);
            if (BattleSkills.IsAvailable(playableId))
            {
                var restored = BattleState.RestoreSnapshot(battle.CaptureSnapshot(), hero, enemy, stats);
                Check(restored.Skills.Single().Id == playableId &&
                    restored.GetSkillUses(0) == restored.Skills[0].MaxUses,
                    "the regular fallback discards the prototype identity and its spent use");
            }
            else
                ThrowsArgument(() => BattleState.RestoreSnapshot(battle.CaptureSnapshot(), hero, enemy, stats),
                    "a checkpoint with no playable fallback is rejected");

            if (BattleSkills.IsAvailable(playableId)) continue;
            foreach (string folder in new[] { "Data/Adventure/Monsters", "Resources" })
            {
                string directory = Path.Combine(Application.dataPath, "_Aevareth_Monster_Realm", folder);
                Check(!Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories)
                    .Where(path => path.EndsWith(".asset", StringComparison.Ordinal) || path.EndsWith(".json", StringComparison.Ordinal))
                    .Any(path => File.ReadAllText(path).Contains(productionId)), "no new id in active monster or shipped resource data");
            }
        }

        var metal = prepared[0].Skill; var crystal = prepared[1].Skill; var wood = prepared[2].Skill;
        var glass = prepared[3].Skill; var hybrid = prepared[4].Skill; var tech = prepared[5].Skill;
        Check((metal.PowerPercent, metal.MaxUses, metal.UnlockLevel, metal.Effects.PiercePercent) == (120, 15, 10, 20), "Metal armor-pressure bounds");
        Check((crystal.SupportCriticalPoints, crystal.DurationHits, crystal.MaxUses, crystal.UnlockLevel) == (15, 2, 5, 5), "Crystal precision bounds");
        Check((wood.SupportDefencePercent, wood.Effects.SelfHealPercent, wood.DurationHits, wood.MaxUses, wood.UnlockLevel) == (15, 10, 2, 3, 15), "Wood recovery bounds");
        Check((glass.PowerPercent, glass.Effects.ShieldPiercePercent, glass.MaxUses, glass.UnlockLevel) == (85, 15, 25, 1), "Glass bypass bounds");
        Check((hybrid.PowerPercent, hybrid.Effects.LifestealPercent, hybrid.MaxUses, hybrid.UnlockLevel) == (110, 10, 15, 10), "Hybrid drain bounds");
        Check((tech.PowerPercent, tech.Effects.DisruptUses, tech.MaxUses, tech.UnlockLevel) == (75, 1, 20, 1), "Tech disruption bounds");
        ResolvedSignatures(metal, crystal, wood, glass, hybrid, tech);
        ParserRejections(Path.Combine(Application.dataPath, SkillPrototypeCatalog.RelativePath));
        Console.WriteLine("PASS skill preparation: " + _checks + " assertions; " + catalog.Count + " parsed records, " + BattleSkills.All.Count + " published skills.");
        Console.WriteLine("Actual prototype parser and combat sources compiled with data adapters; Unity EditMode, asset import, audiovisual output and Android were not run.");
    }

    private static BattleState Lab(BattleSkill skill, BattleSkill enemySkill = null, int enemyDefence = 0, int enemyOffence = 1, int enemyMaxHp = 10000)
    {
        var hero = Monster("signature-hero", skill.Element); var enemy = Monster("signature-target", MapElement.Grass);
        return BattleLab.Create(hero, enemy, 3, 30, 30, new[] { skill }, new[] { enemySkill ?? BattleSkills.Find("grass-leaf-dart") },
            playerStats: new MonsterStats(1000, 100, 0, 0), enemyStats: new MonsterStats(enemyMaxHp, enemyOffence, enemyDefence, 0));
    }

    private static void ResolvedSignatures(BattleSkill metal, BattleSkill crystal, BattleSkill wood, BattleSkill glass, BattleSkill hybrid, BattleSkill tech)
    {
        var unpierced = new BattleSkill("proto-control-hit", "Control", MapElement.Metal, 0, metal.PowerPercent, SkillKind.Direct, maxUses: metal.MaxUses);
        var control = Lab(unpierced, enemyDefence: 200); var battle = Lab(metal, enemyDefence: 200);
        control.TryUseSkill(0); battle.TryUseSkill(0);
        Check(battle.LastPlayerDamage > control.LastPlayerDamage && battle.LastPlayerHits == 1, "Metal pierces defence in one resolved contact");

        battle = Lab(crystal); Check(battle.TryUseSkill(0), "Crystal activation");
        Check(Math.Abs(battle.PlayerCriticalChance - .15f) < .00001f && battle.GetStatusHits(false, StatusKind.Focus) == 2,
            "Crystal grants exactly the critical bonus and outgoing hit budget");
        battle.Attack(false); Check(battle.GetStatusHits(false, StatusKind.Focus) == 1, "first outgoing attack spends one Focus hit");
        battle.Attack(false); Check(battle.GetStatusHits(false, StatusKind.Focus) == 0 && battle.PlayerCriticalChance == 0, "second attack expires Focus");

        foreach (var skill in new[] { wood, hybrid })
        {
            battle = Lab(skill, enemyOffence: 500); battle.Attack(false);
            int missingHp = battle.PlayerMaxHp - battle.PlayerHp;
            Check(missingHp > 0 && !battle.IsOver, "controlled wounded caster");
            Check(battle.TryUseSkill(0), skill.DisplayName + " resolves");
            int expectedHeal = skill == wood ? Math.Min(missingHp, battle.PlayerMaxHp / 10) : Math.Min(missingHp, battle.LastPlayerDamage / 10);
            Check(battle.LastPlayerHealing == expectedHeal && expectedHeal > 0, skill.DisplayName + " heals only its specified resolved amount");
            if (skill == wood)
                Check(battle.GetStatusHits(false, StatusKind.Guard) == 1, "Wood Guard spends its first incoming hit on the counterattack");
        }

        var shield = new BattleSkill("proto-control-shield", "Control Shield", MapElement.Grass, 0, 0, SkillKind.Shield,
            durationTurns: 5, maxUses: 5, shieldHpPercent: 50);
        foreach (var skill in new[] { glass, hybrid, tech })
        {
            battle = Lab(skill, shield, enemyMaxHp: 1000);
            for (int turn = 0; turn < 10 && battle.EnemyShield == 0 && !battle.IsOver; turn++) battle.Attack(false);
            Check(battle.EnemyShield > 0, "opponent actually raises a shield");
            Check(battle.TryUseSkill(0) && battle.LastPlayerShieldAbsorbed > 0, skill.DisplayName + " meets real protection");
            Check(battle.LastPlayerDamage > 0 == (skill == glass), "only Glass bypasses the intact shield");
            Check(battle.LastPlayerHealing == 0 && battle.LastPlayerDisrupted == 0, "blocked HP damage grants no drain or disruption");
        }

        battle = Lab(tech); Check(battle.EnemyIntentSkill != null, "opponent plans an eligible skill");
        Check(battle.TryUseSkill(0) && battle.LastPlayerDisrupted == 1 && battle.LastEnemyActed, "Tech removes one extra use without canceling the enemy turn");
        var lastUse = new BattleSkill("proto-control-final-use", "Final Use", MapElement.Grass, 0, 90, maxUses: 1);
        battle = Lab(tech, lastUse);
        Check(battle.TryUseSkill(0) && battle.LastPlayerDisrupted == 0 && battle.LastEnemySkill == lastUse, "Tech cannot delete an opponent's final usable charge");
    }

    private static void ParserRejections(string path)
    {
        var json = JsonNode.Parse(File.ReadAllText(path));
        var record = json["skills"].AsArray().Last();
        record["readiness"] = "ProductionReady";
        ThrowsInvalidData(() => SkillPrototypeCatalog.Parse(json.ToJsonString()), "lab refuses production-ready claims");
        record["readiness"] = "LogicOnly"; record["disrupt"] = 2;
        ThrowsInvalidData(() => SkillPrototypeCatalog.Parse(json.ToJsonString()), "lab rejects out-of-range disruption");
        record["disrupt"] = 1; record["id"] = "tech-pulse-jammer";
        ThrowsInvalidData(() => SkillPrototypeCatalog.Parse(json.ToJsonString()), "lab requires prototype id isolation");
    }

    private static MonsterDefinition Monster(string id, MapElement element)
    {
        var monster = ScriptableObject.CreateInstance<MonsterDefinition>(); monster.Id = monster.DisplayName = id; monster.Element = element;
        monster.MaxHp = 1000; monster.Attack = 100; monster.Defence = 0; monster.CritPercent = 0;
        monster.SkillProgression = new[] { "grass-leaf-dart" }; return monster;
    }

    private static void ThrowsArgument(Action action, string message)
    { bool rejected = false; try { action(); } catch (ArgumentException) { rejected = true; } Check(rejected, message); }
    private static void ThrowsInvalidData(Action action, string message)
    { bool rejected = false; try { action(); } catch (InvalidDataException) { rejected = true; } Check(rejected, message); }
    private static void Check(bool condition, string message)
    { _checks++; if (!condition) throw new InvalidOperationException(message); }
}
