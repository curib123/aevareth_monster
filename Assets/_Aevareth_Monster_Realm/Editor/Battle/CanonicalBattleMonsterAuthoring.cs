using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Aevareth.Editor
{
    /// <summary>Adds canonical renderers and explicit overlay sorting to the existing battle, without rebuilding its UI.</summary>
    public static class CanonicalBattleMonsterAuthoring
    {
        public const string PrefabPath = "Assets/_Aevareth_Monster_Realm/Prefabs/Monsters/CanonicalBattleMonster.prefab";
        private const string ScenePath = "Assets/_Aevareth_Monster_Realm/Scenes/Battle/Battle.unity";

        [MenuItem("Tools/Aevareth/Battle/Author Canonical Monster Renderers")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var catalog = AssetDatabase.FindAssets("t:MonsterDefinition", new[] { "Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<MonsterDefinition>(AssetDatabase.GUIDToAssetPath(guid))).ToArray();
            if (catalog.Length == 0 || catalog.Any(monster => monster.EvolutionFront == null || monster.EvolutionFront.Length == 0 ||
                monster.EvolutionFront.Any(sprite => sprite == null) || monster.BattlePresentation == null ||
                monster.BattlePresentation.Length != monster.EvolutionFront.Length || monster.BattlePresentation.Any(form => !form.IsValid)))
                throw new InvalidOperationException("Accept and import every canonical sprite batch with valid per-stage presentation metadata before adopting the saved battle scene.");
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var screen = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<BattleScreen>(true)).Single();
                EnsurePrefab();
                AuthorScreen(screen);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save canonical battle renderers.");
                Debug.Log("CANONICAL_BATTLE_RENDERERS: saved shared prefab, two bound SpriteRenderers, mirrored attachment sockets and authored overlays.");
            }
            finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
        }

        public static void PreparePrefab()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            EnsurePrefab();
        }

        /// <summary>Exercises the exact authoring operation on a disposable scene without accepting unreviewed artwork.</summary>
        public static void AuthorPreview(BattleScreen screen)
        {
            if (screen == null || !EditorSceneManager.IsPreviewScene(screen.gameObject.scene))
                throw new InvalidOperationException("Preview authoring requires a disposable preview scene.");
            AuthorScreen(screen);
        }

        private static void AuthorScreen(BattleScreen screen)
        {
            var stage = screen.GetComponent<BattleStageLayout>();
            var cinematic = screen.GetComponent<BattleCinematicPlayer>();
            var statuses = screen.GetComponent<SkillStatusController>();
            Canvas canvas = screen.GetComponent<Canvas>();
            if (stage == null || cinematic == null || statuses == null || canvas == null || canvas.worldCamera == null)
                throw new InvalidOperationException("The existing battle camera, layout, cinematic and status owners are required.");
            var data = new SerializedObject(stage);
            var enemy = data.FindProperty("_enemyArt").objectReferenceValue as Image;
            var player = data.FindProperty("_playerArt").objectReferenceValue as Image;
            var cinematicData = new SerializedObject(cinematic);
            var arena = cinematicData.FindProperty("_arena").objectReferenceValue as RectTransform;
            var effectRoot = cinematicData.FindProperty("_effectRoot").objectReferenceValue as RectTransform;
            if (enemy == null || player == null || arena == null || effectRoot == null ||
                enemy.transform.parent != arena || player.transform.parent != arena)
                throw new InvalidOperationException("Keep the two original fighter sockets directly under their authored arena.");
            if (canvas.renderMode == RenderMode.ScreenSpaceOverlay)
                throw new InvalidOperationException("Battle requires its existing camera canvas to render canonical monster sprites.");

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null) throw new InvalidOperationException("Run PreparePrefab before previewing canonical battle rendering.");
            int baseOrder = canvas.sortingOrder;
            BattleMonsterVisual enemyVisual = AuthorVisual(enemy, prefab, false, canvas.sortingLayerID, baseOrder + 10);
            BattleMonsterVisual playerVisual = AuthorVisual(player, prefab, true, canvas.sortingLayerID, baseOrder + 11);
            data.FindProperty("_enemyVisual").objectReferenceValue = enemyVisual;
            data.FindProperty("_playerVisual").objectReferenceValue = playerVisual;
            data.ApplyModifiedPropertiesWithoutUndo();

            var statusRoot = arena.Find("Battle Status Overlay") as RectTransform;
            if (statusRoot == null)
            {
                statusRoot = new GameObject("Battle Status Overlay", typeof(RectTransform)).GetComponent<RectTransform>();
                statusRoot.gameObject.layer = arena.gameObject.layer;
                statusRoot.SetParent(arena, false);
                statusRoot.anchorMin = Vector2.zero;
                statusRoot.anchorMax = Vector2.one;
                statusRoot.offsetMin = statusRoot.offsetMax = Vector2.zero;
                statusRoot.localScale = Vector3.one;
                statusRoot.SetSiblingIndex(effectRoot.GetSiblingIndex());
            }
            AuthorOverlay(statusRoot.gameObject, canvas, baseOrder + 15, false);
            var statusData = new SerializedObject(statuses);
            statusData.FindProperty("_statusRoot").objectReferenceValue = statusRoot;
            statusData.ApplyModifiedPropertiesWithoutUndo();
            AuthorOverlay(effectRoot.gameObject, canvas, baseOrder + 20, false);
            var foreground = arena.Find("Battle Foreground Effects");
            if (foreground != null) AuthorOverlay(foreground.gameObject, canvas, baseOrder + 14, false);
            AuthorReference(cinematicData, "_feedback", canvas, baseOrder + 30, false);

            var screenData = new SerializedObject(screen);
            foreach (string field in new[] { "_captureOrb", "_feedback", "_itemPulse" })
                AuthorReference(screenData, field, canvas, baseOrder + 30, false);
            AuthorReference(screenData, "_hitFlash", canvas, baseOrder + 35, false);
            AuthorReference(screenData, "_retreatConfirmation", canvas, baseOrder + 100, true);
            AuthorReference(screenData, "_resultPanel", canvas, baseOrder + 100, true);
            var party = screen.GetComponent<BattlePartyView>();
            var items = screen.GetComponent<BattleItemView>();
            if (party != null) AuthorReference(new SerializedObject(party), "_sheet", canvas, baseOrder + 90, true);
            if (items != null) AuthorReference(new SerializedObject(items), "_drawer", canvas, baseOrder + 80, true);

        }

        private static GameObject EnsurePrefab()
        {
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (existing != null)
            {
                if (existing.GetComponent<SpriteRenderer>() == null)
                    throw new InvalidOperationException("The canonical battle prefab must retain its SpriteRenderer.");
                return existing;
            }
            var root = new GameObject("Canonical Battle Monster", typeof(SpriteRenderer));
            try
            {
                root.layer = 5;
                var renderer = root.GetComponent<SpriteRenderer>();
                renderer.sprite = null;
                renderer.sortingOrder = 10;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                renderer.enabled = false;
                return PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static BattleMonsterVisual AuthorVisual(Image image, GameObject prefab, bool faceRight, int sortingLayer, int order)
        {
            BattleMonsterVisual visual = image.GetComponent<BattleMonsterVisual>();
            if (visual == null) visual = image.gameObject.AddComponent<BattleMonsterVisual>();
            SpriteRenderer renderer = visual.Renderer;
            if (renderer == null)
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, image.transform);
                renderer = instance.GetComponent<SpriteRenderer>();
                renderer.gameObject.layer = image.gameObject.layer;
                renderer.sortingLayerID = sortingLayer;
                renderer.sortingOrder = order;
                visual.ConfigureRenderer(renderer);
            }
            // Preserve the authored socket's current family/stage while switching its reference.
            MonsterBattlePresentation presentation = MonsterBattlePresentation.Grounded;
            var sizing = MonsterStageSizing.Load();
            if (sizing != null && sizing.TryGetForm(image.sprite, out MonsterDefinition monster, out int stage))
            {
                if (monster.EvolutionFront != null && stage <= monster.EvolutionFront.Length && monster.EvolutionFront[stage - 1] != null)
                    image.sprite = monster.EvolutionFront[stage - 1];
                else image.sprite = monster.Front;
                if (monster.BattlePresentation != null && stage <= monster.BattlePresentation.Length && monster.BattlePresentation[stage - 1].IsValid)
                    presentation = monster.BattlePresentation[stage - 1];
            }
            visual.SetFacing((presentation.DefaultFacing == MonsterFacing.Right) != faceRight);
            return visual;
        }

        private static void AuthorReference(SerializedObject owner, string field, Canvas parent, int order, bool interactive)
        {
            UnityEngine.Object reference = owner.FindProperty(field)?.objectReferenceValue;
            GameObject target = reference as GameObject ?? (reference as Component)?.gameObject;
            if (target != null) AuthorOverlay(target, parent, order, interactive);
        }

        private static void AuthorOverlay(GameObject target, Canvas parent, int order, bool interactive)
        {
            // A separately sorted canvas is culled by its own GameObject layer, not its parent's, so an overlay on
            // a layer outside the battle camera's culling mask never renders (the invisible capture Prism).
            if (target.layer != parent.gameObject.layer) target.layer = parent.gameObject.layer;
            Canvas canvas = target.GetComponent<Canvas>();
            bool added = canvas == null;
            if (canvas == null)
            {
                canvas = target.AddComponent<Canvas>();
                canvas.sortingLayerID = parent.sortingLayerID;
                canvas.sortingOrder = order;
            }
            var data = new SerializedObject(canvas);
            var overrideSorting = data.FindProperty("m_OverrideSorting");
            // Inactive Canvas setters drop this flag; persist it without activating authored modals.
            if (added || !target.activeInHierarchy && canvas.sortingLayerID == parent.sortingLayerID && canvas.sortingOrder == order)
            {
                overrideSorting.boolValue = true;
                data.ApplyModifiedPropertiesWithoutUndo();
            }
            if (!overrideSorting.boolValue || canvas.sortingLayerID != parent.sortingLayerID || canvas.sortingOrder < parent.sortingOrder + 12)
                throw new InvalidOperationException("Retain a deliberate overlay order above both canonical fighters: " + target.name);
            if (interactive && target.GetComponent<GraphicRaycaster>() == null) target.AddComponent<GraphicRaycaster>();
        }
    }
}
