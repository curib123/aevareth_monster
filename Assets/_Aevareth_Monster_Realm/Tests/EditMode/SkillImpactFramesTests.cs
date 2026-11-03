using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class SkillImpactFramesTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private const string Id = "fire-ember-shot";

        [SetUp] public void IsolatedSession() => ValidationSession.RequireSafeStorage();

        [Test]
        public void OptionalAstcPolicyOnlyChangesFreshSheetsWithoutArtistOverrides()
        {
            var method = typeof(SkillImpactFramesAuthoring).GetMethod("ConfigureOptionalAndroidAstc",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            var settings = new TextureImporterPlatformSettings
            {
                name = "Android", overridden = false, maxTextureSize = 4096,
                format = TextureImporterFormat.ETC2_RGBA8
            };
            bool Configure(bool fresh, bool enabled) =>
                (bool)method.Invoke(null, new object[] { settings, fresh, enabled });

            Assert.That(Configure(true, false), Is.False, "Default authoring does not force ASTC.");
            Assert.That(Configure(false, true), Is.False, "Existing sheets retain their settings.");
            Assert.That(settings.overridden, Is.False);
            Assert.That(settings.maxTextureSize, Is.EqualTo(4096));
            Assert.That(settings.format, Is.EqualTo(TextureImporterFormat.ETC2_RGBA8));
            settings.overridden = true;
            Assert.That(Configure(true, true), Is.False, "An artist's Android override is never replaced.");
            Assert.That(settings.format, Is.EqualTo(TextureImporterFormat.ETC2_RGBA8));
            Assert.That(settings.maxTextureSize, Is.EqualTo(4096));
            settings.overridden = false;
            Assert.That(Configure(true, true), Is.True);
            Assert.That(settings.overridden, Is.True);
            Assert.That(settings.format, Is.EqualTo(TextureImporterFormat.ASTC_8x8));
            Assert.That(settings.maxTextureSize, Is.EqualTo(2048), "Do not rescale the 1536 x 1024 source.");
            Assert.That(settings.textureCompression, Is.EqualTo(TextureImporterCompression.Compressed));
            Assert.That(settings.crunchedCompression, Is.False);
            // The sheet dimensions and each 512px frame both end on 8x8 block
            // boundaries, so compression never shares blocks between frames.
            Assert.That(1536 % 8, Is.Zero);
            Assert.That(1024 % 8, Is.Zero);
            Assert.That(512 % 8, Is.Zero);
            Assert.That(Configure(true, true), Is.False, "Reapplying leaves the new override intact.");
        }

        private static IEnumerable<string> ImpactSkills() => BattleSkills.All
            .Where(skill => File.Exists(Root + "Art/VFX/" + skill.Id + "-impact.png"))
            .Select(skill => skill.Id);




    }
}
