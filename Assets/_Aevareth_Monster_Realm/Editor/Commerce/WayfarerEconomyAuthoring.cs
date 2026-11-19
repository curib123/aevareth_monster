using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Aevareth.Editor
{
    /// <summary>Applies the starting economy to the existing catalogs without recreating any world or quest.</summary>
    public static class WayfarerEconomyAuthoring
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private const string DrawPath = Root + "Resources/Aevareth/Adventure/WayfarerDraws.asset";
        private static readonly string[] Products =
        {
            ItemIds.GrowthBerry, ItemIds.SpiritFruit, ItemIds.ElderNectar, ItemIds.AstralFeast,
            WayfarerDrawCatalog.DrawTicketId, ItemIds.TrainingResetSeed, ItemIds.LearnSkillItem
        };

        public static void AuthorAll()
        {
            Author();
            CommerceShellBuilder.AuthorDrawHub();
            CommerceShellBuilder.AuthorDrawRarityReveal();
            CommerceShellBuilder.AuthorMonsterItemInventory();
            RefreshSkillTomeArtwork(CommerceCatalog.Load().FindItem(ItemIds.LearnSkillItem).Icon);
        }

        [MenuItem("Tools/Aevareth/Commerce/Author Wayfarer Economy")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            var commerce = CommerceCatalog.Load();
            if (commerce == null || !commerce.IsValid) throw new InvalidOperationException("The existing shop is unavailable.");
            var worldIds = RealmAdventureContent.WorldIds;
            var stories = worldIds.Select(id => Require<RealmWorldStory>(Root + "Data/Adventure/WorldStories/" + id + ".asset")).ToArray();
            var chests = worldIds.Select(id => Require<TreasureRewardTable>(Root + "Data/Adventure/Treasure/" + id + "-treasure.asset")).ToArray();
            var periodic = Require<PeriodicRewardTable>(Root + "Resources/Aevareth/Adventure/PeriodicRewards.asset");
            var icons = Products.Select(ImportIcon).ToArray();

            var defaults = CommerceCatalog.CreateDefaults();
            try
            {
                for (int i = 0; i < Products.Length; i++)
                {
                    ItemDefinition defaultItem = defaults.FindItem(Products[i]);
                    if (defaultItem == null || !defaultItem.IsValid)
                        throw new InvalidOperationException("Invalid new shop product " + Products[i]);
                    commerce.AddMissingItem(defaultItem);
                    var product = commerce.FindItem(Products[i]);
                    product.Icon = icons[i];
                    if (product.Id == ItemIds.LearnSkillItem) product.DisplayName = defaultItem.DisplayName;
                }
                EditorUtility.SetDirty(commerce);
            }
            finally { UnityEngine.Object.DestroyImmediate(defaults); }

            if (AssetDatabase.LoadAssetAtPath<WayfarerDrawCatalog>(DrawPath) == null)
                AssetDatabase.CreateAsset(WayfarerDrawCatalog.CreateDefaults(), DrawPath);

            for (int i = 0; i < stories.Length; i++)
            {
                AuthorChests(chests[i], i);
                AuthorStory(stories[i], i);
                if (!chests[i].IsValid(commerce)) throw new InvalidOperationException("Invalid treasure table " + worldIds[i]);
            }
            AddDailyItem(periodic, 0, ItemIds.GrowthBerry);
            AddDailyItem(periodic, 3, WayfarerDrawCatalog.DrawTicketId);
            AssetDatabase.SaveAssets();
            Debug.Log("Authored the Wayfarer shop, five draw pools, and reward additions across " + stories.Length + " saved worlds.");
        }

        private static T Require<T>(string path) where T : UnityEngine.Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new InvalidOperationException("Missing existing economy asset " + path);

        private static Sprite ImportIcon(string id)
        {
            string filename = id == ItemIds.LearnSkillItem ? "skill-memory-tome" : id;
            string path = Root + "Art/UI/Commerce/Items/" + filename + ".png";
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("Missing source icon " + path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.maxTextureSize = 256;
            var android = importer.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = 256;
            android.format = TextureImporterFormat.ASTC_5x5;
            importer.SetPlatformTextureSettings(android);
            importer.SaveAndReimport();
            return Require<Sprite>(path);
        }

        private static void AuthorChests(TreasureRewardTable table, int world)
        {
            AddChestItem(table, ItemIds.GrowthBerry, world < 4 ? 4 : 2);
            AddChestItem(table, WayfarerDrawCatalog.DrawTicketId, 2);
            if (world >= 2) AddChestItem(table, ItemIds.SpiritFruit, 3);
            if (world >= 4) AddChestItem(table, ItemIds.ElderNectar, 2);
            if (world >= 5) AddChestItem(table, ItemIds.TrainingResetSeed, 1);
            if (world >= 8) AddChestItem(table, ItemIds.AstralFeast, 1);
            if (world >= 2 && table.MaximumCrystals == 0)
            {
                table.MinimumCrystals = world >= 6 ? 1 : 0;
                table.MaximumCrystals = 1 + world / 3;
            }
            EditorUtility.SetDirty(table);
        }

        private static void AddChestItem(TreasureRewardTable table, string id, int weight)
        {
            if (table.Entries.Any(entry => entry.ItemId == id)) return;
            table.Entries = table.Entries.Append(new TreasureRewardEntry { ItemId = id, Weight = weight }).ToArray();
        }

        private static void AuthorStory(RealmWorldStory story, int world)
        {
            var chapter = story.Activities.Single(activity => activity.Id == FallingStarStory.BeatId(story.WorldId, 2));
            AddQuestItem(chapter, world < 3 ? ItemIds.GrowthBerry :
                world < 6 ? ItemIds.SpiritFruit : world < 9 ? ItemIds.ElderNectar : ItemIds.AstralFeast);
            if (world % 2 == 0) AddQuestItem(chapter, WayfarerDrawCatalog.DrawTicketId);

            var job = story.Quests.Where(quest => quest != null && quest.IsLocalJob && !quest.Retired && quest.ActivityIds.Length > 0)
                .OrderBy(quest => quest.Id, StringComparer.Ordinal).FirstOrDefault();
            if (job != null)
            {
                var end = story.Activities.Single(activity => activity.Id == job.ActivityIds[job.ActivityIds.Length - 1]);
                AddQuestItem(end, WayfarerDrawCatalog.DrawTicketId);
                AddQuestItem(end, world < 4 ? ItemIds.LearnSkillItem : ItemIds.TrainingResetSeed);
            }
            EditorUtility.SetDirty(story);
        }

        private static void AddQuestItem(AdventureActivity activity, string id)
        {
            var rewards = activity.Rewards ?? Array.Empty<ItemGrant>();
            if (!rewards.Any(grant => grant != null && grant.ItemId == id))
                activity.Rewards = rewards.Append(new ItemGrant { ItemId = id, Count = 1 }).ToArray();
        }

        private static void AddDailyItem(PeriodicRewardTable table, int day, string item)
        {
            if (table.Daily[day].HasItem) return;
            table.Daily[day].ItemId = item;
            table.Daily[day].ItemCount = 1;
            EditorUtility.SetDirty(table);
        }

        private static void RefreshSkillTomeArtwork(Sprite icon)
        {
            foreach (string path in new[] { Root + "Scenes/Home/Home.unity", Root + "Scenes/World Map/World Map.unity" })
            {
                var scene = SceneManager.GetSceneByPath(path);
                bool opened = !scene.IsValid() || !scene.isLoaded;
                if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                try
                {
                    bool changed = false;
                    foreach (var image in scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Image>(true)))
                    {
                        if (image.name != "Learn Skill Item Icon" || image.sprite == icon) continue;
                        image.sprite = icon;
                        changed = true;
                    }
                    if (changed && !EditorSceneManager.SaveScene(scene))
                        throw new InvalidOperationException("Could not save skill tome artwork in " + path);
                }
                finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
            }
        }
    }
}
