using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class BattleDeploymentTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";

        [Test]
        public void SavedBattleReusesBothTemplatesWithoutReplacingGroundingSockets()
        {
            var scene = EditorSceneManager.OpenPreviewScene(Root + "Scenes/Battle/Battle.unity");
            try
            {
                var screen = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<BattleScreen>(true)).Single();
                var data = new SerializedObject(screen);
                var layout = new SerializedObject(screen.GetComponent<BattleStageLayout>());
                foreach (string side in new[] { "_player", "_enemy" })
                {
                    var deployment = (BattlePrismDeployment)data.FindProperty(side + "Deployment").objectReferenceValue;
                    Assert.That(deployment, Is.Not.Null);
                    Assert.That(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(deployment), Is.EqualTo(BattleDeploymentAuthoring.DeploymentPath));
                    var bindings = new SerializedObject(deployment);
                    var actor = bindings.FindProperty("_monster").objectReferenceValue;
                    Assert.That(actor, Is.SameAs(layout.FindProperty(side + "Art").objectReferenceValue));
                    foreach (Transform item in deployment.GetComponentsInChildren<Transform>(true))
                        Assert.That(item.gameObject.layer, Is.EqualTo(((Image)actor).gameObject.layer), "The battle camera must render every authored prism graphic.");
                    var fade = (CanvasGroup)bindings.FindProperty("_shadow").objectReferenceValue;
                    Assert.That(fade.transform, Is.SameAs(layout.FindProperty(side + "Shadow").objectReferenceValue));
                    var visual = (BattleShadowGraphic)layout.FindProperty(side + "SharedShadow").objectReferenceValue;
                    Assert.That(visual.transform.parent, Is.SameAs(fade.transform));
                    Assert.That(visual.gameObject.layer, Is.EqualTo(((Image)actor).gameObject.layer));
                    Assert.That(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(visual), Is.EqualTo(BattleDeploymentAuthoring.ShadowPath));
                    Assert.That(fade.GetComponent<BattleShadowGraphic>().enabled, Is.False, "The retained socket must not draw a duplicate shadow.");
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [TestCase(false, false)] [TestCase(true, false)] [TestCase(false, true)]
        public void DeploymentRevealsTheMonsterAndCancellationRestoresItsAuthoredPose(bool reducedMotion, bool reducedFlash)
        {
            var scene = EditorSceneManager.OpenPreviewScene(Root + "Scenes/Battle/Battle.unity");
            try
            {
                var screen = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<BattleScreen>(true)).Single();
                var deployment = (BattlePrismDeployment)new SerializedObject(screen).FindProperty("_playerDeployment").objectReferenceValue;
                var data = new SerializedObject(deployment);
                var actor = (Image)data.FindProperty("_monster").objectReferenceValue;
                var shadow = (CanvasGroup)data.FindProperty("_shadow").objectReferenceValue;
                Vector2 origin = actor.rectTransform.anchoredPosition;
                Vector3 scale = actor.rectTransform.localScale;
                Color tint = actor.color;
                foreach (MapElement element in Elements.All)
                {
                    deployment.Preview(element, .2f, reducedMotion, reducedFlash);
                    Assert.That(actor.color.a, Is.LessThan(tint.a));
                    var closed = (Image)data.FindProperty("_closed").objectReferenceValue;
                    Assert.That(closed.sprite, Is.Not.Null, "Every element needs its real authored prism artwork.");
                    Assert.That(closed.sprite, Is.SameAs(CommerceCatalog.Load().PrismFor(element).Icon));
                    deployment.Preview(element, .55f, reducedMotion, reducedFlash);
                    var upper = (Image)data.FindProperty("_upper").objectReferenceValue;
                    if (!reducedMotion) Assert.That(upper.rectTransform.anchoredPosition.y, Is.GreaterThan(0f), "The elemental prism visibly opens.");
                    deployment.Preview(element, .8f, reducedMotion, reducedFlash);
                    Assert.That(actor.color.a, Is.InRange(.01f, tint.a));
                    Assert.That(shadow.alpha, Is.InRange(.01f, 1f));
                    if (reducedMotion || reducedFlash)
                        Assert.That(((Image)data.FindProperty("_glow").objectReferenceValue).color.a, Is.Zero);
                    if (reducedMotion) Assert.That(actor.rectTransform.localScale, Is.EqualTo(scale));
                    deployment.Cancel();
                    Assert.That(actor.rectTransform.anchoredPosition, Is.EqualTo(origin));
                    Assert.That(actor.rectTransform.localScale, Is.EqualTo(scale));
                    Assert.That(actor.color, Is.EqualTo(tint));
                    Assert.That(shadow.alpha, Is.EqualTo(1f));
                    Assert.That(deployment.gameObject.activeSelf, Is.False);
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
