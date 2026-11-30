using System.Collections;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        /// <summary>An impact belongs to the struck monster alone: from contact until its reaction ends, the shared arena never moves
        /// and a single-strike attacker holds its contact pose, while the target still reacts.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator OnlyTheStruckMonsterMovesDuringAnImpact()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                Assert.Ignore("Impact motion needs a graphics-enabled batch Editor.");
            // Ranged, single-strike Direct, and a Multi-Hit Direct whose attacker legitimately moves between its strikes.
            var ids = new[] { "grass-leaf-dart", "electric-lightning-dash", "grass-seed-lance", "fire-pyreclaw-swipe", "grass-rootfist-barrage" };
            yield return OpenAuthoredSkillBattle("leafkit", ids[0], 100, additionalSkills: ids.Skip(1).Take(3).ToArray());
            var player = SceneComponent<BattleCinematicPlayer>();
            var canvas = player.GetComponentInParent<Canvas>().rootCanvas;
            var stage = canvas.GetComponent<BattleStageLayout>();
            var arena = NativeField<RectTransform>(player, "_arena");
            var catalog = NativeField<BattleSkillPresentationCatalog>(player, "_catalog");
            var caster = FindImage("Player Back Art"); var receiver = FindImage("Enemy Front Art");
            player.Muted = true; player.ReducedMotion = false;
            yield return null;
            foreach (string id in ids)
            {
                var skill = BattleSkills.Find(id); var prefab = catalog.Find(id);
                Assert.That(skill, Is.Not.Null, id); Assert.That(prefab, Is.Not.Null, id);
                bool multiHit = (skill.Effects?.Hits ?? 1) > 1;
                Vector2 arenaHome = arena.anchoredPosition; Vector3 arenaScale = arena.localScale; float arenaTilt = arena.localEulerAngles.z;
                float contact = prefab.ContactTime;
                float window = contact + Mathf.Min(BattleCinematicPlayer.ImpactReactionTime, (1f - contact) * .5f);
                var cast = player.PlaySkill(skill, caster, receiver, stage, false, skill.DealsDamage ? 20 : 0, true);
                bool started = false;
                Vector2 casterAtContact = default, receiverAtContact = default;
                float arenaPan = 0, arenaZoom = 0, arenaRot = 0, casterMove = 0, receiverMove = 0;
                try
                {
                    while (cast.MoveNext())
                    {
                        if (player.HasImpacted && player.NormalizedTime <= window)
                        {
                            if (!started) { started = true; casterAtContact = caster.rectTransform.anchoredPosition; receiverAtContact = receiver.rectTransform.anchoredPosition; }
                            arenaPan = Mathf.Max(arenaPan, Vector2.Distance(arena.anchoredPosition, arenaHome));
                            arenaZoom = Mathf.Max(arenaZoom, Mathf.Abs(arena.localScale.x - arenaScale.x));
                            arenaRot = Mathf.Max(arenaRot, Mathf.Abs(Mathf.DeltaAngle(arena.localEulerAngles.z, arenaTilt)));
                            casterMove = Mathf.Max(casterMove, Vector2.Distance(caster.rectTransform.anchoredPosition, casterAtContact));
                            receiverMove = Mathf.Max(receiverMove, Vector2.Distance(receiver.rectTransform.anchoredPosition, receiverAtContact));
                        }
                        yield return cast.Current;
                    }
                }
                finally { player.ResetPresentation(); }
                TestContext.WriteLine($"IMPACT_ISOLATION {id} arenaPan={arenaPan:F2} arenaZoom={arenaZoom:F4} arenaTilt={arenaRot:F2} casterMove={casterMove:F2} targetMove={receiverMove:F2}");
                Assert.That(started, Is.True, id + " must reach its impact.");
                Assert.That(arenaPan, Is.LessThan(.01f), id + " must not pan the shared arena at impact.");
                Assert.That(arenaZoom, Is.LessThan(.0001f), id + " must not zoom the shared arena at impact.");
                Assert.That(arenaRot, Is.LessThan(.01f), id + " must not tilt the shared arena at impact.");
                if (!multiHit) Assert.That(casterMove, Is.LessThan(.5f), id + " attacker must hold still while the target reacts.");
                Assert.That(receiverMove, Is.GreaterThan(1f), id + " target must still react to the hit.");
            }
        }
    }
}
