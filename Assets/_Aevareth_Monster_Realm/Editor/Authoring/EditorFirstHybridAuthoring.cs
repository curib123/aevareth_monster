using System;
using System.IO;
using System.Linq;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Editor
{
    /// <summary>Explicit additive migration. Never rebuilds gameplay, catalogs, maps or monster assets.</summary>
    public static class EditorFirstHybridAuthoring
    {
        private const string Root="Assets/_Aevareth_Monster_Realm";
        [MenuItem("Tools/Aevareth/Author Editor-First Hybrid (Validation Only)")]
        public static void Author()
        {
            Guard();
            EditorFirstAudioAuthoring.Author();EditorFirstSkillAuthoring.Author();
            EditorFirstCommerceAuthoring.AuthorExisting();
            EditorFirstAdventureAuthoring.AuthorHomeAndWorldMap();
            EditorFirstMiscAuthoring.AuthorExistingPresentationComponents();
            AuthorBindings();
            EditorFirstSkinAuthoring.Author();
            AssetDatabase.SaveAssets();Debug.Log("EDITOR_FIRST_HYBRID_AUTHORING_COMPLETE");
        }
        public static void CompilePlayerScripts()
        {
            Guard();
            var settings=new UnityEditor.Build.Player.ScriptCompilationSettings
            {group=BuildTargetGroup.Standalone,target=BuildTarget.StandaloneWindows64,options=(UnityEditor.Build.Player.ScriptCompilationOptions)0};
            string output=Path.GetFullPath("Logs/EditorFirstHybrid/PlayerAssemblies");Directory.CreateDirectory(output);
            var result=UnityEditor.Build.Player.PlayerBuildInterface.CompilePlayerScripts(settings,output);
            if(result.assemblies==null||result.assemblies.Count==0)throw new InvalidOperationException("Player assembly compilation produced no assemblies.");
            Debug.Log("EDITOR_FIRST_PLAYER_COMPILE_COMPLETE: "+result.assemblies.Count+" assemblies");
        }
        public static void AuthorBindings()
        {
            Guard();var previous=EditorSceneManager.GetSceneManagerSetup();
            try
            {
                foreach(string folder in new[]{Root+"/Prefabs/UI",Root+"/Resources/Aevareth/UI"})
                foreach(string guid in AssetDatabase.FindAssets("t:Prefab",new[]{folder}))
                {
                    string path=AssetDatabase.GUIDToAssetPath(guid);var contents=PrefabUtility.LoadPrefabContents(path);
                    try { if(AuthorRoot(contents))PrefabUtility.SaveAsPrefabAsset(contents,path); }
                    finally {PrefabUtility.UnloadPrefabContents(contents);}
                }
                foreach(string guid in AssetDatabase.FindAssets("t:Scene",new[]{Root+"/Scenes"}))
                {
                    var scene=EditorSceneManager.OpenScene(AssetDatabase.GUIDToAssetPath(guid));bool changed=false;
                    foreach(var owner in scene.GetRootGameObjects())changed=AuthorRoot(owner)||changed;
                    if(changed){EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);}
                }
            }
            finally{EditorFirstHybridAuthoring.RestoreSetup(previous);}
        }
        internal static bool AuthorRoot(GameObject root)
        {
            string before=Fingerprint(root);
            foreach(var card in root.GetComponentsInChildren<BattleSkillCardView>(true))
                SkillCardPanel.Attach(card.GetComponent<Button>());
            foreach(var training in root.GetComponentsInChildren<CompanionTrainingView>(true))
            {
                var data=new SerializedObject(training);var slots=data.FindProperty("_slotButtons");
                if(slots!=null)for(int i=0;i<slots.arraySize;i++)if(slots.GetArrayElementAtIndex(i).objectReferenceValue is Button button)SkillCardPanel.Attach(button);
                if(data.FindProperty("_skillTemplate")?.objectReferenceValue is Button template)SkillCardPanel.Attach(template);
            }
            EditorFirstSkillAuthoring.AuthorSkillHierarchy(root);
            foreach(var cinematic in root.GetComponentsInChildren<BattleCinematicPlayer>(true))cinematic.AuthorVoices();
            foreach(var drawer in root.GetComponentsInChildren<BattleItemView>(true))drawer.Author();
            foreach(var screen in root.GetComponentsInChildren<BattleScreen>(true))
            {
                var data=new SerializedObject(screen);
                var status=screen.GetComponent<SkillStatusController>()??screen.gameObject.AddComponent<SkillStatusController>();
                data.FindProperty("_statusPresentation").objectReferenceValue=status;
                if(data.FindProperty("_itemPulse").objectReferenceValue==null)
                {
                    var player=data.FindProperty("_playerArt").objectReferenceValue as Image;
                    if(player==null)throw new InvalidOperationException("Retain the authored player artwork before item authoring.");
                    var image=new GameObject("Battle Item Effect",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image)).GetComponent<Image>();
                    // Share the arena's layer: a later overlay Canvas on this object is culled by its own layer.
                    image.gameObject.layer=player.gameObject.layer;
                    image.transform.SetParent(player.transform.parent,false);image.preserveAspect=true;image.raycastTarget=false;
                    image.rectTransform.sizeDelta=Vector2.one*170;image.gameObject.SetActive(false);
                    data.FindProperty("_itemPulse").objectReferenceValue=image;
                }
                data.ApplyModifiedPropertiesWithoutUndo();
            }
            return before!=Fingerprint(root);
        }
        private static string Fingerprint(GameObject root)=>string.Join("\n",root.GetComponentsInChildren<Component>(true).Where(c=>c!=null).Select(c=>EditorJsonUtility.ToJson(c)));
        internal static void RestoreSetup(SceneSetup[] setup)
        {
            if(System.Array.Exists(setup,item=>item.isLoaded&&item.isActive&&!string.IsNullOrEmpty(item.path)))EditorSceneManager.RestoreSceneManagerSetup(setup);
            else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        }
        private static void Guard()
        {
            string project=Path.GetFullPath(Path.Combine(Application.dataPath,"..")).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
            if(Application.isPlaying||!string.Equals(project,Path.GetFullPath("C:/AevarethCleanupValidation-20261029"),StringComparison.OrdinalIgnoreCase)||PlayerSettings.companyName!="CodexValidation"||PlayerSettings.productName!="AevarethExplorationValidated")
                throw new InvalidOperationException("Hybrid authoring requires the isolated validation project and save identity.");
            for(int i=0;i<UnityEngine.SceneManagement.SceneManager.sceneCount;i++)
            {var scene=UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);if(scene.isLoaded&&scene.isDirty&&scene.rootCount>0)throw new InvalidOperationException("Preserve unsaved scenes before explicit authoring.");}
        }
    }
}
