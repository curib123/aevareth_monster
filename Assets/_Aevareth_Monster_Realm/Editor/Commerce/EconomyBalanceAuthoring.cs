using System;
using Aevareth.Adventure;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>
    /// Explicit, idempotent application of the economy rebalance to the saved assets: repeat-battle payouts, the bag limit, and
    /// the prices of the new consumables. Older item prices, icons and every one-time reward are left as authored.
    /// Never runs on import, startup or Play Mode entry. See docs/economy-balance.md for the reasoning behind each number.
    /// </summary>
    public static class EconomyBalanceAuthoring
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm";
        public const int RepeatWildCoins = 12, RepeatTrainerCoins = 22, RepeatBossCoins = 40, MaxItemStack = 99;

        [MenuItem("Tools/Aevareth/Commerce/Apply Economy Balance")]
        public static void Apply()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            CommerceShellBuilder.Guard(allowScopedSession: true);
            var balance = AssetDatabase.LoadAssetAtPath<GameBalance>(Root + "/Resources/" + GameBalance.ResourcePath + ".asset");
            if (balance == null) throw new InvalidOperationException("The game balance asset is missing.");
            var fields = new SerializedObject(balance);
            fields.FindProperty("RepeatWildCoins").intValue = RepeatWildCoins;
            fields.FindProperty("RepeatTrainerCoins").intValue = RepeatTrainerCoins;
            fields.FindProperty("RepeatBossCoins").intValue = RepeatBossCoins;
            fields.FindProperty("CampaignWildCoinStep").intValue = 2;
            fields.FindProperty("CampaignTrainerCoinStep").intValue = 4;
            fields.FindProperty("CampaignBossCoinStep").intValue = 8;
            fields.FindProperty("GuardianFirstClearBonusCoins").intValue = 210;
            fields.FindProperty("MaxItemStack").intValue = MaxItemStack;
            fields.ApplyModifiedPropertiesWithoutUndo();
            if (!balance.IsValid) throw new InvalidOperationException("The rebalanced game balance is invalid.");
            EditorUtility.SetDirty(balance);

            var catalog = AssetDatabase.LoadAssetAtPath<CommerceCatalog>(Root + "/Resources/" + CommerceCatalog.ResourcePath + ".asset");
            var defaults = CommerceCatalog.CreateDefaults();
            try
            {
                // Only the consumables added with the rebalance are priced here; earlier items keep their authored prices.
                foreach (string id in ConsumableItemAuthoring.NewIcons.Length > 0 ? Array.ConvertAll(ConsumableItemAuthoring.NewIcons, icon => icon.Id) : Array.Empty<string>())
                {
                    var item = catalog.FindItem(id);
                    if (item == null) throw new InvalidOperationException("Author the new consumables first: " + id);
                    item.Price = defaults.FindItem(id).Price;
                }
                if (!catalog.IsValid) throw new InvalidOperationException("The repriced commerce catalog is invalid.");
                EditorUtility.SetDirty(catalog);
            }
            finally { UnityEngine.Object.DestroyImmediate(defaults); }
            AssetDatabase.SaveAssets();
            Debug.Log("Applied the economy balance.");
        }

        /// <summary>Batch entry: -executeMethod Aevareth.Editor.EconomyBalanceAuthoring.ApplyBatch</summary>
        public static void ApplyBatch() => Apply();
    }
}
