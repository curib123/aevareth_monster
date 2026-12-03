using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class MonsterRecoveryTests
    {
        private string _directory, _path;
        private DateTime _now;
        private readonly List<ScriptableObject> _assets = new List<ScriptableObject>();
        [SetUp] public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "aevareth-rest-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory); _path = Path.Combine(_directory, "progress.json");
            _now = new DateTime(2026, 10, 23, 0, 0, 0, DateTimeKind.Utc);
        }
        [TearDown] public void TearDown()
        {
            foreach (var asset in _assets) Object.DestroyImmediate(asset);
            if (Directory.Exists(_directory)) Directory.Delete(_directory, true);
        }
        private MonsterDefinition Monster(string id = "leafkit")
        {
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>(); _assets.Add(monster);
            monster.Id = monster.DisplayName = id; monster.MaxHp = 1000; monster.Attack = 10;
            var native = BattleSkills.ForElement(MapElement.Grass);
            monster.SkillProgression = new[] { native[0].Id, native[1].Id, native[2].Id, native[3].Id };
            return monster;
        }
        private WorldSession Session()
        {
            var ctor = typeof(WorldSession).GetConstructor(new[] { typeof(string), typeof(Func<DateTime>) });
            Assert.That(ctor, Is.Not.Null, "Recovery needs an injectable UTC clock for deterministic elapsed-time calculations.");
            var session = (WorldSession)ctor.Invoke(new object[] { _path, (Func<DateTime>)(() => _now) });
            session.TryUpdateRecovery("leafkit", null);
            return session;
        }
        private bool Tick(WorldSession session, params MonsterDefinition[] catalog)
        {
            var method = typeof(WorldSession).GetMethod("TryUpdateRecovery", new[] { typeof(string), typeof(MonsterDefinition[]) });
            Assert.That(method, Is.Not.Null, "The world session must advance automatic recovery.");
            return (bool)method.Invoke(session, new object[] { "leafkit", catalog });
        }
        private void Legacy(int hp, int level = 1,int? experienceOverride=null, int saveVersion = WorldSession.CurrentSaveVersion)
        {
            File.WriteAllText(_path, "{\"version\":" + saveVersion + ",\"capturedMonsterIds\":[\"aquafin\"],\"monsterHealth\":[{\"monsterId\":\"leafkit\",\"hp\":" + hp + "}]," +
                "\"monsterExperience\":[{\"monsterId\":\"leafkit\",\"experience\":" + (experienceOverride??MonsterGrowth.ExperienceForLevel(level)) + "}]}");
        }
        public static IEnumerable<int> Levels { get { for (int i = 1; i <= 100; i++) yield return i; } }
        private void WithSkillCharges(int hp, int spent)
        {
            Legacy(hp);
            string text = File.ReadAllText(_path);
            File.WriteAllText(_path, text.Substring(0, text.Length - 1) + ",\"skillUses\":[{\"monsterId\":\"leafkit\",\"skillId\":\"grass-leaf-dart\",\"spent\":" + spent + "}]}");
        }
        [TestCase(1000, 25)] [TestCase(1000, 3)] [TestCase(400, 0)] [TestCase(0, 25)]
        public void RecoveryRestoresHpAndSkillsTogetherAndCompletesOnlyWhenBothAreFull(int hp, int spent)
        {
            WithSkillCharges(hp, spent); var monster = Monster(); var session = Session(); Tick(session, monster);
            var skill = BattleSkills.Find("grass-leaf-dart");
            Assert.That(session.TrySetMonsterSleeping(monster, true), Is.True, session.LastError);
            int before = session.Progress.GetSkillUses(monster.Id, skill);
            _now = _now.AddSeconds(5); Tick(session, monster);
            Assert.That(session.Progress.GetSkillUses(monster.Id, skill), Is.EqualTo(Math.Min(skill.MaxUses, before + 1)));
            if (hp < 1000) Assert.That(session.Progress.GetMonsterHp(monster), Is.GreaterThan(hp));
            Assert.That(session.IsMonsterSleeping(monster), Is.True);
            Assert.That(session.RecoverySecondsRemaining(monster), Is.GreaterThan(0));
            _now = _now.AddMinutes(20); session = Session(); Tick(session, monster);
            Assert.That(session.Progress.GetMonsterHp(monster), Is.EqualTo(session.Progress.GetMonsterStats(monster).MaxHp));
            Assert.That(session.Progress.HasMissingSkillUses(monster), Is.False);
            Assert.That(session.IsMonsterSleeping(monster), Is.False);
            Assert.That(session.CanBattleWith(monster.Id, monster.Id, new[] { monster }), Is.True, session.LastError);
        }
        [Test] public void SkillFractionSurvivesRestartAndRepeatedUpdatesWithoutFreeCharges()
        {
            WithSkillCharges(1000, 25); var monster = Monster(); var session = Session();
            var skill = BattleSkills.Find("grass-leaf-dart");
            Assert.That(session.TrySetMonsterSleeping(monster, true), Is.True);
            for (int i = 0; i < 4; i++)
            {
                _now = _now.AddSeconds(1); Tick(session, monster); session = Session(); Tick(session, monster);
                Assert.That(session.Progress.GetSkillUses(monster.Id, skill), Is.Zero);
            }
            _now = _now.AddSeconds(1); Tick(session, monster);
            Assert.That(session.Progress.GetSkillUses(monster.Id, skill), Is.EqualTo(1));
            string saved = File.ReadAllText(_path);
            session = Session(); Tick(session, monster);
            Assert.That(session.Progress.GetSkillUses(monster.Id, skill), Is.EqualTo(1));
            Assert.That(File.ReadAllText(_path), Is.EqualTo(saved));
        }
        [Test] public void AwakeFullHpCompanionsDoNotRegenerateSkillsUntilRecoveryIsRequested()
        {
            WithSkillCharges(1000, 25); var monster = Monster(); var session = Session(); Tick(session, monster);
            _now = _now.AddHours(1); Tick(session, monster);
            Assert.That(session.Progress.GetSkillUses(monster.Id, BattleSkills.Find("grass-leaf-dart")), Is.Zero);
            Assert.That(session.GetBattleReadyMonster(monster.Id, new[] { monster }), Is.Null);
            Assert.That(session.CanBattleWith(monster.Id, monster.Id, new[] { monster }), Is.False);
            Assert.That(session.TrySetMonsterSleeping(monster, true), Is.True);
            _now = _now.AddSeconds(5); Tick(session, monster);
            Assert.That(session.TrySetMonsterSleeping(monster, false), Is.True);
            Assert.That(session.CanBattleWith(monster.Id, monster.Id, new[] { monster }), Is.True);
        }
        [Test] public void FailedSkillRecoverySaveRetainsChargesAndElapsedTimeForRetry()
        {
            WithSkillCharges(1000, 3); var monster = Monster(); var session = Session();
            var skill = BattleSkills.Find("grass-leaf-dart");
            Assert.That(session.TrySetMonsterSleeping(monster, true), Is.True);
            int before = session.Progress.GetSkillUses(monster.Id, skill); string saved = File.ReadAllText(_path);
            File.Delete(_path); Directory.CreateDirectory(_path); _now = _now.AddSeconds(5);
            Assert.That(Tick(session, monster), Is.False);
            Assert.That(session.Progress.GetSkillUses(monster.Id, skill), Is.EqualTo(before));
            Directory.Delete(_path); File.WriteAllText(_path, saved);
            Assert.That(Tick(session, monster), Is.True);
            Assert.That(session.Progress.GetSkillUses(monster.Id, skill), Is.EqualTo(before + 1));
        }
        [Test] public void SkillRecoveryFinishingDuringItemUseDoesNotConsumeTheItem()
        {
            WithSkillCharges(1000, 1);
            string saved = File.ReadAllText(_path);
            File.WriteAllText(_path, saved.Substring(0, saved.Length - 1) +
                ",\"inventory\":[{\"itemId\":\"" + ItemIds.SkillRenewalElixir + "\",\"count\":1}]}");
            var monster = Monster(); var session = Session(); Tick(session, monster);
            var catalog = CommerceCatalog.CreateDefaults(); _assets.Add(catalog);
            Assert.That(session.TrySetMonsterSleeping(monster, true), Is.True);
            _now = _now.AddSeconds(5);
            Assert.That(session.TryUseInventoryItem(catalog, ItemIds.SkillRenewalElixir, monster.Id, monster.Id,
                new[] { monster }, "recover-item-race"), Is.False);
            Assert.That(session.Progress.GetItemCount(ItemIds.SkillRenewalElixir), Is.EqualTo(1));
            Assert.That(Tick(session, monster), Is.True);
            Assert.That(session.Progress.HasMissingSkillUses(monster), Is.False);
            Assert.That(new WorldSession(_path).Progress.GetItemCount(ItemIds.SkillRenewalElixir), Is.EqualTo(1));
        }
        [Test] public void BattleReadinessUsesAnEquippedHealthyReserveWithUsableSkills()
        {
            WithSkillCharges(1000, 25); var starter = Monster(); var reserve = Monster("aquafin"); var catalog = new[] { starter, reserve };
            var session = Session(); Tick(session, catalog);
            Assert.That(session.GetBattleReadyMonster(starter.Id, catalog), Is.Null);
            Assert.That(session.CanBattleWith(reserve.Id, starter.Id, catalog), Is.False);
            Assert.That(session.TryEquipMonster(reserve.Id, starter.Id, catalog), Is.True);
            Assert.That(session.GetBattleReadyMonster(starter.Id, catalog), Is.SameAs(reserve));
            Assert.That(session.CanBattleWith(starter.Id, starter.Id, catalog), Is.False);
            Assert.That(session.CanBattleWith(reserve.Id, starter.Id, catalog), Is.True);
        }
        [TestCaseSource(nameof(Levels))] public void EverySupportedLevelRecoversTheSpecifiedFractionInFifteenSeconds(int level)
        {
            Legacy(0, level); var monster = Monster(); var session = Session();
            Assert.That(Tick(session, monster), Is.True);
            Assert.That(session.IsMonsterSleeping(monster), Is.True);
            int maximum = session.Progress.GetMonsterStats(monster).MaxHp;
            _now = _now.AddSeconds(15); Assert.That(Tick(session, monster), Is.True);
            int expected = (int)Math.Floor(maximum * (level >= 67 ? .20 : .10 + level * .0015) + 1e-8);
            Assert.That(session.Progress.GetMonsterHp(monster), Is.EqualTo(expected));
        }
        [Test] public void LegacyInjuryStartsNowAndRepeatedTimestampCannotHeal()
        {
            Legacy(11); var monster = Monster(); var session = Session();
            Assert.That(Tick(session, monster), Is.True); Assert.That(Tick(session, monster), Is.True);
            Assert.That(session.Progress.GetMonsterHp(monster), Is.EqualTo(11));
        }
        [TestCase(499)] [TestCase(500)]
        public void VoluntarySleepPersistsForInjuredMonsters(int hp)
        {
            Legacy(hp); var monster = Monster(); var session = Session();
            Assert.That(session.IsMonsterSleeping(monster), Is.False);
            Assert.That(session.TrySetMonsterSleeping(monster, true), Is.True);
            Assert.That(Session().IsMonsterSleeping(monster), Is.True);
        }
        [Test] public void WakingImmediatelyStopsRecoveryAndSleepingAgainRestartsIt()
        {
            Legacy(400); var monster = Monster(); var session = Session();
            Assert.That(session.TrySetMonsterSleeping(monster, true), Is.True);
            _now = _now.AddSeconds(15); Assert.That(Tick(session, monster), Is.True);
            Assert.That(session.Progress.GetMonsterHp(monster), Is.EqualTo(501));
            Assert.That(session.TrySetMonsterSleeping(monster, false), Is.True);
            Assert.That(session.IsMonsterSleeping(monster), Is.False);
            _now = _now.AddSeconds(15); Assert.That(Tick(session, monster), Is.True);
            Assert.That(session.Progress.GetMonsterHp(monster), Is.EqualTo(501));
            Assert.That(Session().IsMonsterSleeping(monster), Is.False);
            Assert.That(session.TrySetMonsterSleeping(monster, true), Is.True);
            _now = _now.AddSeconds(15); Assert.That(Tick(session, monster), Is.True);
            Assert.That(session.Progress.GetMonsterHp(monster), Is.EqualTo(603));
        }
        [Test] public void AwakeInjuredMonstersNeverHealAutomatically()
        {
            Legacy(600); var monster = Monster(); var session = Session(); Tick(session, monster);
            _now = _now.AddSeconds(15); Assert.That(Tick(session, monster), Is.True);
            Assert.That(session.Progress.GetMonsterHp(monster), Is.EqualTo(600));
            Assert.That(session.RecoverySecondsRemaining(monster), Is.Zero);
        }
        [Test] public void SleepAndWakeRejectUnownedCompanionsWithoutCreatingRecoveryRecords()
        {
            Legacy(400); var starter = Monster(); var unowned = Monster("unowned"); var session = Session();
            Assert.That(Tick(session, starter, unowned), Is.True);
            string saved = File.ReadAllText(_path); var progress = session.Progress;
            Assert.That(session.TrySetMonsterSleeping(unowned, true), Is.False);
            Assert.That(session.TrySetMonsterSleeping(unowned, false), Is.False);
            Assert.That(session.LastError, Does.Contain("owned"));
            Assert.That(session.Progress, Is.SameAs(progress));
            Assert.That(File.ReadAllText(_path), Is.EqualTo(saved));
        }
        [Test] public void FreeSpringRestoresAnEntirelyFaintedPartyWithoutMoneyOrPaddockAssignments()
        {
            Legacy(0); var starter = Monster(); var reserve = Monster("aquafin");
            File.WriteAllText(_path, File.ReadAllText(_path).Replace("\"monsterHealth\":[", "\"monsterHealth\":[{\"monsterId\":\"aquafin\",\"hp\":0},"));
            var session = Session(); var catalog = new[] { starter, reserve };
            Assert.That(Tick(session, catalog), Is.True);
            Assert.That(session.TryEquipMonster(reserve.Id, starter.Id, catalog), Is.True, session.LastError);
            Assert.That(session.GetBattleReadyMonster(starter.Id, catalog), Is.Null);
            int coins = session.Progress.Coins, crystals = session.Progress.Crystals;
            Assert.That(session.TryRecoverCompanions(starter.Id, catalog), Is.True, session.LastError);
            foreach (var monster in catalog)
            {
                Assert.That(session.Progress.GetMonsterHp(monster), Is.EqualTo(session.Progress.GetMonsterStats(monster).MaxHp));
                Assert.That(session.IsMonsterRecoveringFromFaint(monster), Is.False);
            }
            Assert.That(session.GetBattleReadyMonster(starter.Id, catalog), Is.Not.Null);
            Assert.That(session.Progress.Coins, Is.EqualTo(coins)); Assert.That(session.Progress.Crystals, Is.EqualTo(crystals));
            Assert.That(new WorldSession(_path).Progress.GetMonsterHp(starter), Is.EqualTo(session.Progress.GetMonsterStats(starter).MaxHp));
        }
        [Test] public void NewSessionsPreserveSleepAndWakeChoices()
        {
            Legacy(400); var monster = Monster(); var session = Session();
            Assert.That(session.TrySetMonsterSleeping(monster, true), Is.True);
            Assert.That(Session().IsMonsterSleeping(monster), Is.True);
            Assert.That(session.TrySetMonsterSleeping(monster, false), Is.True);
            Assert.That(session.IsMonsterSleeping(monster), Is.False);
            Assert.That(Session().IsMonsterSleeping(monster), Is.False);
        }
        [Test] public void FractionalHealingSurvivesFrequentUpdatesAndApplicationRestarts()
        {
            Legacy(0); var monster = Monster(); monster.MaxHp = 10; var session = Session();
            Assert.That(session.TrySetMonsterSleeping(monster, true), Is.True); Tick(session, monster);
            for (int i = 0; i < 30; i++)
            {
                _now = _now.AddSeconds(1); Assert.That(Tick(session, monster), Is.True);
                session = Session(); Assert.That(Tick(session, monster), Is.True);
            }
            Assert.That(session.Progress.GetMonsterHp(monster), Is.EqualTo(2));
        }
        [Test] public void OfflineRecoveryIsCappedAndCannotBeAppliedTwiceOnReload()
        {
            Legacy(25); var monster = Monster(); var session = Session();
            Assert.That(session.TrySetMonsterSleeping(monster, true), Is.True); Tick(session, monster);
            _now = _now.AddDays(30); session = Session(); Tick(session, monster);
            Assert.That(session.Progress.GetMonsterHp(monster), Is.EqualTo(1000));
            Assert.That(session.IsMonsterSleeping(monster), Is.False);
            string saved = File.ReadAllText(_path);
            session = Session(); Tick(session, monster); Assert.That(session.Progress.GetMonsterHp(monster), Is.EqualTo(1000));
            Assert.That(session.IsMonsterSleeping(monster), Is.False);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(saved));
        }
        [Test] public void BackwardClockRebasesWithoutHealingThenRecoveryResumes()
        {
            Legacy(0); var monster = Monster(); var session = Session();
            Assert.That(session.TrySetMonsterSleeping(monster, true), Is.True); Tick(session, monster);
            _now = _now.AddHours(-1); session = Session(); Tick(session, monster);
            Assert.That(session.Progress.GetMonsterHp(monster), Is.Zero);
            _now = _now.AddSeconds(15); Tick(session, monster);
            Assert.That(session.Progress.GetMonsterHp(monster), Is.EqualTo(101));
        }
        [Test] public void FailedRecoverySaveDoesNotPublishHpOrConsumeElapsedTime()
        {
            Legacy(0); var monster = Monster(); var session = Session();
            Assert.That(session.TrySetMonsterSleeping(monster, true), Is.True); Tick(session, monster);
            string original = File.ReadAllText(_path); File.Delete(_path); Directory.CreateDirectory(_path);
            _now = _now.AddSeconds(15); Assert.That(Tick(session, monster), Is.False);
            Assert.That(session.Progress.GetMonsterHp(monster), Is.Zero);
            Directory.Delete(_path); File.WriteAllText(_path, original);
            Assert.That(Tick(session, monster), Is.True); Assert.That(session.Progress.GetMonsterHp(monster), Is.EqualTo(101));
        }
        [Test] public void FailedFullRecoverySaveKeepsWakeAndEligibilityPendingUntilRetry()
        {
            Legacy(0); var monster = Monster(); var session = Session(); Tick(session, monster);
            string original = File.ReadAllText(_path);
            File.Delete(_path); Directory.CreateDirectory(_path);
            _now = _now.AddMinutes(20);
            Assert.That(Tick(session, monster), Is.False);
            Assert.That(session.IsMonsterRecoveringFromFaint(monster), Is.True);
            Assert.That(session.CanBattleWith(monster.Id, monster.Id, new[] { monster }), Is.False);

            Directory.Delete(_path); File.WriteAllText(_path, original);
            Assert.That(Tick(session, monster), Is.True);
            Assert.That(session.IsMonsterSleeping(monster), Is.False);
            Assert.That(session.CanBattleWith(monster.Id, monster.Id, new[] { monster }), Is.True);
        }

        [Test] public void FailedSleepSaveLeavesTheMonsterAwake()
        {
            Legacy(400); var monster = Monster(); var session = Session();
            string original = File.ReadAllText(_path); File.Delete(_path); Directory.CreateDirectory(_path);
            Assert.That(session.TrySetMonsterSleeping(monster, true), Is.False);
            Assert.That(session.IsMonsterSleeping(monster), Is.False);
            Directory.Delete(_path); File.WriteAllText(_path, original);
            Assert.That(session.TrySetMonsterSleeping(monster, true), Is.True);
            Assert.That(Session().IsMonsterSleeping(monster), Is.True);
        }
        [Test] public void OldFarmAssignmentDoesNotPreventPartiallyHealedBattleEntry()
        {
            File.WriteAllText(_path, "{\"version\":10,\"farmSlots\":[\"leafkit\",\"\",\"\"],\"monsterHealth\":[{\"monsterId\":\"leafkit\",\"hp\":1}]}");
            var monster = Monster(); var session = new WorldSession(_path);
            Assert.That(session.CanBattleWith("leafkit", "leafkit", new[] { monster }), Is.True);
        }
        private BattleState Battle(WorldSession session, MonsterDefinition monster, MonsterDefinition reserve = null, bool decisive = false)
        {
            var enemy = Monster("enemy");
            if (decisive) enemy.MaxHp = 1;
            var map = ScriptableObject.CreateInstance<MapDefinition>(); _assets.Add(map); map.Id = "rest-test";
            map.EncounterPool = new[] { enemy };
            map.Nodes = new[] { new MapNodeDefinition { Id = "wild", Trigger = NodeTrigger.Wild, Level = decisive ? 9 : 1 } };
            Assert.That(session.VisitNode(map, "wild", 0), Is.EqualTo(NodeVisitResult.Battle));
            return session.CreateBattle("leafkit", reserve == null ? new[] { monster } : new[] { monster, reserve }, 0);
        }
        [Test] public void BattleParticipantPausesWhileSleepingReserveRecovers()
        {
            Legacy(200); var monster = Monster(); var reserve = Monster("aquafin");
            File.WriteAllText(_path, File.ReadAllText(_path).Replace("\"monsterHealth\":[", "\"monsterHealth\":[{\"monsterId\":\"aquafin\",\"hp\":0},"));
            var session = Session();
            Assert.That(session.TrySetMonsterSleeping(reserve, true), Is.True);
            Tick(session, monster, reserve); var battle = Battle(session, monster, reserve);
            _now = _now.AddSeconds(15); Tick(session, monster, reserve);
            Assert.That(session.Progress.GetMonsterHp(monster), Is.EqualTo(200));
            Assert.That(session.Progress.GetMonsterHp(reserve), Is.EqualTo(101));
            Assert.That(session.TryBattleRetreat(battle),Is.True); Assert.That(session.ResolveBattle(battle), Is.True);
            Tick(session, monster, reserve); Assert.That(session.Progress.GetMonsterHp(monster), Is.EqualTo(200));
            _now = _now.AddSeconds(15); Tick(session, monster, reserve);
            Assert.That(session.Progress.GetMonsterHp(monster), Is.EqualTo(200));
        }
        [Test] public void ExplicitRecoveryCannotHealAnUnequippedReserveDuringAnActiveOrSuspendedBattle()
        {
            Legacy(200); var starter = Monster(); var reserve = Monster("aquafin");
            File.WriteAllText(_path, File.ReadAllText(_path).Replace("\"monsterHealth\":[", "\"monsterHealth\":[{\"monsterId\":\"aquafin\",\"hp\":100},"));
            var session = Session(); var catalog = new[] { starter, reserve };
            Assert.That(Tick(session, catalog), Is.True);
            Assert.That(session.TrySetMonsterSleeping(reserve, true), Is.True);
            Battle(session, starter, reserve);
            Assert.That(session.IsMonsterInBattle(reserve.Id), Is.False);
            string saved = File.ReadAllText(_path);
            _now = _now.AddSeconds(15);
            Assert.That(session.TrySetMonsterSleeping(reserve, false), Is.False);
            Assert.That(session.TryRecoverCompanions(starter.Id, catalog), Is.False);
            Assert.That(session.Progress.GetMonsterHp(reserve), Is.EqualTo(100));
            Assert.That(File.ReadAllText(_path), Is.EqualTo(saved));
            var reopened = Session();
            Assert.That(reopened.TrySetMonsterSleeping(reserve, false), Is.False);
            Assert.That(reopened.TryRecoverCompanions(starter.Id, catalog), Is.False);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(saved));
        }
        [Test] public void ReserveWakingOfflineDoesNotChangeTheSuspendedRoster()
        {
            Legacy(200);
            var monster = Monster();
            var reserve = Monster("aquafin");
            File.WriteAllText(_path, File.ReadAllText(_path).Replace("\"monsterHealth\":[", "\"monsterHealth\":[{\"monsterId\":\"aquafin\",\"hp\":0},"));
            var session = Session();
            var catalog = new[] { monster, reserve };
            Assert.That(session.TryEquipMonster(reserve.Id, monster.Id, catalog), Is.True, session.LastError);
            Assert.That(Battle(session, monster, reserve).PlayerPartyCount, Is.EqualTo(1));
            var map = session.Encounter.Map;
            var enemy = session.Encounter.Enemy;
            session.CancelEncounter();
            _now = _now.AddMinutes(20);

            session = Session();
            Assert.That(Tick(session, catalog), Is.True);
            Assert.That(session.IsMonsterSleeping(reserve), Is.False);
            var battleCatalog = new[] { monster, reserve, enemy };
            Assert.That(session.TryResumeItemBattle(new[] { map }, battleCatalog, monster.Id), Is.True, session.LastError);
            var restored = session.CreateBattle(monster.Id, battleCatalog, 7);
            Assert.That(restored.PlayerPartyCount, Is.EqualTo(1));
            Assert.That(restored.GetPartyMember(0).Id, Is.EqualTo(monster.Id));
        }

        [Test] public void BattleParticipantsCannotBePutToSleepOrShownSleeping()
        {
            Legacy(200); var monster = Monster(); var session = Session(); Tick(session, monster);
            Assert.That(session.TrySetMonsterSleeping(monster, true), Is.True);
            Assert.That(session.CanBattleWith("leafkit", "leafkit", new[] { monster }), Is.False);
            Assert.That(session.TrySetMonsterSleeping(monster, false), Is.True);
            Battle(session, monster);
            Assert.That(session.IsMonsterSleeping(monster), Is.False);
            Assert.That(session.TrySetMonsterSleeping(monster, true), Is.False);
            Assert.That(session.TrySetMonsterSleeping(monster, false), Is.False);
        }
        [Test] public void RestartDuringBattleDoesNotAwardBattleTimeAndPreservesTheLastInjury()
        {
            Legacy(200); var monster = Monster(); var session = Session(); Tick(session, monster);
            var battle = Battle(session, monster);var map=session.Encounter.Map;var enemy=session.Encounter.Enemy;
            Assert.That(session.TryBattleAttack(battle),Is.True,session.LastError);int remaining = battle.PlayerHp;
            Tick(session, monster); _now = _now.AddHours(2);
            var loaded = Session(); Tick(loaded, monster);
            Assert.That(loaded.Progress.GetMonsterHp(monster), Is.EqualTo(remaining));
            _now = _now.AddSeconds(15); Tick(loaded, monster);
            Assert.That(loaded.Progress.GetMonsterHp(monster), Is.EqualTo(remaining),"A suspended checkpoint remains in battle and cannot recover offline.");
            Assert.That(loaded.TryResumeItemBattle(new[]{map},new[]{monster,enemy},"leafkit"),Is.True,loaded.LastError);
            var resumed=loaded.CreateBattle("leafkit",new[]{monster,enemy},999);Assert.That(resumed.PlayerHp,Is.EqualTo(remaining));
            Assert.That(loaded.TryBattleRetreat(resumed),Is.True,loaded.LastError);
            _now=_now.AddSeconds(15);Tick(loaded,monster);Assert.That(loaded.Progress.GetMonsterHp(monster),Is.EqualTo(remaining));
        }
        [Test] public void FaintRecoveryBlocksWakeAndBattleUntilFullAcrossReload()
        {
            Legacy(0); var monster = Monster(); monster.MaxHp = 10; var session = Session();
            var catalog = new[] { monster };
            Assert.That(session.IsMonsterSleeping(monster), Is.True);
            Assert.That(Tick(session, monster), Is.True);
            Assert.That(session.TrySetMonsterSleeping(monster, false), Is.False);
            Assert.That(session.CanBattleWith(monster.Id, monster.Id, catalog), Is.False);
            _now = _now.AddSeconds(15); Tick(session, monster);
            Assert.That(session.Progress.GetMonsterHp(monster), Is.EqualTo(1));

            session = Session();
            Assert.That(session.IsMonsterRecoveringFromFaint(monster), Is.True);
            Assert.That(session.TrySetMonsterSleeping(monster, false), Is.False);
            Assert.That(session.GetBattleReadyMonster(monster.Id, catalog), Is.Null);
            _now = _now.AddMinutes(20); Tick(session, monster);
            Assert.That(session.Progress.GetMonsterHp(monster), Is.EqualTo(10));
            Assert.That(session.IsMonsterSleeping(monster), Is.False);
            Assert.That(session.CanBattleWith(monster.Id, monster.Id, catalog), Is.True);
            Assert.That(Session().IsMonsterSleeping(monster), Is.False);
        }

        [Test] public void LegacyFullHpSleeperWakesAndStaysAwake()
        {
            Legacy(1000, saveVersion: 10); var monster = Monster();
            File.WriteAllText(_path, File.ReadAllText(_path).Replace("\"version\":10",
                "\"version\":11,\"monsterRecovery\":[{\"monsterId\":\"leafkit\",\"utcTicks\":" + _now.Ticks + ",\"fraction\":0,\"inBattle\":false}]"));
            var session = Session();
            Assert.That(Tick(session, monster), Is.True);
            Assert.That(session.IsMonsterSleeping(monster), Is.False);
            Assert.That(session.TrySetMonsterSleeping(monster, true), Is.False);
            Assert.That(session.CanBattleWith(monster.Id, monster.Id, new[] { monster }), Is.True);
            Assert.That(Session().IsMonsterSleeping(monster), Is.False);
        }

        [Test] public void BattleDefeatSavesFaintRecoveryBeforeReturningHome()
        {
            Legacy(1); var monster = Monster(); var session = Session();
            var battle = Battle(session, monster);
            for (int i = 0; i < 10 && !battle.IsOver; i++)
                Assert.That(session.TryBattleAttack(battle), Is.True, session.LastError);
            Assert.That(battle.IsOver && !battle.Victory, Is.True);
            Assert.That(session.HasPendingBattle, Is.False);
            Assert.That(session.Progress.GetMonsterHp(monster), Is.Zero);
            Assert.That(session.IsMonsterSleeping(monster), Is.True);

            _now = _now.AddSeconds(15);
            session = Session(); Tick(session, monster);
            Assert.That(session.Progress.GetMonsterHp(monster), Is.GreaterThan(0));
            Assert.That(session.IsMonsterRecoveringFromFaint(monster), Is.True);
        }

        [Test] public void EvolutionKeepsTheInjuredHpRatioInsteadOfAddingTheMaximumIncrease()
        {
            int milestone = GameBalance.Current.EvolutionTwo;
            Legacy(100, milestone - 1,MonsterGrowth.ExperienceForLevel(milestone)-1); var monster = Monster(); monster.EvolutionFront = new Sprite[5];
            var session = Session(); Tick(session, monster); int oldMaximum = session.Progress.GetMonsterStats(monster).MaxHp;
            var battle = Battle(session, monster, decisive: true);
            // A decisive actual battle crosses the first evolution threshold.
            while (!battle.IsOver) Assert.That(session.TryBattleAttack(battle),Is.True,session.LastError);
            int remaining = battle.PlayerHp;
            Assert.That(session.ResolveBattle(battle), Is.True);
            int newMaximum = session.Progress.GetMonsterStats(monster).MaxHp;
            Assert.That(newMaximum, Is.GreaterThan(oldMaximum));
            Assert.That(session.Progress.GetMonsterHp(monster), Is.EqualTo((int)Math.Floor((double)remaining * newMaximum / oldMaximum)),
                "Evolution preserves the HP ratio, including injuries.");
        }
        [TestCase(0L)] [TestCase(-1L)] [TestCase(1L)] [TestCase(long.MaxValue)]
        public void InvalidSavedTimestampCannotAwardHpAndDoesNotFreezeFutureRecovery(long ticks)
        {
            Legacy(0); var monster = Monster(); var session = Session();
            Assert.That(session.TrySetMonsterSleeping(monster, true), Is.True); Tick(session, monster);
            string document = File.ReadAllText(_path);
            document = System.Text.RegularExpressions.Regex.Replace(document, "\"utcTicks\": [0-9]+", "\"utcTicks\": " + ticks);
            File.WriteAllText(_path, document); session = Session();
            Assert.That(Tick(session, monster), Is.True); Assert.That(session.Progress.GetMonsterHp(monster), Is.Zero);
            _now = _now.AddSeconds(15); Tick(session, monster);
            Assert.That(session.Progress.GetMonsterHp(monster), Is.EqualTo(101));
        }
        [Test] public void AutomaticHomeVisitSettlesTheLegacyHomecomingWithoutManualHealing()
        {
            Legacy(12, saveVersion: 10); File.WriteAllText(_path, File.ReadAllText(_path).Replace("\"version\":10", "\"version\":10,\"storyFlags\":[\"lanterns-homecoming\"]"));
            var session = Session(); var monster = Monster();
            var method = typeof(WorldSession).GetMethod("TryRecordHomeRest");
            Assert.That(method, Is.Not.Null, "The removed manual Farm milestone must settle automatically at Home.");
            Assert.That(method.Invoke(session, new object[] { "leafkit", new[] { monster } }), Is.True);
            Assert.That(session.Progress.HasStoryFlag("sanctuary-epilogue"), Is.True);
            Assert.That(session.Progress.GetMonsterHp(monster), Is.EqualTo(12), "A Home visit must not manually refill HP.");
        }
    }
}
