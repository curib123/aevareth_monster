using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Aevareth.Editor
{
    public static partial class PlatformerWorldSceneAuthoring
    {
        private const string DiscoveryArtFolder = CampaignRoot + "Art/Worlds/Platformer/Discoveries";
        private const string DiscoveryAnimationFolder = CampaignRoot + "Animations/PlatformerDiscoveries";
        private const string DiscoveryAtlasPath = DiscoveryArtFolder + "/eyes-and-motes.png";
        private static readonly Dictionary<Sprite, Bounds> DiscoveryVisibleBounds = new Dictionary<Sprite, Bounds>();
        private static readonly string[] DiscoveryMoteNames = { "Leaf", "Droplet", "Ember", "Wind", "Spark", "Shard", "Ray", "Shadow", "Spore", "Rune" };
        /// <summary>Adds presentation to the existing treasure chests without rebuilding a course or changing its data.</summary>
        [MenuItem("Tools/Aevareth/Platformer/Author Elemental Chests")]
        public static void AuthorElementalDiscoveries()
        {
            RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession || PrefabStageUtility.GetCurrentPrefabStage() != null)
                throw new InvalidOperationException("Use a closed, clean batch Editor with AEVARETH_TEST_SESSION and no Prefab Mode.");
            JourneySavePaths.ResolveDirectory(Environment.GetEnvironmentVariable("AEVARETH_TEST_SESSION"));
            DiscoveryVisibleBounds.Clear();
            EnsureDiscoveryFolder(DiscoveryArtFolder);
            EnsureDiscoveryFolder(DiscoveryAnimationFolder);
            var atlas = ImportDiscoveryAtlas();
            var particleMaterial = DiscoveryParticleMaterial(atlas["Glow"].texture);
            for (int index = 0; index < RealmAdventureContent.WorldIds.Length; index++)
            {
                string id = RealmAdventureContent.WorldIds[index];
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(CampaignRoot + "Data/Adventure/Maps/" + id + ".asset");
                if (map == null || EditorUtility.IsDirty(map) || map.Nodes == null || map.Nodes.Any(node => node == null) ||
                    map.Nodes.Count(node => node != null && node.Trigger == NodeTrigger.Treasure) != 4)
                    throw new InvalidOperationException("Preserve this world's incomplete or dirty discovery data: " + id);
                var chestSprites = ImportDiscoveryChest(id);
                var controller = DiscoveryChestController(id, chestSprites);
                var sounds = new[] { "idle", "reaction", "reveal" }.Select(phase =>
                    AssetDatabase.LoadAssetAtPath<AudioClip>(CampaignRoot + "Art/Audio/ElementalDiscoveries/" + id + "-" + phase + ".wav")).ToArray();
                if (sounds.Any(clip => clip == null)) throw new InvalidOperationException("Each discovery needs original idle, reaction and reveal audio: " + id);
                string path = CampaignRoot + "Prefabs/" + (index == 0 ? "VerdantCourse" : index == 1 ? "TideglassPlaceholder" : map.DisplayName.Replace(" ", "") + "Course") + ".prefab";
                Scene scene = default;
                GameObject course = null;
                try
                {
                    if (index == 0)
                    {
                        scene = EditorSceneManager.OpenScene(VerdantScene, OpenSceneMode.Additive);
                        course = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PlatformerAdventureView>(true)).Single().gameObject;
                    }
                    else course = PrefabUtility.LoadPrefabContents(path);
                    bool changed = AuthorWorldDiscoveries(course, map, index, chestSprites, controller, atlas, particleMaterial, sounds);
                    VerifyWorldDiscoveries(course, map);
                    if (changed)
                    {
                        if (index == 0)
                        {
                            EditorSceneManager.MarkSceneDirty(scene);
                            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save " + VerdantScene);
                        }
                        else if (PrefabUtility.SaveAsPrefabAsset(course, path) == null) throw new InvalidOperationException("Could not save " + path);
                    }
                    Debug.Log("ELEMENTAL_DISCOVERIES_" + (changed ? "AUTHORED: " : "PRESERVED: ") + id + "; chests=4");
                }
                finally
                {
                    if (index == 0 && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
                    else if (course != null) PrefabUtility.UnloadPrefabContents(course);
                }
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>Aligns decorative art with painted treads while keeping authored physics and return positions intact.</summary>
        [MenuItem("Tools/Aevareth/Platformer/Align Discovery Painted Treads")]
        public static void AlignDiscoveryPaintedTreads()
        {
            RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession || PrefabStageUtility.GetCurrentPrefabStage() != null)
                throw new InvalidOperationException("Use a closed, clean batch Editor with AEVARETH_TEST_SESSION and no Prefab Mode.");
            JourneySavePaths.ResolveDirectory(Environment.GetEnvironmentVariable("AEVARETH_TEST_SESSION"));
            DiscoveryVisibleBounds.Clear();
            for (int index = 0; index < RealmAdventureContent.WorldIds.Length; index++)
            {
                string id = RealmAdventureContent.WorldIds[index];
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(CampaignRoot + "Data/Adventure/Maps/" + id + ".asset");
                if (map == null) throw new InvalidOperationException("The saved world is missing: " + id);
                string path = CampaignRoot + "Prefabs/" + (index == 0 ? "VerdantCourse" : index == 1 ? "TideglassPlaceholder" : map.DisplayName.Replace(" ", "") + "Course") + ".prefab";
                Scene scene = default; GameObject course = null;
                try
                {
                    if (index == 0)
                    {
                        scene = EditorSceneManager.OpenScene(VerdantScene, OpenSceneMode.Additive);
                        course = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PlatformerAdventureView>(true)).Single().gameObject;
                    }
                    else course = PrefabUtility.LoadPrefabContents(path);
                    bool changed = false;
                    foreach (var motion in course.GetComponentsInChildren<PlatformerDiscoveryMotion>(true))
                    {
                        var fields = new SerializedObject(motion);
                        if (fields.FindProperty("_eyes").arraySize > 0 || index != 1 && index != 4 ||
                            motion.transform.Find("Painted Tread Presentation") != null) continue;
                        const float offset = -.13f;
                        var group = new GameObject("Painted Tread Presentation").transform;
                        group.SetParent(motion.transform, false); group.localPosition = Vector3.up * offset;
                        foreach (string field in new[] { "_artwork", "_glow", "_idleParticles", "_revealParticles" })
                        {
                            var component = fields.FindProperty(field).objectReferenceValue as Component;
                            if (component == null || component.transform.parent != motion.transform)
                                throw new InvalidOperationException("Preserve customized discovery presentation parents for review: " + id + "/" + motion.name);
                            component.transform.SetParent(group, false);
                            RecordDiscoveryOverride(component.transform);
                        }
                        changed = true;
                    }
                    foreach (var node in map.Nodes.Where(node => node.Trigger == NodeTrigger.Treasure))
                    {
                        var point = course.GetComponentsInChildren<PlatformerStoryPoint>(true).Single(item => item.Matches(id, node.Id));
                        var artwork = new SerializedObject(point).FindProperty("_tapArtwork").objectReferenceValue as SpriteRenderer;
                        if (artwork == null) throw new InvalidOperationException("The authored discovery hit artwork is missing: " + id + "/" + node.Id);
                        changed |= FitDiscoveryHitbox(point, artwork);
                    }
                    VerifyWorldDiscoveries(course, map);
                    if (changed)
                    {
                        if (index == 0)
                        {
                            EditorSceneManager.MarkSceneDirty(scene);
                            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save the discovery presentation offsets in " + VerdantScene);
                        }
                        else if (PrefabUtility.SaveAsPrefabAsset(course, path) == null) throw new InvalidOperationException("Could not save discovery presentation offsets in " + path);
                    }
                    Debug.Log("DISCOVERY_PAINTED_TREADS_" + (changed ? "ALIGNED: " : "PRESERVED: ") + id);
                }
                finally
                {
                    if (index == 0 && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
                    else if (course != null) PrefabUtility.UnloadPrefabContents(course);
                }
            }
            AssetDatabase.SaveAssets();
        }

        private static bool AuthorWorldDiscoveries(GameObject course, MapDefinition map, int index,
            Sprite[] chestSprites, RuntimeAnimatorController controller, Dictionary<string, Sprite> atlas, Material material, AudioClip[] sounds)
        {
            if (course == null || course.GetComponent<PlatformerAdventureView>() == null || course.GetComponent<PlatformerStoryPresentation>() == null)
                throw new InvalidOperationException("Extend only a complete, existing saved world: " + map.Id);
            bool changed = false;
            var targets = new List<PlatformerStoryPoint>();
            foreach (var node in map.Nodes.Where(node => node.Trigger == NodeTrigger.Treasure))
            {
                var point = course.GetComponentsInChildren<PlatformerStoryPoint>(true).Single(item => item.Matches(map.Id, node.Id));
                targets.Add(point);
                var fields = new SerializedObject(point);
                var visual = ExplorationVisual(course, map, node.Id);
                const string name = "Elemental Treasure";
                if (visual.transform.Find(name) != null) continue;
                var checkpoint = fields.FindProperty("_checkpoint").objectReferenceValue as Transform;
                if (checkpoint == null) throw new InvalidOperationException("Keep the existing checkpoint binding: " + node.Id);
                float ground = DiscoverySupportTop(course, point.transform.position.x, checkpoint.position.y - .03f);
                foreach (var renderer in visual.GetComponentsInChildren<SpriteRenderer>(true))
                { renderer.enabled = false; RecordDiscoveryOverride(renderer); }
                foreach (var previousAnimation in visual.GetComponentsInChildren<Animator>(true))
                { previousAnimation.enabled = false; RecordDiscoveryOverride(previousAnimation); }
                var root = new GameObject(name).transform;
                root.SetParent(visual.transform, false);
                root.position = new Vector3(point.transform.position.x, ground, 0f);
                root.rotation = Quaternion.identity;
                var parentScale = visual.transform.lossyScale;
                if (Mathf.Abs(parentScale.x) < .0001f || Mathf.Abs(parentScale.y) < .0001f || Mathf.Abs(parentScale.z) < .0001f)
                    throw new InvalidOperationException("Preserve the actor with a singular authored scale: " + node.Id);
                root.localScale = new Vector3(1f / parentScale.x, 1f / parentScale.y, 1f / parentScale.z);
                var contact = new GameObject("Ground Contact").transform; contact.SetParent(root, false);
                Sprite sprite = chestSprites[0];
                const float width = 1.45f;
                var artwork = DiscoverySprite(root, "Artwork", sprite, Vector3.zero, width, Color.white, 5);
                var visible = DiscoveryVisibleGeometry(sprite);
                artwork.transform.localScale = Vector3.one * (width / visible.size.x);
                artwork.transform.localPosition = new Vector3(-visible.center.x * artwork.transform.localScale.x, -visible.min.y * artwork.transform.localScale.y, 0f);
                var glow = DiscoverySprite(root, "Elemental Glow", atlas["Glow"], new Vector3(0f, .4f, 0f), width * .85f,
                    new Color(map.Accent.r, map.Accent.g, map.Accent.b, .08f), 4);
                glow.transform.localScale = Vector3.Scale(glow.transform.localScale, new Vector3(1f, .72f, 1f));
                var idle = DiscoveryParticles(root, "Idle Elemental Motes", atlas[DiscoveryMoteNames[index]], material, map.Accent, index, false, width);
                var reveal = DiscoveryParticles(root, "Reveal Elemental Burst", atlas[DiscoveryMoteNames[index]], material, map.Accent, index, true, width);
                var audio = root.gameObject.AddComponent<AudioSource>();
                audio.playOnAwake = false; audio.loop = false; audio.spatialBlend = 0f; audio.volume = .28f;
                var motion = root.gameObject.AddComponent<PlatformerDiscoveryMotion>();
                var motionFields = new SerializedObject(motion);
                motionFields.FindProperty("_artwork").objectReferenceValue = artwork.transform;
                motionFields.FindProperty("_glow").objectReferenceValue = glow;
                motionFields.FindProperty("_idleParticles").objectReferenceValue = idle;
                motionFields.FindProperty("_revealParticles").objectReferenceValue = reveal;
                motionFields.FindProperty("_audio").objectReferenceValue = audio;
                motionFields.FindProperty("_idleSound").objectReferenceValue = sounds[0];
                motionFields.FindProperty("_reactionSound").objectReferenceValue = sounds[1];
                motionFields.FindProperty("_revealSound").objectReferenceValue = sounds[2];
                TuneDiscoveryMotion(motionFields, index);
                motionFields.ApplyModifiedPropertiesWithoutUndo();
                fields.FindProperty("_tapArtwork").objectReferenceValue = artwork;
                fields.FindProperty("_interactionDistance").floatValue = 2.4f;
                fields.ApplyModifiedPropertiesWithoutUndo();
                FitDiscoveryHitbox(point, artwork);
                var chest = fields.FindProperty("_chest").objectReferenceValue as PlatformerTreasureChest;
                if (chest == null) throw new InvalidOperationException("Keep the existing reward chest authority: " + node.Id);
                var animator = artwork.gameObject.AddComponent<Animator>(); animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false; animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                CampaignReference(chest, "_animator", animator); CampaignReference(chest, "_motion", motion);
                changed = true;
            }
            foreach (var reserve in map.Nodes.Where(n => n.PracticeReserve))
                targets.Add(course.GetComponentsInChildren<PlatformerStoryPoint>(true).Single(p => p.Matches(map.Id, reserve.Id)));
            foreach (var controls in course.GetComponentsInChildren<PlatformerTouchControls>(true))
            {
                var fields = new SerializedObject(controls); var taps = fields.FindProperty("_tapTargets");
                bool same = taps.arraySize == targets.Count;
                for (int i = 0; same && i < targets.Count; i++) same &= taps.GetArrayElementAtIndex(i).objectReferenceValue == targets[i];
                if (same) continue;
                taps.arraySize = targets.Count;
                for (int i = 0; i < targets.Count; i++) taps.GetArrayElementAtIndex(i).objectReferenceValue = targets[i];
                fields.ApplyModifiedPropertiesWithoutUndo(); changed = true;
            }
            return changed;
        }

        private static void TuneDiscoveryMotion(SerializedObject fields, int index)
        {
            fields.FindProperty("_volume").floatValue = .24f;
            fields.FindProperty("_idleAmplitude").floatValue = .005f;
            fields.FindProperty("_strongAmplitude").floatValue = .035f;
            fields.FindProperty("_rotationAmplitude").floatValue = .6f;
            fields.FindProperty("_verticalDrift").floatValue = 0f;
            fields.FindProperty("_idleCycle").floatValue = 7.3f + index * .43f;
            fields.FindProperty("_shakeSeconds").floatValue = .55f;
            fields.FindProperty("_eyesSeconds").floatValue = .28f;
            fields.FindProperty("_revealSeconds").floatValue = .45f;
        }

        private static SpriteRenderer DiscoverySprite(Transform parent, string name, Sprite sprite, Vector3 position, float width, Color tint, int order)
        {
            var go = new GameObject(name, typeof(SpriteRenderer)); go.transform.SetParent(parent, false); go.transform.localPosition = position;
            go.transform.localScale = Vector3.one * (width / DiscoveryVisibleGeometry(sprite).size.x);
            var renderer = go.GetComponent<SpriteRenderer>(); renderer.sprite = sprite; renderer.color = tint; renderer.sortingOrder = order;
            renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
            return renderer;
        }

        private static float DiscoverySupportTop(GameObject course, float x, float expected)
        {
            var supports = course.GetComponentsInChildren<BoxCollider2D>(true)
                .Where(box => box.enabled && !box.isTrigger && box.gameObject.activeSelf && Mathf.Abs(box.transform.eulerAngles.z) < .01f)
                .Select(box => new { Box = box, Left = box.transform.TransformPoint(box.offset - Vector2.right * box.size.x * .5f).x,
                    Right = box.transform.TransformPoint(box.offset + Vector2.right * box.size.x * .5f).x,
                    Top = box.transform.TransformPoint(box.offset + Vector2.up * box.size.y * .5f).y })
                .Where(item => x >= Mathf.Min(item.Left, item.Right) - .01f && x <= Mathf.Max(item.Left, item.Right) + .01f && Mathf.Abs(item.Top - expected) < .75f)
                .OrderBy(item => Mathf.Abs(item.Top - expected)).ToArray();
            if (supports.Length == 0) throw new InvalidOperationException("A discovery needs existing supported terrain at " + x + ", near " + expected);
            return supports[0].Top;
        }

        private static bool FitDiscoveryHitbox(PlatformerStoryPoint point, SpriteRenderer artwork)
        {
            var box = point.GetComponent<BoxCollider2D>();
            var bounds = DiscoveryVisibleGeometry(artwork.sprite);
            var min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            var max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            for (int i = 0; i < 4; i++)
            {
                var corner = new Vector3((i & 1) == 0 ? bounds.min.x : bounds.max.x,
                    (i & 2) == 0 ? bounds.min.y : bounds.max.y, 0f);
                Vector2 local = point.transform.InverseTransformPoint(artwork.transform.TransformPoint(corner));
                min = Vector2.Min(min, local); max = Vector2.Max(max, local);
            }
            var inverse = point.transform.worldToLocalMatrix;
            var padding = new Vector2(new Vector3(inverse.m00, inverse.m01, inverse.m02).magnitude,
                new Vector3(inverse.m10, inverse.m11, inverse.m12).magnitude) * .06f;
            Vector2 offset = (min + max) * .5f, size = max - min + 2f * padding;
            if (box.isTrigger && (box.offset - offset).sqrMagnitude < 1e-8f && (box.size - size).sqrMagnitude < 1e-8f) return false;
            box.isTrigger = true; box.offset = offset; box.size = size;
            RecordDiscoveryOverride(box);
            return true;
        }

        private static void RecordDiscoveryOverride(Object owner)
        {
            if (PrefabUtility.IsPartOfPrefabInstance(owner)) PrefabUtility.RecordPrefabInstancePropertyModifications(owner);
        }

        private static Bounds DiscoveryVisibleGeometry(Sprite sprite)
        {
            if (DiscoveryVisibleBounds.TryGetValue(sprite, out var bounds)) return bounds;
            var source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                string path = AssetDatabase.GetAssetPath(sprite);
                if (!source.LoadImage(File.ReadAllBytes(path))) throw new InvalidOperationException("Cannot inspect the discovery's original silhouette: " + path);
                var factories = new SpriteDataProviderFactories(); factories.Init();
                var provider = factories.GetSpriteEditorDataProviderFromObject(AssetImporter.GetAtPath(path)); provider.InitSpriteEditorDataProvider();
                var retainedRect = provider.GetSpriteRects().SingleOrDefault(rect => rect.name == sprite.name);
                var rect = retainedRect != null ? retainedRect.rect : new Rect(0f, 0f, source.width, source.height);
                var visible = DiscoveryOpaqueBounds(source.GetPixels32(), source.width, new RectInt(Mathf.FloorToInt(rect.x), Mathf.FloorToInt(rect.y),
                    Mathf.FloorToInt(rect.width), Mathf.FloorToInt(rect.height)));
                var localBounds = sprite.bounds;
                Vector3 min = new Vector3(Mathf.LerpUnclamped(localBounds.min.x, localBounds.max.x, (visible.xMin - rect.x) / rect.width),
                    Mathf.LerpUnclamped(localBounds.min.y, localBounds.max.y, (visible.yMin - rect.y) / rect.height), 0f);
                Vector3 max = new Vector3(Mathf.LerpUnclamped(localBounds.min.x, localBounds.max.x, (visible.xMax - rect.x) / rect.width),
                    Mathf.LerpUnclamped(localBounds.min.y, localBounds.max.y, (visible.yMax - rect.y) / rect.height), 0f);
                bounds = new Bounds((min + max) * .5f, max - min); DiscoveryVisibleBounds.Add(sprite, bounds);
                return bounds;
            }
            finally { Object.DestroyImmediate(source); }
        }

        private static ParticleSystem DiscoveryParticles(Transform parent, string name, Sprite sprite, Material material, Color color, int index, bool burst, float width)
        {
            var go = new GameObject(name, typeof(ParticleSystem)); go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, .5f, 0f);
            var particles = go.GetComponent<ParticleSystem>(); particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main;
            main.playOnAwake = false; main.loop = !burst; main.duration = burst ? .5f : 3f; main.useUnscaledTime = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local; main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = burst ? 36 : 12;
            main.startLifetime = burst ? new ParticleSystem.MinMaxCurve(.35f, .8f) : new ParticleSystem.MinMaxCurve(1.1f, 2.1f);
            main.startSpeed = burst ? new ParticleSystem.MinMaxCurve(.6f, 1.5f) : new ParticleSystem.MinMaxCurve(.06f, .17f);
            main.startSize = new ParticleSystem.MinMaxCurve(index == 3 ? .16f : .055f, index == 3 ? .25f : .13f);
            main.startRotation = new ParticleSystem.MinMaxCurve(-Mathf.PI, Mathf.PI);
            main.startColor = new ParticleSystem.MinMaxGradient(Color.Lerp(color, Color.white, .25f), Color.white);
            main.gravityModifier = index == 1 ? -.08f : index == 5 ? .04f : index == 2 ? -.04f : 0f;
            var emission = particles.emission; emission.rateOverTime = burst ? 0f : 1.4f;
            if (burst) emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)(index == 4 ? 22 : 16)) });
            var shape = particles.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Circle; shape.radius = width * .28f;
            shape.radiusThickness = burst ? .2f : 1f; shape.arc = 360f;
            var velocity = particles.velocityOverLifetime; velocity.enabled = true; velocity.space = ParticleSystemSimulationSpace.Local;
            velocity.y = index == 5 ? -.06f : index == 1 || index == 2 || index == 8 ? .14f : .04f;
            if (index == 3 || index == 7 || index == 9) velocity.orbitalZ = burst ? .65f : .22f;
            var spin = particles.rotationOverLifetime; spin.enabled = true; spin.z = index == 3 ? 1.2f : index == 0 || index == 5 ? .5f : .18f;
            var sheet = particles.textureSheetAnimation; sheet.enabled = true; sheet.mode = ParticleSystemAnimationMode.Sprites; sheet.AddSprite(sprite);
            var fade = particles.colorOverLifetime; fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(burst ? .72f : .34f, .15f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            var size = particles.sizeOverLifetime; size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, .35f), new Keyframe(.25f, 1), new Keyframe(1, .15f)));
            var renderer = particles.GetComponent<ParticleSystemRenderer>(); renderer.sharedMaterial = material; renderer.sortingOrder = 8;
            renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off; renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return particles;
        }

        private static Material DiscoveryParticleMaterial(Texture texture)
        {
            string path = DiscoveryArtFolder + "/DiscoveryParticles.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            var source = AssetDatabase.LoadAssetAtPath<Material>(CampaignRoot + "Art/VFX/elemental-mist.mat");
            if (source == null) throw new InvalidOperationException("The existing Android-compatible elemental particle material is missing.");
            material = new Material(source) { name = "DiscoveryParticles", mainTexture = texture };
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static Dictionary<string, Sprite> ImportDiscoveryAtlas()
        {
            string[] names = { "Eye", "Glow", "Leaf", "Droplet", "Ember", "Wind", "Spark", "Shard", "Ray", "Shadow", "Spore", "Rune" };
            return ImportDiscoverySprites(DiscoveryAtlasPath, 4, 3, names, false).ToDictionary(sprite => sprite.name);
        }

        private static Sprite[] ImportDiscoveryChest(string id) => ImportDiscoverySprites(DiscoveryArtFolder + "/" + id + "-chest.png", 3, 1,
            new[] { "Closed", "Opening", "Open" }, true);

        private static Sprite[] ImportDiscoverySprites(string path, int columns, int rows, string[] names, bool chest, bool fixedFrames = false)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("The finished transparent discovery artwork is missing: " + path);
            importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = 100f; importer.alphaIsTransparency = true; importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear; importer.wrapMode = TextureWrapMode.Clamp; importer.maxTextureSize = 2048;
            importer.npotScale = TextureImporterNPOTScale.None;
            var textureSettings = new TextureImporterSettings(); importer.ReadTextureSettings(textureSettings);
            textureSettings.spriteMeshType = SpriteMeshType.FullRect; importer.SetTextureSettings(textureSettings);
            var android = importer.GetPlatformTextureSettings("Android"); android.overridden = true; android.maxTextureSize = 2048;
            android.format = TextureImporterFormat.ASTC_6x6; importer.SetPlatformTextureSettings(android);
            var source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!source.LoadImage(File.ReadAllBytes(path))) throw new InvalidOperationException("Cannot inspect discovery source alpha: " + path);
                var pixels = source.GetPixels32();
                var factories = new SpriteDataProviderFactories(); factories.Init();
                var provider = factories.GetSpriteEditorDataProviderFromObject(importer); provider.InitSpriteEditorDataProvider();
                var existing = provider.GetSpriteRects().ToDictionary(rect => rect.name);
                var tight = new RectInt[names.Length];
                var soft = new RectInt[names.Length];
                var cells = new RectInt[names.Length];
                for (int i = 0; i < tight.Length; i++)
                {
                    int column = i % columns, row = i / columns;
                    int left = column * source.width / columns, right = (column + 1) * source.width / columns;
                    int bottom = (rows - 1 - row) * source.height / rows, top = (rows - row) * source.height / rows;
                    cells[i] = new RectInt(left, bottom, right - left, top - bottom);
                    tight[i] = DiscoveryOpaqueBounds(pixels, source.width, cells[i]);
                    // Keep soft light and antialiasing in the imported sprite; solid alpha owns physical ground/scale only.
                    soft[i] = DiscoveryOpaqueBounds(pixels, source.width, cells[i], 2, 4);
                }
                var rects = new List<SpriteRect>();
                for (int i = 0; i < names.Length; i++)
                {
                    Rect rect = new Rect(soft[i].x, soft[i].y, soft[i].width, soft[i].height);
                    Vector2 pivot = new Vector2(((tight[i].xMin + tight[i].xMax) * .5f - rect.x) / rect.width,
                        ((tight[i].yMin + tight[i].yMax) * .5f - rect.y) / rect.height);
                    if (chest)
                    {
                        int cellX = cells[i].x;
                        float left = soft.Select((value, n) => value.xMin - cells[n].x).Min();
                        float right = soft.Select((value, n) => value.xMax - cells[n].x).Max();
                        float bottom = soft.Min(value => value.yMin), top = soft.Max(value => value.yMax);
                        rect = new Rect(cellX + left, bottom, right - left, top - bottom);
                        pivot = new Vector2(((tight[0].xMin + tight[0].xMax) * .5f - left) / rect.width, (tight[0].yMin - bottom) / rect.height);
                    }
                    if (fixedFrames)
                    {
                        var cell = cells[i];
                        rect = new Rect(cell.x, cell.y, cell.width, cell.height);
                        pivot = new Vector2(.5f, .5f);
                    }
                    rects.Add(new SpriteRect { name = names[i], rect = rect, pivot = pivot, alignment = SpriteAlignment.Custom,
                        spriteID = existing.TryGetValue(names[i], out var retained) ? retained.spriteID : GUID.Generate() });
                }
                bool changed = existing.Count != rects.Count || rects.Any(rect => !existing.TryGetValue(rect.name, out var retained) ||
                    retained.rect != rect.rect || retained.pivot != rect.pivot);
                if (changed)
                {
                    provider.SetSpriteRects(rects.ToArray());
                    provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(rects.Select(rect => new SpriteNameFileIdPair(rect.name, rect.spriteID)).ToArray());
                    provider.Apply(); importer.SaveAndReimport();
                }
            }
            finally { Object.DestroyImmediate(source); }
            var imported = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToDictionary(sprite => sprite.name);
            return names.Select(name => imported[name]).ToArray();
        }

        private static RectInt DiscoveryOpaqueBounds(Color32[] pixels, int width, RectInt cell, byte alpha = 180, int padding = 0)
        {
            int left = cell.xMax, right = cell.xMin, bottom = cell.yMax, top = cell.yMin;
            for (int y = cell.yMin; y < cell.yMax; y++)
                for (int x = cell.xMin; x < cell.xMax; x++)
                    if (pixels[y * width + x].a >= alpha)
                    { left = Math.Min(left, x); right = Math.Max(right, x); bottom = Math.Min(bottom, y); top = Math.Max(top, y); }
            if (right <= left || top <= bottom) throw new InvalidOperationException("A discovery atlas cell has no finished visible artwork.");
            left = Mathf.Max(cell.xMin, left - padding); right = Mathf.Min(cell.xMax - 1, right + padding);
            bottom = Mathf.Max(cell.yMin, bottom - padding); top = Mathf.Min(cell.yMax - 1, top + padding);
            return new RectInt(left, bottom, right - left + 1, top - bottom + 1);
        }

        private static RuntimeAnimatorController DiscoveryChestController(string id, Sprite[] sprites)
        {
            string folder = DiscoveryAnimationFolder + "/" + id; EnsureDiscoveryFolder(folder);
            string path = folder + "/Chest.controller";
            var current = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(path);
            if (current != null) return current;
            var idle = DiscoveryChestClip(folder, "Idle", true, new[] { sprites[0], sprites[0] }, new[] { 0f, 3f });
            var opening = DiscoveryChestClip(folder, "Opening", false, new[] { sprites[0], sprites[1], sprites[2], sprites[2] }, new[] { 0f, .12f, .3f, .6f });
            var opened = DiscoveryChestClip(folder, "Opened", true, new[] { sprites[2], sprites[2] }, new[] { 0f, 1f });
            var controller = AnimatorController.CreateAnimatorControllerAtPath(path); controller.AddParameter("Open", AnimatorControllerParameterType.Bool);
            var machine = controller.layers[0].stateMachine;
            var rest = machine.AddState("Idle"); rest.motion = idle; machine.defaultState = rest;
            var start = machine.AddState("Opening"); start.motion = opening;
            var end = machine.AddState("Opened"); end.motion = opened;
            var open = rest.AddTransition(start); open.hasExitTime = false; open.duration = 0f; open.AddCondition(AnimatorConditionMode.If, 0f, "Open");
            var finish = start.AddTransition(end); finish.hasExitTime = true; finish.exitTime = 1f; finish.duration = 0f;
            return controller;
        }

        private static AnimationClip DiscoveryChestClip(string folder, string name, bool loop, Sprite[] sprites, float[] times)
        {
            var clip = new AnimationClip { name = name, frameRate = 30f };
            AnimationUtility.SetObjectReferenceCurve(clip, EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite"),
                sprites.Select((sprite, index) => new ObjectReferenceKeyframe { time = times[index], value = sprite }).ToArray());
            var settings = AnimationUtility.GetAnimationClipSettings(clip); settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings); AssetDatabase.CreateAsset(clip, folder + "/" + name + ".anim");
            return clip;
        }

        private static void EnsureDiscoveryFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int split = path.LastIndexOf('/'); string parent = path.Substring(0, split); EnsureDiscoveryFolder(parent);
            AssetDatabase.CreateFolder(parent, path.Substring(split + 1));
        }

        private static void VerifyWorldDiscoveries(GameObject course, MapDefinition map)
        {
            foreach (var node in map.Nodes.Where(node => node.Trigger == NodeTrigger.Treasure))
            {
                var point = course.GetComponentsInChildren<PlatformerStoryPoint>(true).Single(item => item.Matches(map.Id, node.Id));
                var fields = new SerializedObject(point);
                if (fields.FindProperty("_tapArtwork").objectReferenceValue == null || fields.FindProperty("_checkpoint").objectReferenceValue == null)
                    throw new InvalidOperationException("The authored deliberate-tap target or retained checkpoint is missing: " + map.Id + "/" + node.Id);
                var owner = fields.FindProperty("_chest").objectReferenceValue;
                if (owner == null || new SerializedObject(owner).FindProperty("_motion").objectReferenceValue == null)
                    throw new InvalidOperationException("The existing discovery authority must bind its authored motion: " + map.Id + "/" + node.Id);
            }
        }
    }
}
