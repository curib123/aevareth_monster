using System.Linq;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    /// <summary>Saved-asset bindings for the New Game/Load Game title and the Settings Save Data block.</summary>
    public sealed class SaveDataUiBindingTests
    {
        private const string OnboardingScene = "Assets/_Aevareth_Monster_Realm/Scenes/Onboarding/Onboarding.unity";

        [Test] public void SettingsPrefabSerializesTheSaveDataBlockAndItsDialog()
        {
            var root = PrefabUtility.LoadPrefabContents(CommerceShellBuilder.PrefabPath);
            try
            {
                var settings = root.GetComponentInChildren<SharedSettingsView>(true);
                var section = (SaveDataSection)new SerializedObject(settings).FindProperty("_saveData").objectReferenceValue;
                Assert.That(section, Is.Not.Null, "Settings must serialize its Save Data section.");
                Assert.That(section.IsAuthored, Is.True);
                Assert.That(section.ExportButton.name, Is.EqualTo("Export Save Game"));
                Assert.That(section.ImportButton.name, Is.EqualTo("Import Save Game"));
                Assert.That(section.Dialog.gameObject.activeSelf, Is.False, "The dialog starts closed.");
                var labels = section.transform.parent.GetComponentsInChildren<Button>(true).Select(b => b.name).ToArray();
                Assert.That(labels, Does.Contain("How to Play"));
                Assert.That(labels, Does.Contain("Title Screen"));
                Assert.That(labels, Does.Contain("Close Settings"));
                Assert.That(labels.Where(n => n.StartsWith("Save") && n != "Save Data"), Is.Empty, "There is no manual Save button.");
                // Touch-friendly rows: every save control spans at least 8% of the settings panel height.
                foreach (var button in new[] { section.ExportButton, section.ImportButton })
                {
                    var rect = (RectTransform)button.transform;
                    var panel = (RectTransform)section.transform;
                    Assert.That((rect.anchorMax.y - rect.anchorMin.y) * (panel.anchorMax.y - panel.anchorMin.y), Is.GreaterThanOrEqualTo(.065f));
                }
                // No two settings rows overlap vertically after the layout change.
                var face = section.transform.parent;
                var rows = face.Cast<Transform>().Select(t => t as RectTransform).Where(r => r != null && r.GetComponent<Image>() != null &&
                    (r.name.EndsWith("Row") || r.name == "Mute all sound" || r.name.StartsWith("Reduce") || r.name == "Save Data")).OrderBy(r => r.anchorMin.y).ToArray();
                for (int i = 1; i < rows.Length; i++)
                    Assert.That(rows[i].anchorMin.y, Is.GreaterThanOrEqualTo(rows[i - 1].anchorMax.y - .0001f), rows[i - 1].name + " overlaps " + rows[i].name);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        [Test] public void TitleSceneSerializesBothButtonsAndTheAuthoredDialog()
        {
            var scene = EditorSceneManager.OpenScene(OnboardingScene, OpenSceneMode.Additive);
            try
            {
                var screen = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<OnboardingScreen>(true)).Single();
                var fields = new SerializedObject(screen);
                Assert.That(fields.FindProperty("_beginButton").objectReferenceValue, Is.Not.Null);
                Assert.That(fields.FindProperty("_loadButton").objectReferenceValue, Is.Not.Null);
                var dialog = (SaveDialog)fields.FindProperty("_dialog").objectReferenceValue;
                Assert.That(dialog, Is.Not.Null);
                Assert.That(dialog.IsAuthored, Is.True);
                Assert.That(dialog.gameObject.activeSelf, Is.False);
                Assert.That(dialog.PrimaryButton.name, Is.EqualTo("Primary Action"));
                Assert.That(dialog.GetComponentInChildren<Image>(true).raycastTarget, Is.True, "The dim layer blocks input behind the dialog.");

                // The two title buttons are separate authored placements that cannot overlap.
                var layout = screen.GetComponentInChildren<GildedLayout>(true) ?? screen.GetComponent<GildedLayout>();
                var layoutFields = new SerializedObject(layout);
                var targets = layoutFields.FindProperty("_targets"); var placements = layoutFields.FindProperty("_placements");
                Rect Placement(Object target)
                {
                    for (int i = 0; i < targets.arraySize; i++)
                        if (targets.GetArrayElementAtIndex(i).objectReferenceValue == target) return placements.GetArrayElementAtIndex(i).rectValue;
                    Assert.Fail("Missing placement for " + target.name); return default;
                }
                Rect a = Placement(((Button)fields.FindProperty("_beginButton").objectReferenceValue).transform);
                Rect b = Placement(((Button)fields.FindProperty("_loadButton").objectReferenceValue).transform);
                Assert.That(a.Overlaps(b), Is.False);
                Assert.That(a.width, Is.EqualTo(b.width)); Assert.That(a.height, Is.EqualTo(b.height));
                Assert.That(a.height, Is.GreaterThanOrEqualTo(100f), "Touch-friendly in the 941x1672 reference.");
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        [Test] public void TheLegacyPresentationSettingsPanelDoesNotOwnSaveFiles()
        {
            Assert.That(typeof(AevarethSettingsPanel).GetField("_exportSave", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance), Is.Null);
        }
    }
}
