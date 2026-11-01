using Aevareth.UI;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class MonsterIdleMotionTests
    {
        [Test]
        public void StarterCardsAndShopTemplatesHaveAuthoredIdleSockets()
        {
            var scene=EditorSceneManager.OpenPreviewScene("Assets/_Aevareth_Monster_Realm/Scenes/Starter Selection/Starter Selection.unity");
            try
            {
                var cards=scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<MonsterCardPanel>(true)).ToArray();
                Assert.That(cards,Has.Length.EqualTo(3));
                foreach(var card in cards)Assert.That(card.Portrait.GetComponent<MonsterIdleMotion>(),Is.Not.Null,card.name);
            }
            finally {EditorSceneManager.ClosePreviewScene(scene);}
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/UI/CommerceShell.prefab");
            Assert.That(prefab,Is.Not.Null);
            var shop=prefab.GetComponentInChildren<InventoryShopView>(true);
            Assert.That(shop,Is.Not.Null);
            var data=new SerializedObject(shop);
            var product=(Button)data.FindProperty("_productTemplate").objectReferenceValue;
            var detail=(RectTransform)data.FindProperty("_detailTemplate").objectReferenceValue;
            Assert.That(product.transform.Find("Product Artwork").GetComponent<MonsterIdleMotion>(),Is.Not.Null);
            Assert.That(detail.Find("Detail Artwork").GetComponent<MonsterIdleMotion>(),Is.Not.Null);
        }

        [Test]
        public void SharedBreathIsBoundedAndReducedMotionIsStill()
        {
            var expanded=MonsterIdleMotion.SampleScale(.25f,1f,.02f,0f,false);
            Assert.That(expanded.y,Is.EqualTo(1.02f).Within(.0001f));
            Assert.That(expanded.x,Is.LessThan(1f));
            Assert.That(MonsterIdleMotion.SampleScale(.25f,1f,.02f,0f,true),Is.EqualTo(Vector3.one));
            Assert.That(MonsterIdleMotion.SampleScale(.25f,1f,1f,0f,false).y,Is.LessThanOrEqualTo(1.06f));
        }

        [Test]
        public void EditModePreviewKeepsAuthoredImageGeometryUntouched()
        {
            var root=new GameObject("Monster preview",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image));
            try
            {
                var effect=root.AddComponent<MonsterIdleMotion>();
                using(var vertices=new VertexHelper())
                {
                    var vertex=UIVertex.simpleVert;vertex.position=new Vector3(8,15,0);vertices.AddVert(vertex);
                    effect.ModifyMesh(vertices);
                    vertices.PopulateUIVertex(ref vertex,0);
                    Assert.That(vertex.position,Is.EqualTo(new Vector3(8,15,0)));
                }
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
