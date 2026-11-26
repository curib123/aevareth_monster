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
    public sealed class GuardianCompanionFormTests
    {
        private MonsterDefinition _guardian, _reserve, _enemy;
        private Texture2D _texture;
        private Sprite[] _stages;
        private string _directory, _path;

        [SetUp] public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "aevareth-guardian-forms-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory); _path = Path.Combine(_directory, "world.json");
            _texture = new Texture2D(5, 1);
            _stages = Enumerable.Range(0, 5).Select(index =>
                Sprite.Create(_texture, new Rect(index, 0, 1, 1), Vector2.one * .5f)).ToArray();
            _guardian = Guardian("guardian-form-test"); _reserve = Guardian("guardian-form-reserve");
            _enemy = Guardian("guardian-form-opponent");
            _enemy.Type = MonsterType.Common; _enemy.LockedEvolutionStage = 0;
            _enemy.MaxHp = 200; _enemy.Attack = 1;
        }

        [TearDown] public void TearDown()
        {
            Object.DestroyImmediate(_guardian); Object.DestroyImmediate(_reserve); Object.DestroyImmediate(_enemy);
            foreach (var stage in _stages) Object.DestroyImmediate(stage);
            Object.DestroyImmediate(_texture);
            if (Directory.Exists(_directory)) Directory.Delete(_directory, true);
        }

        private MonsterDefinition Guardian(string id)
        {
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            monster.Id = monster.DisplayName = id; monster.Type = MonsterType.AncientGuardian;
            monster.LockedEvolutionStage = 5; monster.MaxHp = 72; monster.Attack = 12;
            monster.Defence = 6; monster.CritPercent = 5;
            monster.EvolutionFront = monster.EvolutionBack = _stages;
            monster.Front = monster.Back = _stages[4];
            monster.BattlePresentation = Enumerable.Range(0, 5).Select(index => {
                var presentation = MonsterBattlePresentation.Grounded;
                presentation.CastPoint = new Vector2(.1f + .1f * index, .5f);
                return presentation;
            }).ToArray();
            monster.SkillProgression = BattleSkills.ForElement(monster.Element).Take(3).Select(skill => skill.Id).ToArray();
            monster.SkillUnlockLevels = new[] { 1, 5, 10 };
            return monster;
        }

        [TestCase(1, 1)] [TestCase(9, 1)] [TestCase(10, 2)] [TestCase(20, 3)]
        [TestCase(40, 4)] [TestCase(79, 4)] [TestCase(80, 4)] [TestCase(100, 4)]
        public void AnchoredGuardianGrowsAtNormalMilestonesWhileItsOpponentFormStaysFive(int level, int stage)
        {
            var session = Session(level);
            Assert.That(_guardian.GetCompanionEvolutionStage(level), Is.EqualTo(stage));
            Assert.That(session.Progress.GetMonsterStage(_guardian), Is.EqualTo(stage));
            Assert.That(_guardian.GetEvolutionStage(level), Is.EqualTo(5));
            Assert.That(_guardian.ResolveEvolutionStage(level), Is.EqualTo(5));
            Assert.That(_guardian.ResolveCompanionEvolutionStage(level, stage), Is.EqualTo(stage));
            Assert.That(new WorldSession(_path).Progress.GetMonsterStage(_guardian), Is.EqualTo(stage));
        }

        [Test] public void ExplicitCompanionArtworkUsesItsFormWithoutRelaxingGuardianEnemyValidation()
        {
            Assert.That(_guardian.GetFrontForStage(1), Is.SameAs(_stages[0]));
            Assert.That(_guardian.GetBackForStage(1), Is.SameAs(_stages[0]));
            Assert.That(_guardian.GetBattlePresentationForStage(1).CastPoint.x, Is.EqualTo(.1f));
            Assert.That(_guardian.GetFrontForLevel(1), Is.SameAs(_stages[4]));
            Assert.That(_guardian.HasEvolutionStage(1), Is.False);
            Assert.That(_guardian.HasCompanionEvolutionStage(1), Is.True);
            Assert.Throws<ArgumentOutOfRangeException>(() => _guardian.ResolveEvolutionStage(1, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new BattleState(_guardian, _reserve, true, 72, 1, 90, playerStage: 1, enemyStage: 1));
            _guardian.EvolutionFront = Array.Empty<Sprite>();
            Assert.That(_guardian.GetFrontForLevel(1), Is.SameAs(_stages[4]), "Legacy Front-only guardians keep their fallback.");
        }

        [Test] public void FirstFormGuardianUsesAuthoredLevelOneStatsAndStartingSkills()
        {
            var session = Session(1);
            var stats = session.Progress.GetMonsterStats(_guardian);
            Assert.That(stats.MaxHp, Is.EqualTo(72));
            Assert.That(stats.Offence, Is.EqualTo(12));
            Assert.That(stats.Defence, Is.EqualTo(6));
            Assert.That(stats.CriticalChance, Is.EqualTo(.05f).Within(.000001f));
            Assert.That(session.Progress.GetAllocation(_guardian.Id).Total, Is.Zero);
            Assert.That(session.Progress.GetFreeStatPoints(_guardian), Is.Zero);
            Assert.That(session.Progress.GetKnownSkillIds(_guardian), Is.EqualTo(new[] { _guardian.SkillProgression[0] }));
            var battle = new BattleState(_guardian, _enemy, false, 72, 1, 1, playerStage: 1);
            Assert.That(battle.PlayerStage, Is.EqualTo(1));
            Assert.That(battle.PlayerMaxHp, Is.EqualTo(stats.MaxHp));
            Assert.That(battle.PlayerAttack, Is.EqualTo(stats.Offence));
            Assert.That(battle.Skills.Select(skill => skill.Id), Is.EqualTo(session.Progress.GetKnownSkillIds(_guardian)));
        }

        [Test] public void LegacyUnanchoredGuardianRetainsItsFifthFormWithoutWritingOnRead()
        {
            var session = Session(1, anchored: false);
            string saved = File.ReadAllText(_path);
            Assert.That(session.Progress.GetMonsterStage(_guardian), Is.EqualTo(5));
            Assert.That(session.Progress.GetMonsterStage(_guardian, 10), Is.EqualTo(5));
            Assert.That(_guardian.ResolveCompanionEvolutionStage(1), Is.EqualTo(5));
            Assert.That(File.ReadAllText(_path), Is.EqualTo(saved));
            Assert.That(session.Save(), Is.True, session.LastError);
            Assert.That(new WorldSession(_path).Progress.GetMonsterStage(_guardian), Is.EqualTo(5));
        }

        [Test] public void GuardianPartyFormsSurviveSwitchingAndCheckpointRestore()
        {
            var battle = Party(false);
            Assert.That(battle.TrySwitchPlayer(1), Is.True);
            Assert.That(battle.PlayerStage, Is.EqualTo(2));
            var restored = Restore(JsonUtility.FromJson<BattleSnapshot>(JsonUtility.ToJson(Snapshot(battle))));
            Assert.That(restored.PlayerStage, Is.EqualTo(2));
            Assert.That(restored.GetPartyMember(0).Stage, Is.EqualTo(1));
            Assert.That(restored.PlayerHp, Is.EqualTo(battle.PlayerHp));
            Assert.That(restored.TrySwitchPlayer(0), Is.True);
            Assert.That(restored.PlayerStage, Is.EqualTo(1));
            Assert.That(restored.GetPartyMember(1).Stage, Is.EqualTo(2));
        }

        [TestCase(1)] [TestCase(2)] [TestCase(3)]
        public void LegacyGuardianBattleFormsStayFiveAcrossEveryCheckpointFormat(int version)
        {
            var battle = version == 3 ? Party(true) : new BattleState(_guardian, _enemy, false, 72, 1, 1);
            var snapshot = Snapshot(battle);
            snapshot.version = version; snapshot.formVersion = 0;
            snapshot.playerStage = snapshot.enemyStage = 0;
            if (snapshot.playerParty != null) foreach (var member in snapshot.playerParty) member.stage = 0;
            Assert.That(snapshot.IsValid, Is.True);
            var restored = Restore(JsonUtility.FromJson<BattleSnapshot>(JsonUtility.ToJson(snapshot)));
            Assert.That(restored.PlayerStage, Is.EqualTo(5));
            if (version == 3) Assert.That(restored.GetPartyMember(1).Stage, Is.EqualTo(5));
            Assert.That(Snapshot(restored).formVersion, Is.EqualTo(1));
        }

        [Test] public void UnsupportedExplicitGuardianCompanionFormRejectsTheCheckpoint()
        {
            var battle = new BattleState(_guardian, _enemy, false, 72, 1, 1, playerStage: 1);
            var snapshot = Snapshot(battle);
            snapshot.playerStage = 3;
            _guardian.EvolutionFront = new[] { _stages[0], _stages[1] };
            Assert.That(snapshot.IsValid, Is.True);
            var error = Assert.Throws<TargetInvocationException>(() => Restore(snapshot));
            Assert.That(error.InnerException, Is.InstanceOf<ArgumentOutOfRangeException>());
        }

        [Test] public void EarnedGuardianEvolutionReceiptRestoresAndAcknowledgesItsSecondForm()
        {
            var session = Session(10, pendingEvolution: true);
            var receipt = session.GetPendingProgression(new[] { _guardian }).Single();
            Assert.That(receipt.InitialStage, Is.EqualTo(1));
            Assert.That(receipt.FinalStage, Is.EqualTo(2));
            Assert.That(receipt.Evolutions.Select(step => step.Stage), Is.EqualTo(new[] { 2 }));
            Assert.That(receipt.BeforePortrait, Is.SameAs(_stages[0]));
            Assert.That(receipt.AfterPortrait, Is.SameAs(_stages[1]));
            int experience = session.Progress.GetMonsterExperience(_guardian.Id);
            Assert.That(session.TryCompleteEvolution(_guardian.Id, 2), Is.True, session.LastError);
            Assert.That(session.TryCompleteEvolution(_guardian.Id, 2), Is.True, session.LastError);
            var loaded = new WorldSession(_path);
            Assert.That(loaded.Progress.GetMonsterExperience(_guardian.Id), Is.EqualTo(experience));
            Assert.That(loaded.Progress.GetMonsterStage(_guardian), Is.EqualTo(2));
            Assert.That(loaded.GetPendingProgression(new[] { _guardian }), Is.Empty);
        }

        private WorldSession Session(int level, bool anchored = true, bool pendingEvolution = false)
        {
            int experience = MonsterGrowth.ExperienceForLevel(level);
            var saved = new SaveFixture {
                version = WorldSession.CurrentSaveVersion, experienceCurve = GameBalance.Current.ExperienceCurve,
                capturedMonsterIds = new[] { _guardian.Id },
                monsterExperience = new[] { new ExperienceFixture { monsterId = _guardian.Id, experience = experience } },
                monsterForms = anchored ? new[] { new FormFixture { monsterId = _guardian.Id, stage = 1, level = 1 } } : null,
                pendingProgression = pendingEvolution ? new[] { new PendingFixture {
                    monsterId = _guardian.Id, beforeExperience = experience - 1, afterExperience = experience,
                    evolutionStages = new[] { 2 } } } : null };
            File.WriteAllText(_path, JsonUtility.ToJson(saved));
            return new WorldSession(_path);
        }

        private BattleState Party(bool legacy)
        {
            int firstStage = legacy ? 0 : 1, reserveStage = legacy ? 0 : 2;
            var battle = new BattleState(_guardian, _enemy, false, 72, 1, 1, playerStage: firstStage);
            var first = MonsterStats.For(_guardian, 1); var reserve = MonsterStats.For(_reserve, 10);
            battle.ConfigurePlayerParty(new[] {
                new BattlePartyMember(_guardian, 1, first.MaxHp, first, battle.Skills, stage: firstStage),
                new BattlePartyMember(_reserve, 10, reserve.MaxHp, reserve, null, stage: reserveStage) });
            return battle;
        }

        private static BattleSnapshot Snapshot(BattleState battle) =>
            (BattleSnapshot)typeof(BattleState).GetMethod("CaptureSnapshot", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(battle, null);

        private BattleState Restore(BattleSnapshot snapshot)
        {
            string method = snapshot.version == 3 ? "RestorePartySnapshot" : "RestoreSnapshot";
            object[] args = snapshot.version == 3
                ? new object[] { snapshot, _enemy, new[] { _guardian, _reserve, _enemy } }
                : new object[] { snapshot, _guardian, _enemy, MonsterStats.For(_guardian, snapshot.playerLevel) };
            return (BattleState)typeof(BattleState).GetMethod(method, BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, args);
        }

        [Serializable] private sealed class SaveFixture
        {
            public int version;
            public string[] capturedMonsterIds;
            public ExperienceCurveProfile experienceCurve;
            public ExperienceFixture[] monsterExperience;
            public FormFixture[] monsterForms;
            public PendingFixture[] pendingProgression;
        }
        [Serializable] private sealed class ExperienceFixture { public string monsterId; public int experience; }
        [Serializable] private sealed class FormFixture { public string monsterId; public int stage, level; }
        [Serializable] private sealed class PendingFixture
        {
            public string monsterId;
            public int beforeExperience, afterExperience;
            public int[] evolutionStages;
            public SkillUnlockFixture[] skillUnlocks = Array.Empty<SkillUnlockFixture>();
        }
        [Serializable] private sealed class SkillUnlockFixture { public string skillId; public int slot; public bool revealed; }
    }
}
