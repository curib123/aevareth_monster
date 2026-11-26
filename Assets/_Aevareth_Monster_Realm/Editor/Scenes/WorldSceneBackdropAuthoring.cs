using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Aevareth.Editor
{
    /// <summary>
    /// Authors the fullscreen, ever-changing scene behind the title and loading screens: the scene catalog, the reusable
    /// backdrop prefab, and its two hosts. Explicit and additive: it never deletes the existing title or loading artwork
    /// (that art is hidden, and the original cover stays in the rotation), and re-running it changes nothing that exists.
    /// </summary>
    public static partial class WorldSceneBackdropAuthoring
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        public const string CatalogPath = Root + "Resources/Aevareth/UI/WorldSceneCatalog.asset";
        public const string PrefabPath = Root + "Prefabs/UI/WorldSceneBackdrop.prefab";
        private const string OnboardingScene = Root + "Scenes/Onboarding/Onboarding.unity";
        private const string LoadingPrefab = Root + "Resources/Aevareth/UI/GildedLoading.prefab";
        // Saving a prefab names its root after the file, so hosts hold an object called "WorldSceneBackdrop".
        private const string BackdropName = "WorldSceneBackdrop";
        private const string PlateName = "Bottom Plate";
        // The plate's top edge sits above the NPC's bottom edge and just under the monster's feet; the buttons start below it.
        private const float OnboardingPlateTop = .205f;
        private const float OnboardingNpcSink = .08f, LoadingNpcSink = .04f;
        /// <summary>Only each monster's final active form is shown.</summary>
        private static readonly int[] StageIndexes = { MonsterGrowth.MaxEvolutionStage - 1 };
        /// <summary>Every native monster of a world is a candidate, so each loading can show a different one.</summary>
        private const int MonstersPerWorld = 12;

        private struct World { public string Id, Folder; }

        // Order of the rotation after the preserved cover.
        private static readonly World[] Worlds =
        {
            new World { Id = "tideglass-coast", Folder = "Tideglass Coast" },
            new World { Id = "emberfall-peaks", Folder = "Emberfall Peaks" },
            new World { Id = "zephyr-heights", Folder = "Zephyr Heights" },
            new World { Id = "stormforge-reach", Folder = "Stormforge Reach" },
            new World { Id = "frostveil-expanse", Folder = "Frostveil Expanse" },
            new World { Id = "dawnspire-sanctuary", Folder = "Dawnspire Sanctuary" },
            new World { Id = "umbral-hollow", Folder = "Umbral Hollow" },
            new World { Id = "venomfen-marsh", Folder = "Venomfen Marsh" },
            new World { Id = "astral-reverie", Folder = "Astral Reverie" },
            new World { Id = "verdant-reach", Folder = "Verdant Reach" },
        };

        [MenuItem("Tools/Aevareth/Project/Author World Scene Backdrops")]
        public static void Apply()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var catalog = BuildCatalog();
            var prefab = BuildPrefab(catalog);
            WireOnboarding(prefab);
            WireLoading(prefab);
            AssetDatabase.SaveAssets();
        }

        /// <summary>Batch entry: -executeMethod Aevareth.Editor.WorldSceneBackdropAuthoring.ApplyBatch</summary>
        public static void ApplyBatch() => Apply();

        internal static void LimitMonsterStages()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<WorldSceneCatalog>(CatalogPath);
            var theme = CommerceUiTheme.Load();
            if (catalog == null || theme == null || EditorUtility.IsDirty(catalog))
                throw new InvalidOperationException("Save the existing backdrop catalog and sizing theme before limiting monster stages.");
            bool changed = false;
            foreach (var entry in catalog.Entries.Where(entry => !entry.HideCharacters))
            {
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/" + entry.WorldId + ".asset");
                foreach (var shot in entry.Monsters.Where(shot => shot.StageNumbers.Any(stage => stage > MonsterGrowth.MaxEvolutionStage)))
                {
                    var monster = map?.EncounterPool.FirstOrDefault(member => member != null && member.Id == shot.MonsterId);
                    var sprite = monster?.GetFrontForStage(MonsterGrowth.MaxEvolutionStage);
                    if (sprite == null) throw new InvalidOperationException("Missing active backdrop sprite for " + shot.MonsterId);
                    shot.Stages = new[] { sprite };
                    shot.StageNumbers = new[] { MonsterGrowth.MaxEvolutionStage };
                    shot.Visible = new[] { theme.VisibleBounds(sprite) };
                    changed = true;
                }
            }
            if (!changed) return;
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssetIfDirty(catalog);
        }

        // ---- Catalog ------------------------------------------------------------------------------------------------
        private static Sprite Sub(string path, string name) =>
            AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().FirstOrDefault(sprite => sprite.name == name);

        private static WorldSceneCatalog BuildCatalog()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<WorldSceneCatalog>(CatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<WorldSceneCatalog>();
                Directory.CreateDirectory(Path.GetDirectoryName(CatalogPath));
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }
            var theme = CommerceUiTheme.Load();
            if (theme == null) throw new InvalidOperationException("The shared monster sizing theme is missing.");
            var entries = new List<WorldSceneCatalog.Entry>();
            // The current title cover is preserved as the first scene; it already contains its heroes and starters.
            var cover = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "Art/UI/Onboarding/onboarding-cover.png");
            if (cover == null) throw new InvalidOperationException("The existing onboarding cover is missing.");
            entries.Add(new WorldSceneCatalog.Entry { WorldId = "aevareth", DisplayName = "Aevareth", Background = cover, HideCharacters = true });
            foreach (var world in Worlds)
            {
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/" + world.Id + ".asset");
                if (map == null) throw new InvalidOperationException("Missing map " + world.Id);
                string folder = Root + "Art/Worlds/Platformer/" + world.Folder + "/";
                Sprite background; var npcs = new List<Sprite>();
                if (world.Id == "verdant-reach")
                {
                    background = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "Art/Battle/grass-battle.png");
                    npcs.Add(AssetDatabase.LoadAssetAtPath<Sprite>(Root + "Art/UI/Adventure/Reference/guide-lira.png"));
                }
                else
                {
                    background = Sub(folder + world.Id + "-far.png", "Far");
                    foreach (string name in new[] { "NpcPortrait", "TrainerPortrait" }) npcs.Add(Sub(folder + world.Id + "-kit.png", name));
                    foreach (string name in new[] { "SupportPortrait1", "SupportPortrait2" }) npcs.Add(Sub(folder + world.Id + "-cast.png", name));
                }
                if (background == null || npcs.Any(sprite => sprite == null))
                    throw new InvalidOperationException("Missing backdrop or NPC art for " + world.Id);
                var monsters = new List<WorldSceneCatalog.MonsterShot>();
                foreach (var monster in map.EncounterPool.Where(m => m != null).Take(MonstersPerWorld))
                {
                    var indexes = StageIndexes.Where(index => index < monster.EvolutionFront.Length && monster.EvolutionFront[index] != null).ToArray();
                    if (indexes.Length == 0) throw new InvalidOperationException(monster.Id + " has no front sprites.");
                    var stages = indexes.Select(index => monster.EvolutionFront[index]).ToArray();
                    monsters.Add(new WorldSceneCatalog.MonsterShot
                    {
                        MonsterId = monster.Id, Stages = stages, StageNumbers = indexes.Select(index => index + 1).ToArray(),
                        Visible = stages.Select(sprite => theme.VisibleBounds(sprite)).ToArray(),
                    });
                }
                if (monsters.Count == 0) throw new InvalidOperationException(world.Id + " has no native monsters.");
                entries.Add(new WorldSceneCatalog.Entry
                {
                    WorldId = world.Id, DisplayName = string.IsNullOrEmpty(map.DisplayName) ? world.Id : map.DisplayName,
                    Background = background, Npcs = npcs.ToArray(), Monsters = monsters.ToArray(),
                });
            }
            entries.AddRange(catalog.Entries.Where(entry => PlatformerWorldArtImport.IsAdditionalWorld(entry.WorldId)));
            catalog.Entries = entries.ToArray();
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            return catalog;
        }

        // ---- Prefab -------------------------------------------------------------------------------------------------
        private static RectTransform Rect(string name, Transform parent, Vector2 min, Vector2 max)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = min; rect.anchorMax = max; rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static Image Picture(string name, Transform parent)
        {
            var rect = Rect(name, parent, new Vector2(.5f, .5f), new Vector2(.5f, .5f));
            var image = rect.gameObject.AddComponent<Image>();
            image.raycastTarget = false; image.enabled = false;
            return image;
        }

        private static GameObject BuildPrefab(WorldSceneCatalog catalog)
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (existing != null)
            {
                var data = new SerializedObject(existing.GetComponent<WorldSceneBackdrop>());
                if (data.FindProperty("_catalog").objectReferenceValue != catalog)
                {
                    data.FindProperty("_catalog").objectReferenceValue = catalog;
                    data.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(existing);
                    AssetDatabase.SaveAssets();
                }
                return existing;
            }
            var root = Rect(BackdropName, null, Vector2.zero, Vector2.one);
            try
            {
                var backdrop = root.gameObject.AddComponent<WorldSceneBackdrop>();
                var layers = new WorldSceneBackdrop.Layer[2];
                for (int i = 0; i < layers.Length; i++)
                {
                    var layer = Rect("Scene Layer " + (char)('A' + i), root, Vector2.zero, Vector2.one);
                    var group = layer.gameObject.AddComponent<CanvasGroup>(); group.alpha = i == 0 ? 1f : 0f; group.blocksRaycasts = false;
                    var zoom = Rect("Zoom", layer, Vector2.zero, Vector2.one);
                    var background = Picture("Background", zoom);
                    var fit = background.gameObject.AddComponent<AspectRatioFitter>();
                    fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent; fit.aspectRatio = 941f / 1672f;
                    var band = Rect("Character Band", layer, new Vector2(0f, .2f), new Vector2(1f, .58f));
                    var npc = Picture("NPC", band); var monster = Picture("Monster", band);
                    layers[i] = new WorldSceneBackdrop.Layer { Group = group, Zoom = zoom, Background = background, Fit = fit, Band = band, Npc = npc, Monster = monster };
                }
                var data = new SerializedObject(backdrop);
                data.FindProperty("_catalog").objectReferenceValue = catalog;
                var array = data.FindProperty("_layers");
                array.arraySize = layers.Length;
                for (int i = 0; i < layers.Length; i++)
                {
                    var item = array.GetArrayElementAtIndex(i);
                    item.FindPropertyRelative("Group").objectReferenceValue = layers[i].Group;
                    item.FindPropertyRelative("Zoom").objectReferenceValue = layers[i].Zoom;
                    item.FindPropertyRelative("Background").objectReferenceValue = layers[i].Background;
                    item.FindPropertyRelative("Fit").objectReferenceValue = layers[i].Fit;
                    item.FindPropertyRelative("Band").objectReferenceValue = layers[i].Band;
                    item.FindPropertyRelative("Npc").objectReferenceValue = layers[i].Npc;
                    item.FindPropertyRelative("Monster").objectReferenceValue = layers[i].Monster;
                }
                data.ApplyModifiedPropertiesWithoutUndo();
                Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath));
                return PrefabUtility.SaveAsPrefabAsset(root.gameObject, PrefabPath);
            }
            finally { UnityEngine.Object.DestroyImmediate(root.gameObject); }
        }

        // ---- Hosts --------------------------------------------------------------------------------------------------
        private static GameObject AddBackdrop(GameObject prefab, Transform parent, int siblingIndex, string firstScene,
            float secondsPerScene, Vector2 bandMin, Vector2 bandMax, float npcSink)
        {
            // Re-running must never stack a second backdrop on a host: keep the first and remove any extras.
            var matches = parent.Cast<Transform>().Where(child => child.name == BackdropName).ToList();
            for (int i = 1; i < matches.Count; i++) UnityEngine.Object.DestroyImmediate(matches[i].gameObject);
            GameObject instance = matches.Count > 0 ? matches[0].gameObject : null;
            if (instance == null)
            {
                instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                var rect = (RectTransform)instance.transform;
                rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero;
                rect.localScale = Vector3.one;
                instance.transform.SetSiblingIndex(siblingIndex);
                var data = new SerializedObject(instance.GetComponent<WorldSceneBackdrop>());
                data.FindProperty("_firstSceneId").stringValue = firstScene;
                data.FindProperty("_secondsPerScene").floatValue = secondsPerScene;
                data.ApplyModifiedPropertiesWithoutUndo();
            }
            foreach (var band in instance.GetComponentsInChildren<RectTransform>(true).Where(r => r.name == "Character Band"))
            { band.anchorMin = bandMin; band.anchorMax = bandMax; band.offsetMin = band.offsetMax = Vector2.zero; }
            // The NPC portrait is cropped at the bottom; each host sinks it far enough that its plate hides the cropped edge.
            var tuning = new SerializedObject(instance.GetComponent<WorldSceneBackdrop>());
            tuning.FindProperty("_npcSink").floatValue = npcSink;
            tuning.ApplyModifiedPropertiesWithoutUndo();
            return instance;
        }

        /// <summary>The transparent title logo, since the cover that used to carry it is now one scene of many. Re-running only re-fits it.</summary>
        private static void AddLogo(Transform parent, string name, Vector2 min, Vector2 max)
        {
            var existing = parent.Find(name) as RectTransform;
            if (existing != null)
            {
                existing.anchorMin = min; existing.anchorMax = max; existing.offsetMin = existing.offsetMax = Vector2.zero;
                return;
            }
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "Art/UI/Onboarding/aevareth-title-logo.png");
            if (sprite == null) throw new InvalidOperationException("The title logo image is missing.");
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = min; rect.anchorMax = max; rect.offsetMin = rect.offsetMax = Vector2.zero;
            var image = go.GetComponent<Image>();
            image.sprite = sprite; image.preserveAspect = true; image.raycastTarget = false;
        }

        /// <summary>
        /// The parchment plate behind the title buttons, like the loading screen's: the NPC portrait is cropped at the bottom,
        /// so its cropped edge stands behind this plate instead of floating above the buttons.
        /// </summary>
        private static void AddPlate(Transform canvas, Sprite paper, float top)
        {
            var plate = canvas.Find(PlateName) as RectTransform;
            if (plate == null)
            {
                var go = new GameObject(PlateName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                go.transform.SetParent(canvas, false);
                plate = (RectTransform)go.transform;
                // After the backdrop (so it stands over the NPC) and before the safe-area content (so the buttons stand over it).
                plate.SetSiblingIndex(1);
                var image = go.GetComponent<Image>();
                image.sprite = paper; image.raycastTarget = false;
            }
            plate.anchorMin = Vector2.zero; plate.anchorMax = new Vector2(1f, top); plate.offsetMin = plate.offsetMax = Vector2.zero;
        }

        private static void Hide(Transform parent, params string[] names)
        {
            foreach (string name in names)
            {
                var child = parent.Find(name);
                if (child != null) child.gameObject.SetActive(false);
            }
        }

        private static void WireOnboarding(GameObject prefab)
        {
            var scene = SceneManager.GetSceneByPath(OnboardingScene);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(OnboardingScene, OpenSceneMode.Additive);
            try
            {
                var canvas = scene.GetRootGameObjects().Single(go => go.name == "Onboarding Canvas").transform;
                // The title starts on the preserved cover, then wanders through every world. The characters stand between
                // the logo and the buttons, with their feet just behind the top of the New Game button.
                AddBackdrop(prefab, canvas, 0, "aevareth", 8f, new Vector2(0f, .19f), new Vector2(1f, .5f), OnboardingNpcSink);
                // The framed illustration is hidden, not deleted: the same art is still the first scene of the rotation.
                var safeArea = canvas.Find("Safe Area");
                if (safeArea != null)
                {
                    var paper = safeArea.Find("Gilded Paper")?.GetComponent<Image>();
                    if (paper == null || paper.sprite == null) throw new InvalidOperationException("The title's parchment sprite is missing.");
                    AddPlate(canvas, paper.sprite, OnboardingPlateTop);
                    Hide(safeArea, "Gilded Paper", "Cover", "Gilded Outer Frame");
                    AddLogo(safeArea, "Title Logo", new Vector2(.06f, .70f), new Vector2(.94f, .965f));
                }
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save Onboarding.");
            }
            finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
        }

        private static void WireLoading(GameObject prefab)
        {
            var content = PrefabUtility.LoadPrefabContents(LoadingPrefab);
            try
            {
                var backdrop = content.transform.Find("Loading Backdrop");
                if (backdrop == null) throw new InvalidOperationException("The loading prefab has no Loading Backdrop.");
                // Inside Loading Backdrop, which the iris hides while it is open. The characters' feet sit on the top
                // edge of the parchment plate.
                AddBackdrop(prefab, backdrop, 0, string.Empty, 3.5f, new Vector2(0f, .14f), new Vector2(1f, .6f), LoadingNpcSink);
                // The battle iris waits closed while a scene loads. The backdrop stands above it and fades in with the loading
                // panel there, so leaving a battle shows the changing scenes too. A group lets the presenter fade it.
                if (backdrop.GetComponent<CanvasGroup>() == null) backdrop.gameObject.AddComponent<CanvasGroup>();
                var iris = content.transform.Find("Battle Iris");
                if (iris != null) iris.SetSiblingIndex(0);
                var portrait = content.transform.Find("Loading Portrait");
                if (portrait != null)
                {
                    AddLogo(portrait, "Loading Logo", new Vector2(.08f, .70f), new Vector2(.92f, .985f));
                    Hide(portrait, "Loading Illustration");
                    // The parchment becomes a plate behind the progress text and bar instead of covering the screen.
                    var paper = portrait.Find("Loading Paper") as RectTransform;
                    if (paper != null) { paper.anchorMin = Vector2.zero; paper.anchorMax = new Vector2(1f, .14f); paper.offsetMin = paper.offsetMax = Vector2.zero; }
                }
                PrefabUtility.SaveAsPrefabAsset(content, LoadingPrefab);
            }
            finally { PrefabUtility.UnloadPrefabContents(content); }
        }
    }
}
