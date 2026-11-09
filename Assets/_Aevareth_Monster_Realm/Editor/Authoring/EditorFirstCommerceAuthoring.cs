using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace Aevareth.Editor
{
    /// <summary>Adds bound commerce templates without rebuilding existing screens.</summary>
    public static class EditorFirstCommerceAuthoring
    {
        [MenuItem("Tools/Aevareth/Project/Update Commerce Item Descriptions")]
        public static void UpdateItemDescriptions()
        {
            CommerceShellBuilder.Guard(allowScopedSession: true);
            const string path="Assets/_Aevareth_Monster_Realm/Resources/Aevareth/Commerce/CommerceCatalog.asset";
            var catalog=AssetDatabase.LoadAssetAtPath<CommerceCatalog>(path);
            if(catalog==null||!catalog.IsValid)
                throw new System.InvalidOperationException("The authored commerce catalog is missing or invalid.");
            // Compute and validate every description before changing the asset.
            var descriptions=catalog.Items.Select(DescribeItem).ToArray();
            var data=new SerializedObject(catalog);var items=data.FindProperty("_items");
            if(items==null||items.arraySize!=descriptions.Length)
                throw new System.InvalidOperationException("The commerce item bindings do not match the catalog.");
            for(int i=0;i<descriptions.Length;i++)
            {
                var description=items.GetArrayElementAtIndex(i).FindPropertyRelative("Description");
                if(description==null)throw new System.InvalidOperationException("The item description field is missing.");
                description.stringValue=descriptions[i];
            }
            data.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssetIfDirty(catalog);
        }

        private static string DescribeItem(ItemDefinition item)
        {
            if(item==null||!item.IsValid)throw new System.InvalidOperationException("Invalid commerce item.");
            switch(item.Effect)
            {
                case ItemEffect.Heal: return "Restore "+item.Percent+"% maximum HP to a living monster.";
                case ItemEffect.Empower: return "Increase a companion's offence by "+item.Percent+"% for "+item.DurationTurns+(item.DurationTurns==1?" turn":" turns")+" in battle.";
                case ItemEffect.Weaken: return "Reduce an enemy's offence by "+item.Percent+"% for "+item.DurationTurns+(item.DurationTurns==1?" turn":" turns")+" in battle.";
                case ItemEffect.Revive: return "Revive a fainted monster with "+item.Percent+"% of its maximum HP.";
                case ItemEffect.RestoreSkills: return item.Percent>=100?"Fully restore the uses of every skill a living monster knows.":"Restore "+(item.Percent==50?"half":item.Percent+"%")+" of the uses of every skill a living monster knows.";
                case ItemEffect.Cleanse: return "Remove Poison, Weaken and Sunder from a companion in battle.";
                case ItemEffect.Shield: return "Shield a companion for "+item.Percent+"% of its maximum HP for "+item.DurationTurns+(item.DurationTurns==1?" turn":" turns")+" in battle.";
                case ItemEffect.Capture:
                    if(item.IsPrism)return "Attempt to capture a wild monster, with a higher chance against "+Elements.DisplayName(item.PrismElement)+" monsters.";
                    break;
            }
            throw new System.InvalidOperationException("Unsupported commerce item effect: "+item.Id);
        }

        [MenuItem("Tools/Aevareth/Author Editor First Commerce (Validation Only)")]
        public static void AuthorExisting()
        {
            CommerceShellBuilder.Guard(allowScopedSession: true);
            var setup=EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var prefab=PrefabUtility.LoadPrefabContents(CommerceShellBuilder.PrefabPath);
                try{AuthorRoot(prefab);PrefabUtility.SaveAsPrefabAsset(prefab,CommerceShellBuilder.PrefabPath);}
                finally{PrefabUtility.UnloadPrefabContents(prefab);}
                foreach(var name in new[]{"Home/Home","World Map/World Map","Starter Selection/Starter Selection"})
                {
                    var scene=EditorSceneManager.OpenScene("Assets/_Aevareth_Monster_Realm/Scenes/"+name+".unity");
                    foreach(var root in scene.GetRootGameObjects())AuthorRoot(root);
                    EditorSceneManager.SaveScene(scene);
                }
                AssetDatabase.SaveAssets();
            }
            finally
            {
                if(setup.Any(item=>item.isLoaded&&item.isActive))EditorSceneManager.RestoreSceneManagerSetup(setup);
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            }
        }
        public static void AuthorRoot(GameObject root)
        {
            foreach(var view in root.GetComponentsInChildren<InventoryShopView>(true)){view.Author(CommerceUiTheme.Load());EditorUtility.SetDirty(view);}
            foreach(var view in root.GetComponentsInChildren<CompanionTrainingView>(true)){view.AuthorCommercePresentation();EditorUtility.SetDirty(view);}
            foreach(var view in root.GetComponentsInChildren<CompanionCarousel>(true)){view.AuthorNavigationHints();EditorUtility.SetDirty(view);}
            foreach(var view in root.GetComponentsInChildren<PrismIconGraphic>(true)){view.AuthorGlyph();EditorUtility.SetDirty(view);}
        }
    }
}
