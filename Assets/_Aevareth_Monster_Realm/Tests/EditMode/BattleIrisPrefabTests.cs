using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class BattleIrisPrefabTests
    {
        [Test]
        public void LoadingPrefabOwnsAnInactiveIrisAndAllPresentationBindings()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Resources/Aevareth/UI/GildedLoading.prefab");
            Assert.That(prefab, Is.Not.Null);
            var loading = prefab.GetComponent<GildedLoadingScreen>();
            Assert.That(loading, Is.Not.Null);
            var data = new SerializedObject(loading);
            foreach (string name in new[] { "_irisGraphic", "_irisFade", "_irisLoadingGroup", "_irisBackdrop" })
            {
                var property = data.FindProperty(name);
                Assert.That(property, Is.Not.Null, name + " must be authored in the loading prefab.");
                Assert.That(property.objectReferenceValue, Is.Not.Null, name);
            }
            var graphic = ((Component)data.FindProperty("_irisGraphic").objectReferenceValue);
            Assert.That(graphic.gameObject.activeSelf, Is.False, "Normal transitions must keep their existing loading screen.");
            Assert.That(graphic.GetComponent<UnityEngine.UI.Graphic>().raycastTarget, Is.True, "The transition must block input.");
        }

        [TestCase(540f, 960f)]
        [TestCase(1024f, 768f)]
        public void IrisMeshCoversTheWholeViewportAndFullyOpens(float width, float height)
        {
            var host = new GameObject("Iris mesh test", typeof(RectTransform), typeof(CanvasRenderer), typeof(BattleIrisGraphic));
            try
            {
                var iris = host.GetComponent<BattleIrisGraphic>();
                iris.rectTransform.sizeDelta = new Vector2(width, height);
                var populate = typeof(BattleIrisGraphic).GetMethod("OnPopulateMesh", BindingFlags.Instance | BindingFlags.NonPublic,
                    null, new[] { typeof(VertexHelper) }, null);
                using (var mesh = new VertexHelper())
                {
                    iris.SetFrame(1f, MapElementGraphic.ElementColor(MapElement.Fire));
                    populate.Invoke(iris, new object[] { mesh });
                    Assert.That(mesh.currentVertCount, Is.Zero, "An open iris must not cover the destination.");
                    iris.SetFrame(0f, MapElementGraphic.ElementColor(MapElement.Fire));
                    populate.Invoke(iris, new object[] { mesh });
                    Assert.That(mesh.currentVertCount, Is.EqualTo(4), "A closed iris must cover the full viewport.");
                    var vertex = new UIVertex();
                    for (int i = 0; i < mesh.currentVertCount; i++)
                    {
                        mesh.PopulateUIVertex(ref vertex, i);
                        Assert.That(vertex.color.a, Is.EqualTo(255));
                        Assert.That(Mathf.Abs(vertex.position.x), Is.EqualTo(width * .5f).Within(.01f));
                        Assert.That(Mathf.Abs(vertex.position.y), Is.EqualTo(height * .5f).Within(.01f));
                    }
                    iris.SetFrame(.5f, MapElementGraphic.ElementColor(MapElement.Fire));
                    populate.Invoke(iris, new object[] { mesh });
                    Assert.That(mesh.currentVertCount, Is.GreaterThan(4), "The intermediate frame needs a visible iris edge.");
                    mesh.PopulateUIVertex(ref vertex, 0); Assert.That(vertex.color.a, Is.Zero);
                    mesh.PopulateUIVertex(ref vertex, 2); Assert.That(vertex.color.a, Is.EqualTo(255));
                }
            }
            finally { Object.DestroyImmediate(host); }
        }
    }
}
