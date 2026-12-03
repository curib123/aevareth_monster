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
            Assert.That(persistentScales.Length, Is.GreaterThan(2), "Published persistent effects use different sizes.");
        }

        [Test] public void GrovebarkBulwarkUsesASmallerPersistentEffectThanTheShieldAndBind()
        {
            float grove = Prefab("grass-grovebark-bulwark").GetComponentInChildren<SkillPersistentArtwork>(true).EffectScale;
            Assert.That(grove, Is.EqualTo(.65f).Within(.001f));
            Assert.That(grove, Is.LessThan(Prefab("grass-root-aegis").GetComponentInChildren<SkillPersistentArtwork>(true).EffectScale));
            Assert.That(grove, Is.LessThan(Prefab("grass-thornbind").GetComponentInChildren<SkillPersistentArtwork>(true).EffectScale));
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
