using System;
using System.Linq;
using Aevareth.UI;
using UnityEngine;
using static Aevareth.Editor.CinematicAssetAuthoring;

namespace Aevareth.Editor
{
    public static partial class SkillPresentationPolishAuthoring
    {
        public const string LightningStrikeId = "electric-lightning-strike";
        private const string LightningStrikeHero = "Golden bolt descending";

        /// <summary>
        /// Gives the showcase Lightning Strike the same layered treatment as Pressure Needle:
        /// a dark contour behind the hero art, a streak accent and a contact ring/flare, then
        /// authored particle impacts and a target reaction. The original three atlas tracks,
        /// their frames and timing are retained; nothing is suppressed.
        /// Called on an unsaved prefab root by the Android cheat-test authoring.
        /// </summary>
        public static void PolishLightningStrike(GameObject root, BattleSkillPresentation owner)
        {
            var score = owner != null ? owner.AuthoredSequence : null;
            if (score == null || owner.SkillId != LightningStrikeId)
                throw new InvalidOperationException("An authored Lightning Strike presentation is required.");
            if (score.Sprites.Any(t => t.Image != null && t.Image.name.StartsWith(IllustratedLayerPrefix, StringComparison.Ordinal)) ||
                root.transform.Find("Impact contact shadow") != null)
                throw new InvalidOperationException("Lightning Strike polish is already present.");
            EnsureRetainedShapeSprites();
            var shapes = UnityEditor.AssetDatabase.LoadAllAssetsAtPath(ShapeSheet).OfType<Sprite>().ToDictionary(s => s.name);
            Sprite ring = shapes["elemental-shapes_5"], star = shapes["elemental-shapes_9"], streak = shapes["elemental-shapes_14"];
            float release = owner.ReleaseTime, contact = owner.ContactTime, recovery = owner.RecoveryTime;
            var target = SkillAuthoredSequence.Anchor.Target;
            var ivory = new Color(1, .97f, .76f); var gold = new Color(1, .76f, .16f);
            string[] names = IllustratedLayerNames(LightningStrikeId);

            // Dark amber contour keeps the pale bolt legible on bright arenas.
            var hero = score.Sprites.Single(t => t.Image.name == LightningStrikeHero);
            var contour = Track(root, names[0], hero.Frames.ToArray(), hero.Anchor, hero.Start, hero.End,
                hero.Size * 1.045f, hero.Offset + new Vector2(2, -4), hero.FramesPerSecond, hero.Loop, hero.Aim,
                CopyCurve(hero.Scale), CopyCurve(hero.Opacity));
            contour.Image.color = new Color(1, 1, 1, .42f);
            contour.ColorOverLife = Palette(new Color(.28f, .16f, .02f), new Color(.24f, .13f, .02f));
            contour.Image.transform.SetSiblingIndex(hero.Image.transform.GetSiblingIndex());

            // Vertical streak that leads the bolt down, then a ground ring and star flare at contact.
            var accent = Layer(owner, names[1], streak, target, release, contact, new Vector2(620, 70),
                new Vector2(0, 150), .55f, ivory, gold);
            accent.Rotation = Curve(0, 90, 1, 90);
            accent.ScaleX = Curve(0, .3f, .35f, 1, 1, 1.15f);
            var tail = Layer(owner, names[2], ring, target, contact, Mathf.Min(.99f, recovery + .1f),
                new Vector2(430, 150), new Vector2(0, -105), .5f, ivory, gold);
            tail.Scale = Curve(0, .22f, .3f, .8f, 1, 1.2f);
            tail.Image.transform.SetAsFirstSibling();
            var flare = Layer(owner, IllustratedLayerPrefix + "lightning-strike flare", star, target, contact,
                Mathf.Min(.99f, contact + .09f), new Vector2(270, 270), new Vector2(0, 10), .7f, ivory, gold);
            flare.Rotation = Curve(0, -14, 1, 18);
            score.Sprites = score.Sprites.Concat(new[] { contour, accent, tail, flare }).ToArray();

            AddContactParticles(root, owner, new Color(1, .84f, .2f), new Color(.06f, .045f, .01f, .70f), new Color(1, .96f, .75f, .9f),
                1.15f, new Vector2(0, -90), "Impact electric shards");
            AddDirectTargetReaction(score, contact, recovery, 25, 5, -4);
        }

