using System.Linq;
using System.Reflection;
using System.IO;
using System.Collections.Generic;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEditor;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class ElementalArsenalTests
    {
        // These authored Hybrid progressions carry two different actions from the same secondary element.
        private static readonly Dictionary<string, MapElement> AuthoredHybridPairs = new Dictionary<string, MapElement>
        {
            { "dualtalon", MapElement.Fire }, { "duodawn", MapElement.Fire }, { "equinohart", MapElement.Fire },
            { "tidegem", MapElement.Fire }, { "eclipsedrake", MapElement.Light },
            { "frostmane", MapElement.Ice }, { "snowbrand", MapElement.Ice }, { "torchfrost", MapElement.Ice },
            { "rootshock", MapElement.Grass }, { "sparkbloom", MapElement.Grass }, { "voltgrove", MapElement.Grass }
        };

        [Test] public void ProductionArsenalsHaveTheirAuthoredSupportRoles()
        {
            var roles = new[] { SkillKind.Buff, SkillKind.Debuff, SkillKind.Shield };
            var support = BattleSkills.All.Where(s => s.Type != SkillType.Attack).ToArray();
            foreach (var element in Elements.All)
            {
                var expected = element == MapElement.Hybrid ? System.Array.Empty<SkillKind>() : roles;
                Assert.That(support.Where(s => s.Element == element).Select(s => s.Kind).Distinct(), Is.EquivalentTo(expected), element.ToString());
            }
            Assert.That(support.Where(s => s.Element == MapElement.Wood && s.Kind == SkillKind.Shield).Select(s => s.Id),
                Is.SupersetOf(new[] { "wood-woven-bark", "wood-bark-palisade" }));
        }

        private static string[] SupportIds() => BattleSkills.All.Where(s => s.Type != SkillType.Attack).Select(s => s.Id).ToArray();

        [TestCaseSource(nameof(SupportIds))]
        public void EverySupportResolvesBoundedGameplayAndSpendsExactlyOneUse(string id)
        {
            var skill = BattleSkills.Find(id);
            var player = ScriptableObject.CreateInstance<MonsterDefinition>();
            var enemy = ScriptableObject.CreateInstance<MonsterDefinition>();
            try
            {
                player.Id = "arsenal-player"; enemy.Id = "arsenal-enemy";
                player.Element = enemy.Element = skill.Element;
                // A plain counter guarantees a shield absorbs the hit, even on the damage floor.
                var attack = BattleSkills.Find("grass-leaf-dart");
                player.SkillProgression = new[] { skill.Id, attack.Id }; enemy.SkillProgression = new[] { attack.Id };
                var battle = BattleLab.Create(player, enemy, 42, 100, 100, new[] { skill, attack }, new[] { attack },
                    playerStats:new MonsterStats(10000,100,100,.2f), enemyStats:new MonsterStats(10000,120,10,0));
                Assert.That(battle.TryUseSkill(0), Is.True, id);
                Assert.That(battle.GetSkillUses(0), Is.EqualTo(skill.MaxUses - 1));
                Assert.That(battle.PlayerEnergy, Is.EqualTo(battle.PlayerMaxEnergy));
                Assert.That(battle.PlayerHp, Is.InRange(1,10000));
                if (skill.Kind == SkillKind.Shield)
                {
                    Assert.That(battle.StatusAfterPlayerAction(false).Shield, Is.EqualTo(10000 * skill.ShieldHpPercent / 100));
                    Assert.That(battle.StatusAfterPlayerAction(false).ShieldHits, Is.EqualTo(skill.DurationHits));
                    Assert.That(battle.LastEnemyShieldAbsorbed, Is.Positive);
                    int reflectPercent = skill.Effects?.ReflectPercent ?? 0;
                    int reflected = reflectPercent == 0 ? 0 : System.Math.Max(1, battle.LastEnemyShieldAbsorbed * reflectPercent / 100);
                    Assert.That(battle.LastEnemyReflected, Is.EqualTo(reflected));
                    Assert.That(battle.EnemyHp, Is.EqualTo(battle.EnemyMaxHp - reflected));
                }
                if (skill.Kind == SkillKind.Buff)
                {
                    Assert.That(battle.StatusAfterPlayerAction(false).Hits(skill.Status), Is.EqualTo(skill.DurationHits));
                    Assert.That(battle.PlayerAttack, Is.InRange(100,160));
                    Assert.That(battle.PlayerDefence, Is.InRange(100,160));
                }
                for (int i = 0; i < 7; i++) battle.Attack(false);
                Assert.That(battle.PlayerShieldHits, Is.Zero);
                Assert.That(battle.PlayerAttack, Is.EqualTo(100), "Expired modifiers restore the base attribute.");
                Assert.That(battle.PlayerDefence, Is.EqualTo(100));
                Assert.That(battle.PlayerCriticalChance, Is.EqualTo(.2f).Within(.0001f));
                Assert.That(battle.EnemyCriticalChance, Is.Zero);
                var snapshot = Capture(battle);
                Assert.That(snapshot.IsValid, Is.True, id + " yields a saveable battle.");
            }
            finally { Object.DestroyImmediate(player); Object.DestroyImmediate(enemy); }
        }

        [Test] public void CompletedSupportsNoLongerAwaitVisualProduction()
        {
            var missing = BattleSkills.All.Where(s => s.Readiness == SkillReadiness.ReadyForVisualProduction).ToArray();
            Assert.That(missing, Is.Empty);
            foreach (string id in new[]
            {
                "air-eagle-eye", "electric-static-interference", "fire-kiln-heart", "ice-permafrost-seal",
                "water-restoring-current", "dark-hollow-curse", "psychic-lucid-focus"
            })
            {
                var skill = BattleSkills.Find(id);
                Assert.That(skill, Is.Not.Null, id);
                Assert.That(BattleSkillPipeline.IsPromoted(id), Is.True, id);
                Assert.That(skill.Type, Is.Not.EqualTo(SkillType.Attack), id);
                Assert.That(skill.MaxUses, Is.InRange(3, 5), id);
            }
        }

        [Test] public void SupportsHaveDistinctGameplayTradeoffsExceptTheAuthoredCleanseShields()
        {
            foreach (var kind in new[] { SkillKind.Buff, SkillKind.Debuff, SkillKind.Shield })
            {
                var shared = BattleSkills.All.Where(s => s.Kind == kind).GroupBy(s =>
                    string.Join("/", s.Status, s.PowerPercent, s.SupportOffencePercent, s.SupportDefencePercent,
                        s.SupportCriticalPoints, s.DurationHits, s.ShieldHpPercent, s.Effects?.SelfHealPercent ?? 0,
                        s.Effects?.CleanseSelf ?? false, s.Effects?.ReflectPercent ?? 0, s.Effects?.Applies ?? ElementalCondition.None))
                    .Where(group => group.Count() > 1).SelectMany(group => group.Select(skill => skill.Id));
                var expected = kind == SkillKind.Shield
                    ? new[] { "light-sanctum-aegis", "mythic-selvedge-shelter" }
                    : System.Array.Empty<string>();
                Assert.That(shared, Is.EquivalentTo(expected), kind.ToString());
            }
            Assert.That(BattleSkills.Find("light-sanctum-aegis").UnlockLevel, Is.EqualTo(50));
            Assert.That(BattleSkills.Find("mythic-selvedge-shelter").UnlockLevel, Is.EqualTo(15));
        }

        private static BattleSnapshot Capture(BattleState battle) => (BattleSnapshot)typeof(BattleState)
            .GetMethod("CaptureSnapshot", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(battle, null);

        [Test] public void RetainedPresentationsStayBoundAndCompletedSupportsUseSavedTemplates()
        {
            var catalog=AssetDatabase.LoadAssetAtPath<BattleSkillPresentationCatalog>(
                "Assets/_Aevareth_Monster_Realm/Data/Adventure/Skills/ElementalSkillPresentations.asset");
            Assert.That(catalog, Is.Not.Null);
            Assert.That(catalog.Count, Is.EqualTo(BattleSkills.All.Count(skill => skill.Readiness != SkillReadiness.ReadyForVisualProduction)));
            foreach(var skill in BattleSkills.All)
            {
                var prefab=catalog.Find(skill.Id);
                if(skill.Readiness==SkillReadiness.ReadyForVisualProduction)
                {Assert.That(prefab,Is.Null,skill.Id);continue;}
                Assert.That(prefab,Is.Not.Null,skill.Id);Assert.That(prefab.Artwork,Is.Not.Null,skill.Id);
                Assert.That(prefab.AuthoredSequence,Is.Not.Null,skill.Id);
                for(int phase=0;phase<4;phase++)Assert.That(prefab.Cue(phase),Is.Not.Null,skill.Id+" phase "+phase);
                Assert.That(prefab.RecoveryCue,Is.Not.Null,skill.Id);
                Assert.That(SkillArtworkView.Resolve(skill),Is.Not.Null,skill.Id);
            }
            Assert.That(Resources.Load<SkillStatusPresentation>(SkillStatusPresentation.FallbackResource),Is.Not.Null);
            Assert.That(Resources.Load<SkillArtworkView>(SkillArtworkView.PrefabResource),Is.Not.Null);
        }

        private static MonsterDefinition[] Monsters() => AssetDatabase.FindAssets("t:MonsterDefinition",
                new[] { "Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters" })
            .Select(g => AssetDatabase.LoadAssetAtPath<MonsterDefinition>(AssetDatabase.GUIDToAssetPath(g))).ToArray();

        [Test] public void AllCatalogFamiliesHavePrimaryElementMixedMilestonesAndViableFourSkillLoadouts()
        {
            var monsters = Monsters().Where(monster => !monster.IsRemovedFromRoster).ToArray();
            var expectedIds = Aevareth.Editor.ElementalWorldContent.ReadProductionMonsters().Select(family => family.id);
            Assert.That(monsters.Select(monster => monster.Id), Is.EquivalentTo(expectedIds));
            Assert.That(monsters.Select(m => string.Join(",", m.SkillProgression)).Distinct().Count(), Is.EqualTo(monsters.Length));
            var reached = new HashSet<string>();
            foreach (var monster in monsters)
            {
                Assert.That(monster.SkillProgression.Length, Is.InRange(4,21), monster.Id);
                Assert.That(monster.SkillUnlockLevels.Length, Is.EqualTo(monster.SkillProgression.Length), monster.Id);
                Assert.That(monster.SkillUnlockLevels[0], Is.EqualTo(1));
                Assert.That(monster.SkillUnlockLevels.Last(), Is.EqualTo(100));
                Assert.That(monster.SkillUnlockLevels.Distinct().Count(), Is.EqualTo(monster.SkillUnlockLevels.Length));
                Assert.That(monster.SkillUnlockLevels, Is.Ordered);
                Assert.That(ElementalLearnsets.IsOrdered(monster.Element, monster.SkillProgression), Is.True, monster.Id);
                var arsenal = ElementalLearnsetTests.ExistingRegularArsenal(monster).ToArray();
                var primary = ElementalLearnsetTests.EstablishedOpeningElement(monster);
                Assert.That(arsenal[0].Element, Is.EqualTo(primary), monster.Id);
                Assert.That(arsenal.Count(s => s.Element == primary), Is.GreaterThanOrEqualTo(arsenal.Length * .7f), monster.Id);
                Assert.That(arsenal.Any(s => s.Element != primary), Is.True, monster.Id);
                var foreign = arsenal.Where(s => s.Element != primary).ToArray();
                var foreignElements = foreign.Select(skill => skill.Element).ToArray();
                if (AuthoredHybridPairs.TryGetValue(monster.Id, out MapElement secondary))
                {
                    Assert.That(monster.Element, Is.EqualTo(MapElement.Hybrid), monster.Id);
                    Assert.That(foreignElements, Is.EqualTo(new[] { secondary, secondary }), monster.Id);
                }
                else Assert.That(foreignElements, Is.Unique, monster.Id);
                foreach (var skill in SkillLearning.Progression(monster))
                {
                    int level = SkillLearning.UnlockLevel(monster, skill);
                    Assert.That(level == 1 || level >= 5 && level <= 100 && level % 5 == 0, Is.True);
                    reached.Add(skill.Id);
                }
                // Native support admission is explicit and can add a third reviewed support while the four-slot
                // combat loadout remains viable.
                Assert.That(arsenal.Count(s => s.Type != SkillType.Attack), Is.InRange(0,3));
                var stats = MonsterStats.For(monster,100);
                foreach (EnemyStrategy strategy in System.Enum.GetValues(typeof(EnemyStrategy)))
                    foreach (int level in new[] { 1,5,10,15,20,50,100 })
                    {
                        var skills = EnemyLoadouts.For(monster,level,stats,42,strategy);
                        Assert.That(skills.Count, Is.InRange(1,4), monster.Id);
                        Assert.That(skills.All(s => SkillLearning.Eligible(s,monster,level,stats)), Is.True);
                        Assert.That(skills.Any(s => s.Type == SkillType.Attack), Is.True);
                    }
                Assert.That(EnemyLoadouts.For(monster,100,stats,42,EnemyStrategy.Balanced), Has.Count.EqualTo(4));
            }
            Assert.That(reached, Is.EquivalentTo(BattleSkills.All.Select(s => s.Id)), "Every retained attack and support has curated family coverage.");
        }

        private static BattleState Restore(BattleSnapshot snapshot, MonsterDefinition player, MonsterDefinition enemy) =>
            (BattleState)typeof(BattleState).GetMethod("RestoreSnapshot", BindingFlags.Static | BindingFlags.NonPublic)
                .Invoke(null, new object[] { snapshot, player, enemy, MonsterStats.For(player,100) });

        [Test] public void TimberfallFinisherStartsAtItsThresholdAndSpendsOneUse()
        {
            var timber = BattleSkills.Find("wood-timberfall");
            var counter = BattleSkills.Find("wood-acorn-knock");
            var player = ScriptableObject.CreateInstance<MonsterDefinition>();
            var enemy = ScriptableObject.CreateInstance<MonsterDefinition>();
            try
            {
                player.Id = "finisher-player";
                enemy.Id = "finisher-enemy";
                player.Element = enemy.Element = MapElement.Wood;
                player.SkillProgression = new[] { timber.Id };
                enemy.SkillProgression = new[] { counter.Id };
                var starting = new BattleState(player, enemy, false, 42, 100, 100,
                    playerStats: new MonsterStats(1000, 100, 10, 0), equippedSkills: new[] { timber },
                    enemyStats: new MonsterStats(1000, 20, 0, 0), enemyEquipment: new[] { counter });
                var checkpoint = Capture(starting);

                int HitAt(int hp)
                {
                    checkpoint.enemy.hp = hp;
                    var battle = Restore(checkpoint, player, enemy);
                    Assert.That(battle.TryUseSkill(0), Is.True);
                    Assert.That(battle.GetSkillUses(0), Is.EqualTo(timber.MaxUses - 1));
                    Assert.That(battle.LastPlayerHits, Is.EqualTo(1));
                    return battle.LastPlayerDamage;
                }

                Assert.That(HitAt(280), Is.GreaterThan(HitAt(281)));
                Assert.That(HitAt(281), Is.EqualTo(HitAt(500)));
            }
            finally { Object.DestroyImmediate(player); Object.DestroyImmediate(enemy); }
        }

        [Test] public void LegacyCheckpointAliasesAndCrossElementEquipmentMigrateWithoutRefundingSpentUses()
        {
            var player = Object.Instantiate(Monsters().Single(m => m.Id == "mosshellet"));
            var enemy = Object.Instantiate(player);
            try
            {
                var battle = new BattleState(player,enemy,false,42,100,100);
                var saved = Capture(battle);
                saved.playerMoves = new[] {
                    new BattleMoveSnapshot { id="grass-grove-focus",uses=8 },
                    new BattleMoveSnapshot { id="grass-monolith-ward",uses=8 },
                    new BattleMoveSnapshot { id="water-brine-veil",uses=8 } };
                Assert.That(saved.IsValid, Is.True);
                var restored = Restore(saved,player,enemy);
                Assert.That(restored.PlayerHp, Is.EqualTo(battle.PlayerHp));
                // A checkpoint restores the moves it saved; it never equips an extra move the player did not choose.
                Assert.That(restored.Skills, Has.Count.EqualTo(saved.playerMoves.Length));
                Assert.That(restored.Skills.All(s => player.SkillProgression.Contains(s.Id)), Is.True);
                Assert.That(restored.GetSkillUses(restored.Skills.ToList().FindIndex(s=>s.Id=="grass-grovebark-bulwark")), Is.EqualTo(1));
                Assert.That(restored.GetSkillUses(restored.Skills.ToList().FindIndex(s=>s.Id=="grass-root-aegis")), Is.EqualTo(2));
            }
            finally { Object.DestroyImmediate(player); Object.DestroyImmediate(enemy); }
        }

        [Test] public void ModifiedBuffMagnitudeSurvivesCheckpointAndExpiresWithoutChangingBaseStats()
        {
            var player = Object.Instantiate(Monsters().Single(m => m.Id == "flampio"));
            var enemy = Object.Instantiate(player);
            try
            {
                var buff = BattleSkills.Find("fire-kiln-heart");
                var attack = BattleSkills.Find("fire-cinder-brand");
                player.Passive = enemy.Passive = PassiveKind.None;
                enemy.SkillProgression = new[] { attack.Id }; enemy.SkillUnlockLevels = new[] { 1 };
                var battle = new BattleState(player,enemy,false,42,100,100,playerStats:new MonsterStats(10000,100,100,0),
                    equippedSkills:new[] { buff,attack },enemyStats:new MonsterStats(10000,1,1,0));
                battle.TryUseSkill(0);
                Assert.That(battle.PlayerAttack, Is.EqualTo(120));
                var restored=Restore(Capture(battle),player,enemy);
                Assert.That(restored.PlayerAttack, Is.EqualTo(120));
                Assert.That(restored.GetStatusHits(false,StatusKind.Empower), Is.EqualTo(4));
                for(int i=0;i<4;i++) restored.Attack(false);
                Assert.That(restored.PlayerAttack, Is.EqualTo(100));
                Assert.That(restored.GetStatusHits(false,StatusKind.Empower), Is.Zero);
            }
            finally { Object.DestroyImmediate(player); Object.DestroyImmediate(enemy); }
        }

        [Test] public void RejectedPureDebuffLeavesExistingShieldAndItsHitBudgetIntact()
        {
            var player = Object.Instantiate(Monsters().Single(m => m.Id == "emberlyn"));
            var enemy = Object.Instantiate(player);
            try
            {
                var skill = BattleSkills.Find("fire-smoke-screen-hex");
                var attack = BattleSkills.Find("fire-cinder-brand");
                var battle = new BattleState(player,enemy,false,42,100,100,equippedSkills:new[] {skill},enemyEquipment:new[] {attack});
                var saved=Capture(battle);
                saved.enemy.shield=25;saved.enemy.shieldTurns=1;saved.enemy.shieldHits=2;
                var restored=Restore(saved,player,enemy);
                int index=restored.Skills.ToList().FindIndex(s=>s.Id==skill.Id);
                restored.TryUseSkill(index);
                Assert.That(restored.EnemyShield, Is.EqualTo(25));
                Assert.That(restored.EnemyShieldHits, Is.EqualTo(2));
                Assert.That(restored.LastPlayerDebuffBlocked, Is.True, "The cast presents the block even though it deals zero damage.");
                Assert.That(restored.LastEnemyDebuffBlocked, Is.False);
                Assert.That(restored.LastPlayerDebuffApplied, Is.Null, "The shield prevented the application roll.");
                Assert.That(restored.GetStatusHits(true,StatusKind.Weaken), Is.Zero);
            }
            finally { Object.DestroyImmediate(player); Object.DestroyImmediate(enemy); }
        }

        [Test] public void ReplacingDefenceBuffWithShieldRemovesItsModifierImmediately()
        {
            var player = Object.Instantiate(Monsters().Single(m => m.Id == "mosshellet"));
            var enemy = Object.Instantiate(player);
            try
            {
                player.Passive = enemy.Passive = PassiveKind.None;
                var buff = BattleSkills.Find("grass-grovebark-bulwark");
                var shield = BattleSkills.Find("grass-root-aegis");
                var attack = BattleSkills.Find("grass-leaf-dart");
                var battle = new BattleState(player,enemy,false,42,100,100,playerStats:new MonsterStats(10000,100,100,0),
                    equippedSkills:new[] {buff,shield},enemyStats:new MonsterStats(10000,1,1,0),enemyEquipment:new[] {attack});
                battle.TryUseSkill(0);
                Assert.That(battle.PlayerDefence, Is.EqualTo(140));
                battle.TryUseSkill(1);
                Assert.That(battle.PlayerDefence, Is.EqualTo(100));
                Assert.That(battle.GetStatusHits(false,StatusKind.Guard), Is.Zero);
                Assert.That(battle.PlayerShield, Is.GreaterThan(0));
                Assert.That(battle.GetSkillUses(0), Is.EqualTo(buff.MaxUses-1));
                Assert.That(battle.GetSkillUses(1), Is.EqualTo(shield.MaxUses-1));
            }
            finally { Object.DestroyImmediate(player); Object.DestroyImmediate(enemy); }
        }

        [Test] public void FailedApplicationPreservesEnemyBuffAndSuccessfulApplicationReplacesIt()
        {
            var player = Object.Instantiate(Monsters().Single(m => m.Id == "emberlyn"));
            var enemy = Object.Instantiate(player);
            try
            {
                var debuff = BattleSkills.Find("fire-smoke-screen-hex");
                var attack = BattleSkills.Find("fire-cinder-brand");
                bool failed=false, succeeded=false;
                for (int seed=1;seed<=100 && !(failed&&succeeded);seed++)
                {
                    var battle=new BattleState(player,enemy,false,seed,100,100,
                        playerStats:new MonsterStats(10000,100,100,0),equippedSkills:new[]{debuff},
                        enemyStats:new MonsterStats(10000,1,1,0),enemyEquipment:new[]{attack});
                    var saved=Capture(battle);
                    saved.enemy.statuses[(int)StatusKind.Empower]=1;saved.enemy.statusHits[(int)StatusKind.Empower]=3;
                    var restored=Restore(saved,player,enemy);
                    restored.TryUseSkill(restored.Skills.ToList().FindIndex(s=>s.Id==debuff.Id));
                    var frame=restored.StatusAfterPlayerAction(true);
                    if (restored.LastMessage.Contains("resisted the status"))
                    {
                        failed=true;
                        Assert.That(restored.LastPlayerDebuffApplied, Is.False);
                        Assert.That(frame.Hits(StatusKind.Empower), Is.EqualTo(3));
                        Assert.That(frame.Hits(StatusKind.Weaken), Is.Zero);
                    }
                    else
                    {
                        succeeded=true;
                        Assert.That(restored.LastPlayerDebuffApplied, Is.True);
                        Assert.That(frame.Hits(StatusKind.Empower), Is.Zero);
                        Assert.That(frame.Hits(StatusKind.Weaken), Is.EqualTo(debuff.DurationHits));
                    }
                }
                Assert.That(failed && succeeded, Is.True, "Exercise both seeded application outcomes.");
            }
            finally { Object.DestroyImmediate(player); Object.DestroyImmediate(enemy); }
        }

        [Test] public void SeededDraftsRepeatWithoutRerollAndDifferentSeedsVaryCrossElementChoices()
        {
            foreach (var monster in ElementalLearnsetTests.LoadPublishedMonsters())
            {
                var draft = ElementalLearnsets.Randomize(monster,20261116);
                Assert.That(draft, Is.EqualTo(ElementalLearnsets.Randomize(monster,20261116)), monster.Id);
                Assert.That(draft.Length, Is.InRange(4, SkillLearning.MaximumAutomaticSkills), monster.Id);
                var opening = BattleSkills.Find(draft[0]);
                var primary = ElementalLearnsets.PrimaryLearnsetElement(monster);
                Assert.That(opening.Type, Is.EqualTo(SkillType.Attack), monster.Id);
                Assert.That(opening.Element, Is.EqualTo(primary), monster.Id);
                if (primary == ElementalLearnsetTests.EstablishedOpeningElement(monster))
                    Assert.That(draft[0], Is.EqualTo(monster.SkillProgression[0]), monster.Id);
                Assert.That(draft.Distinct().Count(), Is.EqualTo(draft.Length), monster.Id + " keeps distinct choices.");
                Assert.That(Enumerable.Range(1,8).Select(seed => string.Join(",",ElementalLearnsets.Randomize(monster,seed))).Distinct().Count(),
                    Is.GreaterThan(1), monster.Id + " responds to an explicit seed change.");
            }
        }

        [Test] public void AuthoredCrossElementSkillsAreLearnableWhileNativeOnlyQueriesStillFilterThem()
        {
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            try
            {
                monster.Element = MapElement.Fire;
                var foreign = BattleSkills.Find("grass-leaf-dart");
                monster.SkillProgression = new[] { foreign.Id };
                Assert.That(SkillLearning.UnlockLevel(monster, foreign), Is.EqualTo(1));
                Assert.That(SkillLearning.Progression(monster), Has.Count.EqualTo(1));
                Assert.That(SkillLearning.Eligible(foreign, monster, 100, MonsterStats.For(monster, 100)), Is.True);
                Assert.That(SkillLearning.Eligible(foreign, monster, 100, MonsterStats.For(monster, 100), nativeOnly:true), Is.False);
                Assert.That(SkillLearning.UnlockLevel(monster, BattleSkills.Find("water-pressure-needle")), Is.Zero, "Unassigned skills remain unavailable.");
                Assert.That(BattleSkills.NativeLearnset(MapElement.Fire).All(s => s.Element == MapElement.Fire), Is.True);
                Assert.That(BattleSkills.ForElement(MapElement.Fire).All(s => s.Element == MapElement.Fire), Is.True);
            }
            finally { Object.DestroyImmediate(monster); }
        }
    }
}
