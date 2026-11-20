using System;
using System.Linq;
using System.Collections.Generic;
using Aevareth.Adventure;
using UnityEditor;
using UnityEngine;
namespace Aevareth.Editor
{
    public static class CommerceCatalogBuilder
    {
        public static void Build() { RealmRulesResourceBuilder.Build(); }

        [MenuItem("Tools/Aevareth/Commerce/Author Learn Skill Item")]
        public static void AuthorLearnSkillItemBatch()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            CommerceShellBuilder.Guard(allowScopedSession: true);
            var catalog = CommerceCatalog.Load();
            if (catalog == null || !catalog.IsValid) throw new InvalidOperationException("The saved commerce catalog is unavailable.");
            var defaults = CommerceCatalog.CreateDefaults();
            try
            {
                catalog.AddMissingItem(defaults.FindItem(ItemIds.LearnSkillItem));
                var item = catalog.FindItem(ItemIds.LearnSkillItem);
                if (item.Icon == null)
                    item.Icon = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Aevareth_Monster_Realm/Art/UI/Generated/Icons/Navigation/nav_art_codex.png");
                if (item.Icon == null) throw new InvalidOperationException("The Learn Skill Item artwork is unavailable.");
                EditorUtility.SetDirty(catalog);
                AssetDatabase.SaveAssets();
            }
            finally { UnityEngine.Object.DestroyImmediate(defaults); }
        }

        [MenuItem("Tools/Aevareth/Append Expanded Consumables (Validation Only)")]
        public static void AppendExpandedConsumables()
        {
            CommerceShellBuilder.Guard();
            var catalog=CommerceCatalog.Load();var adventure=RealmAdventureCatalog.Load();
            if(catalog==null||!catalog.IsValid||adventure==null)throw new InvalidOperationException("Preserve and restore the existing catalogs before authoring.");
            var defaults=CommerceCatalog.CreateDefaults();RealmAdventureCatalog rewards=null;
            try
            {
                rewards=RealmAdventureContent.CreateDefaults();
                catalog.AddMissingDefaults(defaults);
                string[] ids={ItemIds.GreaterVitalDraught,ItemIds.EmpowerElixir,ItemIds.WeakeningFlask};
                foreach(string id in ids)
                {
                    var item=catalog.FindItem(id);
                    if(item.Icon==null)item.Icon=catalog.FindItem(item.Effect==ItemEffect.Heal?ItemIds.VitalDraught:item.Effect==ItemEffect.Empower?ItemIds.EmpowerTonic:ItemIds.WeakeningVial).Icon;
                    if(item.Icon==null)throw new InvalidOperationException("Missing existing consumable artwork.");
                }
                foreach(var source in rewards.Activities)
                {
                    var destination=adventure.FindActivity(source.Id);if(destination==null)continue;
                    var grants=new List<ItemGrant>(destination.Rewards??Array.Empty<ItemGrant>());
                    foreach(var grant in source.Rewards)if(ids.Contains(grant.ItemId)&&!grants.Any(existing=>existing.ItemId==grant.ItemId))grants.Add(grant);
                    destination.Rewards=grants.ToArray();
                }
                if(!catalog.IsValid)throw new InvalidOperationException("Expanded consumable configuration is invalid.");
                EditorUtility.SetDirty(catalog);EditorUtility.SetDirty(adventure);AssetDatabase.SaveAssets();
            }
            finally{UnityEngine.Object.DestroyImmediate(defaults);UnityEngine.Object.DestroyImmediate(rewards);}
        }
    }
}
