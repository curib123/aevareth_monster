using System.Collections;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        [UnityTest]
        public IEnumerator PublishedAttackAppliesItsPassiveAndPersistsThroughSaveReload()
        {
            const string id = "fire-cinder-brand";
            yield return OpenAuthoredSkillBattle("flampio", id, 100, battleSeed: 1);
            var screen = CurrentBattleScreen();
            var battle = screen.State;
            var skill = BattleSkills.Find(id);
            int slot = Enumerable.Range(0, battle.Skills.Count).Single(i => battle.Skills[i].Id == id);
            var cinematic = SceneComponent<BattleCinematicPlayer>();
            var cast = cinematic.Catalog.Find(id);
            Assert.That(cast, Is.Not.Null);
            Assert.That(cast.AuthoredSequence, Is.Not.Null, "Cinder Brand uses its published attack presentation.");
            var caster = FindImage("Player Back Art");
            var target = FindImage("Enemy Front Art");
            Vector2 casterHome = caster.rectTransform.anchoredPosition, targetHome = target.rectTransform.anchoredPosition;
            SetBuffIndicatorFixtureDamage(battle, false);
            SetBuffIndicatorFixtureDamage(battle, true);
            SetShieldFixtureEnemyMove(battle, BattleSkills.Find("grass-leaf-dart"));
            int turn = battle.TurnNumber, uses = battle.GetSkillUses(slot);
            yield return Click(FindButton("BattleMoveButton" + slot));
            yield return WaitForBattleAction();
            Assert.That(battle.TurnNumber, Is.EqualTo(turn + 1));
            Assert.That(battle.GetSkillUses(slot), Is.EqualTo(uses - 1));
            Assert.That(battle.GetStatusHits(false, StatusKind.Empower), Is.EqualTo(skill.DurationHits));
            var status = screen.GetComponent<SkillStatusController>().Find(false, StatusKind.Empower);
            Assert.That(status, Is.Not.Null, "The confirmed ability presents its actual gameplay status.");
            Assert.That(status.SourceSkillId, Is.EqualTo(id));
            Assert.That(status.Energy, Is.Null);
            Assert.That(battle.LastPlayerDamage, Is.Positive);
            var panel = screen.GetComponentsInChildren<MonsterHealthPanel>(true)
                .Single(view => view.name == "Player Health Panel");
            Assert.That(panel.StatusIndicators.Buff.VisibleCount, Is.EqualTo(skill.DurationHits));
            Assert.That(panel.StatusIndicators.Buff.UnitSprite.name, Does.Contain("stat_attack"));
            Assert.That(Vector2.Distance(caster.rectTransform.anchoredPosition, casterHome), Is.LessThan(.1f));
            Assert.That(Vector2.Distance(target.rectTransform.anchoredPosition, targetHome), Is.LessThan(.1f));

            string saved = File.ReadAllText(WorldPath);
            var loaded = new WorldSession(WorldPath);
            Assert.That(loaded.LastError, Is.Empty);
            Assert.That(loaded.HasPendingBattle, Is.True);
            var monsters = NativeField<MonsterDefinition[]>(screen, "_monsters");
            string starterId = AppRoot.Instance.Profile.StarterId;
            Assert.That(loaded.TryResumeItemBattle(new[] { screen.MusicEncounter.Map }, monsters, starterId),
                Is.True, loaded.LastError);
            var restored = loaded.CreateBattle(starterId, monsters, 0);
            int restoredSlot = Enumerable.Range(0, restored.Skills.Count).Single(i => restored.Skills[i].Id == id);
            Assert.That(restored.GetSkillUses(restoredSlot), Is.EqualTo(uses - 1));
            Assert.That(restored.GetStatusHits(false, StatusKind.Empower), Is.EqualTo(skill.DurationHits));
            Assert.That(restored.PlayerAttack, Is.EqualTo(battle.PlayerAttack));
            Assert.That(restored.TurnNumber, Is.EqualTo(turn + 1));
            Assert.That(File.ReadAllText(WorldPath), Is.EqualTo(saved), "Resuming never rewrites the save.");
        }
    }
}
