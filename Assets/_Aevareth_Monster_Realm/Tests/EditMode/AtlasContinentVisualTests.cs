using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class AtlasContinentVisualTests
    {
        [Test]
        public void EveryAtlasWorldProvidesItsOwnArtworkToTheReveal()
        {
            ValidationSession.RequireSafeStorage();
            var scene = EditorSceneManager.OpenPreviewScene("Assets/_Aevareth_Monster_Realm/Scenes/World Map/World Map.unity");
            try
            {
                var view = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<WorldSelectionView>(true)).Single();
                var continents = view.Scroll.content.GetComponentsInChildren<AtlasContinent>(true);
                var worlds = RealmAdventureCatalog.Load().Worlds;
                Assert.That(continents.Select(continent => continent.Map), Is.EquivalentTo(worlds));
                Assert.That(continents.Select(continent => continent.Artwork), Is.Unique);
                view.Open(null, new WorldSession(), worlds[0], worlds[0], null);
                var lookup = typeof(WorldSelectionView).GetMethod("GetContinentArtwork", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(lookup, Is.Not.Null);
                foreach (var continent in continents)
                {
                    Assert.That(continent.Map, Is.Not.Null);
                    var expected = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Aevareth_Monster_Realm/Art/Worlds/Atlas/Continents/" + continent.Map.Id + ".png");
                    Assert.That(expected, Is.Not.Null, continent.Map.Id);
                    Assert.That(lookup.Invoke(view, new object[] { continent.Map }), Is.SameAs(expected), continent.Map.Id);
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [TestCase("tideglass-coast")]
        [TestCase("emberfall-peaks")]
        public void SavedUnlockRevealAnimatesTheSelectedAtlasContinent(string worldId)
        {
            ValidationSession.RequireSafeStorage();
            var scene = EditorSceneManager.OpenPreviewScene("Assets/_Aevareth_Monster_Realm/Scenes/World Map/World Map.unity");
            string key = AevarethUiPreferences.ReducedMotionKey;
            bool hadPreference = PlayerPrefs.HasKey(key);
            int previous = PlayerPrefs.GetInt(key);
            try
            {
                PlayerPrefs.SetInt(key, 0);
                var reveal = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<WorldUnlockReveal>(true)).Single();
                var fields = new SerializedObject(reveal);
                var imageField = fields.FindProperty("_continent");
                Assert.That(imageField, Is.Not.Null, "The saved reveal needs its own authored continent artwork socket.");
                var image = imageField.objectReferenceValue as Image;
                Assert.That(image, Is.Not.Null, "The reveal socket must be bound in the saved scene.");
                var phase = fields.FindProperty("_phase").objectReferenceValue as Text;
                Assert.That(phase, Is.Not.Null);
                Vector3 authoredScale = image.rectTransform.localScale;
                Vector2 authoredPosition = image.rectTransform.anchoredPosition;
                var fadeField = fields.FindProperty("_fade");
                Assert.That(fadeField, Is.Not.Null, "The reveal needs an authored transition fade.");
                var fade = fadeField.objectReferenceValue as CanvasGroup;
                Assert.That(fade, Is.Not.Null);
                float authoredOpacity = fade.alpha;
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/" + worldId + ".asset");
                var art = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Aevareth_Monster_Realm/Art/Worlds/Atlas/Continents/" + worldId + ".png");
                Assert.That(map, Is.Not.Null);
                Assert.That(art, Is.Not.Null);
                typeof(WorldUnlockReveal).GetMethod("Begin").Invoke(reveal,
                    new object[] { map, null, (System.Action<bool>)(_ => { }), null, art });
                Assert.That(image.sprite, Is.SameAs(art));
                Assert.That(image.color, Is.EqualTo(Color.black), "The selected continent begins as a silhouette.");
                Assert.That(fade.alpha, Is.EqualTo(0f), "The reveal eases in from the course.");
                Assert.That(phase.text, Is.EqualTo("THE ANCIENT SEAL AWAKENS"));
                Assert.That(image.rectTransform.localScale.x, Is.LessThan(authoredScale.x));
                Assert.That(image.rectTransform.anchoredPosition.y, Is.LessThan(authoredPosition.y));
                var frame = typeof(WorldUnlockReveal).GetMethod("ApplyFrame", BindingFlags.Instance | BindingFlags.NonPublic);
                frame.Invoke(reveal, new object[] { 1.4f });
                Assert.That(image.color.r, Is.InRange(.01f, .99f), "The silhouette gradually gains color.");
                frame.Invoke(reveal, new object[] { 2.5f });
                Assert.That(image.color, Is.EqualTo(Color.white), "The same illustrated continent is fully revealed.");
                Assert.That(fade.alpha, Is.EqualTo(authoredOpacity));
                frame.Invoke(reveal, new object[] { 3.5f });
                Assert.That(phase.text, Is.EqualTo("A NEW REALM IS OPEN"));
                Assert.That(image.rectTransform.localScale, Is.EqualTo(authoredScale));
                Assert.That(image.rectTransform.anchoredPosition, Is.EqualTo(authoredPosition));
                frame.Invoke(reveal, new object[] { 5f });
                Assert.That(fade.alpha, Is.EqualTo(0f), "The reveal eases out before returning control.");
                frame.Invoke(reveal, new object[] { 1.4f });
                reveal.Interrupt();
                Assert.That(image.rectTransform.localScale, Is.EqualTo(authoredScale));
                Assert.That(image.rectTransform.anchoredPosition, Is.EqualTo(authoredPosition));
                Assert.That(fade.alpha, Is.EqualTo(authoredOpacity));
            }
            finally
            {
                if (hadPreference) PlayerPrefs.SetInt(key, previous); else PlayerPrefs.DeleteKey(key);
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [Test]
        public void SavedUnlockRevealBindsDistinctAudioClipsToTheExistingSource()
        {
            var scene = EditorSceneManager.OpenPreviewScene("Assets/_Aevareth_Monster_Realm/Scenes/World Map/World Map.unity");
            try
            {
                var reveal = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<WorldUnlockReveal>(true)).Single();
                var fields = new SerializedObject(reveal);
                var audio = (AudioSource)fields.FindProperty("_audio").objectReferenceValue;
                Assert.That(audio, Is.SameAs(reveal.GetComponent<AudioSource>()));
                Assert.That(audio, Is.Not.Null);
                Assert.That(audio.playOnAwake, Is.False);
                Assert.That(audio.loop, Is.False);
                Assert.That(audio.spatialBlend, Is.Zero);
                var clips = new[] { "_chargeCue", "_sealBreakCue", "_resolveCue" }
                    .Select(field => fields.FindProperty(field).objectReferenceValue as AudioClip).ToArray();
                Assert.That(clips, Has.None.Null);
                Assert.That(clips.Distinct().Count(), Is.EqualTo(3));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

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
