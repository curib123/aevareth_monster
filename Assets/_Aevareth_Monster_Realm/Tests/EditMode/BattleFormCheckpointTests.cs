using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class BattleFormCheckpointTests
    {
        private MonsterDefinition _lead, _reserve, _enemy, _enemyReserve;
        private MapDefinition _map;
        private CommerceCatalog _commerce;
        private string _directory, _path;

        [SetUp] public void SetUp()
        {
            _lead = Monster("form-lead"); _reserve = Monster("form-reserve");
            _enemy = Monster("form-enemy"); _enemyReserve = Monster("form-enemy-reserve");
            _directory = Path.Combine(Path.GetTempPath(), "aevareth-battle-forms-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory); _path = Path.Combine(_directory, "world.json");
            _commerce = CommerceCatalog.CreateDefaults();
            _map = ScriptableObject.CreateInstance<MapDefinition>();
            _map.Id = "form-world"; _map.EncounterPool = new[] { _enemy };
            _map.Nodes = new[] { new MapNodeDefinition { Id = "wild", Trigger = NodeTrigger.Wild, Level = 90,
                WildEvolutionStageWeights = new[] { 1, 0, 0 } } };
        }

        [TearDown] public void TearDown()
        {
            Object.DestroyImmediate(_lead); Object.DestroyImmediate(_reserve);
            Object.DestroyImmediate(_enemy); Object.DestroyImmediate(_enemyReserve);
            Object.DestroyImmediate(_map); Object.DestroyImmediate(_commerce);
            if (Directory.Exists(_directory)) Directory.Delete(_directory, true);
        }

        private static MonsterDefinition Monster(string id)
        {
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            monster.Id = monster.DisplayName = id;
            monster.MaxHp = 1000; monster.Attack = 8; monster.Defence = 20;
            monster.EvolutionFront = new Sprite[5];
            monster.SkillProgression = BattleSkills.ForElement(monster.Element).Select(skill => skill.Id).ToArray();
            return monster;
        }

        private BattleState Party(bool trainer = false, bool fragileFirstEnemy = false)
        {
            var playerStats = MonsterStats.For(_lead, 90);
            var enemyStats = fragileFirstEnemy ? new MonsterStats(1, 8, 1, 0f) : MonsterStats.For(_enemy, 90);
            var battle = new BattleState(_lead, _enemy, trainer, 72, 90, 90,
                playerStats: playerStats, enemySkillSeed: 12, enemyStats: enemyStats,
                playerStage: 1, enemyStage: 2);
            var reserveStats = MonsterStats.For(_reserve, 90);
            battle.ConfigurePlayerParty(new[] {
                new BattlePartyMember(_lead, 90, playerStats.MaxHp, playerStats, battle.Skills, stage: 1),
                new BattlePartyMember(_reserve, 90, reserveStats.MaxHp, reserveStats, null, stage: 3) });
            if (trainer)
                battle.ConfigureTrainerTeam(new[] {
                    new BattleEnemyMember(_enemy, 90, enemyStats, 12, stage: 2),
                    new BattleEnemyMember(_enemyReserve, 90, MonsterStats.For(_enemyReserve, 90), 13, stage: 3) });
            return battle;
        }

        private static object Invoke(BattleState battle, string method, params object[] args) =>
            typeof(BattleState).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(battle, args);

        private static BattleSnapshot Snapshot(BattleState battle) => (BattleSnapshot)Invoke(battle, "CaptureSnapshot");

        private BattleState Restore(BattleSnapshot snapshot)
        {
            string method = snapshot.version == 3 ? "RestorePartySnapshot" : "RestoreSnapshot";
            object[] args = snapshot.version == 3
                ? new object[] { snapshot, _enemy, new[] { _lead, _reserve, _enemy, _enemyReserve } }
                : new object[] { snapshot, _lead, _enemy, MonsterStats.For(_lead, snapshot.playerLevel) };
            return (BattleState)typeof(BattleState).GetMethod(method, BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, args);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void AssignedMovesAndTheirUsesSurviveCheckpoint(bool party)
        {
            var leadRoll = ElementalLearnsets.ForInstance(_lead, 72);
            var reserveUnlock = Enumerable.Range(1, 8).SelectMany(seed => ElementalLearnsets.ForInstance(_reserve, seed))
                .First(unlock => leadRoll.All(lead => lead.SkillId != unlock.SkillId));
            var reserveRoll = new[] { reserveUnlock };
            var enemyRoll = ElementalLearnsets.ForInstance(_enemy, 11);
            var leadMove = BattleSkills.Find(leadRoll[0].SkillId);
            var reserveMove = BattleSkills.Find(reserveUnlock.SkillId);
            var enemyMove = BattleSkills.Find(enemyRoll[0].SkillId);
            var leadStats = MonsterStats.For(_lead, 90);
            var battle = new BattleState(_lead, _enemy, false, 72, 90, 90, playerStats: leadStats,
                equippedSkills: new[] { leadMove }, enemyEquipment: new[] { enemyMove },
                playerInstanceSkills: leadRoll, enemyInstanceSkills: enemyRoll);
            Assert.Throws<ArgumentException>(() => new BattleState(_lead, _enemy, false, 72, 90, 90,
                equippedSkills: new[] { reserveMove }, playerInstanceSkills: leadRoll));
            if (party)
            {
                var reserveStats = MonsterStats.For(_reserve, 90);
                battle.ConfigurePlayerParty(new[] {
                    new BattlePartyMember(_lead, 90, leadStats.MaxHp, leadStats, battle.Skills,
                        stage: battle.PlayerStage, instanceSkills: leadRoll),
                    new BattlePartyMember(_reserve, 90, reserveStats.MaxHp, reserveStats, new[] { reserveMove }, instanceSkills: reserveRoll)
                });
                Assert.That(battle.TrySwitchPlayer(1), Is.True);
            }
            Assert.That(battle.TryUseSkill(0), Is.True);
            var checkpoint = JsonUtility.FromJson<BattleSnapshot>(JsonUtility.ToJson(Snapshot(battle)));
            var invalid = checkpoint.Copy();
            invalid.enemyInstanceSkills[0].level = 2;
            Assert.That(invalid.IsValid, Is.False);

            Func<string, IReadOnlyList<InstanceSkillUnlock>> rollsFor = id => id == _lead.Id ? leadRoll : reserveRoll;
            var restored = party
                ? (BattleState)typeof(BattleState).GetMethod("RestorePartySnapshotWithInstanceSkills", BindingFlags.Static | BindingFlags.NonPublic)
                    .Invoke(null, new object[] { checkpoint, _enemy, new[] { _lead, _reserve }, rollsFor })
                : (BattleState)typeof(BattleState).GetMethod("RestoreSnapshotWithInstanceSkills", BindingFlags.Static | BindingFlags.NonPublic)
                    .Invoke(null, new object[] { checkpoint, _lead, _enemy, leadStats, leadRoll });
            var activeMove = party ? reserveMove : leadMove;
            Assert.That(restored.Skills, Is.EqualTo(new[] { activeMove }));
            Assert.That(restored.GetSkillUses(0), Is.EqualTo(activeMove.MaxUses - 1));
            Assert.That(restored.EnemySkills, Is.EqualTo(new[] { enemyMove }));
            var restoredCheckpoint = Snapshot(restored);
            Assert.That(restoredCheckpoint.enemyMoves[0].uses, Is.EqualTo(checkpoint.enemyMoves[0].uses));
            Assert.That(restoredCheckpoint.enemyInstanceSkills.Select(unlock => (unlock.id, unlock.level)),
                Is.EqualTo(enemyRoll.Select(unlock => (unlock.SkillId, unlock.Level))));
            if (party)
                Assert.That(restoredCheckpoint.playerParty[0].moves.Single().id, Is.EqualTo(leadMove.Id));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void RetiredCrownwakeLoadoutResumesWithRegularMovesAndTheirSavedUses(bool party)
        {
            const string removed = "light-crownwake-roar";
            _lead.Id = "divine-starroar";
            _lead.Kind = MonsterKind.Divine;
            _lead.Element = MapElement.Light;
            _lead.SkillProgression = new[] { "light-sunpierce-ray", "light-radiant-lance-charge" };
            var opener = BattleSkills.Find(_lead.SkillProgression[0]);
            var regular = BattleSkills.Find(_lead.SkillProgression[1]);
            var stats = MonsterStats.For(_lead, 100, stage: 3);
            var battle = new BattleState(_lead, _enemy, false, 72, 100, 90, playerStats: stats,
                equippedSkills: new[] { opener, regular }, playerStage: 3, enemyStage: 2);
            if (party)
            {
                var reserveStats = MonsterStats.For(_reserve, 90);
                battle.ConfigurePlayerParty(new[] {
                    new BattlePartyMember(_lead, 100, stats.MaxHp, stats, battle.Skills, stage: 3),
                    new BattlePartyMember(_reserve, 90, reserveStats.MaxHp, reserveStats, null, stage: 2) });
            }

            var checkpoint = Snapshot(battle);
            checkpoint.playerMoves[0] = new BattleMoveSnapshot { id = removed, uses = 1, maxUses = 2 };
            checkpoint.playerMoves[1].uses = regular.MaxUses - 1;
            if (party)
                checkpoint.playerParty[checkpoint.activePlayerIndex].moves = checkpoint.playerMoves;
            Assert.That(checkpoint.IsValid, Is.True);

            var restored = Restore(JsonUtility.FromJson<BattleSnapshot>(JsonUtility.ToJson(checkpoint)));
            Assert.That(BattleSkills.Find(removed), Is.Null);
            Assert.That(restored.PlayerStage, Is.EqualTo(3));
            Assert.That(restored.Skills, Is.EqualTo(new[] { regular, opener }));
            Assert.That(restored.GetSkillUses(0), Is.EqualTo(regular.MaxUses - 1));
            Assert.That(restored.GetSkillUses(1), Is.EqualTo(opener.MaxUses));
            Assert.That(restored.TryUseSkill(0), Is.True);
            Assert.That(restored.GetSkillUses(0), Is.EqualTo(regular.MaxUses - 2));
        }

        [Test] public void EarlierFormsUseTheirOwnStatsAndKeepTheirSkillsAndRandomSequenceAfterRestore()
        {
            var earlier = new BattleState(_lead, _enemy, false, 72, 90, 90, playerStage: 1, enemyStage: 2);
            var evolved = new BattleState(_lead, _enemy, false, 72, 90, 90, playerStage: 3, enemyStage: 3);
            Assert.That(earlier.PlayerMaxHp, Is.LessThan(evolved.PlayerMaxHp));
            Assert.That(earlier.PlayerAttack, Is.LessThan(evolved.PlayerAttack));
            Assert.That(earlier.PlayerDefence, Is.LessThan(evolved.PlayerDefence));
            Assert.That(earlier.PlayerCriticalChance, Is.LessThan(evolved.PlayerCriticalChance));
            Assert.That(earlier.EnemyMaxHp, Is.LessThan(evolved.EnemyMaxHp));
            Assert.That(earlier.EnemyAttack, Is.LessThan(evolved.EnemyAttack));
            Assert.That(earlier.EnemyDefence, Is.LessThan(evolved.EnemyDefence));
            earlier.Attack(false);
            var restored = Restore(JsonUtility.FromJson<BattleSnapshot>(JsonUtility.ToJson(Snapshot(earlier))));
            Assert.That((restored.PlayerStage, restored.EnemyStage), Is.EqualTo((1, 2)));
            Assert.That((restored.PlayerAttack, restored.PlayerDefence, restored.EnemyAttack, restored.EnemyDefence),
                Is.EqualTo((earlier.PlayerAttack, earlier.PlayerDefence, earlier.EnemyAttack, earlier.EnemyDefence)));
            Assert.That(restored.Skills.Select(skill => skill.Id), Is.EqualTo(earlier.Skills.Select(skill => skill.Id)));
            for (int turn = 0; turn < 3; turn++)
            {
                earlier.Attack(false); restored.Attack(false);
                Assert.That(restored.PlayerHp, Is.EqualTo(earlier.PlayerHp));
                Assert.That(restored.EnemyHp, Is.EqualTo(earlier.EnemyHp));
                Assert.That(Snapshot(restored).randomPosition, Is.EqualTo(Snapshot(earlier).randomPosition));
            }
        }

        [Test] public void PartyFormsSurviveJsonRestoreAndTransactionalSwitchWithoutHealing()
        {
            var battle = Party(true);
            Assert.That(battle.TrySwitchPlayer(1), Is.True);
            var snapshot = Snapshot(battle);
            Assert.That(snapshot.IsValid, Is.True);
            var restored = Restore(JsonUtility.FromJson<BattleSnapshot>(JsonUtility.ToJson(snapshot.Copy())));
            Assert.That(restored.PlayerStage, Is.EqualTo(3));
            Assert.That(restored.GetPartyMember(0).Stage, Is.EqualTo(1));
            Assert.That(restored.GetEnemyTeamMember(0).Stage, Is.EqualTo(2));
            Assert.That(restored.GetEnemyTeamMember(1).Stage, Is.EqualTo(3));
            int reserveHp = restored.GetPartyMember(1).Hp;
            var preview = (BattleState)Invoke(restored, "CopyForTransaction");
            Assert.That(preview.TrySwitchPlayer(0), Is.True);
            Assert.That(restored.PlayerStage, Is.EqualTo(3), "A transaction preview must not change the live form.");
            Invoke(restored, "PublishTransaction", preview);
            Assert.That(restored.PlayerStage, Is.EqualTo(1));
            Assert.That(restored.GetPartyMember(1).Hp, Is.EqualTo(reserveHp));
            Assert.That(battle.TrySwitchPlayer(0), Is.True);
            restored.Attack(false); battle.Attack(false);
            Assert.That(restored.PlayerHp, Is.EqualTo(battle.PlayerHp));
            Assert.That(restored.EnemyHp, Is.EqualTo(battle.EnemyHp));
            Assert.That(Snapshot(restored).randomPosition, Is.EqualTo(Snapshot(battle).randomPosition));
        }

        [Test] public void TrainerReplacementRestoresTheActiveAndDefeatedOpponentsForms()
        {
            var battle = Party(true, true);
            battle.Attack(false);
            Assert.That(battle.ActiveEnemyIndex, Is.EqualTo(1));
            Assert.That(battle.EnemyStage, Is.EqualTo(3));
            var snapshot = Snapshot(battle);
            Assert.That(snapshot.IsValid, Is.True);
            var restored = Restore(snapshot.Copy());
            Assert.That(restored.EnemyStage, Is.EqualTo(3));
            Assert.That(restored.GetEnemyTeamMember(0).Stage, Is.EqualTo(2));
            Assert.That(restored.GetEnemyTeamMember(0).IsDefeated, Is.True);
            restored.Attack(false); battle.Attack(false);
            Assert.That(restored.EnemyHp, Is.EqualTo(battle.EnemyHp));
            Assert.That(restored.PlayerHp, Is.EqualTo(battle.PlayerHp));
        }

        [TestCase(1)] [TestCase(2)] [TestCase(3)]
        public void LegacyCheckpointsDeriveFormsOnceThenWriteExplicitForms(int version)
        {
            var battle = version == 3 ? Party() : new BattleState(_lead, _enemy, false, 72, 90, 90);
            var snapshot = Snapshot(battle);
            snapshot.version = version; snapshot.formVersion = 0;
            snapshot.playerStage = snapshot.enemyStage = 0;
            if (snapshot.playerParty != null) foreach (var member in snapshot.playerParty) member.stage = 0;
            if (snapshot.enemyTeam != null) foreach (var member in snapshot.enemyTeam) member.stage = 0;
            // Version one restores its old enemy stat curve; retain a valid injured HP value under either curve.
            if (version == 1) snapshot.enemy.hp = 1;
            Assert.That(snapshot.IsValid, Is.True);
            var restored = Restore(JsonUtility.FromJson<BattleSnapshot>(JsonUtility.ToJson(snapshot)));
            Assert.That(restored.PlayerStage, Is.EqualTo(_lead.GetEvolutionStage(90)));
            Assert.That(restored.EnemyStage, Is.EqualTo(_enemy.GetEvolutionStage(90)));
            if (version == 3) Assert.That(restored.GetPartyMember(1).Stage, Is.EqualTo(_reserve.GetEvolutionStage(90)));
            var migrated = Snapshot(restored);
            Assert.That(migrated.formVersion, Is.EqualTo(1));
            Assert.That(migrated.IsValid, Is.True);
        }

        [Test] public void LegacyTrainerCheckpointDerivesFormsForDefeatedAndActiveMembers()
        {
            var battle = Party(true, true);
            battle.Attack(false);
            var snapshot = Snapshot(battle);
            snapshot.formVersion = 0; snapshot.playerStage = snapshot.enemyStage = 0;
            foreach (var member in snapshot.playerParty) member.stage = 0;
            foreach (var member in snapshot.enemyTeam) member.stage = 0;
            Assert.That(snapshot.IsValid, Is.True);
            var restored = Restore(JsonUtility.FromJson<BattleSnapshot>(JsonUtility.ToJson(snapshot)));
            Assert.That(restored.ActiveEnemyIndex, Is.EqualTo(1));
            Assert.That(restored.GetEnemyTeamMember(0).IsDefeated, Is.True);
            Assert.That(restored.GetEnemyTeamMember(0).Stage, Is.EqualTo(_enemy.GetEvolutionStage(90)));
            Assert.That(restored.EnemyStage, Is.EqualTo(_enemyReserve.GetEvolutionStage(90)));
            Assert.That(restored.GetPartyMember(1).Stage, Is.EqualTo(_reserve.GetEvolutionStage(90)));
            Assert.That(Snapshot(restored).formVersion, Is.EqualTo(1));
        }

        [Test] public void InvalidOrInconsistentExplicitFormsNeverFallBackToLevel()
        {
            var snapshot = Snapshot(Party(true));
            var invalid = snapshot.Copy(); invalid.playerStage = 0;
            Assert.That(invalid.IsValid, Is.False);
            invalid = snapshot.Copy(); invalid.enemyStage = 6;
            Assert.That(invalid.IsValid, Is.False);
            invalid = snapshot.Copy(); invalid.playerParty[1].stage = 0;
            Assert.That(invalid.IsValid, Is.False);
            invalid = snapshot.Copy(); invalid.enemyTeam[0].stage = 3;
            Assert.That(invalid.IsValid, Is.False);
            invalid = snapshot.Copy(); invalid.formVersion = 2;
            Assert.That(invalid.IsValid, Is.False);
            invalid = snapshot.Copy(); invalid.formVersion = 0;
            Assert.That(invalid.IsValid, Is.False);
            invalid = snapshot.Copy(); invalid.enemyTeam[1].stage = 5;
            _enemyReserve.EvolutionFront = new Sprite[2];
            Assert.That(invalid.IsValid, Is.True, "Definition-specific form validation belongs to restore.");
            var error = Assert.Throws<TargetInvocationException>(() => Restore(invalid));
            Assert.That(error.InnerException, Is.InstanceOf<ArgumentException>());
            Assert.That(snapshot.IsValid, Is.True, "Validation must leave the original checkpoint unchanged.");
        }

        [Test] public void WildFormsRespectLevelEligibilityWhileAcquiredPlayersKeepTheirForm()
        {
            Assert.That(() => new BattleState(_lead, _enemy, false, 72, 1, 9, enemyStage: 2),
                Throws.InstanceOf<ArgumentException>());
            var acquired = new BattleState(_lead, _enemy, false, 72, 1, 1, playerStage: 3, enemyStage: 1);
            var restored = Restore(Snapshot(acquired));
            Assert.That(restored.PlayerLevel, Is.EqualTo(1));
            Assert.That(restored.PlayerStage, Is.EqualTo(3), "A fixed acquisition level must not erase the captured form.");
            _enemy.LockedEvolutionStage = 3;
            var locked = new BattleState(_lead, _enemy, false, 72, 1, 1, enemyStage: 3);
            Assert.That(locked.EnemyStage, Is.EqualTo(3));
        }

        [Test] public void ItemTurnCheckpointResumesEarlierFormsWithoutHealingOrSpendingTwice()
        {
            var session = Session();
            var catalog = new[] { _lead, _reserve, _enemy };
            Assert.That(session.TryPurchaseItem(_commerce, ItemIds.VitalDraught, 1, "buy-form-heal"), Is.True, session.LastError);
            Assert.That(session.VisitNode(_map, "wild", 0), Is.EqualTo(NodeVisitResult.Battle), session.LastError);
            Assert.That(session.TryBindEncounterCompanion(_lead.Id, _lead.Id, catalog), Is.True, session.LastError);
            var battle = session.CreateBattle(_lead.Id, catalog, 72);
            Assert.That(battle.PlayerLevel, Is.EqualTo(90));
            Assert.That(battle.PlayerStage, Is.EqualTo(1));
            Assert.That(battle.GetPartyMember(1).Stage, Is.EqualTo(3));
            Assert.That(battle.EnemyLevel, Is.EqualTo(90));
            Assert.That(battle.EnemyStage, Is.EqualTo(1));
            int before = battle.GetPartyMember(1).Hp, turn = battle.TurnNumber;
            var potion = _commerce.FindItem(ItemIds.VitalDraught);
            Assert.That(session.TryUseBattleItem(battle, potion, 1, "form-heal", turn), Is.True, session.LastError);
            Assert.That(battle.GetPartyMember(1).Hp, Is.GreaterThan(before));
            var checkpoint = Snapshot(battle);
            string original = File.ReadAllText(_path);
            var loaded = new WorldSession(_path);
            Assert.That(loaded.TryResumeItemBattle(new[] { _map }, catalog, _lead.Id), Is.True, loaded.LastError);
            var resumed = loaded.CreateBattle(_lead.Id, catalog, 999);
            Assert.That(loaded.Encounter.Stage, Is.EqualTo(1));
            Assert.That(resumed.PlayerStage, Is.EqualTo(1));
            Assert.That(resumed.EnemyStage, Is.EqualTo(1));
            Assert.That(resumed.GetPartyMember(1).Stage, Is.EqualTo(3));
            Assert.That(resumed.PlayerHp, Is.EqualTo(battle.PlayerHp));
            Assert.That(resumed.EnemyHp, Is.EqualTo(battle.EnemyHp));
            Assert.That(resumed.GetPartyMember(1).Hp, Is.EqualTo(battle.GetPartyMember(1).Hp));
            Assert.That(Snapshot(resumed).randomPosition, Is.EqualTo(checkpoint.randomPosition));
            Assert.That(File.ReadAllText(_path), Is.EqualTo(original), "Resuming must not rewrite or heal the checkpoint.");
            Assert.That(loaded.TryUseBattleItem(resumed, potion, 1, "form-heal", turn), Is.True, loaded.LastError);
            Assert.That(loaded.Progress.GetItemCount(ItemIds.VitalDraught), Is.Zero);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(original), "A retried item receipt must not consume another turn or item.");
        }

        [Test] public void IneligibleWildCheckpointFormReturnsFailureAndPreservesSave()
        {
            _map.Nodes[0].Level = 9;
            var session = Session();
            var catalog = new[] { _lead, _reserve, _enemy };
            Assert.That(session.VisitNode(_map, "wild", 0), Is.EqualTo(NodeVisitResult.Battle), session.LastError);
            Assert.That(session.TryBindEncounterCompanion(_lead.Id, _lead.Id, catalog), Is.True, session.LastError);
            session.CreateBattle(_lead.Id, catalog, 72);
            var saved = JsonUtility.FromJson<SessionSave>(File.ReadAllText(_path));
            saved.pendingItemBattle.state.enemyStage = 5;
            Assert.That(saved.pendingItemBattle.IsValid, Is.True, "Level/form compatibility needs the monster definition.");
            File.WriteAllText(_path, JsonUtility.ToJson(saved));
            string original = File.ReadAllText(_path);
            var loaded = new WorldSession(_path);
            Assert.That(loaded.TryResumeItemBattle(new[] { _map }, catalog, _lead.Id), Is.False);
            Assert.That(loaded.LastError, Does.Contain("form"));
            Assert.That(loaded.Encounter, Is.Null);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(original));
        }

        [Test] public void LegacyBattleCheckpointMapsPartyAndOpponentFormsWithoutReplayingATurn()
        {
            var session = Session();
            var catalog = new[] { _lead, _reserve, _enemy };
            Assert.That(session.VisitNode(_map, "wild", 0), Is.EqualTo(NodeVisitResult.Battle));
            Assert.That(session.TryBindEncounterCompanion(_lead.Id, _lead.Id, catalog), Is.True, session.LastError);
            var before = Snapshot(session.CreateBattle(_lead.Id, catalog, 72));
            var saved = JsonUtility.FromJson<SessionSave>(File.ReadAllText(_path));
            saved.version = 21;
            saved.monsterForms[0].stage = 4;
            saved.monsterForms[1].stage = 5;
            var snapshot = saved.pendingItemBattle.state;
            snapshot.playerStage = snapshot.playerParty[snapshot.activePlayerIndex].stage = 4;
            snapshot.playerParty[1].stage = 5;
            snapshot.enemyStage = 5;
            Assert.That(saved.pendingItemBattle.IsValid, Is.True);
            string original = JsonUtility.ToJson(saved);
            File.WriteAllText(_path, original);

            var loaded = new WorldSession(_path);
            Assert.That(loaded.TryResumeItemBattle(new[] { _map }, catalog, _lead.Id), Is.True, loaded.LastError);
            var resumed = loaded.CreateBattle(_lead.Id, catalog, 999);
            Assert.That(resumed.PlayerStage, Is.EqualTo(3));
            Assert.That(resumed.GetPartyMember(1).Stage, Is.EqualTo(3));
            Assert.That(resumed.EnemyStage, Is.EqualTo(3));
            Assert.That(resumed.PlayerHp, Is.EqualTo(before.player.hp));
            Assert.That(resumed.EnemyHp, Is.EqualTo(before.enemy.hp));
            Assert.That(Snapshot(resumed).randomPosition, Is.EqualTo(before.randomPosition));
            Assert.That(File.ReadAllText(_path), Is.EqualTo(original));
        }

        private WorldSession Session()
        {
            var saved = new SessionSave {
                version = WorldSession.CurrentSaveVersion, coins = 1000, skillSeed = 41,
                experienceCurve = GameBalance.Current.ExperienceCurve, activeMonsterId = _lead.Id,
                capturedMonsterIds = new[] { _reserve.Id }, equippedMonsterIds = new[] { _lead.Id, _reserve.Id },
                monsterExperience = new[] {
                    new ExperienceSave { monsterId = _lead.Id, experience = MonsterGrowth.ExperienceForLevel(90) },
                    new ExperienceSave { monsterId = _reserve.Id, experience = MonsterGrowth.ExperienceForLevel(90) } },
                monsterForms = new[] { new FormSave { monsterId = _lead.Id, stage = 1, level = 90 },
                    new FormSave { monsterId = _reserve.Id, stage = 3, level = 90 } },
                monsterHealth = new[] { new HealthSave { monsterId = _reserve.Id, hp = 20 } } };
            File.WriteAllText(_path, JsonUtility.ToJson(saved));
            return new WorldSession(_path);
        }

        [Serializable] private sealed class SessionSave
        {
            public int version, coins, skillSeed;
            public ExperienceCurveProfile experienceCurve;
            public string activeMonsterId;
            public string[] capturedMonsterIds, equippedMonsterIds;
            public ExperienceSave[] monsterExperience;
            public FormSave[] monsterForms;
            public HealthSave[] monsterHealth;
            public ItemBattleCheckpoint pendingItemBattle;
            public bool hasPendingItemBattle;
        }
        [Serializable] private sealed class ExperienceSave { public string monsterId; public int experience; }
        [Serializable] private sealed class FormSave { public string monsterId; public int stage, level; }
        [Serializable] private sealed class HealthSave { public string monsterId; public int hp; }
    }
}
