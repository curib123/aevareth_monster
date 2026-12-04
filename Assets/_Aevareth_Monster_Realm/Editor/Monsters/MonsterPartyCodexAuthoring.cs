using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Aevareth.Editor
{
    /// <summary>Adds party controls to the two existing authored Codex screens without rebuilding them.</summary>
    public static partial class MonsterPartyCodexAuthoring
    {
        private const string Root="Assets/_Aevareth_Monster_Realm/Scenes/";
        private static readonly string[] CodexScenes = { Root + "Home/Home.unity", Root + "World Map/World Map.unity" };

        [MenuItem("Tools/Aevareth/Monsters/Author Codex and Party Presentation")]
        public static void AuthorCodexPresentation()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var previous = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                foreach (string path in CodexScenes)
                {
                    var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                    var view = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MonsterCodexView>(true)).Single();
                    var data = new SerializedObject(view);
                    bool changed = AuthorLibraryPresentation(data);
                    changed |= AuthorPartyOverview(data);
                    changed |= MonsterViewAuthoring.AuthorCodexShowcase(data);
                    if (!changed) continue;
                    EditorSceneManager.MarkSceneDirty(scene);
                    if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save " + path);
                }
                HomeTutorialAuthoring.AuthorCodexGuidance();
                MonsterManagementTutorialAuthoring.AuthorCodexGuidance();
                AssetDatabase.SaveAssets();
            }
            finally { StartupSceneBuilder.RestoreScenes(previous); }
        }

        [MenuItem("Tools/Aevareth/Monsters/Author Codex Divine Tab")]
        public static void AuthorDivineTab()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                foreach (string path in CodexScenes)
                {
                    var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                    var view = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MonsterCodexView>(true)).Single();
                    var data = new SerializedObject(view);
                    var tabs = data.FindProperty("_partyLibraryTabs").objectReferenceValue as RectTransform;
                    var wild = data.FindProperty("_allMonstersTab").objectReferenceValue as Button;
                    var owned = data.FindProperty("_ownedMonstersTab").objectReferenceValue as Button;
                    if (tabs == null || wild == null || owned == null || wild.transform.parent != tabs || owned.transform.parent != tabs)
                        throw new InvalidOperationException("The authored Codex tab row is missing: " + path);
                    var divine = data.FindProperty("_divineMonstersTab");
                    if (divine.objectReferenceValue != null) continue;
                    if (tabs.Find("Divine Monsters") != null)
                        throw new InvalidOperationException("The existing Divine tab needs its presenter binding: " + path);

                    var button = UnityEngine.Object.Instantiate(wild, tabs, false);
                    button.name = "Divine Monsters";
                    button.GetComponentInChildren<Text>(true).text = "Divine";
                    wild.GetComponentInChildren<Text>(true).text = "Wild";
                    SetTabWidth(wild, 0f, .26f);
                    SetTabWidth(owned, .28f, .72f);
                    SetTabWidth(button, .74f, 1f);
                    divine.objectReferenceValue = button;
                    data.ApplyModifiedPropertiesWithoutUndo();
                    EditorSceneManager.MarkSceneDirty(scene);
                    if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save " + path);
                }
            }
            finally { StartupSceneBuilder.RestoreScenes(setup); }
        }

        private static void SetTabWidth(Button button, float minimum, float maximum)
        {
            var rect = (RectTransform)button.transform;
            rect.anchorMin = new Vector2(minimum, rect.anchorMin.y);
            rect.anchorMax = new Vector2(maximum, rect.anchorMax.y);
        }

        [MenuItem("Tools/Aevareth/Monsters/Author Divine Silhouette Material")]
        public static void AuthorDivineSilhouette()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            const string path = "Assets/_Aevareth_Monster_Realm/Art/UI/Commerce/DivineSilhouette.mat";
            var theme = CommerceUiTheme.Load();
            var shader = Shader.Find("Aevareth/UI/Divine Silhouette");
            if (theme == null || shader == null)
                throw new InvalidOperationException("The shared Codex theme and Divine silhouette shader are required.");
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            if (theme.DivineSilhouette == material) return;
            theme.DivineSilhouette = material;
            EditorUtility.SetDirty(theme);
            AssetDatabase.SaveAssetIfDirty(theme);
        }

        public static void RenderDivinePreview()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            string output = Environment.GetEnvironmentVariable("AEVARETH_PREVIEW_DIR");
            if (!JourneySavePaths.IsTestSession || string.IsNullOrWhiteSpace(output))
                throw new InvalidOperationException("Set AEVARETH_TEST_SESSION and AEVARETH_PREVIEW_DIR for the Divine preview.");
            output = Path.GetFullPath(output);
            if ((output.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar)
                .StartsWith(Application.dataPath.Replace('/', Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Write preview captures outside Assets.");
            Directory.CreateDirectory(output);
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var scene = EditorSceneManager.OpenScene(CodexScenes[0], OpenSceneMode.Single);
                var roots = scene.GetRootGameObjects();
                var view = roots.SelectMany(root => root.GetComponentsInChildren<MonsterCodexView>(true)).Single();
                foreach (var panel in roots.SelectMany(root => root.GetComponentsInChildren<AdsTestPanel>(true)))
                    panel.gameObject.SetActive(false);
                var canvas = view.GetComponentInParent<Canvas>(true);
                var session = new WorldSession(Path.Combine(output, "divine-preview-" + Guid.NewGuid().ToString("N") + ".json"));
                view.Open(session, "leafkit", null);
                typeof(MonsterCodexView).GetMethod("ShowDivineLibrary", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(view, null);
                var entry = view.LibraryRoot.GetComponentsInChildren<MonsterCodexCard>().First();
                StartupSceneBuilder.RenderPreview(canvas, canvas.worldCamera, 540, 960,
                    Path.Combine(output, "divine-codex.png"), view.ApplyLayout);
                entry.Button.onClick.Invoke();
                view.SelectForm(2);
                if (!view.IsDetailOpen) throw new InvalidOperationException("The Divine entry did not open.");
                StartupSceneBuilder.RenderPreview(canvas, canvas.worldCamera, 540, 960,
                    Path.Combine(output, "divine-stage-3.png"), view.ApplyLayout);
                view.Close();
            }
            finally { StartupSceneBuilder.RestoreScenes(setup); }
        }

        [MenuItem("Tools/Aevareth/Project/Author Codex Party Controls")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var theme=CommerceUiTheme.Load();
            if(theme==null)throw new InvalidOperationException("The existing companion UI theme is missing.");
            string[] paths=CodexScenes;
            var scenes=new Scene[paths.Length];var opened=new bool[paths.Length];var views=new MonsterCodexView[paths.Length];
            try
            {
                for(int i=0;i<paths.Length;i++)
                {
                    scenes[i]=SceneManager.GetSceneByPath(paths[i]);opened[i]=!scenes[i].IsValid()||!scenes[i].isLoaded;
                    if(opened[i])scenes[i]=EditorSceneManager.OpenScene(paths[i],OpenSceneMode.Additive);
                    views[i]=scenes[i].GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<MonsterCodexView>(true)).Single();
                    var data=new SerializedObject(views[i]);
                    var library=data.FindProperty("_library").objectReferenceValue as GameObject;
                    var detail=data.FindProperty("_detail").objectReferenceValue as GameObject;
                    var cards=data.FindProperty("_cards");
                    if(library==null||detail==null||cards==null||cards.arraySize==0)
                        throw new InvalidOperationException("The existing Codex hierarchy is incomplete: "+paths[i]);
                    if(library.transform.Find("Codex Party Tabs")!=null||detail.transform.Find("Codex Party Toggle")!=null||
                       data.FindProperty("_partyLibraryTabs").objectReferenceValue!=null)
                        throw new InvalidOperationException("The Codex party controls already exist; edit them in the Inspector: "+paths[i]);
                    for(int c=0;c<cards.arraySize;c++)
                    {
                        var card=cards.GetArrayElementAtIndex(c).objectReferenceValue as MonsterCodexCard;
                        if(card==null||card.transform.Find("Party State")!=null||new SerializedObject(card).FindProperty("_partyState").objectReferenceValue!=null)
                            throw new InvalidOperationException("A Codex card is missing or already has party state: "+paths[i]);
                    }
                }
                for(int i=0;i<paths.Length;i++)
                {
                    var data=new SerializedObject(views[i]);
                    var library=(GameObject)data.FindProperty("_library").objectReferenceValue;
                    var detail=(GameObject)data.FindProperty("_detail").objectReferenceValue;
                    var tabs=CommerceUi.Rect("Codex Party Tabs",library.transform);
                    var all=CommerceUi.Button("All Monster Codex",tabs,"All Monster Codex",theme,0,0,.49f,1,null,false,28);
                    var owned=CommerceUi.Button("Captured Equipped Monsters",tabs,"Captured / Equipped",theme,.51f,0,1,1,null,false,28);
                    var toggle=CommerceUi.Button("Codex Party Toggle",detail.transform,"Equip",theme,0,0,1,1,null,true,27);
                    var notice=CommerceUi.Text("Codex Party Notice",detail.transform,string.Empty,theme,0,0,1,1,23,true);
                    notice.raycastTarget=false;notice.gameObject.SetActive(false);
                    toggle.gameObject.SetActive(false);
                    var cards=data.FindProperty("_cards");
                    for(int c=0;c<cards.arraySize;c++)
                    {
                        var card=(MonsterCodexCard)cards.GetArrayElementAtIndex(c).objectReferenceValue;
                        var state=CommerceUi.Text("Party State",card.transform,string.Empty,theme,.49f,.79f,.96f,.96f,23,true);
                        state.color=new Color(.96f,.89f,.68f);state.alignment=TextAnchor.MiddleRight;
                        var outline=state.gameObject.AddComponent<Outline>();outline.effectColor=new Color(.063f,.173f,.188f,.9f);outline.effectDistance=new Vector2(1.5f,-1.5f);
                        state.gameObject.SetActive(false);
                        var cardData=new SerializedObject(card);cardData.FindProperty("_partyState").objectReferenceValue=state;cardData.ApplyModifiedPropertiesWithoutUndo();
                    }
                    data.FindProperty("_partyLibraryTabs").objectReferenceValue=tabs;
                    data.FindProperty("_allMonstersTab").objectReferenceValue=all;
                    data.FindProperty("_ownedMonstersTab").objectReferenceValue=owned;
                    data.FindProperty("_partyToggle").objectReferenceValue=toggle;
                    data.FindProperty("_partyToggleLabel").objectReferenceValue=toggle.GetComponentInChildren<Text>(true);
                    data.FindProperty("_partyNotice").objectReferenceValue=notice;
                    data.ApplyModifiedPropertiesWithoutUndo();
                    EditorSceneManager.MarkSceneDirty(scenes[i]);
                    if(!EditorSceneManager.SaveScene(scenes[i]))throw new InvalidOperationException("Could not save "+paths[i]);
                }
            }
            finally{for(int i=scenes.Length-1;i>=0;i--)if(opened[i]&&scenes[i].IsValid()&&scenes[i].isLoaded)EditorSceneManager.CloseScene(scenes[i],true);}
        }
    }
}
