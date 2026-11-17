using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Editor
{
    /// <summary>Read-only camera captures of saved discoveries and sampled presentation beats.</summary>
    public static class ElementalDiscoveryPreview
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

        [Serializable] private sealed class Receipt
        {
            public string Evidence = "Native EditMode camera images of saved course scenes. Eye, shake, particle and chest-open presentation beats are explicitly sampled; these images do not verify PlayMode input, battle transitions, persistence, device behavior or audio.";
            public string UnityVersion, TestSession;
            public string[] Images;
        }

        [MenuItem("Tools/Aevareth/Platformer/Capture Elemental Discovery Previews")]
        public static void Capture()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with an explicit AEVARETH_TEST_SESSION.");
            string session = Environment.GetEnvironmentVariable("AEVARETH_TEST_SESSION");
            JourneySavePaths.ResolveDirectory(session);
            string selected = Environment.GetEnvironmentVariable("AEVARETH_AUTHOR_WORLD");
            if (!string.IsNullOrWhiteSpace(selected) && !RealmAdventureContent.WorldIds.Contains(selected))
                throw new InvalidOperationException("Select a canonical world for discovery previews.");
            string output = Path.GetFullPath("Logs/ElementalDiscoveries/Previews");
            Directory.CreateDirectory(output);
            var images = new List<string>();
            foreach (string id in string.IsNullOrWhiteSpace(selected) ? RealmAdventureContent.WorldIds : new[] { selected })
            {
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/" + id + ".asset");
                if (map == null) throw new InvalidOperationException("The saved world definition is missing: " + id);
                var scene = EditorSceneManager.OpenPreviewScene(Root + "Scenes/Platformer/" + map.DisplayName + ".unity");
                try
                {
                    var course = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                    course.gameObject.SetActive(true);
                    var viewFields = new SerializedObject(course);
                    (viewFields.FindProperty("_pauseRoot").objectReferenceValue as GameObject)?.SetActive(false);
                    var camera = course.CourseCamera;
                    if (camera == null) throw new InvalidOperationException("A discovery preview needs its saved course camera.");
                    camera.scene = scene;
                    var follow = camera.GetComponent<PlatformerCamera>();
                    typeof(PlatformerCamera).GetField("_camera", PrivateInstance).SetValue(follow, camera);
                    var canvas = course.GetComponentsInChildren<Canvas>(true).Single(item => item.name == "Platformer HUD");
                    canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 1f;
                    var parallax = course.GetComponentsInChildren<PlatformerParallax>(true);
                    foreach (var layer in parallax) typeof(PlatformerParallax).GetMethod("OnEnable", PrivateInstance).Invoke(layer, null);
                    var secret = map.Nodes.Single(node => WorldSession.HiddenLegendary(node) != null);
                    var treasure = map.Nodes.First(node => node.Trigger == NodeTrigger.Treasure);
                    foreach (var node in new[] { secret, treasure })
                    {
                        bool legendary = node == secret;
                        var point = course.GetComponentsInChildren<PlatformerStoryPoint>(true).Single(item => item.Matches(id, node.Id));
                        if (!point.RestoreCheckpoint()) throw new InvalidOperationException("The saved discovery checkpoint is missing: " + id + "/" + node.Id);
                        var pointFields = new SerializedObject(point);
                        var owner = pointFields.FindProperty(legendary ? "_legendaryReveal" : "_chest").objectReferenceValue;
                        var motion = owner != null ? new SerializedObject(owner).FindProperty("_motion").objectReferenceValue as PlatformerDiscoveryMotion : null;
                        if (motion == null) throw new InvalidOperationException("Author the actual saved discovery presentation before previewing: " + id + "/" + node.Id);
                        for (var parent = motion.transform; parent != null && parent != course.transform; parent = parent.parent) parent.gameObject.SetActive(true);
                        var motionFields = new SerializedObject(motion);
                        var artwork = motionFields.FindProperty("_artwork").objectReferenceValue as Transform;
                        var idle = motionFields.FindProperty("_idleParticles").objectReferenceValue as ParticleSystem;
                        var burst = motionFields.FindProperty("_revealParticles").objectReferenceValue as ParticleSystem;
                        typeof(PlatformerDiscoveryMotion).GetMethod("Capture", PrivateInstance).Invoke(motion, null);
                        float originalSize = camera.orthographicSize;
                        string label = legendary ? "legendary" : "chest";
                        Render("context", false);
                        Render(legendary ? "eyes" : "closed", true);
                        if (legendary) Render("reveal", true);
                        else
                        {
                            var animator = new SerializedObject(owner).FindProperty("_animator").objectReferenceValue as Animator;
                            var opened = animator.runtimeAnimatorController.animationClips.Single(clip => clip.name == "Opened");
                            opened.SampleAnimation(animator.gameObject, .1f);
                            Render("opened", true);
                        }
                        camera.orthographicSize = originalSize;
                        idle?.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                        burst?.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

                        void Render(string state, bool detail)
                        {
                            bool reveal = state == "reveal" || state == "opened";
                            typeof(PlatformerDiscoveryMotion).GetMethod("Pose", PrivateInstance).Invoke(motion,
                                new object[] { state == "eyes" ? .025f : 0f, 0f, state == "eyes" ? 1.1f : 0f });
                            typeof(PlatformerDiscoveryMotion).GetMethod("ApplyEyes", PrivateInstance).Invoke(motion,
                                new object[] { legendary && state != "context" ? .9f : 0f, reveal ? .9f : .35f });
                            idle?.Simulate(1.1f, true, true, true);
                            if (reveal) burst?.Simulate(.22f, true, true, true);
                            canvas.enabled = !detail;
                            string path = Path.Combine(output, id + "-" + label + "-" + state + ".png");
                            StartupSceneBuilder.RenderPreview(canvas, camera, 540, 960, path, () =>
                            {
                                follow.SnapToTarget();
                                if (detail)
                                {
                                    camera.orthographicSize = Mathf.Max(2.4f, artwork.GetComponent<SpriteRenderer>().bounds.size.y * .75f);
                                    camera.transform.position = new Vector3(motion.transform.position.x, motion.transform.position.y + 1.15f, camera.transform.position.z);
                                }
                                foreach (var layer in parallax) typeof(PlatformerParallax).GetMethod("LateUpdate", PrivateInstance).Invoke(layer, null);
                                foreach (var safe in canvas.GetComponentsInChildren<AevarethSafeArea>(true)) typeof(AevarethSafeArea).GetMethod("Apply", PrivateInstance).Invoke(safe, null);
                            });
                            images.Add(path);
                        }
                    }
                }
                finally { EditorSceneManager.ClosePreviewScene(scene); }
            }
            File.WriteAllText(Path.Combine(output, "receipt.json"), JsonUtility.ToJson(new Receipt
            { UnityVersion = Application.unityVersion, TestSession = session, Images = images.ToArray() }, true));
            Debug.Log("ELEMENTAL_DISCOVERY_PREVIEWS_CAPTURED: " + images.Count + "; " + output);
        }
    }
}
