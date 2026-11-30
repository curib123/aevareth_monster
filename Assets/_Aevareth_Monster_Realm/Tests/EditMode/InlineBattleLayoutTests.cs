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

        [Test] public void BattleVisibleBoundsLookupKeepsFirstValidEntryAndRebuildsOnConfigure()
        {
            var host = new GameObject("Battle bounds fixture", typeof(BattleStageLayout));
            var texture = new Texture2D(8, 8);
            var sprite = Sprite.Create(texture, new Rect(0, 0, 8, 8), Vector2.one * .5f);
            try
            {
                var layout = host.GetComponent<BattleStageLayout>();
                var method = typeof(BattleStageLayout).GetMethod("VisibleRect", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(method, Is.Not.Null);
                var first = new Rect(.1f, .1f, .7f, .7f);
                var next = new Rect(.2f, .2f, .5f, .5f);
                layout.ConfigureSpriteBounds(new[] { sprite, sprite }, new[] { new Rect(0f, 0f, 0f, 1f), first });
                Assert.That((Rect)method.Invoke(layout, new object[] { sprite }), Is.EqualTo(first));
                Assert.That((Rect)method.Invoke(layout, new object[] { sprite }), Is.EqualTo(first));

                layout.ConfigureSpriteBounds(new[] { sprite }, new[] { next });
                Assert.That((Rect)method.Invoke(layout, new object[] { sprite }), Is.EqualTo(next));
            }
            finally
            {
                Object.DestroyImmediate(sprite);
                Object.DestroyImmediate(texture);
                Object.DestroyImmediate(host);
            }
        }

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
        [TestCase(false)]
        [TestCase(true)]
        public void CaptureRemainsReachableWhenTheLowerLeftSkillIsExhausted(bool lowerRightAvailable)
        {
            var scene = EditorSceneManager.OpenPreviewScene(Root + "Scenes/Battle/Battle.unity");
            try
            {
                var buttons = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<Button>(true)).ToArray();
                var panel = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<BattleSkillPanel>(true)).Single();
                var topLeft = buttons.Single(b => b.name == "BattleMoveButton0");
                var lowerLeft = buttons.Single(b => b.name == "BattleMoveButton2");
                var lowerRight = buttons.Single(b => b.name == "BattleMoveButton3");
                var items = buttons.Single(b => b.name == "BattleItemsButton");
                var swap = buttons.Single(b => b.name == "BattleSwitchButton");
                var retreat = buttons.Single(b => b.name == "BattleRetreatButton");
                topLeft.interactable = true;
                lowerLeft.interactable = false;
                lowerRight.interactable = lowerRightAvailable;
                items.interactable = true;
                swap.interactable = true;
                retreat.interactable = true;
                typeof(BattleSkillPanel).GetMethod("ConfigureNavigation", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(panel, null);
                Assert.That(topLeft.navigation.selectOnDown, Is.SameAs(items),
                    "An exhausted lower card must not make Items unreachable.");
                Assert.That(items.navigation.selectOnUp, Is.SameAs(lowerRightAvailable ? lowerRight : topLeft));
                Assert.That(items.navigation.selectOnRight, Is.SameAs(swap));
                Assert.That(swap.navigation.selectOnRight, Is.SameAs(retreat));
                Assert.That(retreat.navigation.selectOnLeft, Is.SameAs(swap));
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

        [TestCase("verdant-reach")]
        [TestCase("tideglass-coast")]
        [TestCase("emberfall-peaks")]
        [TestCase("zephyr-heights")]
        [TestCase("stormforge-reach")]
        [TestCase("frostveil-expanse")]
        [TestCase("dawnspire-sanctuary")]
        [TestCase("umbral-hollow")]
        [TestCase("venomfen-marsh")]
        [TestCase("astral-reverie")]
        public void LegacyArenaCoordinatesRemainAvailableForMonstersAndShadows(string world)
        {
            var scene=EditorSceneManager.OpenPreviewScene(Root+"Scenes/Battle/Battle.unity");
            try
            {
                var stage=scene.GetRootGameObjects().SelectMany(go=>go.GetComponentsInChildren<BattleStageLayout>(true)).Single();
                var map=AssetDatabase.LoadAssetAtPath<MapDefinition>(Root+"Data/Adventure/Maps/"+world+".asset");
                Assert.That(map,Is.Not.Null,world);
                Assert.That(map.BattleArt,Is.Not.Null,world+" must retain its authored background reference.");
                Assert.That(map.EncounterPool,Is.Not.Empty,world);
                var anchors=new SerializedObject(stage).FindProperty("_elementGroundAnchors");
                Assert.That(anchors,Is.Not.Null,"The saved stage must expose editable ground contacts.");
                var matches=Enumerable.Range(0,anchors.arraySize)
                    .Select(anchors.GetArrayElementAtIndex)
                    .Where(item=>item.FindPropertyRelative("Element").enumValueIndex==(int)map.Element).ToArray();
                Assert.That(matches.Length,Is.EqualTo(1),world+" needs one saved contact pair for its element.");
                Vector2 playerGround=matches[0].FindPropertyRelative("Player").vector2Value;
                Vector2 enemyGround=matches[0].FindPropertyRelative("Enemy").vector2Value;
                Assert.That(playerGround.x,Is.InRange(0f,1080f)); Assert.That(playerGround.y,Is.InRange(0f,1920f));
                Assert.That(enemyGround.x,Is.InRange(0f,1080f)); Assert.That(enemyGround.y,Is.InRange(0f,1920f));
                Assert.That(enemyGround.y,Is.GreaterThan(playerGround.y),world+" must place the enemy farther into the scene.");
                // Exercise raw arena-coordinate compatibility independently of the current painted projection.
                var legacy=new SerializedObject(stage);
                legacy.FindProperty("_referenceComposition").boolValue=false;
                var legacyAnchors=legacy.FindProperty("_elementGroundAnchors");
                for(int i=0;i<legacyAnchors.arraySize;i++)
                    legacyAnchors.GetArrayElementAtIndex(i).FindPropertyRelative("PaintingContacts").boolValue=false;
                legacy.ApplyModifiedPropertiesWithoutUndo();
                stage.Configure(map,map.EncounterPool[0],map.EncounterPool[0]);
                var images=stage.GetComponentsInChildren<Image>(true);
                var player=images.Single(i=>i.name=="Player Back Art");
                var enemy=images.Single(i=>i.name=="Enemy Front Art");
                Assert.That(player.sprite,Is.Not.Null,world); Assert.That(enemy.sprite,Is.Not.Null,world);
                Assert.That(player.rectTransform.anchoredPosition,Is.EqualTo(playerGround),world);
                Assert.That(enemy.rectTransform.anchoredPosition,Is.EqualTo(enemyGround),world);
                var rects=stage.GetComponentsInChildren<RectTransform>(true);
                var playerShadow=rects.Single(r=>r.name=="Player Contact Shadow");
                var enemyShadow=rects.Single(r=>r.name=="Enemy Contact Shadow");
                Assert.That(playerShadow.gameObject.activeSelf,Is.True,world);
                Assert.That(enemyShadow.gameObject.activeSelf,Is.True,world);
                Assert.That(playerShadow.anchoredPosition,Is.EqualTo(playerGround),world);
                Assert.That(enemyShadow.anchoredPosition,Is.EqualTo(enemyGround),world);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
        [Test] public void EnemySilhouetteGrowsAndPlayerSilhouetteShrinksRelativeToTheUnscaledFit()
        {
            var scene = EditorSceneManager.OpenPreviewScene(Root + "Scenes/Battle/Battle.unity");
            try
            {
                var stage = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<BattleStageLayout>(true)).Single();
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/verdant-reach.asset");
                var monster = map.EncounterPool[0];
                var serialized = new SerializedObject(stage);
                serialized.FindProperty("_referenceComposition").boolValue = false;
                var enemyMultiplier = serialized.FindProperty("_enemySizeMultiplier");
                var playerMultiplier = serialized.FindProperty("_playerSizeMultiplier");
                var images = stage.GetComponentsInChildren<Image>(true);
                var enemyArt = images.Single(i => i.name == "Enemy Front Art");
                var playerArt = images.Single(i => i.name == "Player Back Art");

                enemyMultiplier.floatValue = 1f; playerMultiplier.floatValue = 1f;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                stage.Configure(map, monster, monster);
                Vector2 baselineEnemy = enemyArt.rectTransform.sizeDelta, baselinePlayer = playerArt.rectTransform.sizeDelta;

                enemyMultiplier.floatValue = 1.3f; playerMultiplier.floatValue = .9f;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                stage.Configure(map, monster, monster);
                Vector2 tunedEnemy = enemyArt.rectTransform.sizeDelta, tunedPlayer = playerArt.rectTransform.sizeDelta;

                Assert.That(tunedEnemy.x, Is.EqualTo(baselineEnemy.x * 1.3f).Within(.01f));
                Assert.That(tunedEnemy.y, Is.EqualTo(baselineEnemy.y * 1.3f).Within(.01f));
                Assert.That(tunedPlayer.x, Is.EqualTo(baselinePlayer.x * .9f).Within(.01f));
                Assert.That(tunedPlayer.y, Is.EqualTo(baselinePlayer.y * .9f).Within(.01f));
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
