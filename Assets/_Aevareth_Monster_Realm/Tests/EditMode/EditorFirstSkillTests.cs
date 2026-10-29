using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class EditorFirstSkillTests
    {
        [Test]
        public void ReusableArtworkAndStatusFallbackHaveSerializedVisualReferences()
        {
            var artwork=Resources.Load<SkillArtworkView>(SkillArtworkView.PrefabResource);
            Assert.That(artwork,Is.Not.Null);
            Assert.That(artwork.Icon,Is.Not.Null);
            Assert.That(artwork.GetComponentsInChildren<AspectRatioFitter>(true).Length,Is.EqualTo(1));
            Assert.That(artwork.GetComponentsInChildren<Image>(true).Length,Is.EqualTo(3));
            var status=Resources.Load<SkillStatusPresentation>(SkillStatusPresentation.FallbackResource);
            Assert.That(status,Is.Not.Null);
            Assert.That(status.gameObject.activeSelf,Is.False);
            Assert.That(new SerializedObject(status).FindProperty("_counter").objectReferenceValue,Is.Not.Null);
            Assert.That(status.GetComponentsInChildren<Text>(true).Length,Is.EqualTo(1));
        }

        [Test]
        public void RepeatedCardAuthoringKeepsAuthoredVisualsAndTuning()
        {
            var host=new GameObject("Isolated skill card authoring",typeof(RectTransform),typeof(Image),typeof(Button));
            try
            {
                var panel=SkillCardPanel.Attach(host.GetComponent<Button>());
                var children=host.GetComponentsInChildren<Transform>(true);
                panel.Icon.color=Color.magenta;
                Assert.That(SkillCardPanel.Attach(host.GetComponent<Button>()),Is.SameAs(panel));
                panel.EnsureVisuals();
                CollectionAssert.AreEquivalent(children,host.GetComponentsInChildren<Transform>(true));
                Assert.That(panel.Icon.color,Is.EqualTo(Color.magenta));
            }
            finally { Object.DestroyImmediate(host); }
        }
    }
}
