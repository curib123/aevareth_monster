using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class MonsterPartyTests
    {
        private string _folder, _path;
        private MonsterDefinition[] _catalog;
        private CommerceCatalog _commerce;
        private MapDefinition _map;

        [SetUp]
        public void SetUp()
        {
            _folder = Path.Combine(Path.GetTempPath(), "AevarethPartyTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_folder);
            _path = Path.Combine(_folder, "world.json");
            _catalog = new MonsterDefinition[51];
            for (int i = 0; i < _catalog.Length; i++)
            {
                var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
                monster.Id = "m" + i; monster.DisplayName = monster.Id;
                monster.Element = (MapElement)(i == 50 ? 0 : i / 5);
                monster.SkillProgression = BattleSkills.NativeLearnset(monster.Element).Select(skill => skill.Id).ToArray();
                monster.MaxHp = 80; monster.Attack = 12; monster.Defence = 6;
                _catalog[i] = monster;
            }
            _commerce = CommerceCatalog.CreateDefaults();
            _map = ScriptableObject.CreateInstance<MapDefinition>();
            _map.Id = "party-realm"; _map.DisplayName = "Party Realm";
            _map.EncounterPool = _catalog;
            _map.Nodes = new[] { new MapNodeDefinition { Id = "wild", Trigger = NodeTrigger.Wild, WildPool = new[] { _catalog[50] } } };
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var monster in _catalog) Object.DestroyImmediate(monster);
            Object.DestroyImmediate(_commerce); Object.DestroyImmediate(_map);
            string root = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "AevarethPartyTests")) + Path.DirectorySeparatorChar;
            Assert.That(Path.GetFullPath(_folder).StartsWith(root, StringComparison.OrdinalIgnoreCase), Is.True);
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        private WorldSession Load(string[] captured, string active = "m0", int version = 13, string extra = "")
        {
            string ids = string.Join(",", captured.Select(id => "\"" + id + "\""));
            File.WriteAllText(_path, "{\"version\":" + version + ",\"coins\":1000,\"skillSeed\":7,\"activeMonsterId\":\"" + active + "\",\"capturedMonsterIds\":[" + ids + "]" + extra + "}");
            var session = new WorldSession(_path);
            session.TryUpdateRecovery("m0", null);
            return session;
        }

        [Test]
        public void LegacyActiveCompanionBecomesPartyWithoutDiscardingOwnership()
        {
            var session = Load(new[] { "m1", "m2" }, "m1");
            Assert.That(session.GetEquippedMonsters("m0", _catalog).Select(m => m.Id), Is.EqualTo(new[] { "m1" }));
            Assert.That(session.TryEquipMonster("m2", "m0", _catalog), Is.True, session.LastError);
            var loaded = new WorldSession(_path);
            Assert.That(loaded.GetEquippedMonsters("m0", _catalog).Select(m => m.Id), Is.EqualTo(new[] { "m1", "m2" }));
            Assert.That(loaded.GetOwnedMonsters("m0", _catalog).Select(m => m.Id), Is.EquivalentTo(new[] { "m0", "m1", "m2" }));
            Assert.That(loaded.Progress.ActiveMonsterId, Is.EqualTo("m1"));
        }

        [Test]
        public void PartyLimitsAndActiveRemovalAreSavedAtomically()
        {
            var session = Load(new[] { "m1", "m2", "m3", "m4" });
            foreach (string id in new[] { "m1", "m2", "m3" }) Assert.That(session.TryEquipMonster(id, "m0", _catalog), Is.True, session.LastError);
            string before = File.ReadAllText(_path);
            Assert.That(session.TryEquipMonster("m4", "m0", _catalog), Is.False);
            Assert.That(session.TryEquipMonster("m5", "m0", _catalog), Is.False);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(before));
            Assert.That(session.TryUnequipMonster("m0", "m0", _catalog), Is.True, session.LastError);
            Assert.That(session.Progress.ActiveMonsterId, Is.EqualTo("m1"));
            Assert.That(session.TryUnequipMonster("m2", "m0", _catalog), Is.True);
            Assert.That(session.TryUnequipMonster("m3", "m0", _catalog), Is.True);
            before = File.ReadAllText(_path);
            Assert.That(session.TryUnequipMonster("m1", "m0", _catalog), Is.False);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(before));
            Assert.That(new WorldSession(_path).GetEquippedMonsters("m0", _catalog).Single().Id, Is.EqualTo("m1"));
        }

        [Test]
        public void ReplacementKeepsSlotOwnershipFarmExperienceAndAReadyLeadAfterReload()
        {
            var session = Load(new[] { "m1", "m2", "m3", "m4" }, version: 14, extra:
                ",\"equippedMonsterIds\":[\"m0\",\"m1\",\"m2\",\"m3\"],\"monsterHealth\":[{\"monsterId\":\"m4\",\"hp\":0}]," +
                "\"monsterExperience\":[{\"monsterId\":\"m4\",\"experience\":100}]");
            Assert.That(session.TryAssignFarm(0, "m4", "m0", _catalog), Is.True, session.LastError);
            var experience = session.Progress.GetMonsterExperience("m4");
            Assert.That(session.TryReplacePartyMonster("m0", "m4", "m0", _catalog), Is.True, session.LastError);
            var loaded = new WorldSession(_path);
            Assert.That(loaded.GetEquippedMonsters("m0", _catalog).Select(m => m.Id), Is.EqualTo(new[] { "m4", "m1", "m2", "m3" }));
            Assert.That(loaded.GetOwnedMonsters("m0", _catalog).Count, Is.EqualTo(5));
            Assert.That(loaded.Progress.GetFarmMonster(0), Is.EqualTo("m4"));
            Assert.That(loaded.Progress.GetMonsterExperience("m4"), Is.EqualTo(experience));
            Assert.That(loaded.IsMonsterRecoveringFromFaint(_catalog[4]), Is.True);
            Assert.That(loaded.GetActiveMonster("m0", _catalog).Id, Is.EqualTo("m1"));
            Assert.That(loaded.GetBattleReadyMonster("m0", _catalog).Id, Is.EqualTo("m1"));
            string saved = File.ReadAllText(_path);
            Assert.That(loaded.TryReplacePartyMonster("m0", "m4", "m0", _catalog), Is.False);
            Assert.That(loaded.TryReplacePartyMonster("m1", "m2", "m0", _catalog), Is.False);
            Assert.That(loaded.TryReplacePartyMonster("m1", "m5", "m0", _catalog), Is.False);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(saved));
        }

        [Test]
        public void RejectedReplacementDoesNotPublishPartialState()
        {
            var session = Load(new[] { "m1", "m2", "m3", "m4" });
            Assert.That(session.TryReplacePartyMonster("m0", "m4", "m0", _catalog), Is.False);
            foreach (string id in new[] { "m1", "m2", "m3" }) Assert.That(session.TryEquipMonster(id, "m0", _catalog), Is.True);
            var progress = session.Progress;
            File.Delete(_path);
            Directory.CreateDirectory(_path);
            Assert.That(session.TryReplacePartyMonster("m1", "m4", "m0", _catalog), Is.False);
            Assert.That(session.LastError, Is.Not.Empty);
            Assert.That(session.Progress, Is.SameAs(progress));
            Assert.That(session.GetEquippedMonsters("m0", _catalog).Select(m => m.Id), Is.EqualTo(new[] { "m0", "m1", "m2", "m3" }));
        }

        [Test]
        public void RemovingReservePersistsOwnershipAndClearsItsFarmSlotWithoutErasingDiscoveryOrProgress()
        {
            var session = Load(new[] { "m1", "m2" }, extra:",\"monsterExperience\":[{\"monsterId\":\"m1\",\"experience\":100}]");
            Assert.That(session.TryAssignFarm(0, "m1", "m0", _catalog), Is.True, session.LastError);
            Assert.That(session.TryRemoveMonster("m1", "m0", _catalog), Is.True, session.LastError);
            var loaded = new WorldSession(_path);
            Assert.That(loaded.GetOwnedMonsters("m0", _catalog).Select(m => m.Id), Is.EquivalentTo(new[] { "m0", "m2" }));
            Assert.That(loaded.GetEquippedMonsters("m0", _catalog).Select(m => m.Id), Is.EqualTo(new[] { "m0" }));
            Assert.That(loaded.Progress.GetFarmMonster(0), Is.Empty);
            Assert.That(loaded.Progress.HasSeenMonster("m1"), Is.True);
            Assert.That(loaded.Progress.GetMonsterExperience("m1"), Is.EqualTo(MonsterGrowth.ExperienceForLevel(3)));
        }

        [Test]
        public void RemovingEquippedActiveCompanionSelectsRemainingPartyMemberAtomically()
        {
            var session = Load(new[] { "m1", "m2" });
            Assert.That(session.TryEquipMonster("m1", "m0", _catalog), Is.True, session.LastError);
            Assert.That(session.TryEquipMonster("m2", "m0", _catalog), Is.True, session.LastError);
            Assert.That(session.TrySetActiveMonster("m1", "m0", _catalog), Is.True, session.LastError);
            Assert.That(session.TryRemoveMonster("m1", "m0", _catalog), Is.True, session.LastError);
            var loaded = new WorldSession(_path);
            Assert.That(loaded.GetOwnedMonsters("m0", _catalog).Select(m => m.Id), Is.EquivalentTo(new[] { "m0", "m2" }));
            Assert.That(loaded.GetEquippedMonsters("m0", _catalog).Select(m => m.Id), Is.EqualTo(new[] { "m0", "m2" }));
            Assert.That(loaded.Progress.ActiveMonsterId, Is.EqualTo("m0"));
        }

        [Test]
        public void RemovingStarterOrLastEquippedCompanionIsRejectedWithoutSaving()
        {
            var session = Load(new[] { "m1" }, active: "m1");
            string before = File.ReadAllText(_path);
            Assert.That(session.TryRemoveMonster("m0", "m0", _catalog), Is.False);
            Assert.That(session.TryRemoveMonster("m1", "m0", _catalog), Is.False);
            Assert.That(session.TryRemoveMonster("m2", "m0", _catalog), Is.False);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(before));
            Assert.That(session.GetOwnedMonsters("m0", _catalog).Select(m => m.Id), Is.EquivalentTo(new[] { "m0", "m1" }));
            Assert.That(session.GetEquippedMonsters("m0", _catalog).Single().Id, Is.EqualTo("m1"));
        }

        [Test]
        public void RemovingCompanionPreservesUnavailableSavedPartyAndDuringEncounter()
        {
            var session = Load(new[] { "m1", "future-species" }, version: 14,
                extra: ",\"equippedMonsterIds\":[\"m0\",\"future-species\"]");
            string before = File.ReadAllText(_path);
            Assert.That(session.TryRemoveMonster("m1", "m0", _catalog), Is.False);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(before));
            Assert.That(session.Progress.EquippedMonsterIds, Contains.Item("future-species"));
            session = Load(new[] { "m1" });
            session.SelectMap(_map); session.VisitNode(_map, "wild", 1);
            before = File.ReadAllText(_path);
            Assert.That(session.TryRemoveMonster("m1", "m0", _catalog), Is.False);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(before));
            Assert.That(session.GetOwnedMonsters("m0", _catalog).Any(m => m.Id == "m1"), Is.True);
        }

        [Test]
        public void FailedRemovalSaveLeavesOwnershipPartyAndFarmUnchanged()
        {
            var session = Load(new[] { "m1" });
            Assert.That(session.TryEquipMonster("m1", "m0", _catalog), Is.True, session.LastError);
            Assert.That(session.TrySetActiveMonster("m1", "m0", _catalog), Is.True, session.LastError);
            Assert.That(session.TryAssignFarm(0, "m1", "m0", _catalog), Is.True, session.LastError);
            File.Delete(_path); Directory.CreateDirectory(_path);
            Assert.That(session.TryRemoveMonster("m1", "m0", _catalog), Is.False);
            Assert.That(session.LastError, Is.Not.Empty);
            Assert.That(session.GetOwnedMonsters("m0", _catalog).Select(m => m.Id), Is.EquivalentTo(new[] { "m0", "m1" }));
            Assert.That(session.GetEquippedMonsters("m0", _catalog).Select(m => m.Id), Is.EqualTo(new[] { "m0", "m1" }));
            Assert.That(session.Progress.ActiveMonsterId, Is.EqualTo("m1"));
            Assert.That(session.Progress.GetFarmMonster(0), Is.EqualTo("m1"));
        }

        [Test]
        public void UnknownSavedPartyMemberIsPreservedRatherThanSilentlyDropped()
        {
            var session = Load(new[] { "m1", "future-species" }, version: 14, extra: ",\"equippedMonsterIds\":[\"m0\",\"future-species\"]");
            string before = File.ReadAllText(_path);
            Assert.That(session.TryEquipMonster("m1", "m0", _catalog), Is.False);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(before));
            Assert.That(session.Progress.EquippedMonsterIds, Contains.Item("future-species"));
        }

        [Test]
        public void ExplicitPartyNeverDisplaysAnUnequippedSavedActiveMonster()
        {
            var session=Load(new[]{"m1"},active:"m0",version:14,extra:",\"equippedMonsterIds\":[\"m1\"]");
            string before=File.ReadAllText(_path);
            Assert.That(session.GetActiveMonster("m0",_catalog).Id,Is.EqualTo("m1"));
            Assert.That(session.GetEquippedMonsters("m0",_catalog).Single().Id,Is.EqualTo("m1"));
            Assert.That(session.Progress.ActiveMonsterId,Is.EqualTo("m0"),"Reading must preserve the original saved selection.");
            Assert.That(File.ReadAllText(_path),Is.EqualTo(before));
        }

        [Test]
        public void EntirelyUnavailableExplicitPartyDoesNotSilentlySubstituteStarter()
        {
            var session=Load(new[]{"future-species"},active:"m0",version:14,
                extra:",\"equippedMonsterIds\":[\"future-species\"]");
            string before=File.ReadAllText(_path);
            Assert.That(session.GetActiveMonster("m0",_catalog),Is.Null);
            Assert.That(session.GetEquippedMonsters("m0",_catalog),Is.Empty);
            Assert.That(session.TryEquipMonster("m0","m0",_catalog),Is.False);
            Assert.That(File.ReadAllText(_path),Is.EqualTo(before));
        }

        [Test]
        public void CollectionAllowsSameElementFamiliesAndCountsStarterTowardOneThousandSlots()
        {
            var fiveGrass = Load(new[] { "m1", "m2", "m3", "m4" });
            Assert.That(fiveGrass.CollectionCapacityError(_catalog[50], "m0", _catalog), Is.Empty);
            Assert.That(fiveGrass.CollectionCapacityError(_catalog[5], "m0", _catalog), Is.Empty);
            var formerlyFull = Load(Enumerable.Range(1, 49).Select(i => "m" + i).ToArray());
            Assert.That(formerlyFull.CollectionCapacityError(_catalog[50], "m0", _catalog), Is.Empty);
            var full = Load(Enumerable.Range(1, 999).Select(i => "legacy-" + i).ToArray());
            Assert.That(full.CollectionCapacityError(_catalog[50], "m0", _catalog), Does.Contain("full"));
            Assert.That(full.CollectionCapacityError(_catalog[0], "m0", _catalog), Is.Empty, "An owned family consumes no new slot.");
            var legacy = Load(Enumerable.Range(1, 1000).Select(i => "legacy-" + i).ToArray());
            Assert.That(legacy.Save(), Is.True, legacy.LastError);
            Assert.That(new WorldSession(_path).Progress.CapturedMonsterIds.Count, Is.EqualTo(1000));
            Assert.That(WorldSession.PartyCapacity, Is.EqualTo(4));
        }

        [Test]
        public void SixthFamilyOfTheSameElementCanBePurchased()
        {
            var session = Load(new[] { "m1", "m2", "m3", "m4" }, extra: ",\"seenMonsterIds\":[\"m50\"]");
            Assert.That(session.TryPurchaseMonster(_commerce, _catalog[50], "m0", new[] { _map }, "purchase", _catalog), Is.True, session.LastError);
            Assert.That(new WorldSession(_path).Progress.CapturedMonsterIds, Does.Contain("m50"));
        }

        [Test]
        public void FullCollectionRejectsPrismBeforeSpendingOrAdvancingTurn()
        {
            var session = Load(Enumerable.Range(1, 999).Select(i => "legacy-" + i).ToArray());
            string prismId = ItemIds.Prism(MapElement.Grass);
            Assert.That(session.TryPurchaseItem(_commerce, prismId, 1, "buy-prism"), Is.True, session.LastError);
            session.SelectMap(_map);
            Assert.That(session.VisitNode(_map, "wild", 1), Is.EqualTo(NodeVisitResult.Battle), session.LastError);
            var battle = session.CreateBattle("m0", _catalog, 42);
            int before = session.Progress.GetItemCount(prismId), turn = battle.TurnNumber;
            Assert.That(session.TryUseBattleItem(battle, _commerce.FindItem(prismId), "capture-full"), Is.False);
            Assert.That(session.LastError, Does.Contain("full"));
            Assert.That(session.Progress.GetItemCount(prismId), Is.EqualTo(before));
            Assert.That(battle.TurnNumber, Is.EqualTo(turn));
        }

        [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(4)]
        public void BattleStartsWithExactlyTheEquippedPartyAndResumesIt(int count)
        {
            var session = Load(new[] { "m1", "m2", "m3" });
            for (int i = 1; i < count; i++) Assert.That(session.TryEquipMonster("m" + i, "m0", _catalog), Is.True, session.LastError);
            _catalog[50].MaxHp = 400;
            session.SelectMap(_map);
            Assert.That(session.VisitNode(_map, "wild", 1), Is.EqualTo(NodeVisitResult.Battle), session.LastError);
            var battle = session.CreateBattle("m0", _catalog, 42);
            Assert.That(battle.PlayerPartyCount, Is.EqualTo(count));
            var loaded = new WorldSession(_path);
            Assert.That(loaded.LastError, Is.Empty, "A newly written checkpoint must deserialize successfully.");
            Assert.That(loaded.TryResumeItemBattle(new[] { _map }, _catalog, "m0"), Is.True, loaded.LastError);
            var restored = loaded.CreateBattle("m0", _catalog, 999);
            Assert.That(restored.PlayerPartyCount, Is.EqualTo(count));
            for (int i = 0; i < count; i++) Assert.That(restored.GetPartyMember(i).Id, Is.EqualTo("m" + i));
        }

        [Test]
        public void SleepingEquippedMonstersRemainOnTeamButCannotJoinBattle()
        {
            var session = Load(new[] { "m1", "m2" }, extra: ",\"monsterHealth\":[{\"monsterId\":\"m0\",\"hp\":1},{\"monsterId\":\"m1\",\"hp\":1}]");
            Assert.That(session.CanBattleWith("m1", "m0", _catalog), Is.False);
            Assert.That(session.TryEquipMonster("m1", "m0", _catalog), Is.True, session.LastError);
            Assert.That(session.TryEquipMonster("m2", "m0", _catalog), Is.True, session.LastError);
            Assert.That(session.TrySetMonsterSleeping(_catalog[0], true), Is.True);
            Assert.That(session.TrySetMonsterSleeping(_catalog[1], true), Is.True);
            Assert.That(session.GetEquippedMonsters("m0", _catalog).Select(m => m.Id),
                Is.EqualTo(new[] { "m0", "m1", "m2" }));
            Assert.That(session.CanBattleWith("m0", "m0", _catalog), Is.False);
            Assert.That(session.CanBattleWith("m1", "m0", _catalog), Is.False);
            Assert.That(session.GetBattleReadyMonster("m0", _catalog).Id, Is.EqualTo("m2"));
            session.SelectMap(_map);
            Assert.That(session.VisitNode(_map, "wild", 1), Is.EqualTo(NodeVisitResult.Battle));
            var battle = session.CreateBattle("m0", _catalog, 42);
            Assert.That(battle.PlayerPartyCount, Is.EqualTo(1));
            Assert.That(battle.GetPartyMember(0).Id, Is.EqualTo("m2"));
            var loaded = new WorldSession(_path);
            Assert.That(loaded.TryResumeItemBattle(new[] { _map }, _catalog, "m0"), Is.True, loaded.LastError);
            Assert.That(loaded.CreateBattle("m0", _catalog, 99).PlayerPartyCount, Is.EqualTo(1));
        }

        [Test]
        public void AllSleepingEquippedMonstersBlockBattleEntry()
        {
            var session = Load(new[] { "m1" }, extra: ",\"monsterHealth\":[{\"monsterId\":\"m0\",\"hp\":1},{\"monsterId\":\"m1\",\"hp\":1}]");
            Assert.That(session.TryEquipMonster("m1", "m0", _catalog), Is.True, session.LastError);
            Assert.That(session.TrySetMonsterSleeping(_catalog[0], true), Is.True);
            Assert.That(session.TrySetMonsterSleeping(_catalog[1], true), Is.True);
            Assert.That(session.GetBattleReadyMonster("m0", _catalog), Is.Null);
            session.SelectMap(_map);
            Assert.That(session.VisitNode(_map, "wild", 1), Is.EqualTo(NodeVisitResult.Battle));
            Assert.That(() => session.CreateBattle("m0", _catalog, 42),
                Throws.InvalidOperationException.With.Message.Contains("Wake a healthy equipped companion"));
            Assert.That(session.HasPendingBattle, Is.False);
        }

        [Test]
        public void SwitchingCommitsOnceAndResumesTheActiveFighter()
        {
            var session = Load(new[] { "m1" });
            Assert.That(session.TryEquipMonster("m1", "m0", _catalog), Is.True, session.LastError);
            _catalog[50].MaxHp = 400;
            session.SelectMap(_map); session.VisitNode(_map, "wild", 1);
            var battle = session.CreateBattle("m0", _catalog, 42);
            int turn = battle.TurnNumber;
            Assert.That(session.TrySwitchBattleMonster(battle, 1, "switch-once", turn), Is.True, session.LastError);
            Assert.That(battle.ActivePlayerIndex, Is.EqualTo(1));
            Assert.That(battle.TurnNumber, Is.EqualTo(turn + 1));
            Assert.That(session.TrySwitchBattleMonster(battle, 1, "switch-once", turn), Is.True, session.LastError);
            Assert.That(battle.TurnNumber, Is.EqualTo(turn + 1));
            var loaded = new WorldSession(_path);
            Assert.That(loaded.LastError, Is.Empty, "A switched-party checkpoint must deserialize successfully.");
            Assert.That(loaded.TryResumeItemBattle(new[] { _map }, _catalog, "m0"), Is.True, loaded.LastError);
            var restored = loaded.CreateBattle("m0", _catalog, 1);
            Assert.That(restored.PlayerMonster.Id, Is.EqualTo("m1"));
            Assert.That(restored.GetPartyMember(0).Hp, Is.EqualTo(battle.GetPartyMember(0).Hp));
            Assert.That(restored.GetPartyMember(1).Hp, Is.EqualTo(battle.GetPartyMember(1).Hp));
        }

        [Test]
        public void CheckpointCannotAddAnOwnedButUnequippedCompanion()
        {
            var session=Load(new[]{"m1","m2"});
            Assert.That(session.TryEquipMonster("m1","m0",_catalog),Is.True,session.LastError);
            _catalog[50].MaxHp=400;
            session.SelectMap(_map);session.VisitNode(_map,"wild",1);
            session.CreateBattle("m0",_catalog,42);
            string saved=File.ReadAllText(_path);
            int party=saved.IndexOf("\"playerParty\"",StringComparison.Ordinal);
            Assert.That(party,Is.GreaterThanOrEqualTo(0));
            const string oldId="\"monsterId\": \"m1\"", newId="\"monsterId\": \"m2\"";
            int entry=saved.IndexOf(oldId,party,StringComparison.Ordinal);
            Assert.That(entry,Is.GreaterThan(party));
            string tampered=saved.Substring(0,entry)+newId+saved.Substring(entry+oldId.Length);
            File.WriteAllText(_path,tampered);
            var reopened=new WorldSession(_path);
            Assert.That(reopened.LastError,Is.Empty,"The checkpoint remains structurally valid.");
            Assert.That(reopened.TryResumeItemBattle(new[]{_map},_catalog,"m0"),Is.False);
            Assert.That(File.ReadAllText(_path),Is.EqualTo(tampered),"A rejected checkpoint is preserved.");
        }

        [Test]
        public void SwitchedInCompanionUsesItsOwnSavedSkillUses()
        {
            var session=Load(new[]{"m1"});
            Assert.That(session.TryEquipMonster("m1","m0",_catalog),Is.True,session.LastError);
            _catalog[50].MaxHp=400;_catalog[50].Attack=1;
            session.SelectMap(_map);session.VisitNode(_map,"wild",1);
            var battle=session.CreateBattle("m0",_catalog,42);
            Assert.That(session.TrySwitchBattleMonster(battle,1,"switch-reserve",battle.TurnNumber),Is.True,session.LastError);
            int slot=Enumerable.Range(0,battle.Skills.Count).First(i=>battle.CanUseSkill(i));
            var move=battle.Skills[slot];int initial=battle.GetSkillUses(slot);
            Assert.That(session.TryExecuteBattleCommand(battle,BattleCommandKind.Skill,slot,"reserve-move-1",battle.TurnNumber),Is.True,session.LastError);
            Assert.That(session.Progress.GetSkillUses("m1",move),Is.EqualTo(initial-1));
            Assert.That(session.TrySwitchBattleMonster(battle,0,"switch-lead",battle.TurnNumber),Is.True,session.LastError);
            Assert.That(session.TrySwitchBattleMonster(battle,1,"switch-reserve-again",battle.TurnNumber),Is.True,session.LastError);
            Assert.That(session.TryExecuteBattleCommand(battle,BattleCommandKind.Skill,slot,"reserve-move-2",battle.TurnNumber),Is.True,session.LastError);
            Assert.That(session.Progress.GetSkillUses("m1",move),Is.EqualTo(initial-2));
        }

        [TestCase(false)] [TestCase(true)]
        public void FaintedPartyMemberStaysFaintedWhenLevelOrEvolutionIncreasesMaxHealth(bool evolves)
        {
            _catalog[0].EvolutionFront=new Sprite[2];
            var session=Load(new[]{"m1"},extra:",\"monsterHealth\":[{\"monsterId\":\"m0\",\"hp\":1}]");
            Assert.That(session.TryEquipMonster("m1","m0",_catalog),Is.True,session.LastError);
            _catalog[50].MaxHp=400;_catalog[50].Attack=100;
            session.SelectMap(_map);session.VisitNode(_map,"wild",1);
            var battle=session.CreateBattle("m0",_catalog,42);
            for(int i=0;i<10&&!battle.NeedsPlayerReplacement&&!battle.IsOver;i++)
                Assert.That(session.TryBattleAttack(battle),Is.True,session.LastError);
            Assert.That(battle.NeedsPlayerReplacement,Is.True);
            Assert.That(battle.GetPartyMember(0).Hp,Is.Zero);
            var copy=typeof(WorldProgress).GetMethod("Copy",BindingFlags.Instance|BindingFlags.NonPublic);
            var updated=(WorldProgress)copy.Invoke(session.Progress,null);
            int level=evolves?GameBalance.Current.EvolutionTwo:2;
            typeof(WorldProgress).GetMethod("AddMonsterExperience",BindingFlags.Instance|BindingFlags.NonPublic)
                .Invoke(updated,new object[]{_catalog[0],MonsterGrowth.ExperienceForLevel(level),true});
            Assert.That(updated.GetMonsterLevel("m0"),Is.GreaterThan(1));
            if(evolves)Assert.That(_catalog[0].GetEvolutionStage(level),Is.GreaterThan(1));
            typeof(WorldSession).GetMethod("PersistBattleParty",BindingFlags.Instance|BindingFlags.NonPublic)
                .Invoke(session,new object[]{updated,battle,true});
            Assert.That(updated.GetMonsterHp(_catalog[0]),Is.Zero,"A level-up or evolution cannot revive a defeated fighter.");
        }

        [Test]
        public void FailedSwitchSaveLeavesLiveBattleAndReceiptUnchanged()
        {
            var session = Load(new[] { "m1" });
            Assert.That(session.TryEquipMonster("m1", "m0", _catalog), Is.True);
            _catalog[50].MaxHp = 400;
            session.SelectMap(_map); session.VisitNode(_map, "wild", 1);
            var battle = session.CreateBattle("m0", _catalog, 42);
            int turn = battle.TurnNumber, hp = battle.PlayerHp;
            File.Delete(_path); Directory.CreateDirectory(_path);
            Assert.That(session.TrySwitchBattleMonster(battle, 1, "failed-switch", turn), Is.False);
            Assert.That(battle.ActivePlayerIndex, Is.Zero);
            Assert.That(battle.TurnNumber, Is.EqualTo(turn));
            Assert.That(battle.PlayerHp, Is.EqualTo(hp));
        }

        [Test]
        public void FaintedFighterRequiresAReplacementBeforeAnyOtherCommand()
        {
            var session=Load(new[]{"m1"},extra:",\"monsterHealth\":[{\"monsterId\":\"m0\",\"hp\":1}]");
            Assert.That(session.TryEquipMonster("m1","m0",_catalog),Is.True,session.LastError);
            _catalog[50].MaxHp=400;_catalog[50].Attack=100;
            session.SelectMap(_map);session.VisitNode(_map,"wild",1);
            var battle=session.CreateBattle("m0",_catalog,72);
            for(int i=0;i<10&&!battle.NeedsPlayerReplacement&&!battle.IsOver;i++)
                Assert.That(session.TryBattleAttack(battle),Is.True,session.LastError);
            Assert.That(battle.NeedsPlayerReplacement,Is.True,"The lead should faint with a healthy reserve available.");
            int turn=battle.TurnNumber,enemyHp=battle.EnemyHp,reserveHp=battle.GetPartyMember(1).Hp;
            string before=File.ReadAllText(_path);
            Assert.That(session.TryExecuteBattleCommand(battle,BattleCommandKind.Attack,-1,"forbidden-attack",turn),Is.False);
            Assert.That(session.TryExecuteBattleCommand(battle,BattleCommandKind.Skill,0,"forbidden-skill",turn),Is.False);
            Assert.That(session.TryExecuteBattleCommand(battle,BattleCommandKind.Retreat,-1,"forbidden-retreat",turn),Is.False);
            Assert.That(battle.TurnNumber,Is.EqualTo(turn));Assert.That(battle.EnemyHp,Is.EqualTo(enemyHp));
            Assert.That(File.ReadAllText(_path),Is.EqualTo(before),"Rejected commands must not write receipts or checkpoints.");
            Assert.That(session.TrySwitchBattleMonster(battle,1,"forced-switch",turn),Is.True,session.LastError);
            Assert.That(battle.TurnNumber,Is.EqualTo(turn));
            Assert.That(battle.PlayerHp,Is.EqualTo(reserveHp),"Forced replacement must not provoke an extra attack.");
            session.CancelEncounter();

            var resumed = new WorldSession(_path);
            Assert.That(resumed.TryResumeItemBattle(new[] { _map }, _catalog, "m0"), Is.True, resumed.LastError);
            Assert.That(resumed.IsMonsterInBattle("m0"), Is.True);
            Assert.That(resumed.TryUpdateRecovery("m0", _catalog), Is.True);
            Assert.That(resumed.Progress.GetMonsterHp(_catalog[0]), Is.Zero);
            battle = resumed.CreateBattle("m0", _catalog, 72);
            Assert.That(resumed.TryBattleRetreat(battle), Is.True, resumed.LastError);
            Assert.That(resumed.IsMonsterRecoveringFromFaint(_catalog[0]), Is.True);
            Assert.That(new WorldSession(_path).IsMonsterRecoveringFromFaint(_catalog[0]), Is.True);
        }

        [Test]
        public void PotionTargetsAnEquippedReserveWithoutSwitchingOrDuplicating()
        {
            var session = Load(new[] { "m1" }, extra: ",\"monsterHealth\":[{\"monsterId\":\"m1\",\"hp\":20}]");
            Assert.That(session.TryEquipMonster("m1", "m0", _catalog), Is.True, session.LastError);
            Assert.That(session.TryPurchaseItem(_commerce, ItemIds.VitalDraught, 1, "buy-heal"), Is.True, session.LastError);
            _catalog[50].MaxHp = 400;
            session.SelectMap(_map); session.VisitNode(_map, "wild", 1);
            var battle = session.CreateBattle("m0", _catalog, 42);
            int before = battle.GetPartyMember(1).Hp, turn = battle.TurnNumber;
            var potion = _commerce.FindItem(ItemIds.VitalDraught);
            Assert.That(session.TryUseBattleItem(battle, potion, 1, "heal-reserve", turn), Is.True, session.LastError);
            int after = battle.GetPartyMember(1).Hp;
            Assert.That(after, Is.GreaterThan(before));
            Assert.That(battle.ActivePlayerIndex, Is.Zero);
            Assert.That(session.TryUseBattleItem(battle, potion, 1, "heal-reserve", turn), Is.True, session.LastError);
            Assert.That(battle.GetPartyMember(1).Hp, Is.EqualTo(after));
            Assert.That(session.Progress.GetItemCount(ItemIds.VitalDraught), Is.Zero);
            Assert.That(new WorldSession(_path).Progress.GetMonsterHp(_catalog[1]), Is.EqualTo(after));
        }

        [Test]
        public void LegacyTargetlessItemReceiptCannotAcknowledgeAChangedReserveTarget()
        {
            var session=Load(new[]{"m1"},extra:",\"monsterHealth\":[{\"monsterId\":\"m0\",\"hp\":20},{\"monsterId\":\"m1\",\"hp\":20}]");
            Assert.That(session.TryEquipMonster("m1","m0",_catalog),Is.True,session.LastError);
            Assert.That(session.TryPurchaseItem(_commerce,ItemIds.VitalDraught,1,"buy-legacy-heal"),Is.True,session.LastError);
            _catalog[50].MaxHp=400;_catalog[50].Attack=1;
            session.SelectMap(_map);session.VisitNode(_map,"wild",1);
            var battle=session.CreateBattle("m0",_catalog,42);
            Assert.That(session.TryBattleAttack(battle),Is.True,session.LastError);
            Assert.That(battle.TurnNumber,Is.EqualTo(1));
            var potion=_commerce.FindItem(ItemIds.VitalDraught);
            Assert.That(session.TryUseBattleItem(battle,potion,0,"legacy-heal",1),Is.True,session.LastError);
            string json=File.ReadAllText(_path);
            string marker="\"operation\": \"battle-item:"+ItemIds.VitalDraught+":";
            int start=json.IndexOf(marker,StringComparison.Ordinal);
            Assert.That(start,Is.GreaterThanOrEqualTo(0));
            int end=json.IndexOf('"',start+marker.Length);
            string operation=json.Substring(start+"\"operation\": \"".Length,end-(start+"\"operation\": \"".Length));
            Assert.That(operation,Does.EndWith(":1:0"));
            string legacy=operation.Substring(0,operation.Length-2);
            File.WriteAllText(_path,json.Substring(0,start)+json.Substring(start,end-start).Replace(operation,legacy)+json.Substring(end));
            string before=File.ReadAllText(_path);
            var reopened=new WorldSession(_path);
            Assert.That(reopened.TryResumeItemBattle(new[]{_map},_catalog,"m0"),Is.True,reopened.LastError);
            var resumed=reopened.CreateBattle("m0",_catalog,1);
            Assert.That(reopened.TryUseBattleItem(resumed,potion,1,"legacy-heal",resumed.TurnNumber),Is.False);
            Assert.That(reopened.LastError,Does.Contain("another transaction"));
            Assert.That(File.ReadAllText(_path),Is.EqualTo(before));
            Assert.That(reopened.TryUseBattleItem(resumed,potion,0,"legacy-heal",resumed.TurnNumber),Is.True,reopened.LastError);
            Assert.That(File.ReadAllText(_path),Is.EqualTo(before),"A valid retry must not spend twice.");
        }

        [Test]
        public void TrainerReplacementsAreCheckpointedAndRevealedOnlyAsTheyEnter()
        {
            var session = Load(Array.Empty<string>());
            _catalog[5].MaxHp = 1; _catalog[6].MaxHp = 1; _catalog[7].MaxHp = 200;
            var node = _map.Nodes[0]; node.Trigger = NodeTrigger.Trainer;
            node.TrainerTeam = new[] {
                new TrainerTeamMember { Monster = _catalog[5], Level = 1 },
                new TrainerTeamMember { Monster = _catalog[6], Level = 2 },
                new TrainerTeamMember { Monster = _catalog[7], Level = 3 } };
            session.SelectMap(_map);
            Assert.That(session.VisitNode(_map, "wild", 1), Is.EqualTo(NodeVisitResult.Battle), session.LastError);
            var battle = session.CreateBattle("m0", _catalog, 42);
            Assert.That(battle.EnemyTeamCount, Is.EqualTo(3));
            Assert.That(session.TryBattleAttack(battle), Is.True, session.LastError);
            Assert.That(battle.IsOver, Is.False);
            Assert.That(battle.EnemyMonster.Id, Is.EqualTo("m6"));
            Assert.That(session.Progress.HasSeenMonster("m6"), Is.True);
            Assert.That(session.Progress.HasSeenMonster("m7"), Is.False);
            var resumed = new WorldSession(_path);
            Assert.That(resumed.TryResumeItemBattle(new[] { _map }, _catalog, "m0"), Is.True, resumed.LastError);
            var restored = resumed.CreateBattle("m0", _catalog, 999);
            Assert.That(restored.EnemyMonster.Id, Is.EqualTo("m6"));
            Assert.That(restored.ActiveEnemyIndex, Is.EqualTo(1));
            Assert.That(restored.GetEnemyTeamMember(0).IsDefeated, Is.True);
            Assert.That(resumed.Encounter.Enemy.Id, Is.EqualTo("m5"), "The story encounter retains its original lead.");

            node.TrainerTeam[1].Level = 8;
            var incompatible = new WorldSession(_path);
            string before = File.ReadAllText(_path);
            Assert.That(incompatible.TryResumeItemBattle(new[] { _map }, _catalog, "m0"), Is.False);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(before), "Changed authored teams must not overwrite checkpoints.");
        }

        [TestCase(2)] [TestCase(4)]
        public void ExistingSingleTrainerCheckpointFinishesItsOriginalBattleAfterReservesAreAuthored(int teamSize)
        {
            var session = Load(Array.Empty<string>());
            var node = _map.Nodes[0]; node.Trigger = NodeTrigger.Trainer;
            node.TrainerMonster = _catalog[5]; node.Level = 1; node.RewardCoins = 19;
            _catalog[5].MaxHp = 60; _catalog[5].Attack = 1;
            session.SelectMap(_map);
            Assert.That(session.VisitNode(_map, node.Id, 1), Is.EqualTo(NodeVisitResult.Battle), session.LastError);
            var original = session.CreateBattle("m0", _catalog, 42);
            Assert.That(session.TryBattleAttack(original), Is.True, session.LastError);
            Assert.That(original.IsOver, Is.False);
            string before = File.ReadAllText(_path);
            node.TrainerTeam = Enumerable.Range(0, teamSize).Select(index =>
                new TrainerTeamMember { Monster = _catalog[5 + index], Level = 1 }).ToArray();

            var reopened = new WorldSession(_path);
            Assert.That(reopened.TryResumeItemBattle(new[] { _map }, _catalog, "m0"), Is.True, reopened.LastError);
            var resumed = reopened.CreateBattle("m0", _catalog, 999);
            Assert.That(resumed.EnemyTeamCount, Is.EqualTo(1), "An already-started battle keeps its original roster.");
            Assert.That(resumed.EnemyHp, Is.EqualTo(original.EnemyHp));
            Assert.That(resumed.PlayerHp, Is.EqualTo(original.PlayerHp));
            Assert.That(resumed.TurnNumber, Is.EqualTo(original.TurnNumber));
            Assert.That(File.ReadAllText(_path), Is.EqualTo(before), "Resuming does not rewrite the existing checkpoint.");
            int coins = reopened.Progress.Coins;
            for (int turn = 0; turn < 40 && !resumed.IsOver; turn++)
                Assert.That(reopened.TryBattleAttack(resumed), Is.True, reopened.LastError);
            Assert.That(resumed.IsOver && resumed.Victory, Is.True);
            Assert.That(reopened.Progress.Coins, Is.EqualTo(coins + node.RewardCoins));
            Assert.That(reopened.Progress.HasCompleted(_map.Id, node.Id), Is.True);
            Assert.That(reopened.VisitNode(_map, node.Id, 1), Is.EqualTo(NodeVisitResult.Battle), reopened.LastError);
            Assert.That(reopened.CreateBattle("m0", _catalog, 42).EnemyTeamCount, Is.EqualTo(teamSize),
                "Only the next encounter receives the newly authored reserves.");
        }

        [TestCase(0)] [TestCase(2)]
        public void CampaignGuardianWithNewReservesRestoresAndRewardsItsAcceptedSoloBattle(int newTier)
        {
            var campaign = ScriptableObject.CreateInstance<RealmAdventureCatalog>();
            campaign.Worlds = new[] { _map };
            try
            {
                var node = _map.Nodes[0];
                _map.GuardianChallengeNodeId = node.Id;
                node.Trigger = NodeTrigger.Boss;
                node.TrainerMonster = _catalog[5];
                node.Level = 1;
                node.RewardCoins = 19;
                _catalog[5].MaxHp = 60;
                _catalog[5].Attack = 1;
                var session = Configure(Load(Array.Empty<string>()));
                session.SelectMap(_map);
                string beforeEncounter = File.ReadAllText(_path);
                Assert.That(session.VisitNode(_map, node.Id, 1), Is.EqualTo(NodeVisitResult.Battle), session.LastError);
                var original = session.CreateBattle("m0", _catalog, 42);
                Assert.That(session.TryBattleAttack(original), Is.True, session.LastError);
                Assert.That(original.IsOver, Is.False);
                string accepted = File.ReadAllText(_path);

                node.TrainerTeam = Enumerable.Range(5, 4).Select(index =>
                    new TrainerTeamMember { Monster = _catalog[index], Level = 1 }).ToArray();
                node.DifficultyTier = newTier;
                _map.ChallengeBudgets = new[] { new EncounterStatBudget { NodeId = node.Id, HpPercent = 93 } };

                var reopened = Configure(new WorldSession(_path));
                Assert.That(reopened.TryResumeItemBattle(campaign.Worlds, _catalog, "m0"), Is.True, reopened.LastError);
                var resumed = reopened.CreateBattle("m0", _catalog, 999);
                Assert.That(resumed.EnemyTeamCount, Is.EqualTo(1));
                Assert.That(resumed.DifficultyTier, Is.EqualTo(original.DifficultyTier));
                Assert.That((resumed.EnemyHp, resumed.EnemyMaxHp, resumed.PlayerHp, resumed.TurnNumber),
                    Is.EqualTo((original.EnemyHp, original.EnemyMaxHp, original.PlayerHp, original.TurnNumber)));
                Assert.That(File.ReadAllText(_path), Is.EqualTo(accepted));
                int coins = reopened.Progress.Coins;
                for (int turn = 0; turn < 40 && !resumed.IsOver; turn++)
                    Assert.That(reopened.TryBattleAttack(resumed), Is.True, reopened.LastError);
                Assert.That(resumed.IsOver && resumed.Victory, Is.True);
                Assert.That(reopened.ResolveBattle(resumed), Is.True, reopened.LastError);
                var finished = Configure(new WorldSession(_path));
                Assert.That(finished.Progress.Coins, Is.EqualTo(coins + node.RewardCoins));
                Assert.That(finished.IsWorldCompleted(_map), Is.True);

                File.WriteAllText(_path, beforeEncounter);
                var fresh = Configure(new WorldSession(_path));
                Assert.That(fresh.VisitNode(_map, node.Id, 1), Is.EqualTo(NodeVisitResult.Battle), fresh.LastError);
                var expanded = fresh.CreateBattle("m0", _catalog, 42);
                Assert.That(expanded.EnemyTeamCount, Is.EqualTo(4));
                Assert.That(expanded.DifficultyTier, Is.EqualTo(newTier));
            }
            finally { Object.DestroyImmediate(campaign); }

            WorldSession Configure(WorldSession session)
            {
                session.ExplorationContent = false;
                Assert.That(session.TryInitializeAdventure(campaign, _commerce, "m0", _catalog), Is.True, session.LastError);
                return session;
            }
        }

        [TestCase("species")] [TestCase("level")] [TestCase("strategy")] [TestCase("difficulty")]
        public void ExpandedTrainerStillRejectsChangesToTheCheckpointedLead(string change)
        {
            var session = Load(Array.Empty<string>());
            var node = _map.Nodes[0]; node.Trigger = NodeTrigger.Trainer;
            node.TrainerMonster = _catalog[5]; node.Level = 1;
            session.SelectMap(_map);
            Assert.That(session.VisitNode(_map, node.Id, 1), Is.EqualTo(NodeVisitResult.Battle));
            session.CreateBattle("m0", _catalog, 42);
            node.TrainerTeam = new[] {
                new TrainerTeamMember { Monster = _catalog[5], Level = 1 },
                new TrainerTeamMember { Monster = _catalog[6], Level = 1 } };
            if (change == "species") node.TrainerTeam[0].Monster = _catalog[7];
            if (change == "level") node.TrainerTeam[0].Level = 2;
            if (change == "strategy") node.Strategy = EnemyStrategy.Aggressive;
            if (change == "difficulty") node.DifficultyTier = 1;
            string before = File.ReadAllText(_path);
            var reopened = new WorldSession(_path);
            Assert.That(reopened.TryResumeItemBattle(new[] { _map }, _catalog, "m0"), Is.False);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(before));
        }

        [TestCase(1,1)] [TestCase(2,2)] [TestCase(3,3)] [TestCase(4,4)]
        [TestCase(4,1)] [TestCase(1,4)]
        public void CompleteCheckpointedTrainerTeamAwardsOnlyAfterTheLastOpponent(int playerCount,int enemyCount)
        {
            var session=Load(new[]{"m1","m2","m3"});
            for(int i=1;i<playerCount;i++)
                Assert.That(session.TryEquipMonster("m"+i,"m0",_catalog),Is.True,session.LastError);
            for(int i=0;i<playerCount;i++)_catalog[i].Attack=1000;
            var node=_map.Nodes[0];node.Trigger=NodeTrigger.Trainer;node.RewardCoins=19;node.DifficultyTier=2;
            node.TrainerMonster=null;node.TrainerTeam=new TrainerTeamMember[enemyCount];
            for(int i=0;i<enemyCount;i++)
            {
                var enemy=_catalog[5+i];enemy.MaxHp=1;enemy.Attack=1;
                node.TrainerTeam[i]=new TrainerTeamMember{Monster=enemy,Level=i+1};
            }
            int initialCoins=session.Progress.Coins;
            session.SelectMap(_map);
            Assert.That(session.VisitNode(_map,node.Id,17),Is.EqualTo(NodeVisitResult.Battle),session.LastError);
            var battle=session.CreateBattle("m0",_catalog,72);
            Assert.That(battle.PlayerPartyCount,Is.EqualTo(playerCount));
            Assert.That(battle.EnemyTeamCount,Is.EqualTo(enemyCount));
            int[] enemyRewards = node.TrainerTeam.Select(member => MonsterGrowth.RewardExperience(
                member.Level, true, false, battle.GetPartyMember(0).Level, node.DifficultyTier)).ToArray();
            int highestReward = enemyRewards.Max();
            int expectedReward = highestReward + Mathf.RoundToInt((enemyRewards.Sum() - highestReward) * 0.65f);
            for(int opponent=0;opponent<enemyCount;opponent++)
            {
                if(opponent>0&&opponent<playerCount)
                    Assert.That(session.TrySwitchBattleMonster(battle,opponent,"switch-"+opponent,battle.TurnNumber),Is.True,session.LastError);
                Assert.That(session.TryBattleAttack(battle),Is.True,session.LastError);
                if(opponent<enemyCount-1)
                {
                    Assert.That(battle.IsOver,Is.False,"An intermediate knockout must not end the encounter.");
                    Assert.That(session.Progress.HasCompleted(_map.Id,node.Id),Is.False);
                    Assert.That(session.Progress.Coins,Is.EqualTo(initialCoins));
                    for(int i=0;i<playerCount;i++)Assert.That(session.Progress.GetMonsterExperience("m"+i),Is.Zero);
                    session=new WorldSession(_path);
                    Assert.That(session.LastError,Is.Empty);
                    Assert.That(session.TryResumeItemBattle(new[]{_map},_catalog,"m0"),Is.True,session.LastError);
                    battle=session.CreateBattle("m0",_catalog,999);
                    Assert.That(battle.ActiveEnemyIndex,Is.EqualTo(opponent+1));
                    Assert.That(battle.EnemyMonster.Id,Is.EqualTo("m"+(6+opponent)));
                }
            }
            Assert.That(battle.IsOver&&battle.Victory,Is.True);
            Assert.That(session.HasPendingBattle,Is.False);
            Assert.That(session.Progress.HasCompleted(_map.Id,node.Id),Is.True);
            Assert.That(session.Progress.Coins,Is.EqualTo(initialCoins+node.RewardCoins));
            int awarded=Enumerable.Range(0,playerCount).Sum(i=>session.Progress.GetMonsterExperience("m"+i));
            Assert.That(awarded, Is.EqualTo(expectedReward), "All opponents contribute to one shared encounter reward.");
            int meaningful=Math.Min(playerCount,enemyCount);
            for(int i=0;i<meaningful;i++)
                Assert.That(session.Progress.GetMonsterExperience("m"+i),Is.GreaterThan(0),"Each fighter who defeated an opponent should earn a share.");
            int shared = expectedReward * BattleExperienceDistribution.SharedPartyPercent / 100;
            for (int i = meaningful; i < playerCount; i++)
                Assert.That(session.Progress.GetMonsterExperience("m" + i),
                    Is.InRange(shared / playerCount, (shared + playerCount - 1) / playerCount),
                    "An inactive reserve at the same level earns exactly its rounded party share.");
            Assert.That(session.ResolveBattle(battle),Is.True,session.LastError);
            Assert.That(session.Progress.Coins,Is.EqualTo(initialCoins+node.RewardCoins));
            Assert.That(Enumerable.Range(0,playerCount).Sum(i=>session.Progress.GetMonsterExperience("m"+i)),Is.EqualTo(expectedReward));
            var loaded=new WorldSession(_path);
            Assert.That(loaded.LastError,Is.Empty);
            Assert.That(loaded.Progress.HasCompleted(_map.Id,node.Id),Is.True);
            Assert.That(loaded.Progress.Coins,Is.EqualTo(initialCoins+node.RewardCoins));
            Assert.That(Enumerable.Range(0,playerCount).Sum(i=>loaded.Progress.GetMonsterExperience("m"+i)),Is.EqualTo(expectedReward));
        }
    }
}
