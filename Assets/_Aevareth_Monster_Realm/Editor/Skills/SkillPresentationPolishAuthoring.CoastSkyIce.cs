using System.Linq;
using Aevareth.UI;
using UnityEngine;
using static Aevareth.Editor.CinematicAssetAuthoring;

namespace Aevareth.Editor
{
    public static partial class SkillPresentationPolishAuthoring
    {
        // These are local adjustments to existing tracks observed in production battles.
        public static bool RefineCoastSkyIceRelease(BattleSkillPresentation view)
        {
            var score = view.AuthoredSequence;
            switch (view.SkillId)
            {
                case "air-swiftwing-rush":
                case "grass-bramblequake-stomp":
                case "grass-rootfist-barrage":
                case "water-tidal-hammerfin":
                case "water-torrent-combo":
                    // These held drawings already meet the rear opponent. On the reverse
                    // turn their leading tips have to descend into the foreground silhouette.
                    var (name, farReach, turns) = view.SkillId switch
                    {
                        "air-swiftwing-rush" => ("Low sweep afterimages", new Vector2(.32f, .18f), true),
                        "grass-bramblequake-stomp" => ("Heavy double bound", new Vector2(.33f, .12f), true),
                        "grass-rootfist-barrage" => ("Bounding approach", new Vector2(.38f, .96f), false),
                        "water-tidal-hammerfin" => ("Surfing approach", new Vector2(.37f, .32f), true),
                        _ => ("Surfing approach", new Vector2(.44f, .21f), true)
                    };
                    var leadingEdge = score.Sprites.Single(t => t.Image.name == name);
                    leadingEdge.EnemyMeleeReach = farReach;
                    leadingEdge.TurnMeleeDownstage = turns;
                    return true;

                case "grass-rootbind-crush":
                    // Emerge under the receiver after the low burrow clears the caster.
                    var ridge = score.Sprites.Single(t => t.Image.name == "Racing dirt ridge");
                    ridge.MeleeReach = new Vector2(.36f, .78f);
                    return true;

                case "ice-frostbite-fang":
                    // Carry the upper tooth from the near paw into the lower chest.
                    var jaws = score.Sprites.Single(t => t.Image.name == "Frost footprint lunge");
                    jaws.MeleeReach = new Vector2(.22f, .43f);
                    jaws.EnemyMeleeReach = new Vector2(.28f, .88f);
                    return true;

                case "air-skyfang-blitz":
                    // Carry the fang out of the airborne funnel. The original dive-kick regains
                    // opacity as the wind reaches the target, then recovers on its existing path.
                    var fang = score.Sprites.Single(t => t.Image.name == "Fang dive trail");
                    fang.Anchor = SkillAuthoredSequence.Anchor.Projectile;
                    fang.End = view.ContactTime;
                    fang.Offset = new Vector2(-36, 14);
                    fang.Travel = new Vector2(-31, 14);
                    fang.Rotation = Curve(0, 15, .64f, 7, 1, 0);
                    fang.Opacity = Curve(0, 0, .15f, .90f, .73f, 1, .94f, .77f, 1, .34f);
                    score.CasterOpacity = Curve(0, 1, .32f, 1, .37f, 0, .59f, 0,
                        .635f, .22f, .685f, 1, 1, 1);
                    return true;

                case "ice-permafrost-seal":
                    // Keep the receiver's face readable through the ice plate as its fractures set.
                    var plate = score.Sprites.Single(t => t.Image.name == "Cracked plate forms");
                    plate.Opacity = Curve(0, 0, .20f, .63f, .6f, .56f, .85f, .54f, 1, .37f);
                    return true;

                default:
                    return false;
            }
        }
    }
}
