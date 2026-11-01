using System.Reflection;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class SkillProgressionCheckpointTests
    {
        private MonsterDefinition _monster;

        [SetUp] public void SetUp()
        {
            _monster = Object.Instantiate(AssetDatabase.LoadAssetAtPath<MonsterDefinition>(
                "Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/leafkit.asset"));
        }

        [TearDown] public void TearDown() => Object.DestroyImmediate(_monster);

        [TestCase(0)]
        [TestCase(5)]
        public void TrainerReserveRequiresOneToFourEquippedMoves(int count)
        {
            var stats = MonsterStats.For(_monster, 100);
            var battle = new BattleState(_monster, _monster, true, 17, 100, 100, stats.MaxHp, stats,
                enemySkillSeed: 99, enemyStats: stats);
            battle.ConfigurePlayerParty(new[] { new BattlePartyMember(_monster, 100, stats.MaxHp, stats, battle.Skills) });
            var moves = new BattleSkill[count];
            for (int i = 0; i < count; i++) moves[i] = SkillLearning.Progression(_monster)[i];
            Assert.Throws<System.ArgumentException>(() => battle.ConfigureTrainerTeam(new[] {
                new BattleEnemyMember(_monster, 100, stats, 99),
                new BattleEnemyMember(_monster, 100, stats, 100, skills: moves) }));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void LegacyCheckpointReplacesLockedMovesWithoutMutatingSavedData(bool party)
        {
            var battle = new BattleState(_monster, _monster, false, 17);
            if (party)
                battle.ConfigurePlayerParty(new[] { new BattlePartyMember(_monster, 1, battle.PlayerHp,
                    MonsterStats.For(_monster, 1), battle.Skills) });
            var capture = typeof(BattleState).GetMethod("CaptureSnapshot", BindingFlags.Instance | BindingFlags.NonPublic);
            var snapshot = (BattleSnapshot)capture.Invoke(battle, null);
            Assert.That(snapshot.IsValid, Is.True, "A single unlocked move is a valid checkpoint.");
            string locked = SkillLearning.Progression(_monster)[1].Id;
            var legacy = new[] { new BattleMoveSnapshot { id = locked, uses = 1, cooldown = 0 } };
            snapshot.playerMoves = legacy;
            snapshot.enemyMoves = new[] { new BattleMoveSnapshot { id = locked, uses = 1, cooldown = 0 } };
            if (party) snapshot.playerParty[0].moves = legacy;
            Assert.That(snapshot.IsValid, Is.True);

            BattleState restored;
            if (party)
                restored = (BattleState)typeof(BattleState).GetMethod("RestorePartySnapshot", BindingFlags.Static | BindingFlags.NonPublic)
                    .Invoke(null, new object[] { snapshot, _monster, new[] { _monster } });
            else
                restored = (BattleState)typeof(BattleState).GetMethod("RestoreSnapshot", BindingFlags.Static | BindingFlags.NonPublic)
                    .Invoke(null, new object[] { snapshot, _monster, _monster, MonsterStats.For(_monster, 1) });

            Assert.That(restored.Skills.Count, Is.EqualTo(1));
            Assert.That(restored.Skills[0].Id, Is.EqualTo(_monster.SkillProgression[0]));
            Assert.That(restored.EnemySkills.Count, Is.EqualTo(1));
            Assert.That(restored.EnemySkills[0].Id, Is.EqualTo(_monster.SkillProgression[0]));
            Assert.That(snapshot.playerMoves[0].id, Is.EqualTo(locked), "Reading the checkpoint must not rewrite it.");
        }
    }
}
