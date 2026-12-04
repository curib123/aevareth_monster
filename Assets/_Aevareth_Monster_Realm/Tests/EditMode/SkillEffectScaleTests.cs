using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    /// <summary>Skill effects are sized individually; no skill is forced to one size.</summary>
    public sealed class SkillEffectScaleTests
    {
        private static BattleSkillPresentation Prefab(string id) =>
            AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>("Assets/_Aevareth_Monster_Realm/Prefabs/Skills/" + id + ".prefab");

        [TestCase(false)]
        [TestCase(true)]
        public void KilnHeartIdleOrbFitsTheCrownAndRetainsItsFullReaction(bool enemy)
        {
            var instance = Object.Instantiate(Prefab("fire-kiln-heart"));
            try
            {
                Assert.That(instance.AuthoredSequence.SelfFeedbackInset, Is.InRange(.05f, .065f),
                    "The activation word needs space on the opposite side of the furnace.");
                var art = instance.GetComponentInChildren<SkillPersistentArtwork>(true);
                var loop = art.Loops.Single();
                // Production HUD width is 1080. These local bounds place the pawns at their near/far anchors.
                float minX = enemy ? -864f : -308f;
                float maxX = enemy ? 216f : 772f;
                art.Fit(400, enemy, 180, 3, minX + 16, maxX - 16);
                art.SetCounter(4);
                art.Sample(0, true, false);
                float idleWidth = loop.Image.rectTransform.rect.width;
                float outward = loop.Image.rectTransform.anchoredPosition.x * (enemy ? 1f : -1f);
                Assert.That(outward - idleWidth * .36f, Is.GreaterThan(95f),
                    "Visible furnace pixels must clear a centered six-letter contact label at 360 px.");
                Assert.That(outward + idleWidth * .5f, Is.LessThanOrEqualTo((enemy ? maxX : -minX) - 16f + .01f));
                Assert.That(loop.Image.color.a, Is.InRange(.6f, .8f));
                art.HitCue = null;
                art.React();
                art.Sample(0, true, false);
                Assert.That(art.Reaction.enabled, Is.True);
                float reactionWidth = art.Reaction.rectTransform.rect.width;
                Assert.That(idleWidth / reactionWidth, Is.InRange(.3f, .4f));
                Assert.That(art.Reaction.rectTransform.anchoredPosition.x, Is.Zero.Within(.01f));
                Assert.That(loop.Image.rectTransform.anchoredPosition.y, Is.LessThan(art.Reaction.rectTransform.anchoredPosition.y));
                // Existing prefabs serialized before IdleScale keep their full fitted size.
                loop.IdleScale = 0f;
                art.SetCounter(5);
                art.Sample(0, true, false);
                Assert.That(loop.Image.rectTransform.rect.width, Is.EqualTo(reactionWidth).Within(.01f));
            }
            finally { Object.DestroyImmediate(instance.gameObject); }
        }

        [Test] public void EverySkillPrefabCarriesItsAuthoredCastAndPersistentScale()
        {
            foreach (var entry in SkillEffectScaleAuthoring.Scales)
            {
                var owner = Prefab(entry.Key);
                Assert.That(owner, Is.Not.Null, entry.Key);
                Assert.That(owner.AuthoredSequence.EffectScale, Is.EqualTo(entry.Value.Cast).Within(.0001f), entry.Key + " cast scale");
                foreach (var art in owner.GetComponentsInChildren<SkillPersistentArtwork>(true))
                    Assert.That(art.EffectScale, Is.EqualTo(entry.Value.Persistent).Within(.0001f), entry.Key + " persistent scale");
            }
        }

        [Test] public void UnlistedSkillsKeepTheirAuthoredSizeAndTheScalesAreIndividual()
        {
            foreach (var skill in BattleSkills.All.Where(s => !SkillEffectScaleAuthoring.Scales.ContainsKey(s.Id)))
            {
                var owner = Prefab(skill.Id);
                if (owner != null && owner.AuthoredSequence != null)
                    Assert.That(owner.AuthoredSequence.EffectScale, Is.EqualTo(1f), skill.Id + " is unchanged");
            }
            Assert.That(SkillEffectScaleAuthoring.Scales.Values.Select(s => s.Cast).Distinct().Count(), Is.GreaterThan(2), "Casts use different sizes.");
            var persistentScales = BattleSkills.All.SelectMany(skill => Prefab(skill.Id).GetComponentsInChildren<SkillPersistentArtwork>(true))
                .Select(art => art.EffectScale).Distinct().ToArray();
            Assert.That(persistentScales.Length, Is.GreaterThan(1), "The remaining sprite loops use different sizes.");
            var shieldWidths = BattleSkills.All.Where(skill => skill.Kind == SkillKind.Shield)
                .Select(skill => Prefab(skill.Id).GetComponentInChildren<SkillStatusPresentation>(true).Aura.FrontRibbon.Style.BandWidth);
            Assert.That(shieldWidths.Distinct().Count(), Is.GreaterThan(2), "Elemental shield bands use different widths.");
        }

        [Test] public void GrovebarkBulwarkUsesASmallerPersistentEffectThanThornbind()
        {
            float grove = Prefab("grass-grovebark-bulwark").GetComponentInChildren<SkillPersistentArtwork>(true).EffectScale;
            Assert.That(grove, Is.EqualTo(.65f).Within(.001f));
            Assert.That(grove, Is.LessThan(Prefab("grass-thornbind").GetComponentInChildren<SkillPersistentArtwork>(true).EffectScale));
        }

        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public void ThornbindRootsFollowTheGroundAndItsClaspFollowsTheOpponent(bool enemyCaster, bool reducedMotion)
        {
            var owner = Object.Instantiate(Prefab("grass-thornbind"));
            try
            {
                var score = owner.AuthoredSequence;
                var rect = (RectTransform)score.transform;
                rect.sizeDelta = new Vector2(1080f, 1920f);
                var briars = score.Sprites.Single(track => track.Image.name == "Creeping ground briars");
                var accent = score.Sprites.Single(track => track.Image.name == "Illustrated thornbind accent");
                var soil = score.Particles.Single(track => track.System.name == "Stirred bramble soil");
                var clasp = score.Sprites.Single(track => track.Image.name == "Asymmetric thorn clasp");
                Assert.That(briars.Anchor, Is.EqualTo(SkillAuthoredSequence.Anchor.TargetGround));
                Assert.That(accent.Anchor, Is.EqualTo(SkillAuthoredSequence.Anchor.TargetGround));
                Assert.That(soil.Anchor, Is.EqualTo(SkillAuthoredSequence.Anchor.TargetGround));
                Assert.That(clasp.Anchor, Is.EqualTo(SkillAuthoredSequence.Anchor.Target));

                var source = enemyCaster ? new Vector2(830f, 1280f) : new Vector2(300f, 720f);
                var ground = enemyCaster ? new Vector2(300f, 660f) : new Vector2(830f, 1130f);
                var lowSocket = ground + Vector2.up * 65f;
                var highSocket = ground + Vector2.up * 215f;
                var localGround = rect.rect.min + ground;
                float creepTime = Mathf.Lerp(briars.Start, briars.End, .55f);
                void Sample(Vector2 socket, float time) => score.Sample(source, socket, time, owner.Duration,
                    owner.ReleaseTime, owner.ContactTime, reducedMotion, false, targetGround: ground);

                Sample(lowSocket, creepTime);
                Assert.That(briars.Image.enabled, Is.True);
                var earlyBriars = briars.Image.rectTransform.anchoredPosition;
                Assert.That(earlyBriars.x, Is.EqualTo(localGround.x).Within(.01f));
                Assert.That(earlyBriars.y - localGround.y, Is.InRange(45f, 81f));
                Sample(highSocket, creepTime);
                Assert.That(briars.Image.rectTransform.anchoredPosition, Is.EqualTo(earlyBriars));
                Assert.That(accent.Image.rectTransform.anchoredPosition.y, Is.EqualTo(localGround.y + accent.Offset.y).Within(.01f));
                if (!reducedMotion)
                    Assert.That(soil.System.transform.localPosition.y, Is.EqualTo(localGround.y + soil.Offset.y).Within(.01f));

                float claspTime = Mathf.Lerp(owner.ReleaseTime, owner.ContactTime, .55f);
                Sample(lowSocket, claspTime);
                float lowClasp = clasp.Image.rectTransform.anchoredPosition.y;
                Sample(highSocket, claspTime);
                Assert.That(clasp.Image.enabled, Is.True);
                Assert.That(clasp.Image.rectTransform.anchoredPosition.y - lowClasp, Is.EqualTo(150f).Within(.01f));
            }
            finally { Object.DestroyImmediate(owner.gameObject); }
        }

        [TestCase("tech-grid-shear", "Vertical grid opens", SkillAuthoredSequence.Anchor.Target, 424f, 76f)]
        [TestCase("water-undertow-collapse", "Whirlpool draws inward", SkillAuthoredSequence.Anchor.TargetGround, 470f, 42f)]
        [TestCase("crystal-geode-eruption", "Amethyst crown rises", SkillAuthoredSequence.Anchor.TargetGround, 388f, 159f)]
        [TestCase("glass-shatter-bloom", "Mirror panes converge", SkillAuthoredSequence.Anchor.Target, 444f, 42f)]
        [TestCase("wood-timberfall", "Trunk falls through the opening", SkillAuthoredSequence.Anchor.Target, 366f, 330f)]
        [TestCase("dark-hollow-curse", "Curse ring travels", SkillAuthoredSequence.Anchor.Target, 484f, 18f)]
        [TestCase("ice-permafrost-seal", "Cracked plate forms", SkillAuthoredSequence.Anchor.Target, 500f, -15f)]
        public void LargerFormationsStayOnTargetAndWithinThePortraitFrame(string id, string trackName,
            SkillAuthoredSequence.Anchor anchor, float size, float heightOffset)
        {
            var owner = Object.Instantiate(Prefab(id));
            try
            {
                var score = owner.AuthoredSequence;
                var rect = (RectTransform)score.transform;
                rect.sizeDelta = new Vector2(1080, 1920);
                var formation = score.Sprites.Single(track => track.Image.name == trackName);
                var image = formation.Image.rectTransform;
                Assert.That(formation.Anchor, Is.EqualTo(anchor));
                Assert.That(formation.Start, Is.EqualTo(owner.ReleaseTime));
                Assert.That(formation.End, Is.EqualTo(owner.ContactTime));
                Assert.That(formation.Size, Is.EqualTo(Vector2.one * size));
                Assert.That(image.sizeDelta, Is.EqualTo(formation.Size));
                Assert.That(formation.Offset, Is.EqualTo(Vector2.up * heightOffset));

                foreach (bool enemy in new[] { false, true })
                foreach (bool reduced in new[] { false, true })
                foreach (float phase in new[] { .46f, .84f })
                {
                    var caster = enemy ? new Vector2(786, 870) : new Vector2(308, 465);
                    var target = enemy ? new Vector2(308, 465) : new Vector2(786, 870);
                    var ground = enemy ? new Vector2(308, 274) : new Vector2(786, 706);
                    float time = Mathf.Lerp(owner.ReleaseTime, owner.ContactTime, phase);
                    score.Sample(caster, target, time, owner.Duration, owner.ReleaseTime, owner.ContactTime, reduced, reduced,
                        targetGround: ground);

                    Assert.That(formation.Image.enabled, Is.True);
                    var socket = anchor == SkillAuthoredSequence.Anchor.TargetGround ? ground : target;
                    var origin = rect.rect.min + socket + formation.Offset;
                    Assert.That(image.anchoredPosition.x, Is.EqualTo(origin.x).Within(.01f));
                    float endY = origin.y + formation.Travel.y;
                    Assert.That(image.anchoredPosition.y, Is.InRange(Mathf.Min(origin.y, endY) - .01f, Mathf.Max(origin.y, endY) + .01f));
                    var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(rect, image);
                    Assert.That(bounds.min.x, Is.GreaterThanOrEqualTo(rect.rect.xMin + 16));
                    Assert.That(bounds.max.x, Is.LessThanOrEqualTo(rect.rect.xMax - 16));
                    Assert.That(bounds.min.y, Is.GreaterThanOrEqualTo(rect.rect.yMin));
                    Assert.That(bounds.max.y, Is.LessThanOrEqualTo(rect.rect.yMax));
                }
            }
            finally { Object.DestroyImmediate(owner.gameObject); }
        }

        [Test] public void EffectScaleResizesCastSpritesWithoutMovingThem()
        {
            var instance = Object.Instantiate(Prefab("electric-lightning-strike").gameObject);
            try
            {
                var sequence = instance.GetComponent<SkillAuthoredSequence>();
                var rect = (RectTransform)sequence.transform; rect.sizeDelta = new Vector2(1080, 1920);
                var from = new Vector2(300, 600); var to = new Vector2(800, 1200);
                sequence.AnchorCasterSpritesAboveMonster = false;
                sequence.EffectScale = 1f;
                float time = new[] { .35f, .45f, .55f, .65f, .75f, .85f }.First(t =>
                { sequence.Sample(from, to, t, 2f, .3f, .6f, false, false); return sequence.Sprites.Any(s => s.Image != null && s.Image.enabled); });
                sequence.Sample(from, to, time, 2f, .3f, .6f, false, false);
                var track = sequence.Sprites.First(t => t.Image != null && t.Image.enabled);
                var size = track.Image.rectTransform.sizeDelta; var position = track.Image.rectTransform.anchoredPosition;
                sequence.EffectScale = .5f; sequence.Sample(from, to, time, 2f, .3f, .6f, false, false);
                Assert.That(track.Image.rectTransform.sizeDelta.x, Is.EqualTo(size.x * .5f).Within(.01f));
                Assert.That(track.Image.rectTransform.sizeDelta.y, Is.EqualTo(size.y * .5f).Within(.01f));
                Assert.That(track.Image.rectTransform.anchoredPosition, Is.EqualTo(position), "Only the size changes.");
            }
            finally { Object.DestroyImmediate(instance); }
        }
    }
}
