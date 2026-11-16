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
using UnityEngine.UI;

namespace Aevareth.Editor
{
    /// <summary>Explicit, narrow retirement of rejected support presentations. Shared dependencies remain active.</summary>
    public static class ElementalArsenalMaintenance
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private static readonly string[] Retired = { "grass-grove-focus", "grass-monolith-ward", "water-brine-veil" };
        [Serializable] private sealed class Removed { public string path, guid, replacement; }
        [Serializable] private sealed class Receipt { public Removed[] removed; public string[] shared; }

        public static void CleanRetiredPresentations()
        {
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var catalog=AssetDatabase.LoadAssetAtPath<BattleSkillPresentationCatalog>(ElementalSkillAssetBuilder.CatalogPath);
            var prefabs=BattleSkills.All.Where(s=>s.Readiness!=SkillReadiness.ReadyForVisualProduction)
                .Select(s=>catalog.Find(s.Id)).ToArray();
            if(prefabs.Any(p=>p==null))throw new InvalidOperationException("A retained presentation is missing.");
            var replacements=new Dictionary<string,Sprite>();
            foreach(string id in Retired)
            {
                var old=catalog.Find(id);
                var oldIcon=old!=null?old.Artwork:AssetDatabase.LoadAssetAtPath<Sprite>(Root+"Art/UI/Generated/Icons/Skills/rune_"+id+".png");
                var replacement=catalog.Find(BattleSkills.MigrateRetiredId(id));
                if(oldIcon!=null&&replacement!=null)
                    replacements[AssetDatabase.GetAssetPath(oldIcon)]=replacement.Artwork;
            }
            catalog.Configure(prefabs);EditorUtility.SetDirty(catalog);
            var runes=AssetDatabase.LoadAssetAtPath<SkillRuneLibrary>(Root+"Resources/Aevareth/SkillRunes.asset");
            runes.Configure(prefabs);EditorUtility.SetDirty(runes);
            var theme=AssetDatabase.LoadAssetAtPath<AevarethUiTheme>(Root+"Resources/Aevareth/UI/AevarethUiTheme.asset");
            var serialized=new SerializedObject(theme);var sprites=serialized.FindProperty("_sprites");
            for(int i=sprites.arraySize-1;i>=0;i--)
                if(Retired.Any(id=>sprites.GetArrayElementAtIndex(i).FindPropertyRelative("Id").stringValue=="rune_"+id))
                    sprites.DeleteArrayElementAtIndex(i);
            serialized.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(theme);
            var energy=AssetDatabase.LoadAssetAtPath<MonsterEnergyCatalog>(Root+"Data/Adventure/Skills/MonsterEnergyStyles.asset");
            if(energy!=null){energy.Styles=energy.Styles.Where(s=>!Retired.Contains(s.Id)).ToArray();EditorUtility.SetDirty(energy);}
            // Saved Codex rows are reusable slots. Rebind their initial artwork without rebuilding any hierarchy.
            foreach(string path in new[]{Root+"Scenes/Home/Home.unity",Root+"Scenes/World Map/World Map.unity",Root+"Scenes/Starter Selection/Starter Selection.unity"})
            {
                var scene=EditorSceneManager.OpenScene(path,OpenSceneMode.Single);bool changed=false;
                foreach(var go in scene.GetRootGameObjects())
                    foreach(var image in go.GetComponentsInChildren<Image>(true))
                        if(image.sprite!=null&&replacements.TryGetValue(AssetDatabase.GetAssetPath(image.sprite),out var sprite))
                        {image.sprite=sprite;changed=true;}
                if(changed){EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);}
            }
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            AssetDatabase.SaveAssets();
            var all=AssetDatabase.GetAllAssetPaths().Where(p=>p.StartsWith(Root,StringComparison.Ordinal)&&!AssetDatabase.IsValidFolder(p)).ToArray();
            var candidates=new HashSet<string>(all.Where(IsCandidate),StringComparer.Ordinal);
            var shared=new HashSet<string>(StringComparer.Ordinal);
            // Read direct serialized dependencies from every retained owner, including scenes, Resources catalogs and prefabs.
            foreach(string path in all.Where(p=>!candidates.Contains(p)&&SerializedOwner(p)))
                foreach(string dependency in AssetDatabase.GetDependencies(path,false))
                    if(candidates.Contains(dependency))shared.Add(dependency);
            bool added;
            do
            {
                added=false;
                foreach(string path in shared.ToArray())
                    foreach(string dependency in AssetDatabase.GetDependencies(path,false))
                        if(candidates.Contains(dependency)&&shared.Add(dependency))added=true;
            }while(added);
            var removed=candidates.Except(shared).Select(p=>new Removed{path=p,guid=AssetDatabase.AssetPathToGUID(p),
                replacement=Replacement(p)}).ToArray();
            Directory.CreateDirectory("Logs/ElementalArsenal");
            string receiptPath="Logs/ElementalArsenal/retired-assets.json";
            var previous=File.Exists(receiptPath)?JsonUtility.FromJson<Receipt>(File.ReadAllText(receiptPath)):null;
            var cumulative=(previous?.removed??Array.Empty<Removed>()).Concat(removed).GroupBy(r=>r.path).Select(g=>g.First()).ToArray();
            File.WriteAllText(receiptPath,JsonUtility.ToJson(new Receipt{removed=cumulative,shared=shared.ToArray()},true));
            foreach(var entry in removed)
                if(!AssetDatabase.DeleteAsset(entry.path))throw new InvalidOperationException("Could not remove "+entry.path);
            foreach(string folder in new[]{"Art/VFX/GroveFocus","Art/VFX/MonolithWard","Art/VFX/BrineVeil","Audio/Skills/GroveFocus"})
                if(AssetDatabase.IsValidFolder(Root+folder)&&!Directory.EnumerateFileSystemEntries(Root+folder).Any())AssetDatabase.DeleteAsset(Root+folder);
            AssetDatabase.SaveAssets();
            Debug.Log("AEVARETH_RETIRED_SUPPORTS: "+removed.Length+" exclusive assets removed; "+shared.Count+" shared dependencies retained.");
        }

        private static bool SerializedOwner(string path) => new[]{".asset",".prefab",".unity",".mat",".anim",".controller",".playable",".vfx",".shadergraph"}
            .Contains(Path.GetExtension(path));
        private static bool IsCandidate(string path) => Retired.Any(id=>Path.GetFileName(path).Contains(id)) ||
            new[]{"Art/VFX/GroveFocus/","Art/VFX/MonolithWard/","Art/VFX/BrineVeil/","Audio/Skills/GroveFocus/"}.Any(p=>path.StartsWith(Root+p,StringComparison.Ordinal));
        private static string Replacement(string path) => path.Contains("monolith")||path.Contains("Monolith")?"grass-root-aegis":
            path.Contains("brine")||path.Contains("Brine")?"water-waterlogged-drag":"grass-grovebark-bulwark";
    }
}
