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
            yield return OpenWildBattle(Aevareth.Adventure.MapElement.Grass);var screen=SceneComponent<BattleScreen>();
            Assert.That(screen.State.Skills[3].Kind,Is.EqualTo(Aevareth.Adventure.SkillKind.Shield));
            var message=Resources.FindObjectsOfTypeAll<Text>().Single(t=>t.name=="BattleMessage"&&t.gameObject.scene==screen.gameObject.scene);
            Assert.That(message.gameObject.activeInHierarchy,Is.False,"Idle battle filler stays hidden.");yield return Click(FindButton("BattleMoveButton3"));
            Assert.That(message.gameObject.activeInHierarchy,Is.True,"Accepted turns must not hide the Gilded action/turn feedback.");
            yield return WaitForBattleAction();Assert.That(screen.State.IsOver,Is.False);Assert.That(message.gameObject.activeInHierarchy,Is.True);
            Assert.That(message.text,Is.EqualTo(screen.State.LastMessage));
        }
        [UnityTest] public IEnumerator GildedFieldHeaderSettingsPauseAndRestoreTheSavedFieldWithoutWrites()
        {
            _keyboard=InputSystem.AddDevice<Keyboard>();yield return LoadScene(MapPath);
            var owner=CurrentMapScreen();yield return Click(FindButton("WorldNode_"+WorldMaps()[0].Id));
            yield return WaitFor(()=>owner.IsFieldOpen&&!owner.IsSelectingWorld,"World entry must finish.");
            var field=SceneComponent<AdventureFieldView>();yield return new WaitForSecondsRealtime(.5f);
            var header=field.GetComponentInChildren<CelestialHeader>();Assert.That(header,Is.Not.Null);
            var launch=header.GetComponentsInChildren<Button>().Single(button=>button.name=="PresentationSettingsButton");
            string profile=File.ReadAllText(ProfilePath),world=File.ReadAllText(WorldPath);Vector2 hero=field.HeroMapPosition;
            yield return Click(launch);
            Assert.That(SceneComponent<CommerceHost>().IsOpen,Is.True);yield return null;
            Assert.That(owner.IsModalOpen&&field.IsOpen,Is.True);Assert.That(field.Scroll.enabled,Is.False);
            Vector2 camera=field.Scroll.content.anchoredPosition;float zoom=field.Scroll.content.localScale.x;
            yield return new WaitForSecondsRealtime(.35f);Assert.That(field.Scroll.content.anchoredPosition,Is.EqualTo(camera));Assert.That(field.Scroll.content.localScale.x,Is.EqualTo(zoom));
            yield return PressCollectionKey(Key.Escape);yield return null;Assert.That(owner.IsModalOpen,Is.False);Assert.That(field.IsOpen,Is.True);
            Assert.That(owner.IsWorldSelectionOpen,Is.False);Assert.That(field.Scroll.enabled,Is.True);
            Assert.That(EventSystem.current.currentSelectedGameObject.transform.IsChildOf(field.transform),Is.True);
            Assert.That(field.HeroMapPosition,Is.EqualTo(hero));Assert.That(File.ReadAllText(ProfilePath),Is.EqualTo(profile));Assert.That(File.ReadAllText(WorldPath),Is.EqualTo(world));
        }
        [UnityTest] public IEnumerator GildedLockedMarkersAndPooledUnknownCodexArtRemainConcealedWithoutWrites()
        {
            _keyboard=InputSystem.AddDevice<Keyboard>();yield return LoadScene(MapPath);var owner=CurrentMapScreen();string profile=File.ReadAllText(ProfilePath),world=File.ReadAllText(WorldPath);
            foreach(var node in owner.GetComponentsInChildren<WorldSelectionNodeView>(true))
            {
                var glyph=node.GetComponentsInChildren<Image>(true).Single(i=>i.name=="Gilded Realm Element");
                Assert.That(glyph.color,Is.EqualTo(AppRoot.Instance.World.IsWorldUnlocked(node.Map)?MapElementGraphic.ElementColor(node.Map.Element):Color.black));
            }
            yield return Click(FindButton("MonsterCodexButton"));var codex=SceneComponent<MonsterCodexView>();
            codex.SetFilter(string.Empty,-1,Aevareth.Adventure.CodexDiscovery.Undiscovered);yield return null;
            foreach(var card in codex.GetComponentsInChildren<MonsterCodexCard>())
            {var panel=card.GetComponent<MonsterCardPanel>();if(panel==null)panel=card.GetComponentInChildren<MonsterCardPanel>();Assert.That(panel.Portrait.sprite,Is.Not.Null);Assert.That(panel.Portrait.color,Is.EqualTo(Color.black));}
            codex.SetFilter(string.Empty,-1,Aevareth.Adventure.CodexDiscovery.Discovered);yield return null;
            codex.SetFilter(string.Empty,-1,Aevareth.Adventure.CodexDiscovery.Undiscovered);yield return null;
            foreach(var panel in codex.GetComponentsInChildren<MonsterCardPanel>())Assert.That(panel.Portrait.color,Is.EqualTo(Color.black));
            yield return PressCollectionKey(Key.Escape);yield return null;
            Assert.That(File.ReadAllText(ProfilePath),Is.EqualTo(profile));Assert.That(File.ReadAllText(WorldPath),Is.EqualTo(world));
        }
    }
}
