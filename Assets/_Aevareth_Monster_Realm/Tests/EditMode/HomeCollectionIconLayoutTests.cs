using System.Linq;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class HomeCollectionIconLayoutTests
    {
        [Test]
        public void InlineHomeCollectionTemplatePlacesIconsBelowTheMonsterAndAboveHealth()
        {
            var scene = EditorSceneManager.OpenPreviewScene("Assets/_Aevareth_Monster_Realm/Scenes/Home/Home.unity");
            try
            {
                var collection = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MonsterRestCollection>(true)).Single();
                var card = (MonsterRestCard)new SerializedObject(collection).FindProperty("_template").objectReferenceValue;
                var panel = card.GetComponent<MonsterCardPanel>();
                var fields = new SerializedObject(panel);
                var bottom = fields.FindProperty("_compactPortraitBottom");
                Assert.That(bottom, Is.Not.Null);
                Assert.That(fields.FindProperty("_authoredCompactIcons").boolValue, Is.True);
                var element = (Image)fields.FindProperty("_elementGlyph").objectReferenceValue;
                var type = (Image)fields.FindProperty("_typeGlyph").objectReferenceValue;
                var health = (GameObject)fields.FindProperty("_healthRoot").objectReferenceValue;
                Assert.That(type.transform.parent, Is.SameAs(element.transform));
                Assert.That(element.rectTransform.anchorMax.y, Is.LessThan(bottom.floatValue));
                Assert.That(element.rectTransform.anchorMin.y, Is.GreaterThan(((RectTransform)health.transform).anchorMax.y));
                var before = element.rectTransform.anchorMin;
                panel.FitPortrait();
                Assert.That(element.rectTransform.anchorMin, Is.EqualTo(before));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void AuthoredCollectionCardsKeepBothClassificationIconsBelowThePortrait()
        {
            var scene = EditorSceneManager.OpenPreviewScene("Assets/_Aevareth_Monster_Realm/Scenes/Home/Home.unity");
            try
            {
                var view = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MonsterCodexView>(true)).Single();
                var cards = view.GetComponentsInChildren<MonsterCodexCard>(true);
                Assert.That(cards.Length, Is.GreaterThan(0));
                foreach (var card in cards)
                {
                    var panel = card.GetComponent<MonsterCardPanel>();
                    var fields = new SerializedObject(panel);
                    var bottom = fields.FindProperty("_gridPortraitBottom");
                    Assert.That(bottom, Is.Not.Null);
                    var element = (Image)fields.FindProperty("_elementGlyph").objectReferenceValue;
                    var type = (Image)fields.FindProperty("_typeGlyph").objectReferenceValue;
                    Assert.That(element, Is.Not.Null);
                    Assert.That(type, Is.Not.Null);
                    Assert.That(type.transform.parent, Is.SameAs(element.transform));
                    Assert.That(element.rectTransform.anchorMax.y, Is.LessThan(bottom.floatValue));
                    Assert.That(element.rectTransform.anchorMin.y, Is.GreaterThan(.20f));
                    var before = element.rectTransform.anchorMin;
                    panel.FitPortrait();
                    Assert.That(element.rectTransform.anchorMin, Is.EqualTo(before));
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
