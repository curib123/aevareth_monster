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
        public void SavedDrawRevealOwnsARewardGlowBehindTheRewardThatNeverBlocksInput()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Prefabs/UI/CommerceShell.prefab");
            var view = prefab.GetComponentInChildren<Aevareth.UI.WayfarerDrawView>(true);
            Assert.That(view, Is.Not.Null);
            var fields = new SerializedObject(view);
            var glow = fields.FindProperty("_revealGlow").objectReferenceValue as UnityEngine.UI.Image;
            Assert.That(glow, Is.Not.Null, "The reward glow is authored in the shared shell, not created at runtime.");
            Assert.That(glow.raycastTarget, Is.False);
            Assert.That(glow.sprite, Is.Not.Null);
            var sealedReward = ((GameObject)fields.FindProperty("_sealedReward").objectReferenceValue).transform;
            var revealedReward = ((GameObject)fields.FindProperty("_revealedReward").objectReferenceValue).transform;
            Assert.That(glow.transform.parent, Is.SameAs(sealedReward.parent));
            Assert.That(glow.transform.GetSiblingIndex(), Is.LessThan(sealedReward.GetSiblingIndex()), "Behind the sealed medallion.");
            Assert.That(glow.transform.GetSiblingIndex(), Is.LessThan(revealedReward.GetSiblingIndex()), "Behind the revealed reward.");
            Assert.That(fields.FindProperty("_revealColor").colorValue.a, Is.GreaterThan(0f));
            Assert.That(fields.FindProperty("_revealCue").stringValue, Is.Not.Empty);
        }
    }
}
