using System;
using System.Linq;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    public static partial class SkillPresentationPolishAuthoring
    {
        // Lightning Dash replaced Vine Lash; its illustrated layers were first tinted with the vine greens.
        private static readonly Color LightningDashShadow = new Color(.04f, .12f, .24f);
        private static readonly Color LightningDashRingEnd = new Color(.35f, .9f, 1f);
        private static readonly Color LegacyVineShadow = new Color(.07f, .19f, .085f);
        private static readonly Color LegacyVineRingEnd = new Color(.5f, .78f, .23f);

        [MenuItem("Tools/Aevareth/Skills/Repair Lightning Dash Layer Palette")]
        public static void RepairLightningDashPalette()
        {
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            const string id = "electric-lightning-dash";
            string path = PrefabPath(id);
            var owner = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(path);
            RequireIllustratedLayerBindings(owner);
            var root = PrefabUtility.LoadPrefabContents(path);
            int changed = 0;
            try
            {
                var score = root.GetComponent<BattleSkillPresentation>().AuthoredSequence;
                string[] names = IllustratedLayerNames(id);
                // Only replace the exact generated greens; a designer's palette stays intact.
                changed += Retint(score, names[0], LegacyVineShadow, LegacyVineShadow * .85f,
                    LightningDashShadow, LightningDashShadow * .85f);
                changed += Retint(score, names[2], new Color(1, .72f, .24f), LegacyVineRingEnd,
                    new Color(1, .72f, .24f), LightningDashRingEnd);
                if (changed > 0 && PrefabUtility.SaveAsPrefabAsset(root, path) == null)
                    throw new InvalidOperationException("Could not save Lightning Dash palette repair.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
            Debug.Log("AEVARETH_LIGHTNING_DASH_PALETTE_REPAIRED tracks=" + changed);
        }

        private static int Retint(SkillAuthoredSequence score, string name, Color oldFirst, Color oldLast, Color first, Color last)
        {
            var track = score.Sprites.SingleOrDefault(t => t.Image != null && t.Image.name == name);
            if (track == null) return 0;
            if (!SameTwoKeyGradient(track.ColorOverLife, oldFirst, oldLast)) return 0;
            track.ColorOverLife = Palette(first, last);
            return 1;
        }

        private static bool SameTwoKeyGradient(Gradient gradient, Color first, Color last)
        {
            if (gradient == null || gradient.colorKeys.Length != 2) return false;
            var keys = gradient.colorKeys;
            return Near(keys[0].color, first) && Near(keys[1].color, last);
        }

        private static bool Near(Color a, Color b) =>
            Mathf.Abs(a.r - b.r) < .004f && Mathf.Abs(a.g - b.g) < .004f && Mathf.Abs(a.b - b.b) < .004f;
    }
}
