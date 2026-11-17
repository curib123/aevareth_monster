using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>Narrow, explicit binding of deliberate discovery taps to the existing gesture surface.</summary>
    public static class PlatformerDiscoveryAuthoring
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";

        [MenuItem("Tools/Aevareth/Platformer/Bind Deliberate Discoveries")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            foreach (string prefab in PlatformerCourseAudit.CoursePrefabs.Skip(1))
            {
                string path = Root + "Prefabs/" + prefab;
                var course = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    Bind(course);
                    if (PrefabUtility.SaveAsPrefabAsset(course, path) == null) throw new InvalidOperationException(path);
                }
                finally { PrefabUtility.UnloadPrefabContents(course); }
            }
            // Verdant's additional actors belong to its saved scene, not the base template.
            var scene = EditorSceneManager.OpenScene(VerdantLinearCourseAuthoring.ScenePath, OpenSceneMode.Single);
            var verdant = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
            Bind(verdant.gameObject);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save Verdant discovery bindings.");
            AssetDatabase.SaveAssets();
        }

        public static void AuthorArtwork()
        {
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            AdventureArtworkImport.Import();
            foreach (string world in RealmAdventureContent.WorldIds)
            {
                int index = Array.IndexOf(RealmAdventureContent.WorldIds, world);
                if (index == 0)
                {
                    var scene = EditorSceneManager.OpenScene(VerdantLinearCourseAuthoring.ScenePath, OpenSceneMode.Single);
                    var root = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PlatformerAdventureView>(true)).Single().gameObject;
                    ApplyArtwork(root, world, index); Bind(root);
                    EditorSceneManager.MarkSceneDirty(scene);
                    if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException(world);
                }
                else
                {
                    string path = Root + "Prefabs/" + PlatformerCourseAudit.CoursePrefabs[index];
                    var root = PrefabUtility.LoadPrefabContents(path);
                    try { ApplyArtwork(root, world, index); Bind(root); PrefabUtility.SaveAsPrefabAsset(root, path); }
                    finally { PrefabUtility.UnloadPrefabContents(root); }
                }
            }
            AssetDatabase.SaveAssets();
        }

        private static void ApplyArtwork(GameObject course, string world, int index)
        {
            var reveal = course.GetComponentInChildren<PlatformerLegendaryReveal>(true);
            var fields = new SerializedObject(reveal);
            if (fields.FindProperty("_hidingSprite").objectReferenceValue != null) return;
            var visual = (Transform)fields.FindProperty("_artwork").objectReferenceValue;
            var renderer = visual.GetComponentsInChildren<SpriteRenderer>(true).Where(s => s.sprite != null)
                .OrderByDescending(s => s.bounds.size.sqrMagnitude).First();
            var original = new GameObject("Revealed Legendary", typeof(SpriteRenderer));
            original.transform.SetParent(renderer.transform.parent, false);
            original.transform.localPosition = renderer.transform.localPosition;
            original.transform.localScale = renderer.transform.localScale;
            var creature = original.GetComponent<SpriteRenderer>(); creature.sprite = renderer.sprite;
            creature.sharedMaterial = renderer.sharedMaterial; creature.sortingOrder = renderer.sortingOrder + 1;
            creature.sortingLayerID = renderer.sortingLayerID; original.SetActive(false);
            foreach (var animator in visual.GetComponentsInChildren<Animator>(true)) animator.enabled = false;
            renderer.sprite = AssetDatabase.LoadAllAssetsAtPath(AdventureArtworkImport.Folder + world + ".png").OfType<Sprite>().Single();
            renderer.color = Color.white;
            float size = index == 6 ? 2.2f : 1.6f;
            float scale = size / renderer.sprite.bounds.size.y;
            var parentScale = renderer.transform.parent.lossyScale;
            renderer.transform.localScale = new Vector3(scale / Mathf.Abs(parentScale.x), scale / Mathf.Abs(parentScale.y), 1);
            renderer.transform.position = new Vector3(visual.position.x, visual.position.y, visual.position.z);
            fields.FindProperty("_artwork").objectReferenceValue = renderer.transform;
            fields.FindProperty("_hidingSprite").objectReferenceValue = renderer;
            fields.FindProperty("_revealedCreature").objectReferenceValue = original;
            fields.FindProperty("_elementMotion").intValue = index;
            var particles = (ParticleSystem)fields.FindProperty("_particles").objectReferenceValue;
            var ambient = UnityEngine.Object.Instantiate(particles, particles.transform.parent);
            ambient.name = "Idle Elemental Clues"; ambient.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ambient.main; main.loop = true; main.playOnAwake = false; main.maxParticles = 12; main.startSpeed = .15f;
            var emission = ambient.emission; emission.SetBursts(Array.Empty<ParticleSystem.Burst>()); emission.rateOverTime = 2;
            fields.FindProperty("_ambient").objectReferenceValue = ambient;
            fields.ApplyModifiedPropertiesWithoutUndo();
            // Keep the encounter's real identity secret until the deliberate reveal.
            foreach (var label in visual.GetComponentsInChildren<TextMesh>(true)) label.gameObject.SetActive(false);
        }

        public static void Bind(GameObject course)
        {
            var targets = course.GetComponentsInChildren<PlatformerStoryPoint>(true).Where(p => p.RequiresTap).ToArray();
            var presentation = course.GetComponent<PlatformerStoryPresentation>();
            // The base Verdant template intentionally has no scene-owned actor presentation.
            if (presentation == null && targets.Length == 0) return;
            if (presentation == null) throw new InvalidOperationException("Missing actor presentation: " + course.name);
            var actors = new SerializedObject(presentation).FindProperty("_actors");
            foreach (var point in targets)
            {
                GameObject visual = null;
                for (int i = 0; i < actors.arraySize; i++)
                {
                    var actor = actors.GetArrayElementAtIndex(i);
                    if (point.Matches(actor.FindPropertyRelative("WorldId").stringValue, actor.FindPropertyRelative("LocationId").stringValue))
                    { visual = actor.FindPropertyRelative("Visual").objectReferenceValue as GameObject; break; }
                }
                var art = visual != null ? visual.GetComponentsInChildren<SpriteRenderer>(true)
                    .Where(s => s.name != "Revealed Legendary")
                    .Where(s => s.sprite != null).OrderByDescending(s => s.bounds.size.sqrMagnitude).FirstOrDefault() : null;
                if (art == null) throw new InvalidOperationException("Missing discovery artwork: " + point.name);
                var fields = new SerializedObject(point);
                fields.FindProperty("_tapArtwork").objectReferenceValue = art;
                fields.ApplyModifiedPropertiesWithoutUndo();
            }
            foreach (var controls in course.GetComponentsInChildren<PlatformerTouchControls>(true))
            {
                var fields = new SerializedObject(controls);
                var bindings = fields.FindProperty("_tapTargets");
                bindings.arraySize = targets.Length;
                for (int i = 0; i < targets.Length; i++) bindings.GetArrayElementAtIndex(i).objectReferenceValue = targets[i];
                fields.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }
}
