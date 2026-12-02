using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class MonsterRestHomeTests
    {
        private SceneSetup[] _previous;
        private Canvas _canvas;
        [SetUp] public void SetUp()
        {
            _previous = EditorSceneManager.GetSceneManagerSetup();
            var scene = EditorSceneManager.OpenScene("Assets/_Aevareth_Monster_Realm/Scenes/Home/Home.unity");
            _canvas = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Canvas>()).Single();
        }
        [TearDown] public void TearDown()
        {
            if (_previous.Any(scene => scene.isLoaded && scene.isActive && !string.IsNullOrEmpty(scene.path))) EditorSceneManager.RestoreSceneManagerSetup(_previous);
            else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        }
        [Test] public void RecoverySkillReadoutsAndItemArtworkHaveSavedBindings()
        {
            var view = _canvas.GetComponentInChildren<MonsterCodexView>(true);
            var details = new SerializedObject(view);
            Assert.That(details.FindProperty("_recoverySkills").objectReferenceValue, Is.Not.Null);
            Assert.That(details.FindProperty("_recoveryTime").objectReferenceValue, Is.Not.Null);
            foreach (var inventory in _canvas.GetComponentsInChildren<InventoryShopView>(true))
            {
                var data = new SerializedObject(inventory);
                var template = data.FindProperty("_targetTemplate").objectReferenceValue as Button;
                Assert.That(template.transform.Find("Target Artwork")?.GetComponent<Image>(), Is.Not.Null);
            }
            var collection = _canvas.GetComponentInChildren<MonsterRestCollection>(true);
            var card = new SerializedObject(collection).FindProperty("_template").objectReferenceValue as MonsterRestCard;
            Assert.That(new SerializedObject(card).FindProperty("_skillCharges").objectReferenceValue, Is.Not.Null);
        }

        [Test] public void HomeProvidesHorizontalMonsterCollectionWithoutFarmNavigation()
        {
            var collection = _canvas.GetComponentsInChildren<ScrollRect>(true).FirstOrDefault(item => item.name == "Monster Collection");
            Assert.That(collection, Is.Not.Null, "Home must show the sleep and recovery collection directly.");
            Assert.That(collection.horizontal && !collection.vertical, Is.True);
            Assert.That(collection.viewport.GetComponent<RectMask2D>(), Is.Not.Null);
            Assert.That(_canvas.GetComponentsInChildren<Button>(true).Any(button => button.name == "SanctuaryButton" && button.gameObject.activeInHierarchy), Is.False);
            Assert.That(_canvas.GetComponent<SanctuaryScreen>(), Is.Null, "Retired farm actions must not be reachable from Home.");
            Assert.That(_canvas.GetComponentsInChildren<CompanionCollectionView>(true).Length, Is.EqualTo(1), "Selection and training remain available.");
        }

        [Test] public void SleepEffectIsAuthoredOnTheMainMonsterPortraitWithoutBlockingTaps()
        {
            var hub = _canvas.GetComponent<HomeHubScreen>();
            var fields = new SerializedObject(hub);
            var hero = (Image)fields.FindProperty("_hero").objectReferenceValue;
            var zzz = (Text)fields.FindProperty("_heroSleepZzz").objectReferenceValue;
            Assert.That(zzz, Is.Not.Null);
            Assert.That(zzz.transform.IsChildOf(hero.transform), Is.True);
            Assert.That(zzz.raycastTarget, Is.False);
            // The anchor follows the visible head; three authored, staggered Z glyphs inside it replace its own text.
            var fx = (SleepRecoveryFx)fields.FindProperty("_heroFx").objectReferenceValue;
            Assert.That(fx, Is.Not.Null, "The hero's sleep overlay is authored.");
            var glyphs = new SerializedObject(fx).FindProperty("_zs");
            Assert.That(glyphs.arraySize, Is.EqualTo(3));
            for (int i = 0; i < glyphs.arraySize; i++)
            {
                var glyph = (Text)glyphs.GetArrayElementAtIndex(i).objectReferenceValue;
                Assert.That(glyph, Is.Not.Null);
                Assert.That(glyph.transform.parent, Is.SameAs(zzz.transform), "Each Z rises from the head anchor.");
                Assert.That(glyph.text.ToUpperInvariant(), Is.EqualTo("Z"));
                Assert.That(glyph.raycastTarget, Is.False);
            }
            Assert.That(zzz.text, Is.Empty, "The anchor's single-line glyphs retire in favour of the staggered Z's.");
        }

        [Test] public void HomeAndRestCardHaveFramingBoundsForEveryBackFacingForm()
        {
            var hub = _canvas.GetComponent<HomeHubScreen>();
            var catalog = new SerializedObject(_canvas.GetComponent<HomeScreen>()).FindProperty("_monsterCatalog");
            var expected = new HashSet<Sprite>();
            for (int i = 0; i < catalog.arraySize; i++)
            {
                var monster = (MonsterDefinition)catalog.GetArrayElementAtIndex(i).objectReferenceValue;
                if (monster.Back != null) expected.Add(monster.Back);
                foreach (var back in monster.EvolutionBack) if (back != null) expected.Add(back);
            }
            Assert.That(expected.Count, Is.GreaterThan(0));
            var card = _canvas.GetComponentsInChildren<MonsterRestCard>(true).First();
            var panel = (MonsterCardPanel)new SerializedObject(card).FindProperty("_panel").objectReferenceValue;
            var owners = new List<UnityEngine.Object> { hub, panel };
            owners.AddRange(_canvas.GetComponentsInChildren<SanctuaryScreen>(true));
            var theme = CommerceUiTheme.Load();
            var sizing = MonsterStageSizing.Load();
            Assert.That(theme, Is.Not.Null);
            Assert.That(sizing, Is.Not.Null);
            foreach (var owner in owners)
            {
                var fields = new SerializedObject(owner);
                var sprites = fields.FindProperty("_sprites");
                var bounds = fields.FindProperty("_visibleRects");
                Assert.That(bounds.arraySize, Is.EqualTo(sprites.arraySize));
                var authored = new Dictionary<Sprite, Rect>();
                for (int i = 0; i < sprites.arraySize; i++)
                {
                    var sprite = sprites.GetArrayElementAtIndex(i).objectReferenceValue as Sprite;
                    if (sprite != null) authored[sprite] = bounds.GetArrayElementAtIndex(i).rectValue;
                }
                foreach (var sprite in expected)
                {
                    string context = owner.name + ": " + AssetDatabase.GetAssetPath(sprite);
                    if (!authored.TryGetValue(sprite, out Rect rect))
                    {
                        Assert.That(sizing.TryGetForm(sprite, out _), Is.True, context);
                        Assert.That(theme.TryVisibleBounds(sprite, out rect), Is.True, context);
                    }
                    Assert.That(rect.width, Is.GreaterThan(0), context);
                    Assert.That(rect.height, Is.GreaterThan(0), context);
                }
            }
        }

        [Test] public void HomeSleepAnchorAndRevealUseTheSameFramingAsThePortrait()
        {
            var hub = _canvas.GetComponent<HomeHubScreen>();
            var fields = new SerializedObject(hub);
            var hero = (Image)fields.FindProperty("_hero").objectReferenceValue;
            var text = (Text)fields.FindProperty("_heroSleepZzz").objectReferenceValue;
            var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(
                "Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/bloomhart.asset");
            hero.sprite = monster.EvolutionBack.Last();
            Assert.That(hero.sprite, Is.Not.Null);
            var full = new Rect(0, 0, 1, 1);
            Rect visible = MonsterStageSizing.Load().VisibleBounds(hero.sprite, full);
            Assert.That(visible, Is.Not.EqualTo(full));
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(HomeHubScreen).GetMethod("ApplyHeroLayout", flags).Invoke(hub, null);
            Vector2 head = new Vector2(Mathf.Clamp01(visible.xMax), Mathf.Clamp01(visible.yMax));
            Assert.That(text.rectTransform.anchorMin, Is.EqualTo(head));
            Assert.That(text.rectTransform.anchorMax, Is.EqualTo(head));
            Assert.That(typeof(HomeHubScreen).GetField("_heroVisible", flags).GetValue(hub), Is.EqualTo(visible));
        }
    }
}
