using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class SkyfangBlitzAssetTests
    {
        private static BattleSkillPresentation Blitz() =>
            AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(SkyfangBlitzAuthoring.Prefab);

        [Test]
        public void SkyfangBlitzHidesTheMonsterInsideTheTornadoAndRestoresItForTheDive()
        {
            var owner = Blitz();
            Assert.That(owner, Is.Not.Null);
            var score = owner.AuthoredSequence;
            Assert.That(score, Is.Not.Null);
            Assert.That(score.CasterOpacity.Evaluate(.1f), Is.EqualTo(1).Within(.01f), "Visible while winding up and leaping.");
            Assert.That(score.CasterOpacity.Evaluate(.46f), Is.LessThan(.05f), "Hidden inside the spinning tornado.");
            Assert.That(score.CasterOpacity.Evaluate(owner.ContactTime), Is.EqualTo(1).Within(.01f), "Visible for the dive-kick.");
            Assert.That(score.CasterOpacity.Evaluate(1), Is.EqualTo(1).Within(.01f), "Fully restored at the end.");
            var tornado = score.Sprites.Single(t => t.Image != null && t.Image.name == "Tornado spins");
            Assert.That(tornado.Size.x, Is.GreaterThanOrEqualTo(760));
            Assert.That(tornado.Loop, Is.True);
            Assert.That(tornado.Start, Is.LessThanOrEqualTo(.38f));
            Assert.That(tornado.End, Is.GreaterThanOrEqualTo(owner.ReleaseTime));
            Assert.That(AssetDatabase.LoadAllAssetsAtPath(SkyfangBlitzAuthoring.Sheet).OfType<Sprite>().Count(), Is.EqualTo(13));
        }

        [Test]
        public void CasterVisibilityRecoversAfterAuthoredTransformationsAndCover()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<BattleSkillPresentationCatalog>(ElementalSkillAssetBuilder.CatalogPath);
            string[] transformations = { SkyfangBlitzAuthoring.Id, MoonclawRendAuthoring.Id, OrbitfallBreakerAuthoring.Id,
                "light-radiant-lance-charge", "dark-wraithstep-slash", "dark-hexfang-bite", "dark-nightclaw-triple" };
            foreach (var skill in BattleSkills.All)
            {
                var score = catalog.Find(skill.Id)?.AuthoredSequence;
                if (score == null) continue;
                Assert.That(score.CasterOpacity.Evaluate(0), Is.EqualTo(1).Within(.001f), skill.Id);
                Assert.That(score.CasterOpacity.Evaluate(1), Is.EqualTo(1).Within(.001f), skill.Id);
                if (transformations.Contains(skill.Id))
                {
                    Assert.That(score.CasterOpacity.keys.Min(key => key.value), Is.LessThan(.4f), skill.Id);
                    continue;
                }
                if (skill.Id == "grass-rootbind-crush")
                {
                    Assert.That(score.CasterOpacity.keys.Min(key => key.value), Is.EqualTo(.35f).Within(.001f), skill.Id);
                    continue;
                }
                for (float t = 0; t <= 1.0001f; t += .05f)
                    Assert.That(score.CasterOpacity.Evaluate(t), Is.EqualTo(1).Within(.001f), skill.Id);
            }
        }
    }
}