        /// <summary>Shared authored contact burst (shadow, ring, flare, sparks, debris and blocked variants).</summary>
        internal static void AddContactParticles(GameObject root, BattleSkillPresentation owner, Color tint,
            Color shadowTint, Color flashTint, float size, Vector2 ground, string debrisName)
        {
            var soft = ImpactMaterial("skill-impact-soft", 0, false);
            var ringMaterial = ImpactMaterial("skill-impact-ring", 1, false);
            var shard = ImpactMaterial("skill-impact-shard", 2, false);
            var flareMaterial = ImpactMaterial("skill-impact-flare", 3, true);
            float duration = owner.Duration, contact = owner.ContactTime;
            var score = owner.AuthoredSequence;
            var shadow = ImpactBurst(root, "Impact contact shadow", soft, contact, duration, 1,
                0, 230 * size, .28f, shadowTint, 1001);
            shadow.Essential = true; shadow.Offset = ground;
            ShapeSize(shadow.System, 1.3f, .65f);
            var shock = ImpactBurst(root, "Impact pressure ring", ringMaterial, contact, duration, 1,
                0, 260 * size, .27f, tint, 1002);
            shock.Essential = true; shock.Offset = ground;
            var shockSize = shock.System.sizeOverLifetime;
            shockSize.size = new ParticleSystem.MinMaxCurve(1, Curve(0, .24f, .18f, .55f, 1, 1.4f));
            ShapeSize(shock.System, 1.35f, .7f);
            var flash = ImpactBurst(root, "Impact brief flare", flareMaterial, contact, duration, 1,
                0, 175 * size, .085f, flashTint, 1005);
            flash.Bright = true; flash.SuppressWhenBlocked = true;
            ShapeSize(flash.System, 1.8f, .38f);
            var sparks = ImpactBurst(root, "Impact radial sparks", flareMaterial, contact, duration, 12,
                330 * size, 23 * size, .26f, tint, 1004);
            sparks.Bright = true; sparks.SuppressWhenBlocked = true;
            var debris = ImpactBurst(root, debrisName, shard, contact, duration, 12,
                185 * size, 30, .46f, tint, 1003);
            debris.SuppressWhenBlocked = true; debris.Offset = ground;
            ShapeSize(debris.System, .28f, 1.5f);
            var gravity = debris.System.velocityOverLifetime;
            gravity.enabled = true; gravity.space = ParticleSystemSimulationSpace.Local;
            gravity.y = new ParticleSystem.MinMaxCurve(1, Curve(0, 0, 1, -210));
            gravity.x = new ParticleSystem.MinMaxCurve(1, Curve(0, 0, 1, 0));
            gravity.z = new ParticleSystem.MinMaxCurve(1, Curve(0, 0, 1, 0));
            var spin = debris.System.rotationOverLifetime; spin.enabled = true;
            spin.z = new ParticleSystem.MinMaxCurve(-3, 3);
            var block = ImpactBurst(root, "Impact guarded pulse", ringMaterial, contact, duration, 1,
                0, 155 * size, .30f, new Color(.56f, .77f, 1, .8f), 1004);
            block.OnlyWhenBlocked = true; block.Essential = true;
            var blockSparks = ImpactBurst(root, "Impact guard deflection", shard, contact, duration, 5,
                130, 18, .22f, new Color(.66f, .83f, 1, .7f), 1004);
            blockSparks.OnlyWhenBlocked = true;
            score.ImpactParticles = new[] { shadow, shock, flash, sparks, debris, block, blockSparks };
            score.ImpactGraph = SkillImpactGraphAuthoring.Attach(root, 48f * size);
            score.UseParticleImpacts = true;
        }

        /// <summary>A direct hit's recoil, lift and lean, timed to the contact marker.</summary>
        internal static void AddDirectTargetReaction(SkillAuthoredSequence score, float contact, float recovery,
            float recoil, float lift, float lean)
        {
            float settle = Mathf.Min(.97f, Mathf.Max(recovery, contact + .16f));
            score.AuthoredTargetReaction = true;
            score.TargetRecoil = Curve(0, 0, contact - .001f, 0, contact, recoil, contact + .035f, recoil * .8f,
                contact + .10f, -recoil * .08f, settle, 0, 1, 0);
            score.TargetLift = Curve(0, 0, contact - .001f, 0, contact, lift, contact + .045f, lift * 1.6f, settle, 0, 1, 0);
            score.TargetLean = Curve(0, 0, contact - .001f, 0, contact, lean, contact + .09f, 1.1f, settle, 0, 1, 0);
        }
    }
}
