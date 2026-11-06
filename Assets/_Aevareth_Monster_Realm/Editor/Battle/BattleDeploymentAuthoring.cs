using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aevareth.Editor
{
    /// <summary>Narrow additive authoring for the retained battle sockets and shared deployment templates.</summary>
    public static class BattleDeploymentAuthoring
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        public const string ShadowPath = Root + "Prefabs/UI/Components/BattleContactShadow.prefab";
        public const string DeploymentPath = Root + "Prefabs/UI/Components/ElementalPrismDeployment.prefab";
        private const string ScenePath = Root + "Scenes/Battle/Battle.unity";

        [MenuItem("Tools/Aevareth/Battle/Author Prism Deployment And Shared Shadows")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            EnsureTemplates();
            EnsureUiLayer(ShadowPath);
            EnsureUiLayer(DeploymentPath);
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var screen = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<BattleScreen>(true)).Single();
                var stage = screen.GetComponent<BattleStageLayout>();
                var stageData = new SerializedObject(stage);
                var screenData = new SerializedObject(screen);
                Canvas owner = screen.GetComponent<Canvas>();
                foreach (bool enemy in new[] { false, true })
                {
                    string side = enemy ? "Enemy" : "Player", prefix = enemy ? "_enemy" : "_player";
                    var actor = (Image)stageData.FindProperty(prefix + "Art").objectReferenceValue;
                    var shadow = (RectTransform)stageData.FindProperty(prefix + "Shadow").objectReferenceValue;
                    if (actor == null || shadow == null || actor.transform.parent != shadow.parent)
                        throw new InvalidOperationException("Retain the original fighter and contact shadow sockets.");
                    var legacy = shadow.GetComponent<BattleShadowGraphic>();
                    var shared = shadow.Find("Shared Contact Shadow");
                    if (shared == null)
                    {
                        var instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(ShadowPath), shadow);
                        instance.name = "Shared Contact Shadow"; shared = instance.transform;
                        shared.GetComponent<BattleShadowGraphic>().color = legacy != null ? legacy.color : new Color(.06f, .05f, .04f, .4f);
                        Stretch((RectTransform)shared);
                    }
                    if (legacy != null) legacy.enabled = false;
                    var shadowFade = shadow.GetComponent<CanvasGroup>();
                    if (shadowFade == null) shadowFade = shadow.gameObject.AddComponent<CanvasGroup>();
                    shadowFade.interactable = shadowFade.blocksRaycasts = false;
                    stageData.FindProperty(prefix + "SharedShadow").objectReferenceValue = shared.GetComponent<BattleShadowGraphic>();
                    var deployment = actor.transform.parent.Find(side + " Prism Deployment");
                    if (deployment == null)
                    {
                        var instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(DeploymentPath), actor.transform.parent);
                        instance.name = side + " Prism Deployment"; deployment = instance.transform;
                        Stretch((RectTransform)deployment);
                    }
                    var presenter = deployment.GetComponent<BattlePrismDeployment>();
                    var data = new SerializedObject(presenter);
                    data.FindProperty("_monster").objectReferenceValue = actor;
                    data.FindProperty("_shadow").objectReferenceValue = shadowFade;
                    data.FindProperty("_fromRight").boolValue = enemy;
                    data.ApplyModifiedPropertiesWithoutUndo();
                    var canvas = deployment.GetComponent<Canvas>();
                    canvas.sortingLayerID = owner.sortingLayerID; canvas.sortingOrder = owner.sortingOrder + 13;
                    var canvasData = new SerializedObject(canvas);
                    canvasData.FindProperty("m_OverrideSorting").boolValue = true; canvasData.ApplyModifiedPropertiesWithoutUndo();
                    deployment.gameObject.SetActive(false);
                    screenData.FindProperty(prefix + "Deployment").objectReferenceValue = presenter;
                }
                stageData.ApplyModifiedPropertiesWithoutUndo(); screenData.ApplyModifiedPropertiesWithoutUndo();
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save battle deployment references.");
                Debug.Log("BATTLE_DEPLOYMENT_AUTHORED: two shared shadows and two elemental deployment prefab instances bound to retained sockets.");
            }
            finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
        }

        private static void EnsureTemplates()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(ShadowPath) == null)
            {
                var root = new GameObject("Battle Contact Shadow", typeof(RectTransform), typeof(CanvasRenderer), typeof(BattleShadowGraphic));
                try
                {
                    var shadow = root.GetComponent<BattleShadowGraphic>();
                    shadow.color = new Color(.06f, .05f, .04f, .4f); shadow.raycastTarget = false;
                    ((RectTransform)root.transform).sizeDelta = new Vector2(200f, 60f);
                    PrefabUtility.SaveAsPrefabAsset(root, ShadowPath);
                }
                finally { Object.DestroyImmediate(root); }
            }
            if (AssetDatabase.LoadAssetAtPath<GameObject>(DeploymentPath) != null) return;
            var effect = new GameObject("Elemental Prism Deployment", typeof(RectTransform), typeof(Canvas), typeof(BattlePrismDeployment));
            try
            {
                ((RectTransform)effect.transform).sizeDelta = new Vector2(1080f, 1920f);
                var glow = Art("Element Glow", effect.transform); glow.sprite = CommerceUiTheme.Load()?.Circle;
                var ringRoot = new GameObject("Element Release Ring", typeof(RectTransform), typeof(CanvasRenderer), typeof(BattleRingGraphic));
                ringRoot.transform.SetParent(effect.transform, false);
                var ring = ringRoot.GetComponent<BattleRingGraphic>(); ring.raycastTarget = false;
                var prism = new GameObject("Elemental Prism", typeof(RectTransform)); prism.transform.SetParent(effect.transform, false);
                var closed = Art("Closed Prism", prism.transform);
                var upper = Art("Opening Upper Half", prism.transform);
                var lower = Art("Opening Lower Half", prism.transform);
                foreach (Image half in new[] { upper, lower })
                {
                    half.type = Image.Type.Filled; half.fillMethod = Image.FillMethod.Vertical; half.fillAmount = .5f;
                    half.fillOrigin = half == upper ? (int)Image.OriginVertical.Top : (int)Image.OriginVertical.Bottom;
                }
                foreach (Image image in new[] { closed, upper, lower }) Stretch(image.rectTransform);
                var data = new SerializedObject(effect.GetComponent<BattlePrismDeployment>());
                data.FindProperty("_prism").objectReferenceValue = prism.transform;
                data.FindProperty("_closed").objectReferenceValue = closed;
                data.FindProperty("_upper").objectReferenceValue = upper;
                data.FindProperty("_lower").objectReferenceValue = lower;
                data.FindProperty("_glow").objectReferenceValue = glow;
                data.FindProperty("_ring").objectReferenceValue = ring;
                data.ApplyModifiedPropertiesWithoutUndo();
                effect.SetActive(false);
                PrefabUtility.SaveAsPrefabAsset(effect, DeploymentPath);
            }
            finally { Object.DestroyImmediate(effect); }
        }

        private static Image Art(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>(); image.raycastTarget = false; image.preserveAspect = true;
            return image;
        }

        private static void EnsureUiLayer(string path)
        {
            int layer = LayerMask.NameToLayer("UI");
            if (layer < 0) throw new InvalidOperationException("The existing UI layer is required.");
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                bool changed = false;
                foreach (var item in root.GetComponentsInChildren<Transform>(true))
                    if (item.gameObject.layer != layer) { item.gameObject.layer = layer; changed = true; }
                if (changed) PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        public static void Capture()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            string output = Environment.GetEnvironmentVariable("AEVARETH_PREVIEW_DIR");
            if (!Application.isBatchMode || !Aevareth.Core.JourneySavePaths.IsTestSession || string.IsNullOrEmpty(output) ||
                Path.GetFullPath(output).StartsWith(Application.dataPath, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Use a scoped batch Editor and capture directory outside Assets.");
            Directory.CreateDirectory(output);
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var screen = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<BattleScreen>(true)).Single();
                var canvas = screen.GetComponent<Canvas>();
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/verdant-reach.asset");
                var player = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "Data/Adventure/Monsters/flampio.asset");
                var enemy = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "Data/Adventure/Monsters/leafkit.asset");
                screen.PreviewBattle(map, enemy, player, true);
                var deployment = (BattlePrismDeployment)new SerializedObject(screen).FindProperty("_playerDeployment").objectReferenceValue;
                for (int frame = 0; frame <= 20; frame++)
                {
                    float progress = frame / 20f;
                    deployment.Cancel();
                    StartupSceneBuilder.RenderPreview(canvas, canvas.worldCamera, 540, 960, Path.Combine(output, "deployment-" + frame.ToString("D2") + ".png"), () =>
                    {
                        screen.GetComponent<BattleStageLayout>().RefreshItemDrawerLayout();
                        deployment.Preview(player.Element, progress);
                    });
                    if (frame == 5)
                    {
                        var icon = deployment.GetComponentsInChildren<Image>(true).Single(item => item.name == "Closed Prism");
                        var effectCanvas = deployment.GetComponent<Canvas>();
                        Debug.Log("DEPLOYMENT_CAMERA_DIAGNOSTIC active=" + icon.isActiveAndEnabled + " sprite=" + icon.sprite +
                            " size=" + icon.rectTransform.rect.size + " viewport=" + canvas.worldCamera.WorldToViewportPoint(icon.transform.position) +
                            " mode=" + effectCanvas.renderMode + " order=" + effectCanvas.sortingOrder + " rootOrder=" + canvas.sortingOrder);
                        var visible = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                        var hidden = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                        try
                        {
                            visible.LoadImage(File.ReadAllBytes(Path.Combine(output, "deployment-05.png")));
                            deployment.gameObject.SetActive(false);
                            string hiddenPath = Path.Combine(output, "prism-hidden-control.png");
                            StartupSceneBuilder.RenderPreview(canvas, canvas.worldCamera, 540, 960, hiddenPath);
                            hidden.LoadImage(File.ReadAllBytes(hiddenPath));
                            Color32[] a = visible.GetPixels32(), b = hidden.GetPixels32();
                            int changed = 0;
                            for (int pixel = 0; pixel < a.Length; pixel++)
                                if (Mathf.Abs(a[pixel].r - b[pixel].r) + Mathf.Abs(a[pixel].g - b[pixel].g) + Mathf.Abs(a[pixel].b - b[pixel].b) > 12) changed++;
                            if (changed < 100) throw new InvalidOperationException("The thrown elemental prism must change actual camera pixels.");
                            Debug.Log("DEPLOYMENT_PRISM_CAMERA_PIXELS=" + changed);
                        }
                        finally { Object.DestroyImmediate(visible); Object.DestroyImmediate(hidden); }
                    }
                }
                deployment.Cancel();
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }
    }
}
