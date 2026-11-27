using System;
using System.Collections.Generic;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;
using Pattern = Aevareth.UI.MonsterEnergyPattern;

namespace Aevareth.Editor
{
    public static partial class MonsterEnergyAuthoring
    {
        [MenuItem("Tools/Aevareth/Skills/Author Missing Persistent Support Energy")]
        public static void AuthorMissingSupportEnergy()
        {
            RequireCleanBatch();
            var catalog = AssetDatabase.LoadAssetAtPath<MonsterEnergyCatalog>(CatalogPath);
            if (catalog == null) throw new InvalidOperationException("Author the monster energy foundation first.");
            int added = AppendMissingSupportStyles(catalog);
            if (added > 0)
            {
                EditorUtility.SetDirty(catalog);
                AssetDatabase.SaveAssetIfDirty(catalog);
            }
            Debug.Log($"Added {added} persistent skill styles to the existing monster energy catalog.");
        }

        private static int AppendMissingSupportStyles(MonsterEnergyCatalog catalog)
        {
            var styles = new List<MonsterEnergyCatalog.Style>(catalog.Styles);
            foreach (var skill in BattleSkills.All)
            {
                if (!SkillStatusPresentation.Supports(skill) || catalog.Find(skill.Id) != null) continue;
                styles.Add(SupportStyle(skill));
            }
            int added = styles.Count - catalog.Styles.Length;
            if (added > 0) catalog.Styles = styles.ToArray();
            return added;
        }

        private static MonsterEnergyCatalog.Style SupportStyle(BattleSkill skill)
        {
            // Swatches follow the opaque edge and the returning highlight in the cast drawing.
            // Persistent silhouettes carry much less energy than a consumable's one-shot flare.
            var (pattern, shadow, highlight, speed, rise, aspect, count) = skill.Id switch
            {
                "grass-grovebark-bulwark" => (Pattern.Barrier, 0x78603F, 0xBAC67A, .49f, .10f, .71f, 3),
                "water-restoring-current" => (Pattern.Bloom, 0x438D96, 0xB6E8C8, .77f, .25f, .76f, 4),
                "water-mirrorpool-shield" => (Pattern.Renewal, 0x4B859A, 0xC7ECE2, .58f, .08f, 1.19f, 3),
                "fire-kiln-heart" => (Pattern.Cinders, 0xCB713E, 0xFFD18A, .86f, .39f, .64f, 4),
                "fire-ember-mantle" => (Pattern.Barrier, 0xAB583D, 0xF1BA6A, .65f, .27f, .72f, 3),
                "fire-smoke-screen-hex" => (Pattern.Thorns, 0x816679, 0xC99271, .61f, .12f, 1.12f, 3),
                "air-eagle-eye" => (Pattern.Renewal, 0x637D96, 0xDFE9BF, .80f, .25f, .45f, 3),
                "air-vortex-snare" => (Pattern.Thorns, 0x5D8292, 0xC1D5CE, .89f, -.17f, .54f, 4),
                "air-zephyr-shell" => (Pattern.Bloom, 0x7FA2A4, 0xDFEDD5, .70f, .33f, .51f, 3),
                "electric-capacitor-hum" => (Pattern.Cinders, 0xAA8742, 0xEDE0A0, 1.02f, .17f, .46f, 4),
                "electric-static-interference" => (Pattern.Thorns, 0x88719D, 0xCFD68A, 1.10f, -.14f, .47f, 4),
                "electric-faraday-lattice" => (Pattern.Barrier, 0x887256, 0xEBCC79, .84f, .12f, .62f, 3),
                "ice-crystal-poise" => (Pattern.Renewal, 0x668FA8, 0xD9E9F2, .54f, .17f, .61f, 3),
                "ice-glacial-bastion" => (Pattern.Barrier, 0x6D8DA8, 0xCADFE3, .43f, -.11f, .72f, 3),
                "ice-permafrost-seal" => (Pattern.Thorns, 0x687DA3, 0xAAD9DD, .51f, -.25f, .54f, 4),
                "light-blinding-glare" => (Pattern.Purify, 0xAF8C55, 0xF6E5B2, .91f, .21f, .48f, 3),
                "light-dawnward-purge" => (Pattern.Revival, 0xA97C72, 0xF3DA9B, .76f, .32f, .62f, 4),
                "light-sanctum-aegis" => (Pattern.Barrier, 0xAB8552, 0xEDDFAD, .55f, .09f, .76f, 3),
                "dark-nightfall-pact" => (Pattern.Renewal, 0x755781, 0xC390BE, .69f, .15f, .82f, 4),
                "dark-umbral-veil" => (Pattern.Thorns, 0x5B536E, 0xAA91BC, .48f, -.11f, .68f, 3),
                "poison-venomglass-dart" => (Pattern.Thorns, 0x71557C, 0xB9CE73, .71f, -.19f, .73f, 3),
                "poison-toxin-gland-surge" => (Pattern.Bloom, 0x92536F, 0xCEDE73, .83f, .27f, 1.04f, 4),
                "poison-thornshell-ward" => (Pattern.Barrier, 0x645768, 0xA6BD6D, .53f, .13f, .56f, 3),
                "psychic-lucid-focus" => (Pattern.Renewal, 0x73548B, 0xDBACDB, .72f, .12f, 1.10f, 3),
                "psychic-prism-mind-ward" => (Pattern.Barrier, 0x7E68A4, 0xDCCCE8, .61f, .16f, .74f, 3),
                "psychic-thought-siphon" => (Pattern.Renewal, 0x805384, 0xCD95C8, .88f, -.22f, .66f, 4),
                "terra-silt-burden" => (Pattern.Thorns, 0x846649, 0xC4A176, .44f, -.32f, 1.22f, 3),
                "terra-strata-lock" => (Pattern.Barrier, 0x91704C, 0xD4B482, .41f, -.10f, 1.38f, 3),
                "dragonic-crest-forfeit" => (Pattern.Thorns, 0x477467, 0xBBB375, .64f, -.23f, .79f, 4),
                "dragonic-overlap-coat" => (Pattern.Barrier, 0x4A7868, 0xC9BB7E, .57f, -.08f, .89f, 3),
                "mythic-loosened-legend" => (Pattern.Renewal, 0xAA758C, 0x82BDB3, .74f, -.18f, .53f, 3),
                "mythic-selvedge-shelter" => (Pattern.Barrier, 0x507E78, 0xD69CB1, .52f, .13f, .50f, 3),
                _ => throw new InvalidOperationException("Author a persistent energy style for " + skill.Id)
            };
            var style = Style(skill.Id, pattern, Swatch(shadow), Swatch(highlight),
                .16f + .08f / speed, speed, count, .7f + speed * .58f);
            style.Rim = skill.Kind == SkillKind.Shield ? .42f : .36f;
            style.Aura = skill.Kind == SkillKind.Shield ? .13f : .09f;
            style.ParticleRise = rise;
            style.ParticleStretch = new Vector2(aspect, 1.3f / aspect);
            style.Phase = speed * 4.1f;
            return style;
        }

        private static Color Swatch(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
    }
}
