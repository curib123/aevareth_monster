using System.Linq;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class WayfarerEconomySavedDataTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";

        [TestCase(ItemIds.GrowthBerry, 60, 25)]
        [TestCase(ItemIds.SpiritFruit, 130, 50)]
        [TestCase(ItemIds.ElderNectar, 280, 100)]
        [TestCase(ItemIds.AstralFeast, 600, 200)]
        [TestCase(ItemIds.TrainingResetSeed, 100, 1)]
        [TestCase(ItemIds.LearnSkillItem, 150, 1)]
        [TestCase(WayfarerDrawCatalog.DrawTicketId, 180, 1)]
        public void ShopUsesAuthoredPricesEffectsAndTransparentSpriteImports(string id, int coins, int strength)
        {
            var item = CommerceCatalog.Load().FindItem(id);
            Assert.That(item, Is.Not.Null, id);
            Assert.That(item.IsValid && item.IsFieldOnly, Is.True);
            Assert.That(item.PriceCurrency, Is.EqualTo(Currency.Coins));
            Assert.That(item.Price, Is.EqualTo(coins));
            Assert.That(item.Percent, Is.EqualTo(strength));
            Assert.That(item.Icon, Is.Not.Null);
            var importer = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(item.Icon)) as TextureImporter;
            Assert.That(importer, Is.Not.Null);
            var android = importer.GetPlatformTextureSettings("Android");
            Assert.That(android.overridden && importer.alphaIsTransparency, Is.True);
            Assert.That(android.maxTextureSize, Is.EqualTo(256));
            Assert.That(android.format, Is.EqualTo(TextureImporterFormat.ASTC_5x5));
        }

        [Test]
        public void EverySavedWorldCanSupplyProgressionItemsAndLaterWorldsHaveHigherTiers()
        {
            var catalog = CommerceCatalog.Load();
            for (int i = 0; i < RealmAdventureContent.WorldIds.Length; i++)
            {
                string id = RealmAdventureContent.WorldIds[i];
                var treasure = AssetDatabase.LoadAssetAtPath<TreasureRewardTable>(Root + "Data/Adventure/Treasure/" + id + "-treasure.asset");
                Assert.That(treasure, Is.Not.Null, id);
                Assert.That(treasure.IsValid(catalog), Is.True, id);
                Assert.That(treasure.Entries.Any(entry => entry.ItemId == WayfarerDrawCatalog.DrawTicketId), Is.True, id);
                Assert.That(treasure.Entries.Any(entry => entry.ItemId == ItemIds.AstralFeast), Is.EqualTo(i >= 8), id);
                Assert.That(treasure.MaximumCrystals > 0, Is.EqualTo(i >= 2), id);

                var story = AssetDatabase.LoadAssetAtPath<RealmWorldStory>(Root + "Data/Adventure/WorldStories/" + id + ".asset");
                Assert.That(story, Is.Not.Null, id);
                var beat = story.Activities.Single(item => item.Id == FallingStarStory.BeatId(id, 2));
                Assert.That(beat.Rewards.Any(grant => catalog.FindItem(grant.ItemId)?.Effect == ItemEffect.MonsterExperience), Is.True, id);
                Assert.That(beat.Rewards.Any(grant => grant.ItemId == WayfarerDrawCatalog.DrawTicketId), Is.EqualTo(i % 2 == 0), id);
            }
            Assert.That(PeriodicRewardTable.Load().Daily[3].ItemId, Is.EqualTo(WayfarerDrawCatalog.DrawTicketId));
            var draws = Resources.Load<WayfarerDrawCatalog>(WayfarerDrawCatalog.ResourcePath);
            Assert.That(draws != null && draws.IsValid, Is.True);
        }

        [Test]
        public void SavedDrawRevealOwnsARarityGlowBehindTheRewardThatNeverBlocksInput()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Prefabs/UI/CommerceShell.prefab");
            var view = prefab.GetComponentInChildren<Aevareth.UI.WayfarerDrawView>(true);
            Assert.That(view, Is.Not.Null);
            var fields = new SerializedObject(view);
            var glow = fields.FindProperty("_rarityGlow").objectReferenceValue as UnityEngine.UI.Image;
            Assert.That(glow, Is.Not.Null, "The rarity glow is authored in the shared shell, not created at runtime.");
            Assert.That(glow.raycastTarget, Is.False);
            Assert.That(glow.sprite, Is.Not.Null);
            var sealedReward = ((GameObject)fields.FindProperty("_sealedReward").objectReferenceValue).transform;
            var revealedReward = ((GameObject)fields.FindProperty("_revealedReward").objectReferenceValue).transform;
            Assert.That(glow.transform.parent, Is.SameAs(sealedReward.parent));
            Assert.That(glow.transform.GetSiblingIndex(), Is.LessThan(sealedReward.GetSiblingIndex()), "Behind the sealed medallion.");
            Assert.That(glow.transform.GetSiblingIndex(), Is.LessThan(revealedReward.GetSiblingIndex()), "Behind the revealed reward.");
            Assert.That(fields.FindProperty("_rarityColors").arraySize, Is.EqualTo(3));
            Assert.That(fields.FindProperty("_rarityCues").arraySize, Is.EqualTo(3));
        }
    }
}
