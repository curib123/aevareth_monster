using System.Linq;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class EditorFirstSkinTests
    {
        [Test]
        public void DecorationAndLegacySettingsAssetsHaveAuthoredReferences()
        {
            var decoration=Resources.Load<Image>("Aevareth/UI/DecorativeImage");
            Assert.That(decoration,Is.Not.Null);Assert.That(decoration.raycastTarget,Is.False);
            Assert.That(decoration.preserveAspect,Is.True);
            var fixture=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Tests/Fixtures/LegacySettingsHost.prefab");
            Assert.That(fixture,Is.Not.Null);
            Assert.That(fixture.GetComponent<HomeScreen>().enabled,Is.False);
            var settings=fixture.GetComponent<AevarethSettingsPanel>();
            Assert.That(settings,Is.Not.Null);
            var data=new SerializedObject(settings);
            foreach(string field in new[]{"_home","_theme","_modal","_overlay","_safeRoot","_frame","_settingsPage","_helpPage","_launch","_help","_helpBack","_close","_mute","_motion","_flash","_volume","_volumeLabel","_title","_eyebrow"})
                Assert.That(data.FindProperty(field).objectReferenceValue,Is.Not.Null,field);
        }

        [Test]
        public void StandaloneCommerceTemplateRetainsItsAuthoredPaperButton()
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/UI/CommerceShell.prefab");
            Assert.That(prefab,Is.Not.Null);
            var buttons=prefab.GetComponentsInChildren<Button>(true).Where(item=>item.name=="Inventory Shop Switch").ToArray();
            Assert.That(buttons,Has.Length.EqualTo(2));
            foreach(var button in buttons)Assert.That(((Image)button.targetGraphic).sprite,Is.SameAs(CommerceUiTheme.Load().Paper));
            Assert.That(prefab.transform.Find("__EditorFirstSkinAuthored"),Is.Null,"Reusable prefabs keep their own authored style.");
        }

        [TestCase("Home/Home")]
        [TestCase("World Map/World Map")]
        public void SceneCommerceInstanceRetainsPaperUnderItsAuthoredCommerceOwner(string sceneName)
        {
            var setup=EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var scene=EditorSceneManager.OpenScene("Assets/_Aevareth_Monster_Realm/Scenes/"+sceneName+".unity");
                var host=scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<CommerceHost>(true)).Single();
                var buttons=host.GetComponentsInChildren<Button>(true).Where(item=>item.name=="Inventory Shop Switch").ToArray();
                Assert.That(buttons,Has.Length.EqualTo(2));
                foreach(var button in buttons){Assert.That(button.GetComponentInParent<CommerceHost>(true),Is.SameAs(host));Assert.That(((Image)button.targetGraphic).sprite,Is.SameAs(CommerceUiTheme.Load().Paper));}
            }
            finally
            {
                if(setup.Any(item=>item.isLoaded&&item.isActive))EditorSceneManager.RestoreSceneManagerSetup(setup);
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            }
        }

        [Test]
        public void DestroyingSettingsBehaviorPreservesAuthoredOverlayAndLaunch()
        {
            var fixture=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Tests/Fixtures/LegacySettingsHost.prefab");
            Assert.That(fixture,Is.Not.Null);var host=Object.Instantiate(fixture);
            try
            {
                var before=host.GetComponentsInChildren<Transform>(true);
                Object.DestroyImmediate(host.GetComponent<AevarethSettingsPanel>());
                CollectionAssert.AreEquivalent(before,host.GetComponentsInChildren<Transform>(true));
            }
            finally { Object.DestroyImmediate(host); }
        }
    }
}
