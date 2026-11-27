using System.Collections;
using System.Linq;
using System.Reflection;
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
        public IEnumerator MonsterEnergyUsesLiveActivationMarkersItemReplacementAndDisableCleanup()
        {
            yield return OpenAuthoredSkillBattle("flampio", "fire-kiln-heart", 100, additionalSkills: new[] { "fire-cinder-brand", "fire-flarecaster-salvo", "fire-pyreclaw-swipe" });
            var screen = CurrentBattleScreen(); var battle = screen.State;
            var statuses = screen.GetComponent<SkillStatusController>();
            int slot = Enumerable.Range(0, battle.Skills.Count).Single(i => battle.Skills[i].Id == "fire-kiln-heart");
            int uses = battle.GetSkillUses(slot);
            yield return Click(FindButton("BattleMoveButton" + slot));
            Assert.That(statuses.Find(false, StatusKind.Empower), Is.Null, "Wait for the existing impact marker.");
            yield return WaitFor(() => statuses.Find(false, StatusKind.Empower) != null, "Kiln Heart activation marker");
            var buff = statuses.Find(false, StatusKind.Empower);
            Assert.That(buff.Energy.StyleId, Is.EqualTo("fire-kiln-heart"));
            yield return WaitForBattleAction(); yield return null;
            Assert.That(buff.Energy.Rim.enabled, Is.True); Assert.That(battle.GetSkillUses(slot), Is.EqualTo(uses - 1));
            Assert.That(buff.RemainingHits, Is.EqualTo(battle.GetStatusHits(false, StatusKind.Empower)));

            var cinematic = screen.GetComponent<BattleCinematicPlayer>(); cinematic.ReducedMotion = true;
            yield return null; yield return null;
            Assert.That(buff.Energy.Particles.particleCount, Is.Zero);
            Assert.That(buff.Energy.Rim.enabled, Is.True);
            cinematic.ReducedMotion = false;

            var item = CommerceCatalog.Load().FindItem(ItemIds.AegisTonic);
            typeof(WorldProgress).GetMethod("GrantRewardItem", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(AppRoot.Instance.World.Progress, new object[] { item.Id, 1 });
            var temporary = (MonsterEnergyVfx)typeof(BattleScreen).GetField("_playerItemEnergy", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(screen);
            int turn = battle.TurnNumber;
            Assert.That(screen.TryUseItem(item), Is.True);
            yield return WaitFor(() => temporary.StyleId == item.Id, "Item effect buildup");
            Assert.That(statuses.Find(false, StatusKind.Empower), Is.Not.Null);
            yield return WaitFor(() => statuses.Find(false, StatusKind.None) != null, "Item shield activation");
            Assert.That(statuses.Find(false, StatusKind.Empower), Is.Null);
            Assert.That(statuses.Find(false, StatusKind.None).Energy.StyleId, Is.EqualTo(item.Id));
            yield return WaitForBattleAction(); yield return null;
            Assert.That(battle.TurnNumber, Is.EqualTo(turn + 1));
            Assert.That(temporary.Rim.enabled || temporary.Aura.enabled, Is.False);
            Assert.That(temporary.Particles.particleCount, Is.Zero);
            Assert.That(statuses.ActiveCount, Is.EqualTo(1));
            var replacingItem = CommerceCatalog.Load().FindItem(ItemIds.EmpowerTonic);
            typeof(WorldProgress).GetMethod("GrantRewardItem", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(AppRoot.Instance.World.Progress, new object[] { replacingItem.Id, 1 });
            Assert.That(screen.TryUseItem(replacingItem), Is.True);
            screen.enabled = false; yield return null;
            Assert.That(statuses.ActiveCount, Is.Zero);
            Assert.That(screen.GetComponentsInChildren<MonsterEnergyVfx>(true).All(v => !v.Rim.enabled && !v.Aura.enabled && v.Particles.particleCount == 0), Is.True);
            screen.enabled = true; yield return null;
            Assert.That(statuses.Find(false, StatusKind.Empower).Energy.StyleId, Is.EqualTo(replacingItem.Id),
                "An accepted item interrupted during buildup must resume its actual status and presentation identity.");
        }
    }
}
