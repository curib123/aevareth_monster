using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using UnityEditor;
using UnityEngine;
namespace Aevareth.Editor
{
    /// <summary>Explicit data admission only in the disposable validation project.</summary>
    public static class RealmRulesResourceBuilder
    {
        private const string Root="Assets/_Aevareth_Monster_Realm";
        public static void Build()
        {
            string project=Path.GetFullPath(Path.Combine(Application.dataPath,"..")).TrimEnd(Path.DirectorySeparatorChar);
            if(!string.Equals(project,Path.GetFullPath("C:/Users/studi/aevareth-sigil-validation"),StringComparison.OrdinalIgnoreCase)||PlayerSettings.companyName!="CodexValidation"||PlayerSettings.productName!="AevarethExplorationValidated")throw new InvalidOperationException("Use the disposable validation path and identity.");
            for(int i=0;i<UnityEngine.SceneManagement.SceneManager.sceneCount;i++){var scene=UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);if(scene.isLoaded&&scene.isDirty&&scene.rootCount>0)throw new InvalidOperationException("Preserve modified scenes before authoring rules.");}
            Directory.CreateDirectory(Root+"/Resources/Aevareth/Adventure");AssetDatabase.Refresh();
            string balancePath=Root+"/Resources/"+GameBalance.ResourcePath+".asset";
            var balance=AssetDatabase.LoadAssetAtPath<GameBalance>(balancePath);if(balance==null){balance=ScriptableObject.CreateInstance<GameBalance>();AssetDatabase.CreateAsset(balance,balancePath);}
            if(!balance.IsValid)throw new InvalidOperationException("Repair invalid GameBalance configuration before authoring.");
            string commercePath=Root+"/Resources/"+CommerceCatalog.ResourcePath+".asset";var defaults=CommerceCatalog.CreateDefaults();var catalog=AssetDatabase.LoadAssetAtPath<CommerceCatalog>(commercePath);
            if(catalog==null){catalog=UnityEngine.Object.Instantiate(defaults);AssetDatabase.CreateAsset(catalog,commercePath);}else EditorUtility.CopySerialized(defaults,catalog);UnityEngine.Object.DestroyImmediate(defaults);
            foreach(var item in catalog.Items)if(!item.IsPrism){item.Icon=AssetDatabase.LoadAssetAtPath<Sprite>(Root+"/Art/UI/Commerce/Items/"+(item.Effect==ItemEffect.Heal?ItemIds.VitalDraught:item.Effect==ItemEffect.Empower?ItemIds.EmpowerTonic:ItemIds.WeakeningVial)+".png");if(item.Icon==null)throw new InvalidOperationException("Missing existing item artwork "+item.Id);}
            if(catalog.Items.Count!=16||!catalog.IsValid)throw new InvalidOperationException("Author all ten canonical Prisms and six consumables.");EditorUtility.SetDirty(catalog);
            var maps=AssetDatabase.FindAssets("t:MapDefinition",new[]{Root+"/Data/Adventure/Maps"}).Select(g=>AssetDatabase.LoadAssetAtPath<MapDefinition>(AssetDatabase.GUIDToAssetPath(g))).Where(m=>m!=null).ToArray();
            if(maps.Length!=10)throw new InvalidOperationException("The ten elemental map definitions are required.");
            foreach(var map in maps)
            {
                if(map.EncounterPool==null||map.EncounterPool.Length!=5)throw new InvalidOperationException("Keep five produced families in "+map.Id);
                for(int i=0;i<map.EncounterPool.Length;i++){var monster=map.EncounterPool[i];if(monster==null)throw new InvalidOperationException("Missing canonical species.");monster.Rarity=i<3?0:i==3?1:2;EditorUtility.SetDirty(monster);}
            }
            EditorUtility.SetDirty(balance);AssetDatabase.SaveAssets();Debug.Log("Realm rules authored: ten Prisms, six items, configurable balance and capture rarity for fifty existing species. Canonical art unchanged.");
        }
    }
}
