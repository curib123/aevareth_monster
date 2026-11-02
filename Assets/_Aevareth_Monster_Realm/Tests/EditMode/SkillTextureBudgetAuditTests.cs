using Aevareth.Adventure;
using Aevareth.Editor;
using NUnit.Framework;
using UnityEditor;

namespace Aevareth.Tests.EditMode
{
    public sealed class SkillTextureBudgetAuditTests
    {
        [SetUp] public void IsolatedSession() => ValidationSession.RequireSafeStorage();

        [Test]
        public void AuditReportsCatalogDependenciesWithoutChangingImportSettings()
        {
            string path = "Assets/_Aevareth_Monster_Realm/Art/VFX/fire-ember-shot-impact.png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            var before = importer.GetPlatformTextureSettings("Android");
            var result = SkillTextureBudgetAudit.Capture();
            var after = importer.GetPlatformTextureSettings("Android");

            Assert.That(result.SheetCount, Is.EqualTo(BattleSkills.All.Count));
            Assert.That(result.DefaultAndroidCount + result.Astc8AndroidCount + result.OtherAndroidCount,
                Is.EqualTo(result.SheetCount));
            Assert.That(result.ReadableCount, Is.Zero);
            Assert.That(result.MipmappedCount, Is.Zero);
            Assert.That(result.Rgba32Bytes, Is.EqualTo(120L * 1536 * 1024 * 4));
            Assert.That(result.Etc2Rgba8Bytes, Is.EqualTo(120L * 1536 * 1024));
            Assert.That(result.Astc8Bytes, Is.EqualTo(120L * 1536 * 1024 / 4));
            Assert.That(after.overridden, Is.EqualTo(before.overridden));
            Assert.That(after.format, Is.EqualTo(before.format));
            Assert.That(after.maxTextureSize, Is.EqualTo(before.maxTextureSize));
        }
    }
}
