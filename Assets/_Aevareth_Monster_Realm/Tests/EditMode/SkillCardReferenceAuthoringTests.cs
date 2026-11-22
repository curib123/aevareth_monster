using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class SkillCardReferenceAuthoringTests
    {
        [Test]
        public void EquippedCardsAndDedicatedPrefabHaveAuthoredCornerRoleIcons()
        {
            const string root = "Assets/_Aevareth_Monster_Realm/";
            foreach (string path in new[] { "Scenes/Home/Home.unity", "Scenes/World Map/World Map.unity" })
            {
                var scene = EditorSceneManager.OpenPreviewScene(root + path);
                try
                {
                    var view = scene.GetRootGameObjects().SelectMany(item => item.GetComponentsInChildren<MonsterCodexView>(true)).Single();
                    var slots = new SerializedObject(view).FindProperty("_equippedPanels");
                    Assert.That(slots.arraySize, Is.EqualTo(4), path);
                    for (int i = 0; i < slots.arraySize; i++) AssertCorner((SkillCardPanel)slots.GetArrayElementAtIndex(i).objectReferenceValue, path);
                    var library = new SerializedObject(view).FindProperty("_skillPanels");
                    Assert.That(library.arraySize, Is.EqualTo(BattleSkills.All.Count), path);
                    for (int i = 0; i < library.arraySize; i++) AssertLock((SkillCardPanel)library.GetArrayElementAtIndex(i).objectReferenceValue, path);
                }
                finally { EditorSceneManager.ClosePreviewScene(scene); }
            }
            var prefab = PrefabUtility.LoadPrefabContents(root + "Prefabs/UI/Skills/AevarethElementalSkillCard.prefab");
            try { AssertCorner(prefab.GetComponent<SkillCardPanel>(), "dedicated prefab"); AssertLock(prefab.GetComponent<SkillCardPanel>(), "dedicated prefab"); }
            finally { PrefabUtility.UnloadPrefabContents(prefab); }
        }

        private static void AssertLock(SkillCardPanel card, string location)
        {
            Assert.That(card, Is.Not.Null, location);
            var icon = new SerializedObject(card).FindProperty("_libraryLockIcon").objectReferenceValue as Image;
            Assert.That(icon, Is.Not.Null, location + " / " + card.name);
            Assert.That(icon.transform.IsChildOf(card.transform), Is.True);
            Assert.That(icon.sprite, Is.Not.Null);
            Assert.That(icon.raycastTarget, Is.False);
        }

        private static void AssertCorner(SkillCardPanel card, string location)
        {
            Assert.That(card, Is.Not.Null, location);
            var icon = new SerializedObject(card).FindProperty("_cornerRoleIcon").objectReferenceValue as SkillRoleIcon;
            Assert.That(icon, Is.Not.Null, location + " / " + card.name);
            Assert.That(icon.transform.IsChildOf(card.transform), Is.True);
            Assert.That(icon.raycastTarget, Is.False);
        }

        [Test]
        public void MonsterViewSkillIconsFillTheirSocketsWithoutCircularBackingsAfterRefresh()
        {
            const string root = "Assets/_Aevareth_Monster_Realm/";
            foreach (string path in new[] { "Scenes/Home/Home.unity", "Scenes/World Map/World Map.unity" })
            {
                var scene = EditorSceneManager.OpenPreviewScene(root + path);
                try
                {
                    var view = scene.GetRootGameObjects().SelectMany(item => item.GetComponentsInChildren<MonsterCodexView>(true)).Single();
                    var viewData = new SerializedObject(view);
                    foreach (string field in new[] { "_equippedPanels", "_skillPanels" })
                    {
                        var cards = viewData.FindProperty(field);
                        Assert.That(cards.arraySize, Is.EqualTo(field == "_equippedPanels" ? 4 : BattleSkills.All.Count), path);
                        for (int i = 0; i < cards.arraySize; i++)
                        {
                            var card = cards.GetArrayElementAtIndex(i).objectReferenceValue as SkillCardPanel;
                            Assert.That(card, Is.Not.Null, path + " / " + field + " / " + i);
                            AssertDirectIcon(card, path);
                            card.Show(BattleSkills.All[0], null, 1, "Ready", false, true);
                            AssertDirectIcon(card, path);
                            card.Show(null, null, 0, null, false, true);
                            AssertDirectIcon(card, path);
                        }
                    }
                }
                finally { EditorSceneManager.ClosePreviewScene(scene); }
            }
        }

        [Test]
        public void MonsterSkillLibraryLocksAreLargerAndDoNotOverlapText()
        {
            const string root = "Assets/_Aevareth_Monster_Realm/";
            foreach (string path in new[] { "Scenes/Home/Home.unity", "Scenes/World Map/World Map.unity" })
            {
                var scene = EditorSceneManager.OpenPreviewScene(root + path);
                try
                {
                    var view = scene.GetRootGameObjects().SelectMany(item => item.GetComponentsInChildren<MonsterCodexView>(true)).Single();
                    var cards = new SerializedObject(view).FindProperty("_skillPanels");
                    Assert.That(cards.arraySize, Is.EqualTo(BattleSkills.All.Count), path);
                    for (int i = 0; i < cards.arraySize; i++)
                    {
                        var card = (SkillCardPanel)cards.GetArrayElementAtIndex(i).objectReferenceValue;
                        var icon = (Image)new SerializedObject(card).FindProperty("_libraryLockIcon").objectReferenceValue;
                        Assert.That(icon.rectTransform.sizeDelta, Is.EqualTo(new Vector2(72, 72)), path + " / " + card.name);
                    }
                    var sample = (SkillCardPanel)cards.GetArrayElementAtIndex(0).objectReferenceValue;
                    sample.SetLibraryLockVisible(true);
                    sample.Show(BattleSkills.All[0], null, -1, "Locked", true, true);
                    sample.LayoutArchive(960, true, true);
                    var lockIcon = (Image)new SerializedObject(sample).FindProperty("_libraryLockIcon").objectReferenceValue;
                    Assert.That(lockIcon.gameObject.activeSelf, Is.True, path);
                    float lockLeft = 960 * lockIcon.rectTransform.anchorMin.x + lockIcon.rectTransform.anchoredPosition.x -
                        lockIcon.rectTransform.pivot.x * lockIcon.rectTransform.rect.width;
                    foreach (string field in new[] { "_title", "_role", "_uses", "_state" })
                    {
                        var text = (Text)new SerializedObject(sample).FindProperty(field).objectReferenceValue;
                        if (text.gameObject.activeSelf)
                            Assert.That(text.rectTransform.anchoredPosition.x + text.rectTransform.sizeDelta.x,
                                Is.LessThanOrEqualTo(lockLeft - 8 + .01f), path + " / " + field);
                    }
                }
                finally { EditorSceneManager.ClosePreviewScene(scene); }
            }
        }

        [Test]
        public void BattleSkillIconsFillTheirSocketsWithoutCircularBackingsAfterRefresh()
        {
            const string path = "Assets/_Aevareth_Monster_Realm/Scenes/Battle/Battle.unity";
            var scene = EditorSceneManager.OpenPreviewScene(path);
            try
            {
                var cards = scene.GetRootGameObjects().SelectMany(item => item.GetComponentsInChildren<SkillCardPanel>(true)).ToArray();
                // Four battle moves, plus the Skill Unlock modal's unlocked skill and its four slots (shared elemental panels).
                Assert.That(cards.Count(card => card.GetComponentInParent<ProgressionSequenceController>(true) == null), Is.EqualTo(4));
                Assert.That(cards.Count(card => card.GetComponentInParent<ProgressionSequenceController>(true) != null), Is.EqualTo(5));
                foreach (var card in cards)
                {
                    AssertDirectIcon(card, path);
                    card.Show(BattleSkills.All[0], null, 1, "Ready", false, true, true);
                    AssertDirectIcon(card, path);
                    card.Show(null, null, 0, null, false, true, true);
                    AssertDirectIcon(card, path);
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        private static void AssertDirectIcon(SkillCardPanel card, string location)
        {
            var art = new SerializedObject(card).FindProperty("_artwork").objectReferenceValue as SkillArtworkView;
            Assert.That(art, Is.Not.Null, location + " / " + card.name);
            var socket = art.transform.Find("Circular Socket");
            Assert.That(socket, Is.Not.Null, location + " / " + card.name);
            var ring = socket.Find("Brass Rune Ring");
            var disc = socket.Find("Ink Rune Disc");
            Assert.That(ring, Is.Not.Null, location + " / " + card.name);
            Assert.That(disc, Is.Not.Null, location + " / " + card.name);
            Assert.That(ring.gameObject.activeSelf, Is.False, location + " / " + card.name);
            Assert.That(disc.gameObject.activeSelf, Is.False, location + " / " + card.name);
            Assert.That(art.Icon, Is.Not.Null, location + " / " + card.name);
            Assert.That(art.Icon.transform.parent, Is.SameAs(socket));
            Assert.That(art.Icon.preserveAspect, Is.True);
            var rect = art.Icon.rectTransform;
            Assert.That(rect.anchorMin, Is.EqualTo(Vector2.zero));
            Assert.That(rect.anchorMax, Is.EqualTo(Vector2.one));
            Assert.That(rect.offsetMin, Is.EqualTo(Vector2.zero));
            Assert.That(rect.offsetMax, Is.EqualTo(Vector2.zero));
        }

        [Test]
        public void ElementArtworkPreservesAuthoredFaceColorAndOpacity()
        {
            var go = new GameObject("Styled skill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            try
            {
                var face = go.GetComponent<Image>();
                var card = SkillCardPanel.Attach(go.GetComponent<Button>());
                var baseColor = new Color(.8f, .7f, .6f, .45f);
                var data = new SerializedObject(card);
                data.FindProperty("_referenceFace").objectReferenceValue = face;
                data.FindProperty("_referenceFaceBaseColor").colorValue = baseColor;
                data.ApplyModifiedPropertiesWithoutUndo();
                var skill = BattleSkills.All[0];
                card.Show(skill, null, 1, "Ready", false, true);
                Assert.That(face.color, Is.EqualTo(baseColor));
                card.Show(skill, null, 1, "Ready", false, true);
                Assert.That(face.color, Is.EqualTo(baseColor), "Refresh must preserve the authored color.");
                card.Show(null, null, 0, null, false, true);
                Assert.That(face.color, Is.EqualTo(baseColor));
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void SavedSkillCardsUseParchmentFaceAndRetainCircularRuneBindings()
        {
            const string root = "Assets/_Aevareth_Monster_Realm/";
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(root + "Art/UI/Skills/ElementalSkillCard.png");
            Assert.That(sprite, Is.Not.Null);
            Assert.That(sprite.border.x, Is.GreaterThan(0));
            foreach (string path in new[] { "Scenes/Home/Home.unity", "Scenes/World Map/World Map.unity", "Scenes/Battle/Battle.unity" })
            {
                var scene = EditorSceneManager.OpenPreviewScene(root + path);
                try
                {
                    var cards = scene.GetRootGameObjects().SelectMany(item => item.GetComponentsInChildren<SkillCardPanel>(true)).ToArray();
                    if (path.Contains("Battle/"))
                        Assert.That(cards.Count(card => card.GetComponentInParent<ProgressionSequenceController>(true) == null), Is.EqualTo(4), path);
                    else Assert.That(cards.Length, Is.GreaterThan(0), path);
                    foreach (var card in cards) AssertCard(card, sprite, path);
                }
                finally { EditorSceneManager.ClosePreviewScene(scene); }
            }
            var prefab = PrefabUtility.LoadPrefabContents(root + "Prefabs/UI/Skills/AevarethElementalSkillCard.prefab");
            try
            {
                var cards = prefab.GetComponentsInChildren<SkillCardPanel>(true);
                Assert.That(cards.Length, Is.EqualTo(1));
                AssertCard(cards[0], sprite, "dedicated prefab");
                var face = cards[0].GetComponent<Button>().targetGraphic as Image;
                foreach (var element in Elements.All)
                {
                    var skill = PresentationSkill(element);
                    cards[0].Show(skill, SkillArtworkView.Resolve(skill), skill.MaxUses, "Ready", false, true);
                    var expected = AssetDatabase.LoadAssetAtPath<Sprite>(root + "Art/UI/Skills/ElementalSkillCard_" + (element == MapElement.Grass ? "grass" : Elements.AssetKey(element)) + ".png");
                    Assert.That(expected, Is.Not.Null, element.ToString());
                    Assert.That(AssetDatabase.GetAssetPath(face.sprite), Is.EqualTo(AssetDatabase.GetAssetPath(expected)), element.ToString());
                    Assert.That(face.color, Is.EqualTo(Color.white));
                }
                cards[0].Show(null, null, 0, null, false, true);
                Assert.That(AssetDatabase.GetAssetPath(face.sprite), Is.EqualTo(AssetDatabase.GetAssetPath(sprite)));
                Assert.That(face.color, Is.EqualTo(Color.white));
            }
            finally { PrefabUtility.UnloadPrefabContents(prefab); }
        }

        private static BattleSkill PresentationSkill(MapElement element)
        {
            var skill = BattleSkills.All.FirstOrDefault(item => item.Element == element);
            if (skill != null) return skill;
            // An unregistered fixture exercises the face socket without admitting a phase-3 skill.
            var constructor = typeof(BattleSkill).GetConstructors(System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Single();
            object[] values = constructor.GetParameters().Select(p => p.HasDefaultValue ? p.DefaultValue : null).ToArray();
            values[0] = "test-only-element-face"; values[1] = "Face fixture"; values[2] = element; values[3] = 0; values[4] = 100;
            return (BattleSkill)constructor.Invoke(values);
        }

        private static void AssertCard(SkillCardPanel card, Sprite sprite, string location)
        {
            var face = card.GetComponent<Button>().targetGraphic as Image;
            Assert.That(face, Is.Not.Null, location + " / " + card.name);
            Assert.That(AssetDatabase.GetAssetPath(face.sprite), Is.EqualTo(AssetDatabase.GetAssetPath(sprite)), location + " / " + card.name);
            Assert.That(face.type, Is.EqualTo(Image.Type.Sliced));
            Assert.That(face.fillCenter && face.raycastTarget, Is.True);
            Assert.That(new SerializedObject(card).FindProperty("_referenceFace").objectReferenceValue, Is.SameAs(face));
            var bindings = new SerializedObject(card);
            Assert.That(AssetDatabase.GetAssetPath(bindings.FindProperty("_neutralFace").objectReferenceValue), Is.EqualTo(AssetDatabase.GetAssetPath(sprite)));
            var faces = bindings.FindProperty("_elementFaces");
            Assert.That(faces.arraySize, Is.EqualTo(Elements.All.Count));
            foreach (var element in Elements.All)
            {
                var expected = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Aevareth_Monster_Realm/Art/UI/Skills/ElementalSkillCard_" + (element == MapElement.Grass ? "grass" : Elements.AssetKey(element)) + ".png");
                Assert.That(expected, Is.Not.Null, element.ToString());
                Assert.That(AssetDatabase.GetAssetPath(faces.GetArrayElementAtIndex((int)element).objectReferenceValue), Is.EqualTo(AssetDatabase.GetAssetPath(expected)), location + " / " + card.name + " / " + element);
            }
            var art = new SerializedObject(card).FindProperty("_artwork").objectReferenceValue as SkillArtworkView;
            Assert.That(art, Is.Not.Null, location + " / " + card.name);
            Assert.That(art.transform.IsChildOf(card.transform), Is.True);
            Assert.That(art.Icon, Is.Not.Null);
            Assert.That(art.Icon.preserveAspect, Is.True);
            Assert.That(art.transform.Find("Circular Socket/Brass Rune Ring"), Is.Not.Null);
            Assert.That(art.transform.Find("Circular Socket/Ink Rune Disc"), Is.Not.Null);
        }
    }
}
