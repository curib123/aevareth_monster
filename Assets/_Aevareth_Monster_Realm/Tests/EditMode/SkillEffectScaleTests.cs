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
            Assert.That(SkillEffectScaleAuthoring.Scales.Values.Select(s => s.Persistent).Distinct().Count(), Is.GreaterThan(2), "Persistent effects use different sizes.");
        }

        [Test] public void GroveFocusIsSmallerThanTheOtherStatusEffects()
        {
            var grove = SkillEffectScaleAuthoring.Scales["grass-grove-focus"];
            Assert.That(grove.Persistent, Is.LessThan(1f));
            Assert.That(grove.Persistent, Is.LessThan(SkillEffectScaleAuthoring.Scales["grass-root-aegis"].Persistent));
            Assert.That(grove.Persistent, Is.LessThan(SkillEffectScaleAuthoring.Scales["grass-thornbind"].Persistent));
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
