using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using static Aevareth.Editor.StartupSceneBuilder;
using Object = UnityEngine.Object;

namespace Aevareth.Editor
{
    /// <summary>Focused Home-only upgrade. Never runs on import or against the production save identity.</summary>
    public static class MonsterRestSceneBuilder
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm";
        private const string Home = Root + "/Scenes/Home/Home.unity";
        private static readonly Color Gold = new Color(.91f, .77f, .47f);
        private static readonly Color Paper = new Color(.97f, .95f, .89f);
        public static void BuildAndRender()
        {
            if (PlayerSettings.companyName != "CodexValidation") throw new InvalidOperationException("Author monster rest only in the isolated CodexValidation project.");
            string output = Environment.GetEnvironmentVariable("AEVARETH_PREVIEW_DIR");
            if (string.IsNullOrWhiteSpace(output)) throw new InvalidOperationException("Set AEVARETH_PREVIEW_DIR outside Assets.");
            output = Path.GetFullPath(output);
            if ((output + Path.DirectorySeparatorChar).StartsWith(Path.GetFullPath(Application.dataPath) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Previews must be outside Assets.");
            Directory.CreateDirectory(output);
            var previous = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var scene = EditorSceneManager.OpenScene(Home);
                var canvas = scene.GetRootGameObjects().SelectMany(item => item.GetComponentsInChildren<Canvas>()).Single();
                Upgrade(canvas);
                EditorSceneManager.SaveScene(scene, Home);
                AssetDatabase.SaveAssets();
                // Temporary profiles belong to the preview directory, never the player's save location.
                var home = new SerializedObject(canvas.GetComponent<HomeScreen>());
                var catalogProperty = home.FindProperty("_monsterCatalog");
                var catalog = Enumerable.Range(0, catalogProperty.arraySize).Select(i => (MonsterDefinition)catalogProperty.GetArrayElementAtIndex(i).objectReferenceValue).ToArray();
                string path = Path.Combine(output, "render-profile.json");
                var chosen = catalog.Take(8).ToArray();
                File.WriteAllText(path, "{\"version\":10,\"capturedMonsterIds\":[" + string.Join(",", chosen.Select(m => "\"" + m.Id + "\"")) +
                    "],\"monsterHealth\":[" + string.Join(",", chosen.Select((m, i) => "{\"monsterId\":\"" + m.Id + "\",\"hp\":" + (i == 0 ? 0 : i == 1 ? 12 : 999999) + "}")) + "]}");
                var session = new WorldSession(path); session.TryUpdateRecovery(chosen[0].Id, catalog);
                canvas.GetComponentInChildren<MonsterRestCollection>().Bind(session, chosen[0].Id, catalog);
                ((Image)home.FindProperty("_starterPortrait").objectReferenceValue).sprite = chosen[1].Front;
                ((Text)home.FindProperty("_starterName").objectReferenceValue).text = chosen[1].DisplayName;
                var hub = canvas.GetComponent<HomeHubScreen>(); hub.RefreshParty(session, chosen[1]);
                foreach (var size in new[] { (1080, 1920, "portrait"), (1080, 2400, "tall"), (1536, 2048, "tablet"), (1920, 1080, "wide") })
                    RenderPreview(canvas, canvas.worldCamera, size.Item1, size.Item2, Path.Combine(output, "monster-rest-" + size.Item3 + ".png"), hub.ApplyLayout);
                Debug.Log("Automatic monster rest: Home authored and four responsive previews rendered.");
            }
            finally { RestoreScenes(previous); }
        }

        internal static void Upgrade(Canvas canvas)
        {
            var hub = canvas.GetComponent<HomeHubScreen>();
            if (hub == null) throw new InvalidOperationException("Upgrade the existing RPG Home hub before authoring monster rest.");
            var fields = new SerializedObject(hub);
            var safe = (RectTransform)fields.FindProperty("_safeRoot").objectReferenceValue;
            var hubRoot = (RectTransform)fields.FindProperty("_hub").objectReferenceValue;
            var dock = (RectTransform)fields.FindProperty("_dock").objectReferenceValue;
            var farmRoot = (RectTransform)fields.FindProperty("_farmRoot").objectReferenceValue;
            var farm = canvas.GetComponent<SanctuaryScreen>();
            var sanctuary = (Button)fields.FindProperty("_sanctuaryButton").objectReferenceValue;
            var controls = fields.FindProperty("_chrome");
            var retained = Enumerable.Range(0, controls.arraySize).Select(i => controls.GetArrayElementAtIndex(i).objectReferenceValue).Where(item => item != null && item != sanctuary).ToArray();
            controls.arraySize = retained.Length;
            for (int i = 0; i < retained.Length; i++) controls.GetArrayElementAtIndex(i).objectReferenceValue = retained[i];
            fields.FindProperty("_farm").objectReferenceValue = null;
            fields.FindProperty("_farmRoot").objectReferenceValue = null;
            fields.FindProperty("_sanctuaryButton").objectReferenceValue = null;
            ((Image)fields.FindProperty("_hpFill").objectReferenceValue).sprite = AdventureUiBuilder.Circle;
            fields.ApplyModifiedPropertiesWithoutUndo();
            if (farm != null) Object.DestroyImmediate(farm);
            if (farmRoot != null) Object.DestroyImmediate(farmRoot.gameObject);
            if (sanctuary != null) Object.DestroyImmediate(sanctuary.gameObject);
            var destinations = dock.GetComponentsInChildren<Button>(true);
            for (int i = 0; i < destinations.Length; i++) Region((RectTransform)destinations[i].transform, i / (float)destinations.Length, .07f, (i + 1f) / destinations.Length, .95f);

            var existing = hubRoot.Find("Monster Collection Panel");
            if (existing != null) Object.DestroyImmediate(existing.gameObject);
            var panel = CreateRect("Monster Collection Panel", hubRoot);
            Text title = Label("Rest Collection Heading", panel, "MONSTER COLLECTION", 24); title.color = Gold;
            Region(title.rectTransform, .02f, .88f, .98f, 1);
            Text caption = Label("Automatic Rest Caption", panel, "Rest comes naturally · Swipe to see everyone", 19);
            Region(caption.rectTransform, .02f, .80f, .98f, .89f);
            var surface = CreateImage("Monster Collection", panel, null); surface.color = new Color(.02f, .06f, .09f, .70f);
            Region(surface.rectTransform, 0, 0, 1, .78f);
            var scroll = surface.gameObject.AddComponent<ScrollRect>();
            var viewport = CreateRect("Viewport", surface.transform); Stretch(viewport); viewport.gameObject.AddComponent<RectMask2D>();
            var content = CreateRect("Rest Cards", viewport); content.anchorMin = new Vector2(0, 0); content.anchorMax = new Vector2(0, 1); content.pivot = new Vector2(0, .5f); content.sizeDelta = Vector2.zero;
            var layout = content.gameObject.AddComponent<HorizontalLayoutGroup>(); layout.padding = new RectOffset(12, 12, 8, 8); layout.spacing = 16;
            layout.childControlHeight = layout.childControlWidth = true; layout.childForceExpandHeight = true; layout.childForceExpandWidth = false;
            var fitter = content.gameObject.AddComponent<ContentSizeFitter>(); fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = content; scroll.viewport = viewport; scroll.horizontal = true; scroll.vertical = false; scroll.movementType = ScrollRect.MovementType.Clamped; scroll.scrollSensitivity = 50;
            var card = BuildCard(content);
            var empty = Label("Rest Collection Empty", surface.transform, "Choose your first companion to begin.", 24); Stretch(empty.rectTransform);
            var gallery = panel.gameObject.AddComponent<MonsterRestCollection>();
            var galleryFields = new SerializedObject(gallery);
            Set(galleryFields, "_home", canvas.GetComponent<HomeScreen>()); Set(galleryFields, "_scroll", scroll); Set(galleryFields, "_template", card); Set(galleryFields, "_empty", empty); galleryFields.ApplyModifiedPropertiesWithoutUndo();
            fields.Update(); Set(fields, "_collection", panel); fields.ApplyModifiedPropertiesWithoutUndo();
            // Compact the existing journal to leave a clear strip beneath the collection.
            var quest = (RectTransform)fields.FindProperty("_quest").objectReferenceValue;
            var heading = quest.Find("Journal Heading").GetComponent<Text>(); heading.fontSize = 18; heading.resizeTextMaxSize = 18;
            var objective = quest.Find("Hub Objective").GetComponent<Text>(); objective.fontSize = 24; objective.resizeTextMaxSize = 24;
            hub.ShowHome(); Canvas.ForceUpdateCanvases(); hub.ApplyLayout();
            if (SigilGallerySceneBuilder.Available) SigilGallerySceneBuilder.UpgradeHome(canvas);
        }
        private static MonsterRestCard BuildCard(Transform parent)
        {
            var face = CreateImage("Rest Card Template", parent, null); face.color = new Color(.06f, .14f, .19f, .98f); face.raycastTarget = true;
            var element = face.gameObject.AddComponent<LayoutElement>(); element.preferredWidth = element.minWidth = 310;
            var button = face.gameObject.AddComponent<Button>(); button.targetGraphic = face;
            var colors = button.colors; colors.highlightedColor = colors.selectedColor = new Color(1.5f, 1.4f, 1.2f); button.colors = colors;
            var portrait = CreateImage("Rest Portrait", face.transform, null); portrait.preserveAspect = true; portrait.raycastTarget = false;
            Region(portrait.rectTransform, .16f, .39f, .84f, .86f);
            var name = Label("Rest Name", face.transform, "Companion", 21); Region(name.rectTransform, .03f, .86f, .97f, .98f);
            var condition = Label("Rest Status", face.transform, "Ready", 22); Region(condition.rectTransform, .04f, .29f, .96f, .41f);
            var hp = Label("Rest HP", face.transform, "HP", 20); Region(hp.rectTransform, .03f, .18f, .97f, .29f);
            var track = CreateImage("Rest HP Track", face.transform, null); track.color = new Color(.02f, .05f, .08f); track.raycastTarget = false; Region(track.rectTransform, .08f, .14f, .92f, .18f);
            var fill = CreateImage("Rest HP Fill", track.transform, AdventureUiBuilder.Circle); Stretch(fill.rectTransform); fill.color = new Color(.36f, .85f, .67f); fill.type = Image.Type.Filled; fill.fillMethod = Image.FillMethod.Horizontal; fill.raycastTarget = false;
            var glow = CreateImage("Recovery Shimmer", track.transform, null); Stretch(glow.rectTransform); glow.color = new Color(.65f, 1f, .85f, .2f); glow.raycastTarget = false;
            var eta = Label("Rest ETA", face.transform, "Fully recovered", 18); Region(eta.rectTransform, .02f, .01f, .98f, .13f);
            var zzz = Label("Sleep Zzz", face.transform, "Zzz", 28); zzz.color = new Color(.78f, .88f, 1f); Region(zzz.rectTransform, .70f, .56f, .97f, .76f);
            var card = face.gameObject.AddComponent<MonsterRestCard>(); var fields = new SerializedObject(card);
            Set(fields, "_portrait", portrait); Set(fields, "_hpFill", fill); Set(fields, "_glow", glow); Set(fields, "_name", name); Set(fields, "_hp", hp); Set(fields, "_condition", condition); Set(fields, "_eta", eta); Set(fields, "_zzz", zzz); fields.ApplyModifiedPropertiesWithoutUndo();
            face.gameObject.SetActive(false); return card;
        }
        private static Text Label(string name, Transform parent, string text, int size)
        {
            var label = CreateText(name, parent, text, size, FontStyle.Normal); label.color = Paper; label.raycastTarget = false; label.alignment = TextAnchor.MiddleCenter;
            label.resizeTextForBestFit = true; label.resizeTextMinSize = Math.Min(17, size); label.resizeTextMaxSize = size; return label;
        }
        private static void Region(RectTransform rect, float l, float b, float r, float t) => SanctuaryUi.Region(rect, l, b, r, t);
        private static void Set(SerializedObject fields, string name, Object value) => fields.FindProperty(name).objectReferenceValue = value;
    }
}
