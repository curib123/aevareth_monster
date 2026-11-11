using System;
using System.Collections.Generic;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>
    /// Per-skill effect sizes. Each skill has its own cast scale (sprites, meshes, trails, particles) and, for Buff, Debuff and
    /// Shield skills, its own persistent-effect scale on top of the Battle status controller baseline. Chosen from native
    /// battle captures of each skill; every skill not listed keeps its authored size (1). Explicit, additive and idempotent: only
    /// the two EffectScale fields are written, so artwork, timing, positions and GUIDs are untouched.
    /// </summary>
    public static class SkillEffectScaleAuthoring
    {
        private const string PrefabFolder = "Assets/_Aevareth_Monster_Realm/Prefabs/Skills/";

        public readonly struct Scale
        {
            public readonly float Cast, Persistent;
            public Scale(float cast, float persistent = 1f) { Cast = cast; Persistent = persistent; }
        }

        /// <summary>Skills not listed keep their authored size.</summary>
        public static readonly IReadOnlyDictionary<string, Scale> Scales = new Dictionary<string, Scale>
        {
            // The three crowns spread across the screen and floated high above the head: compact, tight to the monster.
            ["grass-grove-focus"] = new Scale(.8f, .5f),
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
    }
}
