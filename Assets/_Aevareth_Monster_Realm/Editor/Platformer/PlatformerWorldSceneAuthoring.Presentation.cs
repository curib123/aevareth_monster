using System;
using System.Collections.Generic;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Aevareth.Editor
{
    public static partial class PlatformerWorldSceneAuthoring
    {
        internal const string ElementalPresentationRoot = "Elemental Presentation";
        private static readonly string[] ExplorationMotifs = { "Pearl Tide Pools", "Basalt Chimneys", "Cloudstone Aeries", "Conductive Gantries",
            "Glacier Shelves", "Sunstone Terraces", "Moonroot Balconies", "Fungal Causeways", "Dreamstone Constellations" };
        private const float VerdantShelfArtworkOffset = .1f;

        /// <summary>Upgrades one existing course's saved presentation without rebuilding its player, HUD or story owners.</summary>
        [MenuItem("Tools/Aevareth/Project/Upgrade Selected World Presentation")]
        public static void UpgradeWorldPresentation()
        {
            RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            string id = Environment.GetEnvironmentVariable("AEVARETH_AUTHOR_WORLD");
            if (PlatformerWorldArtImport.IsAdditionalWorld(id)) { AuthorAdditionalWorlds(BatchOf(id)); return; }
            if (!CampaignWorlds.Contains(id)) throw new InvalidOperationException("Select one successor world with AEVARETH_AUTHOR_WORLD; preserve Verdant separately.");
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(CampaignRoot + "Data/Adventure/Maps/" + id + ".asset");
            if (map == null) throw new InvalidOperationException("The selected canonical map is missing.");
            PlatformerWorldEncounterAuthoring.ConfigureMap(map);
            string path = id == "tideglass-coast" ? PlaceholderPath : CampaignRoot + "Prefabs/" + map.DisplayName.Replace(" ", "") + "Course.prefab";
            var course = PrefabUtility.LoadPrefabContents(path);
            try
            {
                if (course.transform.Find(ElementalPresentationRoot) == null)
                {
                    var follow = course.GetComponent<PlatformerAdventureView>().CourseCamera.GetComponent<PlatformerCamera>();
                    float west = new SerializedObject(follow).FindProperty("_bounds").rectValue.xMin;
                    PlatformerWorldEncounterAuthoring.ConfigureCourse(course, map, west + 12f, 0f);
                }
                UpgradeCoursePresentation(course, map);
                VerifyCampaignCourse(course, map);
                VerifyElementalPresentation(course, map);
                if (PrefabUtility.SaveAsPrefabAsset(course, path) == null) throw new InvalidOperationException("Could not save " + path);
            }
            finally { PrefabUtility.UnloadPrefabContents(course); }
            AssetDatabase.SaveAssets();
            Debug.Log("ELEMENTAL_PRESENTATION_AUTHORED: " + id);
        }

        internal static void UpgradeCoursePresentation(GameObject course, MapDefinition map)
        {
            int index = Array.IndexOf(CampaignWorlds, map.Id);
            float surfaceOffset = PlatformerWorldArtImport.PlatformSurfaceOffset(map);
            if (index < 0 || course.transform.Find(CampaignMarker) == null)
                throw new InvalidOperationException("Only an existing successor campaign course may receive this presentation.");
            if (course.transform.Find(ElementalPresentationRoot) != null)
            {
                var existingSprites = LoadElementalSprites(map);
                ConfigureElementalDialogue(map, existingSprites);
                AuthorElementalActors(course, map, existingSprites);
                CalibrateElementalDepths(course.transform.Find(ElementalPresentationRoot), course.GetComponent<PlatformerAdventureView>().CourseCamera,
                    course.GetComponent<PlatformerParallax>(), existingSprites);
                AuthorElementalTerrain(course, existingSprites, surfaceOffset);
                RepairIncompleteDiscoveryBranches(course, map, existingSprites, index, surfaceOffset);
                foreach (var platform in course.transform.Find(ElementalPresentationRoot).GetComponentsInChildren<BoxCollider2D>(true))
                    if (platform.transform.Find("Platform Artwork") != null) FitDiscoveryArtwork(platform, existingSprites["Platform"], surfaceOffset);
                VerifyElementalPresentation(course, map);
                return;
            }
            var sprites = LoadElementalSprites(map);
            ConfigureElementalDialogue(map, sprites);
            var view = course.GetComponent<PlatformerAdventureView>();
            var parallax = course.GetComponent<PlatformerParallax>();
            if (view == null || view.CourseCamera == null || parallax == null)
                throw new InvalidOperationException("Preserve the existing course, camera and parallax bindings.");

            var root = new GameObject(ElementalPresentationRoot).transform;
            root.SetParent(course.transform, false);
            AuthorElementalDepths(course, root, view.CourseCamera, parallax, sprites);
            AuthorElementalTerrain(course, sprites, surfaceOffset);
            AuthorElementalActors(course, map, sprites);
            AuthorExplorationBranches(course, map, root, sprites, index, surfaceOffset);
            AuthorElementalLandmarks(course, map, root, sprites, index);
            AuthorElementalAtmosphere(view.CourseCamera.transform, map, index);
            var objective = course.GetComponentInChildren<PlatformerObjectivePanel>(true);
            if (objective != null)
            {
                var text = (UnityEngine.UI.Text)new SerializedObject(objective).FindProperty("_objective").objectReferenceValue;
                if (text != null) text.text = "Follow the story. Explore the " + ExplorationMotifs[index].ToLowerInvariant() + ".";
            }
        }

        private static void ConfigureElementalDialogue(MapDefinition map, Dictionary<string, Sprite> sprites) =>
            PlatformerWorldEncounterAuthoring.ConfigureDialogue(map, sprites["NpcPortrait"], sprites["TrainerPortrait"],
                Enumerable.Range(1, 4).Select(i => sprites["SupportPortrait" + i]).ToArray());

        private static Dictionary<string, Sprite> LoadElementalSprites(MapDefinition map)
        {
            string directory = CampaignRoot + "Art/Worlds/Platformer/" + map.DisplayName + "/";
            var sprites = AssetDatabase.LoadAllAssetsAtPath(directory + map.Id + "-environment.png").OfType<Sprite>().Where(sprite => sprite.name != "Far")
                .Concat(AssetDatabase.LoadAllAssetsAtPath(directory + map.Id + "-far.png").OfType<Sprite>())
                .Concat(AssetDatabase.LoadAllAssetsAtPath(directory + map.Id + "-kit.png").OfType<Sprite>())
                .Concat(AssetDatabase.LoadAllAssetsAtPath(directory + map.Id + "-cast.png").OfType<Sprite>()).ToArray();
            var result = new Dictionary<string, Sprite>(StringComparer.Ordinal);
            foreach (string name in new[] { "Far", "Middle", "Foreground", "Platform", "Terrain", "Landmark", "Decoration", "NpcChibi", "TrainerChibi", "NpcPortrait", "TrainerPortrait" }
                .Concat(Enumerable.Range(1, 4).Select(i => "SupportChibi" + i)).Concat(Enumerable.Range(1, 4).Select(i => "SupportPortrait" + i)))
            {
                var matching = sprites.Where(sprite => sprite.name == name).ToArray();
                if (matching.Length != 1) throw new InvalidOperationException("Import exactly one " + name + " sprite for " + map.Id);
                result.Add(name, matching[0]);
            }
            return result;
        }

        private static void AuthorElementalDepths(GameObject course, Transform root, Camera camera, PlatformerParallax parallax, Dictionary<string, Sprite> sprites)
        {
            var old = course.GetComponentsInChildren<SpriteRenderer>(true).Where(renderer => renderer.name == "World Distant Scenery").ToArray();
            if (old.Length != 1 || old[0].transform.parent != camera.transform)
                throw new InvalidOperationException("Preserve an unexpected existing world backdrop instead of replacing it.");
            Object.DestroyImmediate(old[0].gameObject);
            string[] names = { "Far", "Middle", "Foreground" };
            float[] factors = { .86f, .58f, .25f };
            int[] orders = { -30, -20, 8 };
            var layers = new List<PlatformerParallax.Layer>();
            for (int depth = 0; depth < names.Length; depth++)
            {
                var parent = new GameObject(names[depth] + " Parallax").transform;
                parent.SetParent(root, false);
                var sprite = sprites[names[depth]];
                float height = camera.orthographicSize * (depth == 2 ? 4.5f : 4f);
                float scale = height / Mathf.Max(.01f, sprite.bounds.size.y);
                float width = sprite.bounds.size.x * scale;
                for (int tile = -1; tile <= 1; tile++)
                {
                    var go = new GameObject(names[depth] + " Tile " + (tile + 2), typeof(SpriteRenderer));
                    go.transform.SetParent(parent, false);
                    go.transform.localScale = Vector3.one * scale;
                    go.transform.localPosition = new Vector3(camera.transform.localPosition.x + tile * width,
                        camera.transform.localPosition.y, depth == 2 ? -1f : 2f + depth);
                    var renderer = go.GetComponent<SpriteRenderer>();
                    renderer.sprite = sprite;renderer.sortingOrder = orders[depth];renderer.flipX = tile != 0;
                    layers.Add(new PlatformerParallax.Layer { Transform = go.transform, Factor = new Vector2(factors[depth], .8f) });
                }
            }
            var fields = new SerializedObject(parallax);
            fields.FindProperty("_camera").objectReferenceValue = camera.transform;
            var saved = fields.FindProperty("_layers");saved.arraySize = layers.Count;
            for (int i = 0; i < layers.Count; i++)
            {
                saved.GetArrayElementAtIndex(i).FindPropertyRelative("Transform").objectReferenceValue = layers[i].Transform;
                saved.GetArrayElementAtIndex(i).FindPropertyRelative("Factor").vector2Value = layers[i].Factor;
            }
            fields.ApplyModifiedPropertiesWithoutUndo();
            CalibrateElementalDepths(root, camera, parallax, sprites);
        }

        private static void CalibrateElementalDepths(Transform root, Camera camera, PlatformerParallax parallax, Dictionary<string, Sprite> sprites)
        {
            string[] names = { "Far", "Middle", "Foreground" };
            float[] heights = { camera.orthographicSize * 2.2f, camera.orthographicSize * 1.2f, camera.orthographicSize * .8f };
            float[] centers = { camera.transform.localPosition.y, -1.3f + heights[1] * .5f, -2f + heights[2] * .5f };
            float[] factors = { .86f, .58f, .25f };float[] vertical = { 1f, .45f, 0f };
            var data = new SerializedObject(parallax);var layers = data.FindProperty("_layers");
            for (int depth = 0; depth < names.Length; depth++)
            {
                var group = root.Find(names[depth] + " Parallax");
                var tiles = group.GetComponentsInChildren<SpriteRenderer>(true).OrderBy(renderer => renderer.name).ToArray();
                if (tiles.Length != 3) throw new InvalidOperationException("Preserve unexpected authored depth tiles instead of rebuilding.");
                var sprite = sprites[names[depth]];float scale = heights[depth] / Mathf.Max(.01f, sprite.bounds.size.y);
                float width = sprite.bounds.size.x * scale;
                for (int i = 0; i < tiles.Length; i++)
                {
                    var tile = tiles[i];tile.sprite = sprite;tile.transform.localScale = Vector3.one * scale;
                    tile.transform.localPosition = new Vector3(camera.transform.localPosition.x + (i - 1) * width, centers[depth], depth == 2 ? -1f : 2f + depth);
                    tile.flipX = i != 1;
                    var entry = Enumerable.Range(0, layers.arraySize).Select(layers.GetArrayElementAtIndex)
                        .Single(item => item.FindPropertyRelative("Transform").objectReferenceValue == tile.transform);
                    entry.FindPropertyRelative("Factor").vector2Value = new Vector2(factors[depth], vertical[depth]);
                }
            }
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AuthorElementalTerrain(GameObject course, Dictionary<string, Sprite> sprites, float surfaceOffset)
        {
            foreach (var solid in course.GetComponentsInChildren<BoxCollider2D>(true).Where(collider => collider.enabled && !collider.isTrigger).ToArray())
            {
                var renderer = solid.GetComponent<SpriteRenderer>();
                if (renderer == null) continue;
                bool elevated = solid.usedByEffector;
                var sprite = sprites[elevated ? "Platform" : "Terrain"];
                renderer.sprite = sprite;renderer.color = Color.white;renderer.enabled = false;
                float left = solid.transform.TransformPoint(solid.offset - Vector2.right * solid.size.x * .5f).x;
                float right = solid.transform.TransformPoint(solid.offset + Vector2.right * solid.size.x * .5f).x;
                float top = PresentationTop(solid);
                foreach (var child in solid.transform.Cast<Transform>().Where(child => child.name == "Elemental Terrain Artwork" || child.name == "Elemental Surface Artwork").ToArray())
                    Object.DestroyImmediate(child.gameObject);
                int count = Mathf.CeilToInt((right - left) / 2.8f);
                float width = (right - left) / count;
                for (int i = 0; i < count; i++)
                {
                    var art = new GameObject("Elemental Terrain Artwork", typeof(SpriteRenderer));art.transform.SetParent(solid.transform, false);
                    var tile = art.GetComponent<SpriteRenderer>();tile.sprite = sprite;tile.sortingOrder = 1;tile.sharedMaterial = renderer.sharedMaterial;tile.flipX = (i & 1) != 0;
                    FitPresentationArtwork(art.transform, sprite, left + width * (i + .5f), top - (elevated ? .5f : 2.4f) + (elevated ? surfaceOffset : 0f), width + .04f, elevated ? .6f : 2.5f, false);
                    if (elevated) continue;
                    var cap = new GameObject("Elemental Surface Artwork", typeof(SpriteRenderer));cap.transform.SetParent(solid.transform, false);
                    var surface = cap.GetComponent<SpriteRenderer>();surface.sprite = sprites["Platform"];surface.sortingOrder = 2;surface.sharedMaterial = renderer.sharedMaterial;surface.flipX = (i & 1) != 0;
                    FitPresentationArtwork(cap.transform, sprites["Platform"], left + width * (i + .5f), top - .44f + surfaceOffset * (.55f / .6f), width + .04f, .55f, false);
                }
            }
        }

        private static void AuthorElementalActors(GameObject course, MapDefinition map, Dictionary<string, Sprite> sprites)
        {
            var catalog = RealmAdventureCatalog.Load();
            var data = new SerializedObject(course.GetComponent<PlatformerStoryPresentation>());
            var actors = data.FindProperty("_actors");
            for (int i = 0; i < actors.arraySize; i++)
            {
                var actor = actors.GetArrayElementAtIndex(i);
                if (actor.FindPropertyRelative("WorldId").stringValue != map.Id) continue;
                string location = actor.FindPropertyRelative("LocationId").stringValue;
                var node = map.Nodes.Single(item => item.Id == location);
                var visual = actor.FindPropertyRelative("Visual").objectReferenceValue as GameObject;
                var art = visual != null ? visual.transform.Find("Artwork/Sprite") : null;
                if (art == null || art.GetComponent<SpriteRenderer>() == null) throw new InvalidOperationException("A course actor needs its existing saved art socket: " + location);
                var activity = !string.IsNullOrEmpty(node.AdventureId) ? catalog?.FindActivity(node.AdventureId) : catalog?.FindAt(map.Id, node.Id);
                string speaker = activity?.Speaker ?? node.Speaker ?? string.Empty;
                string role = PlatformerWorldEncounterAuthoring.CharacterRole(map, speaker, node.Id);
                bool trainer = node.Trigger == NodeTrigger.Trainer;
                if (trainer && role == null) role = "trainer";
                bool npc = node.Trigger != NodeTrigger.Wild && node.Trigger != NodeTrigger.Boss && node.Trigger != NodeTrigger.Treasure &&
                    node.Trigger != NodeTrigger.Portal && !string.IsNullOrWhiteSpace(speaker) && speaker.IndexOf("Lira", StringComparison.OrdinalIgnoreCase) < 0;
                string characterSprite = role == "scholar" ? "SupportChibi1" : role == "witness" ? "SupportChibi2" :
                    role == "sentinel" ? "SupportChibi3" : role == "secondary-trainer" ? "SupportChibi4" : role == "trainer" ? "TrainerChibi" : "NpcChibi";
                string selected = trainer || npc ? characterSprite : node.Trigger == NodeTrigger.Portal ? "Landmark" :
                    node.Trigger == NodeTrigger.None && string.IsNullOrWhiteSpace(speaker) ? "Decoration" : null;
                if (selected == null) continue;
                Sprite sprite = sprites[selected];
                art.GetComponent<SpriteRenderer>().sprite = sprite;
                art.GetComponent<SpriteRenderer>().color = Color.white;
                var artwork = art.parent;artwork.localScale = Vector3.one;artwork.localPosition = Vector3.zero;
                art.localScale = Vector3.one;art.localPosition = Vector3.zero;
                float height = trainer || npc ? 1.9f : selected == "Landmark" ? 2.8f : .8f;
                FitPresentationArtwork(artwork, sprite, visual.transform.position.x, visual.transform.position.y, 0f, height, true);
                if (trainer || npc)
                    actor.FindPropertyRelative("Identity").stringValue = PlatformerWorldEncounterAuthoring.CharacterName(map, role ?? (trainer ? "trainer" : "guide"));
            }
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AuthorExplorationBranches(GameObject course, MapDefinition map, Transform root, Dictionary<string, Sprite> sprites, int index, float surfaceOffset)
        {
            var branches = new GameObject(ExplorationMotifs[index]).transform;branches.SetParent(root, false);
            var mandatory = new HashSet<string>(CampaignMainRoute(map).Select(node => node.Id));
            var optional = map.Nodes.Where(node => !mandatory.Contains(node.Id) && !node.Legendary &&
                (node.Trigger == NodeTrigger.Treasure || node.Trigger == NodeTrigger.Npc || node.Trigger == NodeTrigger.Trainer || !string.IsNullOrWhiteSpace(node.AdventureId))).ToArray();
            int count = Mathf.Min(optional.Length, 4 + index * 2);
            for (int n = 0; n < count; n++)
            {
                int selected = Mathf.FloorToInt(n * optional.Length / (float)Mathf.Max(1, count));
                var node = optional[selected];
                float height = 1.3f + .13f * index + .24f * (n % 3);
                AuthorDiscoveryAlcove(course, map, branches, sprites, node, height, index + n, index, surfaceOffset);
            }
            foreach (var node in map.Nodes.Where(node => node.Legendary && node.Id.StartsWith("secret-", StringComparison.Ordinal)))
                AuthorDiscoveryAlcove(course, map, branches, sprites, node, 2.6f + index * .16f, index, index, surfaceOffset);
        }

        private static void RepairIncompleteDiscoveryBranches(GameObject course, MapDefinition map, Dictionary<string, Sprite> sprites, int index, float surfaceOffset)
        {
            var root = course.transform.Find(ElementalPresentationRoot);
            var branches = root.Find(ExplorationMotifs[index]);
            if (branches == null) throw new InvalidOperationException("Preserve a missing or renamed discovery container for review.");
            var discoveries = branches.Cast<Transform>().Where(child => child.name.StartsWith("Discovery - ", StringComparison.Ordinal)).ToArray();
            if (discoveries.Length >= 4 + index * 2) return;
            var generated = branches.Cast<Transform>().ToArray();
            if (generated.Any(child => !child.name.StartsWith("Discovery - ", StringComparison.Ordinal) && !child.name.StartsWith("Hidden Refuge - ", StringComparison.Ordinal)))
                throw new InvalidOperationException("Preserve designer additions instead of rebuilding the generated discovery container.");
            var points = course.GetComponentsInChildren<PlatformerStoryPoint>(true);
            var actors = new SerializedObject(course.GetComponent<PlatformerStoryPresentation>()).FindProperty("_actors");
            foreach (var branch in generated)
            {
                string location = branch.name.Substring(branch.name.IndexOf(" - ", StringComparison.Ordinal) + 3);
                var point = points.Single(item => item.Matches(map.Id, location));
                var checkpoint = (Transform)new SerializedObject(point).FindProperty("_checkpoint").objectReferenceValue;
                var position = checkpoint.localPosition;position.y = .03f;checkpoint.localPosition = position;
                position = point.transform.localPosition;position.y = 1f;point.transform.localPosition = position;
                for (int i = 0; i < actors.arraySize; i++)
                {
                    var actor = actors.GetArrayElementAtIndex(i);
                    if (actor.FindPropertyRelative("WorldId").stringValue != map.Id || actor.FindPropertyRelative("LocationId").stringValue != location) continue;
                    var visual = actor.FindPropertyRelative("Visual").objectReferenceValue as GameObject;
                    if (visual == null) throw new InvalidOperationException("Preserve the discovery actor binding before relocating it.");
                    position = visual.transform.localPosition;position.y = 0f;visual.transform.localPosition = position;
                }
            }
            Object.DestroyImmediate(branches.gameObject);
            AuthorExplorationBranches(course, map, root, sprites, index, surfaceOffset);
        }

        private static void AuthorDiscoveryAlcove(GameObject course, MapDefinition map, Transform parent, Dictionary<string, Sprite> sprites, MapNodeDefinition node, float height, int pattern, int biome, float surfaceOffset)
        {
            if (map.Id == "verdant-reach") surfaceOffset += VerdantShelfArtworkOffset;
            var point = course.GetComponentsInChildren<PlatformerStoryPoint>(true).Single(item => item.Matches(map.Id, node.Id));
            float x = point.transform.localPosition.x;
            var branch = new GameObject((node.Legendary ? "Hidden Refuge - " : "Discovery - ") + node.Id).transform;
            branch.SetParent(parent, false);
            int steps = Mathf.CeilToInt(height / .62f);
            float rise = height / steps;
            float direction = (pattern & 1) == 0 ? 1f : -1f;
            for (int step = 1; step <= steps; step++)
            {
                float remaining = steps - step + 1;
                float offset, width;
                switch (biome)
                {
                    case 1: // Alternating basalt teeth.
                        offset = remaining + ((step & 1) == 0 ? .12f : -.12f);width = (step & 1) == 0 ? 1.5f : 1.25f;break;
                    case 2: // Cloud shelves switch back on a narrow vertical aerie.
                        offset = 1.4f + ((step & 1) == 0 ? .55f : -.55f);width = 1.3f;break;
                    case 3: // Broad, compact relay gantries.
                        offset = remaining * .95f;width = 1.95f;break;
                    case 4: // Narrow ice shelves reward precise landings.
                        offset = remaining * 1.25f;width = 1.15f;break;
                    case 5: // Symmetric sunstone pillars have a separate return loop.
                        offset = remaining * 1.05f;width = (step & 1) == 0 ? 1.8f : 1.6f;break;
                    case 6: // Moonroot balconies alternate across a cave shaft.
                        offset = 1.3f + ((step & 1) == 0 ? .6f : -.6f);width = 1.45f;break;
                    case 7: // Mushroom caps form a curved ascent with varied diameters.
                        offset = remaining * .94f + Mathf.Sin(step * .8f) * .22f;width = 1.35f + (step % 3) * .22f;break;
                    case 8: // Constellation stones zigzag between two star paths.
                        offset = 1.5f + ((step & 1) == 0 ? .6f : -.6f);width = 1.25f + (step % 3) * .1f;break;
                    default:
                        offset = remaining * 1.3f;width = step == steps ? 1.8f : 1.35f + .12f * (pattern % 3);break;
                }
                float px = x - direction * offset;
                AuthorDiscoveryPlatform(branch, sprites["Platform"], "Ascent " + step, px, step * rise, width, surfaceOffset);
            }
            AuthorDiscoveryPlatform(branch, sprites["Platform"], "Discovery Shelf", x, height, 4.3f, surfaceOffset);
            if (biome == 5 || (pattern % 3) == 1)
                for (int step = steps - 1; step >= 1; step--)
                    AuthorDiscoveryPlatform(branch, sprites["Platform"], "Return Ledge " + step, x + direction * (steps - step + 1) * 1.25f, step * rise, 1.6f, surfaceOffset);
            var fields = new SerializedObject(point);
            var checkpoint = (Transform)fields.FindProperty("_checkpoint").objectReferenceValue;
            checkpoint.localPosition = new Vector3(x - 1.4f, height + .03f, checkpoint.localPosition.z);
            point.transform.localPosition = new Vector3(x, height + 1f, point.transform.localPosition.z);
            point.GetComponent<BoxCollider2D>().size = new Vector2(1.4f, 2.2f);
            var actors = new SerializedObject(course.GetComponent<PlatformerStoryPresentation>()).FindProperty("_actors");
            for (int i = 0; i < actors.arraySize; i++)
            {
                var actor = actors.GetArrayElementAtIndex(i);
                if (actor.FindPropertyRelative("WorldId").stringValue != map.Id || actor.FindPropertyRelative("LocationId").stringValue != node.Id) continue;
                var visual = actor.FindPropertyRelative("Visual").objectReferenceValue as GameObject;
                if (visual != null) visual.transform.localPosition = new Vector3(x + .5f, height, visual.transform.localPosition.z);
            }
            AuthorPresentationProp(branch, sprites["Decoration"], "Discovery Detail", x - 1.85f, height, .65f, 3);
        }

        private static void AuthorDiscoveryPlatform(Transform parent, Sprite sprite, string name, float x, float top, float width, float surfaceOffset)
        {
            var go = new GameObject(name, typeof(BoxCollider2D), typeof(PlatformEffector2D));go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(x, top - .15f, 0f);
            var collider = go.GetComponent<BoxCollider2D>();collider.size = new Vector2(width, .3f);collider.usedByEffector = true;
            var effector = go.GetComponent<PlatformEffector2D>();effector.useOneWay = true;effector.surfaceArc = 30f;
            var art = new GameObject("Platform Artwork", typeof(SpriteRenderer));art.transform.SetParent(go.transform, false);
            art.GetComponent<SpriteRenderer>().sprite = sprite;art.GetComponent<SpriteRenderer>().sortingOrder = 2;
            FitDiscoveryArtwork(collider, sprite, surfaceOffset);
        }

        private static void FitDiscoveryArtwork(BoxCollider2D platform, Sprite sprite, float surfaceOffset)
        {
            var art = platform.transform.Find("Platform Artwork");
            art.GetComponent<SpriteRenderer>().sprite = sprite;
            float width = Mathf.Abs(platform.size.x * platform.transform.lossyScale.x);
            FitPresentationArtwork(art, sprite, platform.transform.position.x, PresentationTop(platform) - .5f + surfaceOffset, width + .08f, .6f, false);
        }

        [MenuItem("Tools/Aevareth/Platformer/Ground Misaligned Scenery")]
        public static void GroundMisalignedScenery()
        {
            RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession || PrefabStageUtility.GetCurrentPrefabStage() != null)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");

            var scene = EditorSceneManager.OpenScene(VerdantScene, OpenSceneMode.Additive);
            try
            {
                var course = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                var exploration = course.transform.Find("Exploration Adventure");
                var markers = exploration.Cast<Transform>()
                    .Select(branch => branch.Find("Discovery Detail")).Where(marker => marker != null).ToArray();
                var treads = exploration.GetComponentsInChildren<BoxCollider2D>(true)
                    .Where(platform => platform.enabled && platform.usedByEffector && platform.transform.Find("Platform Artwork") != null).ToArray();
                if (markers.Length != 9) throw new InvalidOperationException("Review the saved Verdant scenery shelves.");
                if (treads.Length != 20) throw new InvalidOperationException("Review the saved Verdant walkable ledges.");
                int treadChanges = 0;
                foreach (var tread in treads)
                {
                    var art = tread.transform.Find("Platform Artwork").GetComponent<SpriteRenderer>();
                    if (art.sprite.name != "verdant-reach-platform")
                        throw new InvalidOperationException("Review the Verdant tread at " + tread.transform.parent.name + "/" + tread.name);
                    if (SeatScenery(art, PresentationTop(tread) - .5f + VerdantShelfArtworkOffset)) treadChanges++;
                }
                int markerChanges = 0;
                foreach (var marker in markers)
                {
                    var shelf = marker.parent.Find("Discovery Shelf").GetComponent<BoxCollider2D>();
                    var art = marker.GetComponent<SpriteRenderer>();
                    if (art.sprite.name != "fernbrook-waymarker")
                        throw new InvalidOperationException("Review the saved Verdant waymarker at " + marker.parent.name);
                    // Decorative shelves keep their original, lower painted edge.
                    float inset = shelf.enabled ? 0f : VerdantShelfArtworkOffset;
                    if (SeatScenery(art, PresentationTop(shelf) - inset)) markerChanges++;
                }
                if (markerChanges + treadChanges > 0)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save " + scene.path);
                    Debug.Log($"GROUNDED_VERDANT_ART markers={markerChanges} treads={treadChanges}");
                }
            }
            finally { EditorSceneManager.CloseScene(scene, true); }

            string path = CampaignRoot + "Prefabs/FrostveilExpanseCourse.prefab";
            var frostveil = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var road = frostveil.transform.Find("Campaign Ground").GetComponentsInChildren<BoxCollider2D>(true)
                    .Where(collider => collider.enabled && !collider.isTrigger).Select(PresentationTop).ToArray();
                if (road.Length == 0 || road.Max() - road.Min() > .002f)
                    throw new InvalidOperationException("Review the Frostveil road elevations before seating its landmarks.");
                var altars = frostveil.transform.Find(ElementalPresentationRoot + "/World Landmarks and Terrain Details")
                    .Cast<Transform>().Where(landmark => landmark.name.StartsWith("Landmark - ", StringComparison.Ordinal)).ToArray();
                if (altars.Length != 17) throw new InvalidOperationException("Review the saved Frostveil snow altars.");
                int changes = 0;
                foreach (var altar in altars)
                {
                    var art = altar.GetComponent<SpriteRenderer>();
                    if (art.sprite.name != "Landmark") throw new InvalidOperationException("Review the Frostveil artwork at " + altar.name);
                    if (SeatScenery(art, road[0])) changes++;
                }
                if (changes > 0)
                {
                    if (PrefabUtility.SaveAsPrefabAsset(frostveil, path) == null) throw new InvalidOperationException("Could not save " + path);
                    Debug.Log("GROUNDED_FROSTVEIL_ALTARS " + changes);
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(frostveil); }
        }

        private static bool SeatScenery(SpriteRenderer art, float supportTop)
        {
            float rise = supportTop - art.transform.TransformPoint(0f, art.sprite.bounds.min.y, 0f).y;
            if (Mathf.Abs(rise) < .001f) return false;
            art.transform.position += Vector3.up * rise;
            EditorUtility.SetDirty(art.transform);
            if (PrefabUtility.IsPartOfPrefabInstance(art.transform))
                PrefabUtility.RecordPrefabInstancePropertyModifications(art.transform);
            return true;
        }

        private static void AuthorElementalLandmarks(GameObject course, MapDefinition map, Transform root, Dictionary<string, Sprite> sprites, int index)
        {
            var landmarks = new GameObject("World Landmarks and Terrain Details").transform;landmarks.SetParent(root, false);
            var points = course.GetComponentsInChildren<PlatformerStoryPoint>(true).OrderBy(point => point.transform.localPosition.x).ToArray();
            int stride = Mathf.Max(5, 13 - index);
            for (int i = 0; i < points.Length; i++)
            {
                string id = new SerializedObject(points[i]).FindProperty("_locationId").stringValue;
                var node = map.Nodes.Single(item => item.Id == id);
                float x = points[i].transform.localPosition.x;
                if (node.Trigger == NodeTrigger.Boss || i % stride == 0)
                    AuthorPresentationProp(landmarks, sprites["Landmark"], "Landmark - " + id, x + 3.2f, -.05f, node.Trigger == NodeTrigger.Boss ? 5.2f : 3.5f, -2);
                if (i % 3 == index % 3)
                    AuthorPresentationProp(landmarks, sprites["Decoration"], "Terrain Detail - " + id, x - 2.8f, -.04f, .75f + .12f * (i % 3), 3);
            }
        }

        private static void AuthorPresentationProp(Transform parent, Sprite sprite, string name, float x, float y, float height, int order)
        {
            var go = new GameObject(name, typeof(SpriteRenderer));go.transform.SetParent(parent, false);
            go.GetComponent<SpriteRenderer>().sprite = sprite;go.GetComponent<SpriteRenderer>().sortingOrder = order;
            FitPresentationArtwork(go.transform, sprite, parent.TransformPoint(new Vector3(x, 0, 0)).x, parent.TransformPoint(new Vector3(0, y, 0)).y, 0f, height, true);
        }

        private static void FitPresentationArtwork(Transform art, Sprite sprite, float x, float y, float width, float height, bool preserveAspect)
        {
            Bounds bounds = sprite.bounds;
            float sx = preserveAspect ? height / Mathf.Max(.01f, bounds.size.y) : width / Mathf.Max(.01f, bounds.size.x);
            float sy = height / Mathf.Max(.01f, bounds.size.y);
            Vector3 parentScale = art.parent != null ? art.parent.lossyScale : Vector3.one;
            art.localScale = new Vector3(sx / Mathf.Abs(parentScale.x), sy / Mathf.Abs(parentScale.y), 1f);
            art.position = new Vector3(x - bounds.center.x * sx, y - bounds.min.y * sy, art.position.z);
        }

        private static void AuthorElementalAtmosphere(Transform camera, MapDefinition map, int index)
        {
            if (camera.Find("Elemental Atmosphere") != null) throw new InvalidOperationException("Preserve existing authored atmosphere.");
            var material = AssetDatabase.LoadAssetAtPath<Material>(CampaignRoot + "Art/VFX/elemental-mist.mat");
            if (material == null) throw new InvalidOperationException("The shared elemental particle material is missing.");
            var root = new GameObject("Elemental Atmosphere").transform;root.SetParent(camera, false);root.localPosition = new Vector3(0f, 0f, 9f);
            for (int i = 0; i < 3; i++)
            {
                var go = new GameObject(ExplorationMotifs[index] + " Atmosphere " + (i + 1));go.transform.SetParent(root, false);
                var particles = go.AddComponent<ParticleSystem>();particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = particles.main;main.loop = true;main.playOnAwake = true;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                main.startLifetime = new ParticleSystem.MinMaxCurve(3f + i, 5f + i);main.startSpeed = 0f;
                main.cullingMode = ParticleSystemCullingMode.Pause;
                ApplyAtmosphereLook(particles, map.Accent, i);
                var shape = particles.shape;shape.shapeType = ParticleSystemShapeType.Box;shape.scale = new Vector3(7f, 12f, 0f);
                var velocity = particles.velocityOverLifetime;velocity.enabled = true;velocity.space = ParticleSystemSimulationSpace.Local;
                float fall = map.Element == MapElement.Water || map.Element == MapElement.Ice ? -.35f - i * .1f : .12f + i * .08f;
                velocity.x = map.Element == MapElement.Air ? .35f + i * .12f : (i - 1) * .08f;velocity.y = fall;
                var sheet = particles.textureSheetAnimation;sheet.enabled = true;sheet.numTilesX = 4;sheet.numTilesY = 4;
                sheet.animation = ParticleSystemAnimationType.SingleRow;sheet.rowIndex = (index + i) % 4;sheet.frameOverTime = 0f;
                var fade = particles.colorOverLifetime;fade.enabled = true;
                var gradient = new Gradient();gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .25f), new GradientAlphaKey(0f, 1f) });fade.color = gradient;
                var renderer = go.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial = material;renderer.sortingOrder = 3;
                renderer.shadowCastingMode = ShadowCastingMode.Off;renderer.receiveShadows = false;
                renderer.lightProbeUsage = LightProbeUsage.Off;renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }
        }

        // Size, count and opacity of the background motes: large and bright enough to read on a portrait phone screen.
        internal static void ApplyAtmosphereLook(ParticleSystem particles, Color accent, int layer)
        {
            var main = particles.main;
            main.maxParticles = 36;
            main.startSize = new ParticleSystem.MinMaxCurve(.12f + layer * .06f, .24f + layer * .1f);
            main.startColor = new Color(accent.r, accent.g, accent.b, .85f - layer * .1f);
            var emission = particles.emission;
            emission.rateOverTime = 5f;
        }

        private static void VerifyElementalPresentation(GameObject course, MapDefinition map)
        {
            var root = course.transform.Find(ElementalPresentationRoot);
            if (root == null) throw new InvalidOperationException("The selected world needs its authored elemental presentation.");
            var fields = new SerializedObject(course.GetComponent<PlatformerParallax>());var layers = fields.FindProperty("_layers");
            if (layers.arraySize != 9) throw new InvalidOperationException("The world needs three saved tiles for each of its three depths.");
            var factors = new HashSet<float>();var artworks = new HashSet<Sprite>();
            for (int i = 0; i < layers.arraySize; i++)
            {
                var entry = layers.GetArrayElementAtIndex(i);var transform = entry.FindPropertyRelative("Transform").objectReferenceValue as Transform;
                if (transform == null || !transform.IsChildOf(root) || transform.GetComponent<SpriteRenderer>()?.sprite == null)
                    throw new InvalidOperationException("Every depth tile must reference this world's saved artwork.");
                factors.Add(entry.FindPropertyRelative("Factor").vector2Value.x);artworks.Add(transform.GetComponent<SpriteRenderer>().sprite);
            }
            if (factors.Count != 3 || artworks.Count != 3) throw new InvalidOperationException("Each depth needs independent scrolling and artwork.");
            if (course.GetComponent<PlatformerAdventureView>().CourseCamera.transform.Find("Elemental Atmosphere") == null)
                throw new InvalidOperationException("The saved course needs bounded elemental atmosphere.");
        }

        private static float PresentationTop(BoxCollider2D collider) => collider.transform.TransformPoint(collider.offset + Vector2.up * collider.size.y * .5f).y;
    }
}
