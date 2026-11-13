using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>
    /// Explicit, additive authoring of the Falling Star's visible events into the saved courses: the question-mark marker, the story
    /// props (a blocked path, a dark landmark, a trapped traveler, the dark fragment, the world's recovery) and the labels and idle
    /// characters of the story steps. Everything is placed on the existing road beside the existing story points; no terrain, actor
    /// or checkpoint moves. Safe to run again: the container it owns is rebuilt. Never runs on import, startup or Play Mode entry.
    /// Select one world with AEVARETH_AUTHOR_WORLD.
    /// </summary>
    public static class FallingStarCourseAuthoring
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private const string ArtFolder = Root + "Art/Worlds/Platformer/Star/";
        private const string ManifestPath = "tools/artwork/falling-star/manifest.json";
        private const string VerdantScene = Root + "Scenes/Platformer/Verdant Reach.unity";
        private const string ContainerName = "Falling Star Story";

        private static readonly Dictionary<string, string> Courses = new Dictionary<string, string>
        {
            ["tideglass-coast"] = "TideglassPlaceholder", ["emberfall-peaks"] = "EmberfallPeaksCourse", ["zephyr-heights"] = "ZephyrHeightsCourse",
            ["stormforge-reach"] = "StormforgeReachCourse", ["frostveil-expanse"] = "FrostveilExpanseCourse", ["dawnspire-sanctuary"] = "DawnspireSanctuaryCourse",
            ["umbral-hollow"] = "UmbralHollowCourse", ["venomfen-marsh"] = "VenomfenMarshCourse", ["astral-reverie"] = "AstralReverieCourse",
        };

        // Per world: the colors of its recovery sparkle and its ambient effect, and how many landmarks go dark with the site.
        private sealed class Look
        {
            public Color Burst, AmbientA, AmbientB;
            public Vector2 Drift;
            public float AmbientRate, AmbientSize;
            public int SiteLandmarks = 1;
        }

        private static readonly Look[] Looks =
        {
            new Look { Burst = new Color(.65f, 1f, .5f), AmbientA = new Color(.7f, 1f, .5f), AmbientB = new Color(1f, .95f, .55f), Drift = new Vector2(.2f, -.5f), AmbientRate = 7f, AmbientSize = .18f },
            new Look { Burst = new Color(.5f, .9f, 1f), AmbientA = new Color(.6f, .95f, 1f), AmbientB = Color.white, Drift = new Vector2(0f, .7f), AmbientRate = 8f, AmbientSize = .16f },
            new Look { Burst = new Color(1f, .62f, .2f), AmbientA = new Color(1f, .55f, .15f), AmbientB = new Color(1f, .85f, .4f), Drift = new Vector2(0f, 1.1f), AmbientRate = 9f, AmbientSize = .14f },
            new Look { Burst = new Color(.9f, 1f, 1f), AmbientA = Color.white, AmbientB = new Color(.75f, .95f, 1f), Drift = new Vector2(2.6f, .1f), AmbientRate = 7f, AmbientSize = .22f },
            new Look { Burst = new Color(1f, .95f, .4f), AmbientA = new Color(1f, .95f, .35f), AmbientB = new Color(.55f, .8f, 1f), Drift = new Vector2(0f, .2f), AmbientRate = 10f, AmbientSize = .12f, SiteLandmarks = 2 },
            new Look { Burst = new Color(.7f, .92f, 1f), AmbientA = new Color(.85f, .95f, 1f), AmbientB = Color.white, Drift = new Vector2(.1f, -.6f), AmbientRate = 8f, AmbientSize = .14f },
            new Look { Burst = new Color(1f, .9f, .5f), AmbientA = new Color(1f, .9f, .5f), AmbientB = new Color(1f, .97f, .8f), Drift = new Vector2(0f, .5f), AmbientRate = 7f, AmbientSize = .16f },
            new Look { Burst = new Color(.78f, .58f, 1f), AmbientA = new Color(.8f, .65f, 1f), AmbientB = new Color(.95f, .9f, 1f), Drift = new Vector2(.1f, .15f), AmbientRate = 6f, AmbientSize = .13f, SiteLandmarks = 3 },
            new Look { Burst = new Color(.6f, 1f, .55f), AmbientA = new Color(.55f, 1f, .6f), AmbientB = new Color(.8f, .6f, 1f), Drift = new Vector2(0f, .6f), AmbientRate = 8f, AmbientSize = .15f },
            new Look { Burst = new Color(1f, .75f, .92f), AmbientA = new Color(1f, .8f, .95f), AmbientB = new Color(1f, .95f, .6f), Drift = new Vector2(0f, .3f), AmbientRate = 9f, AmbientSize = .14f },
        };

        private static readonly Color Dim = new Color(.36f, .33f, .46f, 1f);
        private static readonly Color Gloom = new Color(.66f, .62f, .76f, 1f);

        [Serializable] private sealed class ManifestEntry { public string name; public string pivot; public int pixelsPerUnit; }
        [Serializable] private sealed class Manifest { public ManifestEntry[] sprites; }

        private sealed class Art
        {
            public Sprite Marker, ShardDark, ShardCalm, Vines, Patch, Cocoon, CoreDark, CoreBright;
        }

        private sealed class Spot { public Vector2 Position; public GameObject Visual; public int Layer, Order; }

        /// <summary>The story records and nodes first, then the course art, in one Editor session.</summary>
        [MenuItem("Tools/Aevareth/Story/Apply Falling Star Story And Courses")]
        public static void ApplyEverything()
        {
            FallingStarAuthoring.Apply();
            Author();
        }

        [MenuItem("Tools/Aevareth/Story/Author Falling Star Courses")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Run in a closed batch Unity Editor with an isolated AEVARETH_TEST_SESSION.");
            string only = Environment.GetEnvironmentVariable("AEVARETH_AUTHOR_WORLD");
            var art = ConfigureArt();
            foreach (var world in FallingStarStory.Worlds)
            {
                if (!string.IsNullOrEmpty(only) && world.Id != only) continue;
                AuthorWorld(world, art);
                Debug.Log("FALLING_STAR_COURSE_AUTHORED " + world.Id);
            }
            AssetDatabase.SaveAssets();
        }

        // ---- Art import --------------------------------------------------------------------------------------------------

        private static Art ConfigureArt()
        {
            string manifestFile = Path.Combine(Directory.GetCurrentDirectory(), ManifestPath);
            var manifest = JsonUtility.FromJson<Manifest>(File.ReadAllText(manifestFile));
            foreach (var entry in manifest.sprites)
            {
                string path = ArtFolder + entry.name + ".png";
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path) ?? throw new InvalidOperationException("Missing artwork " + path);
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = entry.pixelsPerUnit;
                importer.mipmapEnabled = false;
                importer.isReadable = false;
                importer.alphaIsTransparency = true;
                importer.filterMode = FilterMode.Bilinear;
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteAlignment = (int)(entry.pivot == "bottom" ? SpriteAlignment.BottomCenter : SpriteAlignment.Center);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                importer.SetTextureSettings(settings);
                int max = entry.name == "quest-marker" ? 256 : 1024;
                importer.maxTextureSize = max;
                importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
                {
                    name = "Android", overridden = true, maxTextureSize = max, format = TextureImporterFormat.ASTC_6x6,
                    textureCompression = TextureImporterCompression.Compressed,
                });
                importer.SaveAndReimport();
            }
            Sprite Load(string name) => AssetDatabase.LoadAssetAtPath<Sprite>(ArtFolder + name + ".png") ?? throw new InvalidOperationException("Missing sprite " + name);
            return new Art
            {
                Marker = Load("quest-marker"), ShardDark = Load("star-shard-dark"), ShardCalm = Load("star-shard-calm"), Vines = Load("star-blight-vines"),
                Patch = Load("star-blight-patch"), Cocoon = Load("ice-cocoon"), CoreDark = Load("star-core-dark"), CoreBright = Load("star-core-bright"),
            };
        }

        // ---- Course ------------------------------------------------------------------------------------------------------

        private static void AuthorWorld(StoryWorld world, Art art)
        {
            if (world.Id == "verdant-reach")
            {
                var scene = EditorSceneManager.OpenScene(VerdantScene, OpenSceneMode.Single);
                var view = UnityEngine.Object.FindObjectsByType<PlatformerAdventureView>(FindObjectsInactive.Include, FindObjectsSortMode.None).Single();
                AuthorCourse(view.gameObject, world, art);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save " + VerdantScene);
                return;
            }
            string path = Root + "Prefabs/" + Courses[world.Id] + ".prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                AuthorCourse(root, world, art);
                if (PrefabUtility.SaveAsPrefabAsset(root, path) == null) throw new InvalidOperationException("Could not save " + path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static void AuthorCourse(GameObject root, StoryWorld world, Art art)
        {
            var presentation = root.GetComponent<PlatformerStoryPresentation>() ?? throw new InvalidOperationException(world.Id + ": no story presentation.");
            var guide = root.GetComponentInChildren<PlatformerQuestGuide>(true) ?? throw new InvalidOperationException(world.Id + ": no quest guide.");
            var look = Looks[world.Index];
            var spots = ReadActors(presentation);
            Spot At(StoryBeat beat) => spots.TryGetValue(beat.NodeId, out var spot) ? spot : throw new InvalidOperationException(world.Id + ": no character place for " + beat.NodeId);

            var old = root.transform.Find(ContainerName);
            if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
            var container = new GameObject(ContainerName).transform;
            container.SetParent(root.transform, false);

            var b = world.Beats;
            var first = At(b[0]);
            float ground = first.Position.y;
            var material = AssetDatabase.LoadAssetAtPath<Material>(PlatformerClimateAuthoring.MaterialPath);
            var landmarks = root.GetComponentsInChildren<SpriteRenderer>(true)
                .Where(r => r.gameObject.name.IndexOf("Landmark", StringComparison.OrdinalIgnoreCase) >= 0 && r.sprite != null).ToArray();

            // 1. The place of the first problem: a blocked path in two worlds, a dark landmark everywhere else.
            var claimed = new List<SpriteRenderer>();
            var site = At(b[1]);
            if (world.Index == 0 || world.Index == 5) BuildBarrier(container, world, art, site, look, material, world.Index == 5);
            else BuildDarkSite(container, world, art, site, look, material, landmarks, claimed, ground);

            // 2. The neighbor who needs help.
            BuildRescue(container, world, art, At(b[3]), look, material, world.Index == 5);

            // 3. The dark fragment (the star core in the last world).
            BuildFragment(container, world, art, At(b[4]), look, material, world.Index == 9);

            // 4. The whole world recovers when its Guardian is calmed.
            BuildRecovery(container, world, art, At(b[5]), first, look, material, landmarks, claimed, ground);

            // 5. In the last world, every keeper you helped comes to celebrate beside the thankful keeper.
            if (world.Index == 9) BuildCelebration(container, world, At(b[6]), look, material, ground);

            // 6. The question mark and the labels and idle characters of the steps.
            BuildMarker(container, art, guide, first);
            AuthorLabelsAndStays(presentation, world);
        }

        private static Dictionary<string, Spot> ReadActors(PlatformerStoryPresentation presentation)
        {
            var result = new Dictionary<string, Spot>(StringComparer.Ordinal);
            var actors = new SerializedObject(presentation).FindProperty("_actors");
            for (int i = 0; i < actors.arraySize; i++)
            {
                var actor = actors.GetArrayElementAtIndex(i);
                var visual = actor.FindPropertyRelative("Visual").objectReferenceValue as GameObject;
                string location = actor.FindPropertyRelative("LocationId").stringValue;
                if (visual == null || string.IsNullOrEmpty(location) || result.ContainsKey(location)) continue;
                var sprite = visual.GetComponentInChildren<SpriteRenderer>(true);
                // Props stand where the character stands: the lowest point of its art, not the (sometimes higher) root of the object.
                float feet = visual.transform.position.y;
                if (sprite != null && sprite.sprite != null) feet = sprite.bounds.min.y;
                result[location] = new Spot
                {
                    Position = new Vector2(visual.transform.position.x, feet), Visual = visual,
                    Layer = sprite != null ? sprite.sortingLayerID : 0, Order = sprite != null ? sprite.sortingOrder : 4,
                };
            }
            return result;
        }

        // ---- Props -------------------------------------------------------------------------------------------------------

        private static GameObject Sprite(Transform parent, string name, Sprite sprite, Vector2 position, Spot layer, int orderOffset, Vector2? scale = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(position.x, position.y, 0f);
            if (scale.HasValue) go.transform.localScale = new Vector3(scale.Value.x, scale.Value.y, 1f);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingLayerID = layer.Layer;
            renderer.sortingOrder = layer.Order + orderOffset;
            return go;
        }

        private static ParticleSystem Burst(Transform parent, string name, Vector2 position, Color color, Material material, int count = 34)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(position.x, position.y + .8f, 0f);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.loop = false; main.playOnAwake = false; main.duration = 1f; main.maxParticles = count + 10;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.8f, 1.7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 3.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(.12f, .3f);
            main.startColor = new ParticleSystem.MinMaxGradient(color, Color.white);
            main.gravityModifier = -.06f;
            var emission = system.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Circle; shape.radius = .7f;
            var fade = system.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .12f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            var sheet = system.textureSheetAnimation;
            sheet.enabled = true; sheet.numTilesX = sheet.numTilesY = 4; sheet.animation = ParticleSystemAnimationType.WholeSheet;
            sheet.frameOverTime = 0f; sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 1f);
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.sortingOrder = 70;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return system;
        }

        private static GameObject Ambient(Transform parent, string name, Vector2 position, Look look, Material material, float width)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(position.x, position.y + 1.6f, 0f);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.loop = true; main.playOnAwake = true; main.duration = 6f; main.maxParticles = 90;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 6f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(look.AmbientSize * .6f, look.AmbientSize * 1.6f);
            main.startColor = new ParticleSystem.MinMaxGradient(look.AmbientA, look.AmbientB);
            var emission = system.emission;
            emission.rateOverTime = look.AmbientRate;
            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(width, 3.2f, 0f);
            var velocity = system.velocityOverLifetime;
            velocity.enabled = true; velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(look.Drift.x * .6f, look.Drift.x * 1.4f);
            velocity.y = new ParticleSystem.MinMaxCurve(look.Drift.y * .6f, look.Drift.y * 1.4f);
            velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            var fade = system.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(.9f, .25f), new GradientAlphaKey(.9f, .7f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            var sheet = system.textureSheetAnimation;
            sheet.enabled = true; sheet.numTilesX = sheet.numTilesY = 4; sheet.animation = ParticleSystemAnimationType.WholeSheet;
            sheet.frameOverTime = 0f; sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 1f);
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.sortingOrder = 8;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return go;
        }

        private static PlatformerStoryProp.Stage Stage(IEnumerable<GameObject> show = null, IEnumerable<Collider2D> solid = null,
            IEnumerable<(SpriteRenderer renderer, Color color)> tints = null) => new PlatformerStoryProp.Stage
        {
            Show = (show ?? Array.Empty<GameObject>()).ToArray(), Solid = (solid ?? Array.Empty<Collider2D>()).ToArray(),
            Tints = (tints ?? Array.Empty<(SpriteRenderer, Color)>()).Select(t => new PlatformerStoryProp.Tint { Renderer = t.renderer, Color = t.color }).ToArray(),
        };

        private static void Prop(Transform parent, string name, StoryWorld world, string[] steps, PlatformerStoryProp.Stage[] stages, ParticleSystem burst)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var prop = go.AddComponent<PlatformerStoryProp>();
            var fields = new SerializedObject(prop);
            fields.FindProperty("_worldId").stringValue = world.Id;
            var stepList = fields.FindProperty("_steps");
            stepList.arraySize = steps.Length;
            for (int i = 0; i < steps.Length; i++) stepList.GetArrayElementAtIndex(i).stringValue = steps[i];
            var stageList = fields.FindProperty("_stages");
            stageList.arraySize = stages.Length;
            for (int i = 0; i < stages.Length; i++)
            {
                var stage = stageList.GetArrayElementAtIndex(i);
                var show = stage.FindPropertyRelative("Show"); show.arraySize = stages[i].Show.Length;
                for (int j = 0; j < stages[i].Show.Length; j++) show.GetArrayElementAtIndex(j).objectReferenceValue = stages[i].Show[j];
                var solid = stage.FindPropertyRelative("Solid"); solid.arraySize = stages[i].Solid.Length;
                for (int j = 0; j < stages[i].Solid.Length; j++) solid.GetArrayElementAtIndex(j).objectReferenceValue = stages[i].Solid[j];
                var tints = stage.FindPropertyRelative("Tints"); tints.arraySize = stages[i].Tints.Length;
                for (int j = 0; j < stages[i].Tints.Length; j++)
                {
                    var tint = tints.GetArrayElementAtIndex(j);
                    tint.FindPropertyRelative("Renderer").objectReferenceValue = stages[i].Tints[j].Renderer;
                    tint.FindPropertyRelative("Color").colorValue = stages[i].Tints[j].Color;
                }
            }
            fields.FindProperty("_burst").objectReferenceValue = burst;
            fields.ApplyModifiedPropertiesWithoutUndo();
            // Saved in its first look. Later stages appear only when the story reaches them.
            var first = new HashSet<GameObject>(stages[0].Show);
            foreach (var stage in stages)
                foreach (var shown in stage.Show)
                    if (shown != null) shown.SetActive(first.Contains(shown));
        }

        private static string Step(StoryWorld world, int number) => world.Beats[number - 1].Id;

        private static void BuildBarrier(Transform container, StoryWorld world, Art art, Spot site, Look look, Material material, bool ice)
        {
            // Just beyond the character, inside the view when the player stands at the story point, and solid.
            var at = new Vector2(site.Position.x + 1.9f, site.Position.y);
            var sprite = Sprite(container, ice ? "Frozen Path Ice Wall" : "Dark Vines Barrier", ice ? art.Cocoon : art.Vines, at, site, 3, ice ? new Vector2(1.7f, 1.5f) : (Vector2?)null);
            // A real, solid obstacle. Taller than the route planner's platform limit, so it never looks like a ledge to climb.
            var solid = new GameObject("Barrier Collider");
            solid.transform.SetParent(sprite.transform, false);
            var box = solid.AddComponent<BoxCollider2D>();
            box.size = new Vector2(ice ? 1.5f : 1.3f, 6.5f);
            box.offset = new Vector2(0f, 3f);
            var burst = Burst(container, "Cleared Burst", at, look.Burst, material, 44);
            Prop(container, ice ? "Frozen Path" : "Blocked Spring", world, new[] { Step(world, 2) },
                new[] { Stage(new[] { sprite }, new Collider2D[] { box }), Stage() }, burst);
        }

        private static void BuildDarkSite(Transform container, StoryWorld world, Art art, Spot site, Look look, Material material,
            SpriteRenderer[] landmarks, List<SpriteRenderer> claimed, float ground)
        {
            var near = landmarks.OrderBy(r => Mathf.Abs(r.transform.position.x - site.Position.x)).Take(look.SiteLandmarks).ToArray();
            claimed.AddRange(near);
            var shown = new List<GameObject>();
            foreach (var r in near)
                shown.Add(Sprite(container, "Blight At " + r.gameObject.name, art.Patch, new Vector2(r.transform.position.x, ground), site, -1, new Vector2(1.5f, 1.5f)));
            // Dark thorns wrapped around the place the player is asked to fix, right beside the character so the change is seen.
            shown.Add(Sprite(container, "Blight Thorns", art.Vines, new Vector2(site.Position.x + 1.6f, site.Position.y), site, -1, new Vector2(.7f, .7f)));
            var burst = Burst(container, "Lit Burst", new Vector2(site.Position.x + 1.6f, ground), look.Burst, material, 44);
            Prop(container, "Dark Site", world, new[] { Step(world, 2) },
                new[] { Stage(shown, null, near.Select(r => (r, Multiply(r.color, Dim)))), Stage(null, null, near.Select(r => (r, r.color))) }, burst);
        }

        private static void BuildRescue(Transform container, StoryWorld world, Art art, Spot neighbor, Look look, Material material, bool ice)
        {
            var at = new Vector2(neighbor.Position.x, neighbor.Position.y);
            var sprite = ice
                ? Sprite(container, "Ice Around The Traveler", art.Cocoon, at, neighbor, 2)
                : Sprite(container, "Blight Around The Neighbor", art.Patch, at, neighbor, -1, new Vector2(.9f, .9f));
            var burst = Burst(container, "Freed Burst", at, look.Burst, material, 38);
            Prop(container, ice ? "Frozen Traveler" : "Neighbor In Trouble", world, new[] { Step(world, 4) },
                new[] { Stage(new[] { sprite }), Stage() }, burst);
        }

        private static void BuildFragment(Transform container, StoryWorld world, Art art, Spot spot, Look look, Material material, bool core)
        {
            // Inside the view when the player stands at the story point: the shard just right of the character, the core behind her.
            var at = new Vector2(spot.Position.x + (core ? .8f : 1.5f), spot.Position.y);
            var dark = Sprite(container, core ? "Star Core Dark" : "Dark Fragment", core ? art.CoreDark : art.ShardDark, at, spot, -1);
            var calm = Sprite(container, core ? "Star Core Restored" : "Calm Fragment", core ? art.CoreBright : art.ShardCalm, at, spot, -1);
            var blight = Sprite(container, "Blight Under Fragment", art.Patch, at, spot, -2, new Vector2(core ? 1.9f : 1.2f, core ? 1.9f : 1.2f));
            var burst = Burst(container, "Fragment Burst", new Vector2(at.x, at.y + (core ? 1.2f : .4f)), look.Burst, material, 52);
            // Not there yet; it appears once the neighbor has helped, and turns calm when its Guardian is calmed.
            Prop(container, core ? "Star Core" : "Dark Fragment", world, new[] { Step(world, 4), Step(world, 6) },
                new[] { Stage(), Stage(new[] { dark, blight }), Stage(new[] { calm }) }, burst);
        }

        private static void BuildRecovery(Transform container, StoryWorld world, Art art, Spot guardian, Spot first, Look look, Material material,
            SpriteRenderer[] landmarks, List<SpriteRenderer> claimed, float ground)
        {
            float start = first.Position.x + 24f, end = guardian.Position.x - 6f;
            var patches = new List<GameObject>();
            for (int i = 0; i < 7; i++)
            {
                float x = Mathf.Lerp(start, end, i / 6f);
                patches.Add(Sprite(container, "Blight On The Road " + (i + 1), art.Patch, new Vector2(x, ground), first, -1, new Vector2(1.7f, 1.7f)));
            }
            var others = landmarks.Where(r => !claimed.Contains(r) && r.transform.position.x > first.Position.x - 30f && r.transform.position.x < guardian.Position.x + 12f).ToArray();
            var ambient = Ambient(container, "Recovered Air", new Vector2((start + guardian.Position.x) * .5f, ground), look, material, Mathf.Max(30f, guardian.Position.x - start));
            var burst = Burst(container, "Recovery Burst", new Vector2(guardian.Position.x - 3f, ground), look.Burst, material, 70);
            Prop(container, "World Recovery", world, new[] { Step(world, 6) },
                new[] { Stage(patches, null, others.Select(r => (r, Multiply(r.color, Gloom)))), Stage(new[] { ambient }, null, others.Select(r => (r, r.color))) }, burst);
        }

        private static Color Multiply(Color color, Color by) => new Color(color.r * by.r, color.g * by.g, color.b * by.b, color.a);

        /// <summary>A keeper's own chibi: the sprite of the character the world already shows at its first story stop.</summary>
        private static Sprite KeeperSprite(StoryWorld other)
        {
            var root = PrefabUtility.LoadPrefabContents(Root + "Prefabs/" + Courses[other.Id] + ".prefab");
            try
            {
                var spots = ReadActors(root.GetComponent<PlatformerStoryPresentation>());
                var art = spots[other.Beats[0].NodeId].Visual.GetComponentInChildren<SpriteRenderer>(true);
                return art != null ? art.sprite : null;
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static void BuildCelebration(Transform container, StoryWorld world, Spot thankful, Look look, Material material, float ground)
        {
            var guests = new List<(string name, Sprite sprite)>();
            var lira = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "Art/UI/Adventure/V2/lira-platformer.png");
            if (lira != null) guests.Add(("Lira", lira));
            foreach (var other in FallingStarStory.Worlds.Skip(1).Take(8))
            {
                var sprite = KeeperSprite(other);
                if (sprite != null) guests.Add((other.Keeper.Split(',')[0], sprite));
            }
            if (guests.Count < 9) throw new InvalidOperationException("Every keeper's chibi is required for the celebration; found " + guests.Count);
            var selene = thankful.Visual.GetComponentInChildren<SpriteRenderer>(true);
            float height = selene.bounds.size.y;
            // Left guests start beyond where the player stands (about 1.3 left of the keeper), so nobody hides the player.
            float[] offsets = { -7.6f, -6.2f, -4.8f, -3.4f, 2.6f, 4.0f, 5.4f, 6.8f, 8.2f };
            var shown = new List<GameObject>();
            for (int i = 0; i < guests.Count; i++)
            {
                var guest = new GameObject("Guest " + guests[i].name);
                guest.transform.SetParent(container, false);
                var renderer = guest.AddComponent<SpriteRenderer>();
                renderer.sprite = guests[i].sprite;
                renderer.sortingLayerID = thankful.Layer;
                renderer.sortingOrder = thankful.Order + (i % 2);
                float scale = height / Mathf.Max(.01f, renderer.sprite.bounds.size.y);
                guest.transform.localScale = new Vector3(scale * (offsets[i] > 0f ? -1f : 1f), scale, 1f);
                // Standing on the road: feet at ground level whatever the sprite's own pivot is.
                guest.transform.position = new Vector3(thankful.Position.x + offsets[i], ground - renderer.sprite.bounds.min.y * scale, 0f);
                shown.Add(guest);
            }
            var burst = Burst(container, "Celebration Burst", new Vector2(thankful.Position.x, ground), look.Burst, material, 90);
            Prop(container, "Keepers Celebrate", world, new[] { Step(world, FallingStarStory.BeatsPerWorld) },
                new[] { Stage(), Stage(shown) }, burst);
        }

        private static void BuildMarker(Transform container, Art art, PlatformerQuestGuide guide, Spot layer)
        {
            var go = new GameObject("Quest Marker");
            go.transform.SetParent(container, false);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = art.Marker;
            renderer.sortingLayerID = layer.Layer;
            renderer.sortingOrder = layer.Order + 40;
            renderer.enabled = false;
            var marker = go.AddComponent<PlatformerQuestMarker>();
            var markerFields = new SerializedObject(marker);
            markerFields.FindProperty("_icon").objectReferenceValue = renderer;
            markerFields.ApplyModifiedPropertiesWithoutUndo();
            var guideFields = new SerializedObject(guide);
            guideFields.FindProperty("_marker").objectReferenceValue = marker;
            guideFields.ApplyModifiedPropertiesWithoutUndo();
        }

        private static string Wrap(string text)
        {
            if (text.Length <= 15) return text;
            int mid = text.Length / 2, best = -1;
            for (int i = 0; i < text.Length; i++)
                if (text[i] == ' ' && (best < 0 || Math.Abs(i - mid) < Math.Abs(best - mid))) best = i;
            return best < 0 ? text : text.Substring(0, best) + "\n" + text.Substring(best + 1);
        }

        private static void AuthorLabelsAndStays(PlatformerStoryPresentation presentation, StoryWorld world)
        {
            var actors = new SerializedObject(presentation);
            var list = actors.FindProperty("_actors");
            for (int i = 0; i < list.arraySize; i++)
            {
                var actor = list.GetArrayElementAtIndex(i);
                string location = actor.FindPropertyRelative("LocationId").stringValue;
                var beat = world.Beats.FirstOrDefault(b => b.NodeId == location);
                if (beat == null) continue;
                var visual = actor.FindPropertyRelative("Visual").objectReferenceValue as GameObject;
                if (visual != null)
                    foreach (string labelName in new[] { "Location Label", "Location Label Shadow" })
                    {
                        var label = visual.transform.Find(labelName)?.GetComponent<TextMesh>();
                        if (label != null) label.text = Wrap(beat.Title);
                    }
                // The helpers and the thankful keeper stay in the world once their step is done.
                bool stays = beat.Number == 3 || beat.Number == 4 || beat.Number == FallingStarStory.BeatsPerWorld;
                actor.FindPropertyRelative("StaysAfterStepId").stringValue = stays ? beat.Id : string.Empty;
            }
            actors.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
