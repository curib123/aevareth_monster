using System;
using System.Collections.Generic;
using System.IO;
using Aevareth.Adventure;
using UnityEditor;
using UnityEngine;
namespace Aevareth.Editor
{
    /// <summary>Explicit post-content level-only authoring; IDs, positions, routes, assets and gates remain authoritative.</summary>
    public static class RealmLevelTuningBuilder
    {
        [Serializable] private sealed class Change {public string World,Node;public int Before,After;}
        [Serializable] private sealed class Changes {public string Note="Intentional configured encounter-level retune. Pending battle levels are restored from their accepted snapshot.";public Change[] Rows;}
        public static void Build()
        {
            RealmContentBuilder.ValidateEnvironment();
            string output=Environment.GetEnvironmentVariable("AEVARETH_REALM_OUTPUT");if(string.IsNullOrWhiteSpace(output))output="C:/Users/studi/aevareth-sigil-validation/Logs/RealmExpansion";
            output=Path.GetFullPath(output);RealmBalanceAudit.ValidateTarget(Path.GetFullPath(Path.Combine(Application.dataPath,"..")),PlayerSettings.companyName,PlayerSettings.productName,output);
            var catalog=RealmAdventureCatalog.Load();if(catalog==null)throw new InvalidOperationException("Build the realm adventure resource first.");var changes=new List<Change>();
            foreach(var world in catalog.Worlds)
            {
                if (world == null || world.IsEndless) continue;
                string id = world.Id;
                var map=AssetDatabase.LoadAssetAtPath<MapDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/"+id+".asset");if(map==null)throw new InvalidOperationException("Missing canonical map: "+id);
                foreach(var node in map.Nodes){int before=node.Level,after=CampaignLevels.For(map,node,catalog);if(before!=after)changes.Add(new Change{World=id,Node=node.Id,Before=before,After=after});}
                if (CampaignLevels.Apply(map, catalog)) EditorUtility.SetDirty(map);
            }
            AssetDatabase.SaveAssets();Directory.CreateDirectory(output);File.WriteAllText(Path.Combine(output,"realm-level-retune.json"),JsonUtility.ToJson(new Changes{Rows=changes.ToArray()},true));
        }
    }
}
