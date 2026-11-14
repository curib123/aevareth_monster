using System.Linq;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    /// <summary>Saved-asset bindings for the Settings Graphics Quality block (source/saved prefab inspection, not a rendered check).</summary>
    public sealed class GraphicsQualitySettingsUiTests
    {
        [Test]
        public void SavedSettingsSerializeFiveGraphicsButtonsAndALabelWithoutOverlap()
        {
            var root = PrefabUtility.LoadPrefabContents(CommerceShellBuilder.PrefabPath);
            try
            {
                var settings = root.GetComponentInChildren<SharedSettingsView>(true);
                var so = new SerializedObject(settings);
                var buttons = so.FindProperty("_graphicsButtons");
                Assert.AreEqual(5, buttons.arraySize);
                for (int i = 0; i < 5; i++) Assert.IsNotNull(buttons.GetArrayElementAtIndex(i).objectReferenceValue, "button " + i);
                Assert.IsNotNull(so.FindProperty("_graphicsLabel").objectReferenceValue);
                var markers = so.FindProperty("_graphicsMarkers");
                Assert.AreEqual(4, markers.arraySize, "One authored selection marker per mode.");
                for (int i = 0; i < 4; i++)
                {
                    var marker = (GameObject)markers.GetArrayElementAtIndex(i).objectReferenceValue;
                    Assert.IsNotNull(marker, "marker " + i);
                    Assert.That(marker.transform.parent, Is.SameAs(((Button)buttons.GetArrayElementAtIndex(i).objectReferenceValue).transform));
                    Assert.That(marker.GetComponent<Image>().raycastTarget, Is.False);
                }
                var names = Enumerable.Range(0, 4).Select(i => buttons.GetArrayElementAtIndex(i).objectReferenceValue.name).ToArray();
                CollectionAssert.AreEqual(new[] { "Graphics Auto", "Graphics Smooth", "Graphics Medium", "Graphics High" }, names);
                var face = settings.transform.Find("Settings Controls/Shared Settings Panel") ?? settings.GetComponentsInChildren<RectTransform>(true).First(r => r.name == "Shared Settings Panel");
                var rows = face.Cast<Transform>().Select(t => (RectTransform)t)
                    .Where(r => r.name.EndsWith("Row") || r.name == "Mute all sound" || r.name.StartsWith("Reduce") || r.name == "Save Data" || r.name == "Graphics Quality")
                    .OrderBy(r => r.anchorMin.y).ToArray();
                for (int i = 1; i < rows.Length; i++)
                    Assert.GreaterOrEqual(rows[i].anchorMin.y, rows[i - 1].anchorMax.y, rows[i].name + " overlaps " + rows[i - 1].name);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        [Test]
        public void FpsLimitCyclesThroughAutoThirtyAndSixty()
        {
            int a = SharedSettingsView.NextFpsLimit(0), b = SharedSettingsView.NextFpsLimit(a);
            Assert.AreEqual(30, a); Assert.AreEqual(60, b);
            Assert.AreEqual(0, SharedSettingsView.NextFpsLimit(7), "unknown values return to Auto");
        }
    }
}
