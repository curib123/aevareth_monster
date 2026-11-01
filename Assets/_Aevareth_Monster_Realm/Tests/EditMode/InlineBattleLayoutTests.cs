using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine.EventSystems;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class InlineBattleLayoutTests
    {
        private const string Root="Assets/_Aevareth_Monster_Realm/";
        [Test] public void FourEquippedCardsAreVisibleImmediatelyWithoutFightOrSkillsButtons()
        {
            var scene=EditorSceneManager.OpenPreviewScene(Root+"Scenes/Battle/Battle.unity");
            try
            {
                var buttons=scene.GetRootGameObjects().SelectMany(go=>go.GetComponentsInChildren<Button>(true)).ToArray();
                for(int i=0;i<4;i++) Assert.That(buttons.Single(b=>b.name=="BattleMoveButton"+i).gameObject.activeInHierarchy,Is.True);
                Assert.That(buttons.Any(b=>b.name=="BattleFightButton" || b.name=="BattleSkillButton"),Is.False);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
        [Test] public void CaptureRemainsReachableWhenTheLowerLeftSkillIsExhausted()
        {
            var scene = EditorSceneManager.OpenPreviewScene(Root + "Scenes/Battle/Battle.unity");
            try
            {
                var buttons = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<Button>(true)).ToArray();
                var panel = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<BattleSkillPanel>(true)).Single();
                var topLeft = buttons.Single(b => b.name == "BattleMoveButton0");
                var lowerLeft = buttons.Single(b => b.name == "BattleMoveButton2");
                var capture = buttons.Single(b => b.name == "BattleCaptureButton");
                var retreat = buttons.Single(b => b.name == "BattleRetreatButton");
                topLeft.interactable = true;
                lowerLeft.interactable = false;
                capture.interactable = true;
                retreat.interactable = true;
                typeof(BattleSkillPanel).GetMethod("ConfigureNavigation", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(panel, null);
                Assert.That(topLeft.navigation.selectOnDown, Is.SameAs(capture),
                    "An exhausted lower card must not make Capture unreachable.");
                Assert.That(capture.navigation.selectOnUp, Is.SameAs(topLeft));
                var items=buttons.Single(button=>button.name=="BattleItemsButton");
                Assert.That(retreat.navigation.selectOnLeft, Is.SameAs(items));
                Assert.That(items.navigation.selectOnLeft, Is.SameAs(capture));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test] public void UnsuccessfulCaptureRestoresFocusToCapture()
        {
            EventSystem previous = EventSystem.current;
            var eventObject = new GameObject("Battle Navigation EventSystem", typeof(EventSystem));
            var screenObject = new GameObject("Battle Screen", typeof(BattleScreen));
            var captureObject = new GameObject("Capture", typeof(RectTransform), typeof(CanvasRenderer),
                typeof(Image), typeof(Button));
            try
            {
                var events = eventObject.GetComponent<EventSystem>();
                // Ordinary MonoBehaviour lifecycles are not dispatched by EditMode tests.
                // EventSystem.current only accepts systems registered by OnEnable.
                if (!IsRegistered(events)) EventLifecycle(events, "OnEnable");
                EventSystem.current = events;
                var capture = captureObject.GetComponent<Button>();
                typeof(BattleScreen).GetField("_captureButton", BindingFlags.Instance | BindingFlags.NonPublic)
                    .SetValue(screenObject.GetComponent<BattleScreen>(), capture);
                typeof(BattleScreen).GetMethod("FocusActions", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(screenObject.GetComponent<BattleScreen>(), new object[] {
                        System.Enum.Parse(typeof(BattleScreen).GetNestedType("BattleAction", BindingFlags.NonPublic), "Capture") });
                Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(captureObject));
            }
            finally
            {
                var events = eventObject.GetComponent<EventSystem>();
                if (IsRegistered(events)) EventLifecycle(events, "OnDisable");
                if (previous != null && IsRegistered(previous)) EventSystem.current = previous;
                Object.DestroyImmediate(screenObject);
                Object.DestroyImmediate(captureObject);
                Object.DestroyImmediate(eventObject);
            }
        }

        private static bool IsRegistered(EventSystem system)
        {
            var registry = typeof(EventSystem).GetField("m_EventSystems", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(registry, Is.Not.Null);
            return ((IList<EventSystem>)registry.GetValue(null)).Contains(system);
        }

        private static void EventLifecycle(EventSystem system, string method)
        {
            var callback = typeof(EventSystem).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(callback, Is.Not.Null);
            callback.Invoke(system, null);
        }

        [TestCase("emberfall-peaks",304f,828f,764f,456f)]
        [TestCase("zephyr-heights",223f,873f,806f,464f)]
        [TestCase("stormforge-reach",440f,822f,610f,479f)]
        [TestCase("frostveil-expanse",287f,769f,731f,466f)]
        [TestCase("dawnspire-sanctuary",352f,872f,608f,395f)]
        [TestCase("umbral-hollow",274f,870f,637f,420f)]
        [TestCase("venomfen-marsh",323f,865f,650f,384f)]
        [TestCase("astral-reverie",303f,748f,666f,387f)]
        public void NewArenasUseTheirOwnPaintedCircleCenters(string world,float px,float py,float ex,float ey)
        {
            var scene=EditorSceneManager.OpenPreviewScene(Root+"Scenes/Battle/Battle.unity");
            try
            {
                var stage=scene.GetRootGameObjects().SelectMany(go=>go.GetComponentsInChildren<BattleStageLayout>(true)).Single();
                var map=AssetDatabase.LoadAssetAtPath<MapDefinition>(Root+"Data/Adventure/Maps/"+world+".asset");
                stage.Configure(map,map.EncounterPool[0],map.EncounterPool[0]);
                var images=stage.GetComponentsInChildren<Image>(true);
                Vector2 Convert(float x,float y)
                {
                    Vector2 size=map.BattleArt.rect.size;
                    float scale=Mathf.Max(1080/size.x,1920/size.y);
                    return (new Vector2(1080,1920)-size*scale)*.5f+new Vector2(x,size.y-y)*scale;
                }
                Assert.That(Vector2.Distance(images.Single(i=>i.name=="Player Back Art").rectTransform.anchoredPosition,Convert(px,py)),Is.LessThan(2f));
                Assert.That(Vector2.Distance(images.Single(i=>i.name=="Enemy Front Art").rectTransform.anchoredPosition,Convert(ex,ey)),Is.LessThan(2f));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
        [Test] public void MomentumBoostsHealthyOffenceWithoutDependingOnTheRetiredEnergyGate()
        {
            var player=ScriptableObject.CreateInstance<MonsterDefinition>(); var enemy=ScriptableObject.CreateInstance<MonsterDefinition>();
            try
            {
                player.Id=player.DisplayName="player"; enemy.Id=enemy.DisplayName="enemy";
                player.SkillProgression=enemy.SkillProgression=new[]{BattleSkills.ForElement(MapElement.Grass)[0].Id};
                player.MaxHp=enemy.MaxHp=1000; player.Attack=100; enemy.Attack=1; player.Defence=enemy.Defence=0;
                player.CritPercent=enemy.CritPercent=0;
                int normal=new BattleState(player,enemy,false,0).PreviewSkillDamage(0);
                player.Passive=PassiveKind.Momentum;
                int healthy=new BattleState(player,enemy,false,0).PreviewSkillDamage(0);
                int injured=new BattleState(player,enemy,false,0,1,1,500).PreviewSkillDamage(0);
                Assert.That(healthy,Is.GreaterThan(normal)); Assert.That(injured,Is.EqualTo(normal));
            }
            finally { Object.DestroyImmediate(player); Object.DestroyImmediate(enemy); }
        }
    }
}
