using Aevareth.Adventure;
using Aevareth.UI;
using UnityEngine;

namespace Aevareth.Editor
{
    public static partial class SkillPresentationPolishAuthoring
    {
        internal static bool RefineDirectReach(BattleSkillPresentation owner, BattleSkill skill)
        {
            if (skill.Id == "psychic-orbitfall-breaker")
            {
                // The caster is still a ghost during the rush. Let the solid leading ellipse
                // hand off directly to the impact instead of losing both silhouettes for a frame.
                var orbit = owner.AuthoredSequence.Sprites[1];
                orbit.End = owner.ContactTime;
                orbit.EndAtContact = true;
                orbit.FramesPerSecond = orbit.Frames.Length / ((orbit.End - orbit.Start) * owner.Duration);
                orbit.Opacity = CinematicAssetAuthoring.Curve(0, 0, .12f, 1, .86f, 1, 1, .80f);
                orbit.TurnMeleeDownstage = true;
                return true;
            }
            if (skill.Id is "poison-venom-rupture" or "poison-nettle-lash" or "psychic-foresight-palm"
                or "terra-fault-shoulder" or "mythic-foldstep-press")
            {
                var strike = owner.AuthoredSequence.Sprites[1];
                // The two painted thorns point up from the far monster's snout. Swing each
                // thorn toward the lower lane. The open palm ring only needs translation.
                strike.TurnMeleeDownstage = skill.Element == MapElement.Poison || skill.Id == "mythic-foldstep-press";
                strike.EnemyMeleeReach = skill.Id switch
                {
                    "poison-venom-rupture" => new Vector2(.30f, .26f),
                    "poison-nettle-lash" => new Vector2(.32f, .20f),
                    "terra-fault-shoulder" => new Vector2(.36f, .74f),
                    "mythic-foldstep-press" => new Vector2(.32f, .28f),
                    _ => new Vector2(.46f, .91f)
                };
                return true;
            }
            // The keel skims a shallow diagonal. Both descending blades need greater vertical
            // reach so their low tips meet the near flank before the separate impact begins.
            var reach = skill.Id switch
            {
                "dragonic-keel-drive" => new Vector2(.28f, .64f),
                "dragonic-regal-piledive" => new Vector2(.42f, .98f),
                "mythic-lastfold-descent" => new Vector2(.43f, .88f),
                "terra-mesa-overturn" => new Vector2(.31f, .52f),
                "psychic-echo-palm-series" => new Vector2(.25f, .45f),
                _ => Vector2.zero
            };
            if (reach == Vector2.zero) return false;
            var front = owner.AuthoredSequence.Sprites[1];
            front.MeleeReach = reach;
            return true;
        }

        internal static bool RefineRemainingWorldContrast(BattleSkillPresentation owner, BattleSkill skill)
        {
            var layers = owner.AuthoredSequence.ImpactParticles;
            switch (skill.Id)
            {
                case "poison-toxin-gland-surge":
                    // The sap keeps its apple-green highlights while two burgundy veins rise out of
                    // the dark gland petals. Separate vesicles from the thin lines on the swamp floor.
                    SetContactInk(layers[1].System, new Color(.76f, .36f, .66f), new Color(.32f, .14f, .41f), .96f);
                    SetContactInk(layers[3].System, new Color(.87f, .92f, .37f), new Color(.48f, .69f, .20f), .94f);
                    Fan(layers[3].System, 78, 110, 55, .28f);
                    break;
                case "psychic-lucid-focus":
                    // The seal closes horizontally like the iris in the release drawing. Ink the
                    // eyelid in violet and keep the orbiting satellites pale against violet bodies.
                    FixedAngle(layers[1].System, 0);
                    SetContactInk(layers[1].System, new Color(.39f, .22f, .59f), new Color(.57f, .32f, .62f), .97f);
                    SetContactInk(layers[3].System, new Color(.98f, .76f, .91f), new Color(.56f, .40f, .81f), .91f);
                    break;
                case "psychic-prism-mind-ward":
                    // An indigo facet turns across the white prism over the bright lavender horizon.
                    FixedAngle(layers[1].System, 30);
                    SetContactInk(layers[1].System, new Color(.46f, .32f, .70f), new Color(.66f, .41f, .71f), .92f);
                    SetContactInk(layers[3].System, new Color(.78f, .79f, .98f), new Color(.47f, .40f, .74f), .88f);
                    break;
                case "mythic-selvedge-shelter":
                    // Place a deep weft under the rose warp. The opening of the shelter and the
                    // caster's antlers stay clear against the silver-green meadow.
                    FixedAngle(layers[1].System, 11);
                    SetContactInk(layers[1].System, new Color(.23f, .47f, .46f), new Color(.32f, .27f, .41f), .94f);
                    SetContactInk(layers[3].System, new Color(.95f, .62f, .71f), new Color(.49f, .38f, .58f), .92f);
                    break;
                case "mythic-lastfold-descent":
                    // Carry the teal underside of the last fold to the receiver's near shoulder,
                    // where the pink fairy's body otherwise swallows a rose crease.
                    layers[1].Offset = new Vector2(-62, 7);
                    layers[2].Offset = new Vector2(-50, 6);
                    layers[4].Offset = new Vector2(-42, -6);
                    Fan(layers[4].System, -49, 86, 70, .36f);
                    SetContactInk(layers[1].System, new Color(.24f, .52f, .52f), new Color(.44f, .29f, .43f), .98f);
                    SetContactInk(layers[4].System, new Color(.94f, .69f, .71f), new Color(.39f, .62f, .60f), .94f);
                    break;
                default:
                    return false;
            }
            return true;
        }
    }
}
