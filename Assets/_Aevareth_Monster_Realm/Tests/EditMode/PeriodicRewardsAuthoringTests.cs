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
    /// <summary>Saved Home scene bindings and the authored reward table for the daily/weekly rewards screen.</summary>
    public sealed class PeriodicRewardsAuthoringTests
    {
        private UnityEditor.SceneManagement.SceneSetup[] _previous;

        [SetUp] public void SetUp() => _previous = EditorSceneManager.GetSceneManagerSetup();

        [TearDown] public void TearDown()
        {
            if (_previous.Any(scene => scene.isLoaded && scene.isActive && !string.IsNullOrEmpty(scene.path))) EditorSceneManager.RestoreSceneManagerSetup(_previous);
            else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        }

        [Test] public void TheAuthoredRewardTableIsValidAndMatchesTheShippedDefaults()
        {
            var authored = AssetDatabase.LoadAssetAtPath<PeriodicRewardTable>(PeriodicRewardsAuthoring.TablePath);
            Assert.That(authored, Is.Not.Null);
            Assert.That(authored.IsValid, Is.True);
            var defaults = PeriodicRewardTable.CreateDefaults();
            try
            {
                for (int i = 0; i < 7; i++)
                {
                    Assert.That(authored.Daily[i].Coins, Is.EqualTo(defaults.Daily[i].Coins), "day " + (i + 1));
                    Assert.That(authored.Daily[i].ItemId ?? string.Empty, Is.EqualTo(defaults.Daily[i].ItemId ?? string.Empty), "day " + (i + 1));
                }
                Assert.That(authored.Weekly.Coins, Is.EqualTo(defaults.Weekly.Coins));
                Assert.That(authored.WeeklyRequiredClaims, Is.EqualTo(5));
            }
            finally { Object.DestroyImmediate(defaults); }
        }

        [Test] public void HomeOwnsOneRewardsScreenBoundToItsSavedControls()
        {
            var scene = EditorSceneManager.OpenScene("Assets/_Aevareth_Monster_Realm/Scenes/Home/Home.unity");
            var roots = scene.GetRootGameObjects();
            var views = roots.SelectMany(root => root.GetComponentsInChildren<PeriodicRewardsView>(true)).ToArray();
            Assert.That(views, Has.Length.EqualTo(1));
            var fields = new SerializedObject(views[0]);
            foreach (string name in new[] { "_home", "_overlay", "_launcher", "_close", "_claimDaily", "_claimWeekly", "_launcherBadge", "_runLabel", "_status",
                         "_result", "_weeklyLabel", "_weeklyReward", "_dailyButtonLabel", "_weeklyButtonLabel", "_footer", "_weeklyFill", "_coinSprite" })
                Assert.That(fields.FindProperty(name).objectReferenceValue, Is.Not.Null, name + " is bound in the saved scene.");
            var days = fields.FindProperty("_days");
            Assert.That(days.arraySize, Is.EqualTo(PeriodicRewardTable.DailyCycleLength));
            for (int i = 0; i < days.arraySize; i++)
                foreach (string part in new[] { "Label", "Amount", "Icon", "Highlight", "Plate", "ClaimedPlate" })
                    Assert.That(days.GetArrayElementAtIndex(i).FindPropertyRelative(part).objectReferenceValue, Is.Not.Null, "day " + (i + 1) + " " + part);

            var overlay = (RectTransform)fields.FindProperty("_overlay").objectReferenceValue;
            Assert.That(overlay.gameObject.activeSelf, Is.False, "The screen starts closed.");
            var veil = overlay.GetComponent<Image>();
            Assert.That(veil.color.a, Is.LessThan(.8f));
            Assert.That(veil.color.r + veil.color.g + veil.color.b, Is.GreaterThan(.5f), "The veil is warm parchment brown, not a black overlay.");

            var launcher = (Button)fields.FindProperty("_launcher").objectReferenceValue;
            var home = roots.SelectMany(root => root.GetComponentsInChildren<HomeScreen>(true)).Single();
            Assert.That(new SerializedObject(home).FindProperty("_rewards").objectReferenceValue, Is.SameAs(views[0]), "Home counts the screen as a modal.");
            var hub = roots.SelectMany(root => root.GetComponentsInChildren<HomeHubScreen>(true)).Single();
            var chrome = new SerializedObject(hub).FindProperty("_chrome");
            Assert.That(Enumerable.Range(0, chrome.arraySize).Any(i => chrome.GetArrayElementAtIndex(i).objectReferenceValue == launcher), Is.True,
                "The tile is disabled while another modal owns the screen, like the other Home controls.");
            Assert.That(((RectTransform)launcher.transform).rect.height, Is.GreaterThanOrEqualTo(200f), "A large, easy tap target.");
        }
    }
}
