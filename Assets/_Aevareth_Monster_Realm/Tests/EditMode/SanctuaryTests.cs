using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.Editor;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class SanctuaryTests
    {
        [Serializable] private sealed class ArtworkCatalog { public ArtworkFamily[] monsters; }
        [Serializable] private sealed class ArtworkFamily { public string id; public ArtworkStage[] stages; }
        [Serializable] private sealed class ArtworkStage { public int stage; public ArtworkPaths assets; }
        [Serializable] private sealed class ArtworkPaths { public string front, back; }
        private readonly List<ScriptableObject> _assets = new List<ScriptableObject>();
        private string _directory;
        private string _path;
        [SetUp] public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "aevareth-sanctuary-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
            _path = Path.Combine(_directory, "progress.json");
        }
        [TearDown] public void TearDown()
        {
            foreach (var asset in _assets) Object.DestroyImmediate(asset);
            if (Directory.Exists(_path)) Directory.Delete(_path);
            foreach (string file in Directory.GetFiles(_directory)) File.Delete(file);
            Directory.Delete(_directory);
        }
        private T Call<T>(object target, string name, params object[] args)
        {
            MethodInfo method = target.GetType().GetMethod(name);
            Assert.That(method, Is.Not.Null, name + " must be implemented.");
            return (T)method.Invoke(target, args);
        }
        private MonsterDefinition Monster(string id)
        {
            var m = ScriptableObject.CreateInstance<MonsterDefinition>(); _assets.Add(m);
            m.Id = m.DisplayName = id; m.MaxHp = 60; m.Attack = 10;
            m.SkillProgression = new[] { BattleSkills.ForElement(m.Element)[0].Id }; return m;
        }
        private void Save(int hp = 8)
        {
            File.WriteAllText(_path, "{\"version\":7,\"capturedMonsterIds\":[\"aquafin\"]," +
                "\"monsterHealth\":[{\"monsterId\":\"leafkit\",\"hp\":" + hp + "}],\"farmSlots\":[\"\",\"\",\"\"]}");
        }
        [Test] public void LegacyCompanionsStartHealthyWithoutRewritingTheSave()
        {
            File.WriteAllText(_path, "{\"version\":6}");
            var s = new WorldSession(_path); var m = Monster("leafkit");
            Assert.That(Call<int>(s.Progress, "GetMonsterHp", m), Is.EqualTo(60));
            Assert.That(File.ReadAllText(_path), Is.EqualTo("{\"version\":6}"));
        }
        [Test] public void InjuriesPersistAcrossReloadAndSwitchingCompanions()
        {
            Save(); var s = new WorldSession(_path); var m = Monster("leafkit"); var a = Monster("aquafin");
            Assert.That(s.LastError, Is.Empty);
            Assert.That(Call<int>(s.Progress, "GetMonsterHp", m), Is.EqualTo(8));
            Assert.That(s.TrySetActiveMonster(a.Id, m.Id, new[] { m, a }), Is.True);
            Assert.That(Call<int>(new WorldSession(_path).Progress, "GetMonsterHp", m), Is.EqualTo(8));
        }
        [Test] public void LegacyAssignmentsRemainCompatibleWithoutBlockingRecoveredCompanions()
        {
            Save(0); var s = new WorldSession(_path); var m = Monster("leafkit"); var catalog = new[] { m };
            Assert.That(Call<bool>(s, "CanBattleWith", m.Id, m.Id, catalog), Is.False);
            Assert.That(Call<bool>(s, "TryAssignFarm", 0, m.Id, m.Id, catalog), Is.True);
            Assert.That(Call<bool>(s, "TryRestFarm", m.Id, catalog), Is.True);
            Assert.That(Call<int>(new WorldSession(_path).Progress, "GetMonsterHp", m), Is.EqualTo(60));
            Assert.That(Call<bool>(s, "CanBattleWith", m.Id, m.Id, catalog), Is.True);
            Assert.That(Call<bool>(s, "TryWithdrawFarm", 0), Is.True);
            Assert.That(Call<bool>(s, "CanBattleWith", m.Id, m.Id, catalog), Is.True);
            Assert.That(s.Progress.Coins, Is.Zero);
        }
        [Test] public void UnknownAndDuplicateAssignmentsAreRejectedWithoutChangingTheFarm()
        {
            var s = new WorldSession(_path); var m = Monster("leafkit"); var catalog = new[] { m };
            Assert.That(Call<bool>(s, "TryAssignFarm", 0, "unknown", m.Id, catalog), Is.False);
            Assert.That(Call<bool>(s, "TryAssignFarm", 3, m.Id, m.Id, catalog), Is.False);
            Assert.That(Call<bool>(s, "TryAssignFarm", 0, m.Id, m.Id, catalog), Is.True);
            Assert.That(Call<bool>(s, "TryAssignFarm", 1, m.Id, m.Id, catalog), Is.False);
        }
        [Test] public void FailedRecoveryWriteLeavesHpAndAssignmentUnchanged()
        {
            Save(5); var s = new WorldSession(_path); var m = Monster("leafkit"); var catalog = new[] { m };
            Assert.That(Call<bool>(s, "TryAssignFarm", 0, m.Id, m.Id, catalog), Is.True);
            File.Delete(_path); Directory.CreateDirectory(_path);
            Assert.That(Call<bool>(s, "TryRestFarm", m.Id, catalog), Is.False);
            Assert.That(Call<int>(s.Progress, "GetMonsterHp", m), Is.EqualTo(5));
        }
        [TestCase(-1)] [TestCase(int.MinValue)]
        public void NegativeHealthProtectsTheOriginalDocument(int hp)
        {
            Save(hp); string original = File.ReadAllText(_path); var s = new WorldSession(_path);
            Assert.That(s.LastError, Is.Not.Empty); Assert.That(s.Save(), Is.False);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(original));
        }
        [Test] public void ConfiguredMonsterSpritesAndStagesMatchTheCanonicalManifest()
        {
            string root = "Assets/_Aevareth_Monster_Realm/Art/Monsters";
            var production = ElementalWorldContent.ReadProductionMonsters();
            Assert.That(production.Count(family => family.kind == MonsterKind.Wild && !family.retired &&
                string.IsNullOrEmpty(family.worldId)), Is.EqualTo(50));
            Assert.That(Directory.GetDirectories(root).Select(Path.GetFileName), Is.EquivalentTo(production.Select(family => family.id)));
            var stages = production.SelectMany(family => Enumerable.Range(1, family.finalStage)
                .Select(stage => Path.GetFullPath(root + "/" + family.id + "/stage_" + stage))).ToArray();
            Assert.That(stages, Has.Length.EqualTo(production.Sum(family => family.finalStage)));
            Assert.That(File.Exists(root + "/manifest.json"), Is.True);
            var artwork = JsonUtility.FromJson<ArtworkCatalog>(File.ReadAllText(root + "/manifest.json"));
            Assert.That(artwork.monsters.Select(family => family.id), Is.EquivalentTo(production.Select(family => family.id)));
            var mappedSprites = new HashSet<string>(StringComparer.Ordinal);
            foreach (var family in artwork.monsters)
            {
                int count = production.Single(item => item.id == family.id).finalStage;
                Assert.That(family.stages.Select(stage => stage.stage), Is.EqualTo(Enumerable.Range(1, count)), family.id);
                foreach (var stage in family.stages)
                    foreach (string mapped in new[] { stage.assets.front, stage.assets.back })
                    {
                        Assert.That(mapped, Is.Not.Null.And.Not.Empty, family.id + "/" + stage.stage);
                        const string legacyRoot = "asset/monster_battle/";
                        string path = mapped.StartsWith(legacyRoot, StringComparison.Ordinal)
                            ? root + "/" + mapped.Substring(legacyRoot.Length) : mapped;
                        Assert.That(File.Exists(path), Is.True, path);
                        Assert.That(File.Exists(path + ".meta"), Is.True, path);
                        mappedSprites.Add(Path.GetFullPath(path));
                    }
            }
            Assert.That(mappedSprites.Select(path => Path.GetDirectoryName(path)).Distinct(), Is.EquivalentTo(stages));
            Assert.That(Directory.GetFiles(root, "*.png", SearchOption.AllDirectories).Select(Path.GetFullPath), Is.EquivalentTo(mappedSprites),
                "Keep each manifest-mapped sprite once; an admitted canonical back view may share its front asset.");
        }
        [Test] public void BattleRetreatSavesInjuriesAndTheNextBattleStartsAtThatHp()
        {
            Save(40); var s = new WorldSession(_path); var m = Monster("leafkit"); var enemy = Monster("aquafin");
            var map = ScriptableObject.CreateInstance<MapDefinition>(); _assets.Add(map); map.Id = "meadow";
            map.EncounterPool = new[] { enemy }; map.Nodes = new[] { new MapNodeDefinition { Id = "wild", Trigger = NodeTrigger.Wild } };
            Assert.That(s.VisitNode(map, "wild", 0), Is.EqualTo(NodeVisitResult.Battle));
            var battle = s.CreateBattle(m.Id, new[] { m }, 0);
            Assert.That(battle.PlayerHp, Is.EqualTo(40)); battle.Attack(false);
            int remaining = battle.PlayerHp;
            Assert.That(remaining, Is.LessThan(40), "A real enemy response must leave a persisted injury.");
            battle.Retreat();
            Assert.That(s.ResolveBattle(battle), Is.True);
            var loaded = new WorldSession(_path);
            Assert.That(loaded.Progress.GetMonsterHp(m), Is.EqualTo(remaining));
            Assert.That(loaded.VisitNode(map, "wild", 0), Is.EqualTo(NodeVisitResult.Battle));
            Assert.That(loaded.CreateBattle(m.Id, new[] { m }, 0).PlayerHp, Is.EqualTo(remaining));
        }
        [Test] public void DefeatCanBeRecoveredWithoutCoinsAndResultsCannotBeAppliedTwice()
        {
            Save(1); var s = new WorldSession(_path); var m = Monster("leafkit"); var enemy = Monster("aquafin");
            var map = ScriptableObject.CreateInstance<MapDefinition>(); _assets.Add(map); map.Id = "meadow";
            map.EncounterPool = new[] { enemy }; map.Nodes = new[] { new MapNodeDefinition { Id = "wild", Trigger = NodeTrigger.Wild } };
            s.VisitNode(map,"wild",0); var b = s.CreateBattle(m.Id,new[]{m},0); b.Attack(false);
            Assert.That(b.IsOver, Is.True); Assert.That(b.Victory, Is.False);
            Assert.That(s.ResolveBattle(b), Is.True); Assert.That(s.ResolveBattle(b), Is.False);
            Assert.That(s.Progress.GetMonsterHp(m), Is.Zero);
            Assert.That(s.TryAssignFarm(0,m.Id,m.Id,new[]{m}), Is.True);
            Assert.That(s.TryRestFarm(m.Id,new[]{m}), Is.True); Assert.That(s.TryWithdrawFarm(0), Is.True);
            Assert.That(s.CanBattleWith(m.Id,m.Id,new[]{m}), Is.True);
        }
        [Test] public void CaptureProbabilityIsVisibleAndTrainerCaptureIsAlwaysUnavailable()
        {
            var m = Monster("leafkit"); var enemy = Monster("aquafin");
            var battle = new BattleState(m,enemy,false,0);
            Assert.That(battle.CaptureChance, Is.EqualTo(.2).Within(.0001));
            battle.Attack(false); Assert.That(battle.CaptureChance, Is.GreaterThan(.2));
            var trainer = new BattleState(m,enemy,true,0);
            Assert.That(trainer.CaptureChance, Is.Zero); Assert.That(trainer.TryCapture(), Is.False);
        }
    }
}
