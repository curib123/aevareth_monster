using System.Collections;
using System.IO;
using System.Linq;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        [UnityTest] public IEnumerator GildedBattleFeedbackRemainsVisibleDuringAndAfterAnAcceptedTurn()
        {
            yield return OpenAuthoredSkillBattle("mosshellet", "grass-root-aegis", 40);
            var screen=SceneComponent<BattleScreen>();
            Assert.That(screen.State.Skills[0].Kind,Is.EqualTo(Aevareth.Adventure.SkillKind.Shield));
            var message=Resources.FindObjectsOfTypeAll<Text>().Single(t=>t.name=="BattleMessage"&&t.gameObject.scene==screen.gameObject.scene);
            var shield = NativeField<MonsterHealthPanel>(screen, "_playerHealthPanel").StatusIndicators.Shield;
            var effects = screen.GetComponent<SkillStatusController>();
            Assert.That(message.gameObject.activeInHierarchy, Is.False);
            Assert.That(shield.VisibleCount, Is.Zero, "An idle fighter has no shield status.");
            yield return Click(FindButton("BattleMoveButton0"));
            yield return WaitFor(() => screen.State.TurnNumber == 1, "The shield commits at its authored contact.");
            yield return WaitFor(() => shield.VisibleCount > 0, "The shield must be visible at its confirmed activation.");
            Assert.That(screen.IsPresentingAction, Is.True);
            Assert.That(shield.VisibleCount, Is.EqualTo(effects.Find(false, Aevareth.Adventure.StatusKind.None).RemainingHits));
            yield return WaitForBattleAction();
            Assert.That(screen.State.IsOver, Is.False);
            Assert.That(shield.VisibleCount, Is.EqualTo(screen.State.PlayerShieldHits));
            Assert.That(effects.Find(false, Aevareth.Adventure.StatusKind.None).ShieldHp, Is.EqualTo(screen.State.PlayerShield));
        }
        [UnityTest] public IEnumerator GildedLockedMarkersAndPooledUnknownCodexArtRemainConcealedWithoutWrites()
        {
            _keyboard=InputSystem.AddDevice<Keyboard>();yield return LoadScene(MapPath);var owner=CurrentMapScreen();string profile=File.ReadAllText(ProfilePath),world=File.ReadAllText(WorldPath);
            foreach(var node in owner.GetComponentsInChildren<WorldSelectionNodeView>(true))
            {
                var glyph=node.GetComponentsInChildren<Image>(true).Single(i=>i.name=="Gilded Realm Element");
                bool unlocked = AppRoot.Instance.World.IsWorldUnlocked(node.Map);
                var lockMark = NativeField<GameObject>(node, "_gildedLock");
                Assert.That(lockMark.activeSelf, Is.EqualTo(!unlocked));
                Color locked = NativeField<bool>(node, "_artworkMarker") ? new Color(.61f, .68f, .74f) : Color.black;
                Assert.That(glyph.color, Is.EqualTo(unlocked ? MapElementGraphic.ElementColor(node.Map.Element) : locked));
            }
            yield return Click(FindButton("MonsterCodexButton"));var codex=SceneComponent<MonsterCodexView>();
            codex.SetFilter(string.Empty,-1,Aevareth.Adventure.CodexDiscovery.Undiscovered);yield return null;
            foreach(var card in codex.GetComponentsInChildren<MonsterCodexCard>())
            {var panel=card.GetComponent<MonsterCardPanel>();if(panel==null)panel=card.GetComponentInChildren<MonsterCardPanel>();Assert.That(panel.Portrait.sprite,Is.Not.Null);Assert.That(panel.Portrait.color,Is.EqualTo(Color.black));}
            codex.SetFilter(string.Empty,-1,Aevareth.Adventure.CodexDiscovery.Discovered);yield return null;
            codex.SetFilter(string.Empty,-1,Aevareth.Adventure.CodexDiscovery.Undiscovered);yield return null;
            foreach(var panel in codex.GetComponentsInChildren<MonsterCardPanel>())Assert.That(panel.Portrait.color,Is.EqualTo(Color.black));
            yield return PressCollectionKey(Key.Escape);
            yield return WaitFor(() => !codex.IsOpen, "Escape must finish closing the collection.");
            Assert.That(File.ReadAllText(ProfilePath),Is.EqualTo(profile));Assert.That(File.ReadAllText(WorldPath),Is.EqualTo(world));
        }
    }
}
