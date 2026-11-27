using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEngine;
using static Aevareth.Editor.CinematicAssetAuthoring;

namespace Aevareth.Editor
{
    public static partial class SkillPresentationPolishAuthoring
    {
        // All values are absolute so an explicit repeat pass reproduces the same Inspector score.
        internal static bool ApplyWorldContrast(BattleSkillPresentation view, BattleSkill skill)
        {
            var score = view.AuthoredSequence;
            SkillAuthoredSequence.SpriteTrack Reach(string drawing, float x, float y)
            {
                var track = score.Sprites.Single(t => t.Anchor == SkillAuthoredSequence.Anchor.Caster &&
                    t.Image != null && t.Image.name == drawing);
                track.MeleeReach = new Vector2(x, y);
                return track;
            }
            switch (skill.Id)
            {
                case "fire-kiln-heart":
                    score.SelfFeedbackInset = .055f;
                    var furnace = view.GetComponentInChildren<SkillPersistentArtwork>(true).Loops.Single();
                    furnace.IdleScale = .34f;
                    furnace.IdleHeadOffsetX = -1.30f;
                    furnace.Opacity = .70f;
                    furnace.Bob = .6f;
                    // Settle the transparent lower margin of the four furnace cels onto the crown.
                    furnace.Image.rectTransform.pivot = new Vector2(.5f, .76f);
                    break;
                case "fire-emberfist-flurry":
                    Reach("Low flame dash", .29f, .84f);
                    break;
                case "fire-pyreclaw-swipe":
                    Reach("Low flame dash", .22f, .54f);
                    break;
                case "electric-voltpunch-chain":
                    var punch = Reach("Zigzag strobe approach", .20f, .40f);
                    punch.EnemyMeleeReach = new Vector2(.28f, .58f);
                    punch.TurnMeleeDownstage = true;
                    break;
                case "electric-voltstride-knee":
                    Reach("Zigzag strobe strides", .25f, .61f);
                    break;
                case "light-radiant-lance-charge":
                    Reach("Lance of light streak", .27f, .82f);
                    break;
                case "dark-moonclaw-rend":
                    // Carry the last crouching wolf cel to the near shoulder before trading silhouettes.
                    var leap = Reach("Shadow wolf leaps", .39f, .88f);
                    leap.Opacity = Curve(0, 1, .93f, 1, 1, 0);
                    break;
                case "dark-wraithstep-slash":
                    var wraith = Reach("Smoke vanish streak", 0, 0);
                    wraith.EnemyMeleeReach = new Vector2(.53f, .72f);
                    wraith.TurnMeleeDownstage = true;
                    break;
                case "dark-hexfang-bite":
                    var bite = Reach("Shadow flank slide", 0, 0);
                    bite.EnemyMeleeReach = new Vector2(.49f, .75f);
                    bite.TurnMeleeDownstage = true;
                    break;
                case "dark-nightclaw-triple":
                    var claw = Reach("Vanish and flank", 0, 0);
                    claw.EnemyMeleeReach = new Vector2(.48f, .77f);
                    claw.TurnMeleeDownstage = true;
                    break;
                case "electric-lightning-dash":
                    var wake = score.Sprites.Single(t => t.Image != null && t.Image.name == "Electric dash wake");
                    // The four release drawings already point forward. The previous 160-degree spin
                    // turned the last arrow back toward the attacker just before its contact.
                    // Follow the actual screen diagonal. Mirroring the near-side pitch alone
                    // would send the far fighter's arrow upward above the foreground target.
                    wake.Aim = true;
                    wake.Rotation = Curve(0, -5, .55f, 2, 1, 0);
                    wake.Travel = new Vector2(16, 0);
                    wake.MeleeReach = new Vector2(.42f, .57f);
                    wake.End = view.ContactTime;
                    wake.EndAtContact = true;
                    wake.Opacity = Curve(0, .12f, .18f, .67f, .74f, .86f, 1, .81f);
                    var ring = score.Meshes.Single(t => t.Renderer != null && t.Renderer.name == "Perspective contact shock ring");
                    ring.Size = new Vector2(218, 53);
                    ring.Start = view.ContactTime;
                    ring.End = view.ContactTime + .29f / view.Duration;
                    ring.Scale = Curve(0, .36f, .51f, .86f, 1, 1.04f);
                    ring.Tint = new Color(.41f, .74f, .82f, .42f);
                    break;
                case "light-sanctum-aegis":
                    // On the sunlit shelf the wire cage is pale. Bronze facets below the white
                    // cage sustain its outline while keeping the sky visible through the centre.
                    SetContactInk(score.ImpactParticles[1].System, new Color(.47f, .27f, .18f),
                        new Color(.73f, .47f, .23f), .94f);
                    SetContactInk(score.ImpactParticles[3].System, new Color(.94f, .73f, .43f),
                        new Color(.49f, .31f, .25f), .84f);
                    break;
                case "light-dawnward-purge":
                    // Gold at the tip and an amethyst undertone tie the rising light to the stag's antlers.
                    SetContactInk(score.ImpactParticles[1].System, new Color(.53f, .36f, .44f),
                        new Color(.76f, .49f, .24f), .96f);
                    SetContactInk(score.ImpactParticles[3].System, new Color(.97f, .75f, .45f),
                        new Color(.51f, .38f, .48f), .87f);
                    break;
                case "light-prism-lance-salvo":
                    // Meet the incoming lances at the near shoulder. Separate the violet cut
                    // and amber point from the prismatic wing behind them.
                    score.ImpactParticles[1].Offset = new Vector2(-77, 5);
                    score.ImpactParticles[2].Offset = new Vector2(-63, 5);
                    score.ImpactParticles[4].Offset = new Vector2(-58, 8);
                    SetContactInk(score.ImpactParticles[1].System, new Color(.52f, .38f, .63f),
                        new Color(.83f, .60f, .35f), .98f);
                    SetContactInk(score.ImpactParticles[4].System, new Color(.90f, .70f, .42f),
                        new Color(.49f, .39f, .61f), .93f);
                    break;
                case "fire-flarecaster-salvo":
                    // Scatter hot flecks back toward the incoming embers and off the flame-covered
                    // flank. A darker copper fault keeps the successive hits distinguishable.
                    score.ImpactParticles[1].Offset = new Vector2(-76, -6);
                    score.ImpactParticles[2].Offset = new Vector2(-64, -6);
                    score.ImpactParticles[4].Offset = new Vector2(-68, -6);
                    Fan(score.ImpactParticles[4].System, 141, 81, 72, .34f);
                    SetContactInk(score.ImpactParticles[1].System, new Color(.66f, .32f, .20f),
                        new Color(.44f, .19f, .17f), .97f);
                    SetContactInk(score.ImpactParticles[4].System, new Color(1f, .83f, .50f),
                        new Color(.84f, .34f, .17f), .96f);
                    break;
                default:
                    return false;
            }
            return true;
        }

        private static void SetContactInk(ParticleSystem system, Color front, Color tail, float opacity)
        {
            var tint = system.colorOverLifetime;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(front, 0), new GradientColorKey(tail, .71f) },
                new[] { new GradientAlphaKey(opacity, 0), new GradientAlphaKey(opacity * .91f, .44f), new GradientAlphaKey(0, 1) });
            tint.color = gradient;
        }
    }
}
