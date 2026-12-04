using System;
using System.Collections.Generic;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>
    /// Per-skill effect sizes. Each skill has its own cast scale (sprites, meshes, trails, particles) and, for Buff, Debuff and
    /// Shield skills, its own persistent-effect scale on top of the Battle status controller baseline. Chosen from native
    /// battle captures of each skill. The scale pass writes EffectScale, and the target formation pass sizes individual tracks.
    /// </summary>
    public static class SkillEffectScaleAuthoring
    {
        private const string PrefabFolder = "Assets/_Aevareth_Monster_Realm/Prefabs/Skills/";
        internal const float GridShearFormationSize = 424f;
        internal const float UndertowFormationSize = 470f;
        internal const float GeodeEruptionFormationSize = 388f;
        internal const float GeodeEruptionFormationHeight = 159f;
        internal const float ShatterBloomFormationSize = 444f;
        internal const float TimberfallFormationSize = 366f;
        internal const float HollowCurseFormationSize = 484f;
        internal const float PermafrostSealFormationSize = 500f;

        public readonly struct Scale
        {
            public readonly float Cast, Persistent;
            public Scale(float cast, float persistent = 1f) { Cast = cast; Persistent = persistent; }
        }

        /// <summary>Skills not listed keep their authored size.</summary>
        public static readonly IReadOnlyDictionary<string, Scale> Scales = new Dictionary<string, Scale>
        {
            ["grass-root-aegis"] = new Scale(1f, .8f),
            // Already a compact overhead mark at the 180 px baseline cap; it stays at its authored size.
            ["grass-thornbind"] = new Scale(1f, 1f),
            // Sonic boom, ring and slash covered most of the opponent body at contact.
            ["air-skyfang-blitz"] = new Scale(.85f),
            ["psychic-orbitfall-breaker"] = new Scale(.85f),
            ["dark-nightraven-volley"] = new Scale(.9f),
            // A small contact glow that was easy to miss.
            ["electric-lightning-strike"] = new Scale(1.1f)
        };

        [MenuItem("Tools/Aevareth/Skills/Author Skill Effect Scales")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes(); CommerceShellBuilder.Guard(allowScopedSession: true);
            var catalog = Scales.Select(entry => (id: entry.Key, scale: entry.Value, path: PrefabFolder + entry.Key + ".prefab")).ToArray();
            foreach (var item in catalog)
                if (AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(item.path) == null)
                    throw new InvalidOperationException("Missing skill prefab " + item.path);
            foreach (var item in catalog)
            {
                var root = PrefabUtility.LoadPrefabContents(item.path);
                try
                {
                    var sequence = root.GetComponent<SkillAuthoredSequence>() ?? throw new InvalidOperationException(item.id + " has no authored sequence.");
                    sequence.EffectScale = item.scale.Cast;
                    foreach (var art in root.GetComponentsInChildren<SkillPersistentArtwork>(true)) art.EffectScale = item.scale.Persistent;
                    if (PrefabUtility.SaveAsPrefabAsset(root, item.path) == null) throw new InvalidOperationException("Could not save " + item.path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            AssetDatabase.SaveAssets();
            Debug.Log("Skill effect scales authored for " + catalog.Length + " skills.");
        }

        /// <summary>Batch entry: -executeMethod Aevareth.Editor.SkillEffectScaleAuthoring.AuthorBatch</summary>
        public static void AuthorBatch() => Author();

        public static void AuthorTargetFormationSizes()
        {
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Size target formations in a closed batch Editor with scoped test storage.");
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            AuthorFormationSize("tech-grid-shear", "Vertical grid opens", SkillAuthoredSequence.Anchor.Target, GridShearFormationSize);
            AuthorFormationSize("water-undertow-collapse", "Whirlpool draws inward", SkillAuthoredSequence.Anchor.TargetGround, UndertowFormationSize);
            AuthorFormationSize("crystal-geode-eruption", "Amethyst crown rises", SkillAuthoredSequence.Anchor.TargetGround,
                GeodeEruptionFormationSize, GeodeEruptionFormationHeight);
            AuthorFormationSize("glass-shatter-bloom", "Mirror panes converge", SkillAuthoredSequence.Anchor.Target, ShatterBloomFormationSize);
            AuthorFormationSize("wood-timberfall", "Trunk falls through the opening", SkillAuthoredSequence.Anchor.Target, TimberfallFormationSize);
            AuthorFormationSize("dark-hollow-curse", "Curse ring travels", SkillAuthoredSequence.Anchor.Target, HollowCurseFormationSize);
            AuthorFormationSize("ice-permafrost-seal", "Cracked plate forms", SkillAuthoredSequence.Anchor.Target, PermafrostSealFormationSize);
            AssetDatabase.SaveAssets();
        }

        private static void AuthorFormationSize(string id, string trackName, SkillAuthoredSequence.Anchor anchor, float referenceSize,
            float? groundAlignedHeight = null)
        {
            string path = PrefabFolder + id + ".prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var owner = root.GetComponent<BattleSkillPresentation>();
                var formation = owner?.AuthoredSequence?.Sprites.SingleOrDefault(track => track.Image != null && track.Image.name == trackName);
                if (owner == null || owner.SkillId != id || formation == null || formation.Anchor != anchor)
                    throw new InvalidOperationException("Missing target formation " + trackName + " in " + path);

                var size = Vector2.one * referenceSize;
                var image = formation.Image.rectTransform;
                var offset = formation.Offset;
                if (groundAlignedHeight.HasValue) offset.y = groundAlignedHeight.Value;
                if (formation.Size == size && image.sizeDelta == size && formation.Offset == offset) return;
                formation.Size = image.sizeDelta = size;
                formation.Offset = offset;
                if (PrefabUtility.SaveAsPrefabAsset(root, path) == null)
                    throw new InvalidOperationException("Could not save " + path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}
