using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class AtlasContinentVisualTests
    {
        [Test]
        public void SealedArtworkConcealsColorAndRevealRestoresIt()
        {
            var root = new GameObject("Continent", typeof(RectTransform), typeof(Image));
            try
            {
                var image = root.GetComponent<Image>();
                var continent = root.AddComponent<AtlasContinent>();
                var fields = new SerializedObject(continent);
                fields.FindProperty("_artwork").objectReferenceValue = image;
                fields.ApplyModifiedPropertiesWithoutUndo();

                continent.SetUnlockProgress(0f);
                Assert.That(image.color, Is.EqualTo(Color.black));
                continent.SetUnlockProgress(.5f);
                Assert.That(image.color, Is.EqualTo(new Color(.5f, .5f, .5f, 1f)));
                continent.SetUnlockProgress(1f);
                Assert.That(image.color, Is.EqualTo(Color.white));
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void NewlyAuthoredContinentsFollowStoryUnlockWithoutACourse()
        {
            var root = new GameObject("Atlas", typeof(RectTransform), typeof(WorldSelectionView));
            var viewport = new GameObject("Viewport", typeof(RectTransform), typeof(ScrollRect));
            var content = new GameObject("Content", typeof(RectTransform));
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            var unconfigured = ScriptableObject.CreateInstance<MapDefinition>();
            viewport.transform.SetParent(root.transform, false);
            content.transform.SetParent(viewport.transform, false);
            var scroll = viewport.GetComponent<ScrollRect>();
            scroll.content = content.GetComponent<RectTransform>();
            var view = root.GetComponent<WorldSelectionView>();
            var fields = new SerializedObject(view);
            fields.FindProperty("_worldScroll").objectReferenceValue = scroll;
            fields.ApplyModifiedPropertiesWithoutUndo();
            try
            {
                var session = new WorldSession();
                view.Open(null, session, null, null, null);
                var entry = new GameObject("Continent", typeof(RectTransform), typeof(Image), typeof(AtlasContinent));
                entry.transform.SetParent(content.transform, false);
                var image = entry.GetComponent<Image>();
                var continent = entry.GetComponent<AtlasContinent>();
                var entryFields = new SerializedObject(continent);
                entryFields.FindProperty("_map").objectReferenceValue = map;
                entryFields.FindProperty("_artwork").objectReferenceValue = image;
                entryFields.ApplyModifiedPropertiesWithoutUndo();
                map.Id = "test-new-world";
                map.RequiredWorldId = "not-yet-complete";

                view.Open(null, session, null, null, null);
                Assert.That(image.color, Is.EqualTo(Color.black));
                map.RequiredWorldId = string.Empty;
                view.Open(null, session, null, null, null);
                Assert.That(image.color, Is.EqualTo(Color.white), "Story unlock reveals the art even without an authored course.");
                entryFields.Update();
                entryFields.FindProperty("_map").objectReferenceValue = unconfigured;
                entryFields.ApplyModifiedPropertiesWithoutUndo();
                view.Open(null, session, null, null, null);
                Assert.That(image.color, Is.EqualTo(Color.black), "An unfinished map asset stays concealed.");
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(map);
                Object.DestroyImmediate(unconfigured);
            }
        }

        [Test]
        public void WorldUnlockStartsWithSealedContinentAndRestoresItWhenInterrupted()
        {
            ValidationSession.RequireSafeStorage();
            string key = AevarethUiPreferences.ReducedMotionKey;
            bool hadPreference = PlayerPrefs.HasKey(key);
            int previous = PlayerPrefs.GetInt(key);
            var root = new GameObject("Unlock", typeof(RectTransform));
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            root.SetActive(false);
            var reveal = root.AddComponent<WorldUnlockReveal>();
            float last = -1f;
            try
            {
                PlayerPrefs.SetInt(key, 0);
                reveal.Begin(map, null, _ => { }, progress => last = progress);
                Assert.That(last, Is.EqualTo(0f), "The first reveal frame must conceal the continent.");
                reveal.Interrupt();
                Assert.That(last, Is.EqualTo(1f), "Interrupted presentation restores the story-unlocked state.");
            }
            finally
            {
                if (hadPreference) PlayerPrefs.SetInt(key, previous); else PlayerPrefs.DeleteKey(key);
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(map);
            }
        }
    }
}
