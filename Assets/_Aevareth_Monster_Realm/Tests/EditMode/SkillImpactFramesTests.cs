using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class SkillImpactFramesTests
    {
        [TestCase("grass-leafsplit-volley")]
        [TestCase("dragonic-keel-drive")]
        public void RebuildingFromASparseAtlasPreservesSlotsAndNeverResurrectsContactSprites(string id)
        {
            ValidationSession.RequireSafeStorage();
            var spec = PipelineSkillProduction.FindSpec(id);
            var existing = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(spec.prefab);
            var before = File.ReadAllBytes(spec.atlas + ".meta");
            var sheet = AssetDatabase.LoadAllAssetsAtPath(spec.atlas).OfType<Sprite>().ToArray();
            Assert.That(sheet.Length, Is.LessThan(16), id);
            var root = PipelineSkillProduction.BuildPresentation(spec, BattleSkills.Find(id));
            try
            {
                var rebuilt = root.GetComponent<BattleSkillPresentation>();
                var frames = rebuilt.AuthoredSequence.Sprites.SelectMany(track => track.Frames).ToArray();
                Assert.That(frames, Is.EqualTo(existing.AuthoredSequence.Sprites.SelectMany(track => track.Frames).ToArray()), id);
                Assert.That(frames.All(sprite => sprite != null && sheet.Contains(sprite)), Is.True, id);
                Assert.That(File.ReadAllBytes(spec.atlas + ".meta"), Is.EqualTo(before), "Explicit production preserves the sparse importer.");
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void EverySavedCastUsesParticlesForContactAndKeepsItsReleaseArtwork()
        {
            ValidationSession.RequireSafeStorage();
            foreach (var skill in BattleSkills.All)
            {
                var owner = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(SkillPresentationPolishAuthoring.PrefabPath(skill.Id));
                Assert.That(owner, Is.Not.Null, skill.Id);
                var score = owner.AuthoredSequence;
                Assert.That(score.Sprites, Is.Not.Empty, skill.Id);
                Assert.That(score.Sprites.All(track => track.Image != null && track.Frames.Length > 0 &&
                    track.Frames.All(sprite => sprite != null) && !track.Suppressed), Is.True, skill.Id);
                foreach (var track in score.Sprites.Where(track => track.Start >= owner.ContactTime))
                {
                    Assert.That(skill.Kind == SkillKind.Direct || score.CasterAnimatesAfterContact, Is.True, skill.Id + " post-contact sprite");
                    Assert.That(track.Anchor, Is.EqualTo(SkillAuthoredSequence.Anchor.Caster), skill.Id + " recovery artwork");
                    Assert.That(track.Start, Is.GreaterThan(owner.ContactTime + .1f), skill.Id);
                }
                Assert.That(score.Glows.All(glow => glow.Image != null && glow.Source >= 0 &&
                    glow.Source < score.Sprites.Length), Is.True, skill.Id + " glow source");
                Assert.That(owner.transform.Find("Authored Impact Frames"), Is.Null, skill.Id);
                Assert.That(owner.transform.Find("Original contact frames - target or caster"), Is.Null, skill.Id);
                Assert.That(score.UseParticleImpacts, Is.True, skill.Id);
                Assert.That(score.ImpactParticles, Is.Not.Empty, skill.Id);
                int hits = skill.Effects?.Hits ?? 1;
                if (hits <= 1) continue;
                Assert.That(score.StrikeMarkers, Has.Length.EqualTo(hits), skill.Id);
                Assert.That(score.StrikeMarkers[0], Is.EqualTo(owner.ContactTime), skill.Id);
                for (int i = 1; i < hits; i++)
                    Assert.That(score.StrikeMarkers[i], Is.GreaterThan(score.StrikeMarkers[i - 1]).And.LessThan(owner.RecoveryTime), skill.Id);
            }
        }
    }
}
