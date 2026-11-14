using System;
using System.Collections.Generic;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Aevareth.Editor
{
    /// <summary>Explicit additive authoring; never invoked by import, startup, or Play Mode.</summary>
    public static partial class MonsterEnergyAuthoring
    {
        public const string Root = "Assets/_Aevareth_Monster_Realm/";
        public const string PrefabPath = Root + "Prefabs/Skills/MonsterEnergyVfx.prefab";
        public const string CatalogPath = Root + "Data/Adventure/Skills/MonsterEnergyStyles.asset";

        [MenuItem("Tools/Aevareth/Skills/Author Monster Energy Foundation")]
        public static void AuthorFoundation()
        {
            RequireCleanBatch();
            var shader = EnsureGraph();
            const string materialPath = Root + "Art/VFX/Cinematic/Materials/MonsterEnergy.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null)
            {
                material = new Material(shader) { name = "Monster Energy (shared sprite rim and aura)" };
                AssetDatabase.CreateAsset(material, materialPath);
            }
            var catalog = EnsureCatalog();
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null)
            {
                var root = new GameObject("Monster Energy VFX", typeof(MonsterEnergyVfx));
                root.layer = 5;
                try
                {
                    var rig = root.GetComponent<MonsterEnergyVfx>(); rig.Catalog = catalog;
                    rig.Sizing = MonsterStageSizing.Load();
                    rig.Rim = SpriteChild(root, "Sprite silhouette rim", material);
                    rig.Aura = SpriteChild(root, "Animated energy perimeter", material);
                    rig.Aura.sprite = CinematicVfxFoundationAuthoring.Sprite("Circle");
                    if (rig.Aura.sprite == null) throw new InvalidOperationException("Existing cinematic circle sprite is required.");
                    rig.Particles = ParticleChild(root);
                    rig.Stop();
                    if (PrefabUtility.SaveAsPrefabAsset(root, PrefabPath) == null) throw new InvalidOperationException("Could not save energy rig.");
                }
                finally { UnityEngine.Object.DestroyImmediate(root); }
            }
            AssetDatabase.SaveAssets();
            Debug.Log("MONSTER_ENERGY_FOUNDATION_AUTHORED: reusable rig, Shader Graph, existing particle shader, Inspector style catalog.");
        }

        private static void RequireCleanBatch()
        {
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (PrefabStageUtility.GetCurrentPrefabStage() != null) throw new InvalidOperationException("Close Prefab Mode first.");
        }

        [MenuItem("Tools/Aevareth/Skills/Tune Initial Monster Energy Contrast")]
        public static void TuneInitialContrast()
        {
            RequireCleanBatch();
            var catalog = AssetDatabase.LoadAssetAtPath<MonsterEnergyCatalog>(CatalogPath);
            if (catalog == null) throw new InvalidOperationException("Author the foundation first.");
            foreach (var style in catalog.Styles)
            {
                if (!Mathf.Approximately(style.Rim, .65f) || !Mathf.Approximately(style.Aura, .45f)) continue;
                style.Rim = .85f; style.Aura = .7f;
            }
            EditorUtility.SetDirty(catalog); AssetDatabase.SaveAssets();
        }

        private static MonsterEnergyCatalog EnsureCatalog()
        {
            var existing = AssetDatabase.LoadAssetAtPath<MonsterEnergyCatalog>(CatalogPath);
            if (existing != null) return existing; // Saved palettes and timing belong to the designer.
            var catalog = ScriptableObject.CreateInstance<MonsterEnergyCatalog>();
            var styles = new List<MonsterEnergyCatalog.Style>();
            styles.Add(Style("grass-grove-focus", MonsterEnergyPattern.Bloom, new Color(.3f, .95f, .48f), new Color(1, .93f, .45f), .28f, .9f, 10, 4));
            styles.Add(Style("grass-thornbind", MonsterEnergyPattern.Thorns, new Color(.64f, .34f, .83f), new Color(.68f, .95f, .24f), .2f, .65f, 8, 3));
            styles.Add(Style("grass-root-aegis", MonsterEnergyPattern.Barrier, new Color(.76f, .59f, .23f), new Color(.53f, 1, .63f), .32f, .6f, 12, 3));
            var items = CommerceCatalog.Load();
            if (items == null || !items.IsValid) throw new InvalidOperationException("The saved commerce catalog is required.");
            int index = 0;
            foreach (var item in items.Items)
            {
                if (item.Effect == ItemEffect.Capture) continue; // Elemental Prism presentation is already authored.
                MonsterEnergyPattern pattern;
                Color primary, secondary;
                switch (item.Effect)
                {
                    case ItemEffect.Heal: pattern = MonsterEnergyPattern.Bloom; primary = new Color(.25f, 1, .65f); secondary = new Color(.94f, 1, .66f); break;
                    case ItemEffect.Empower: pattern = MonsterEnergyPattern.Cinders; primary = new Color(1, .4f, .12f); secondary = new Color(1, .86f, .28f); break;
                    case ItemEffect.Weaken: pattern = MonsterEnergyPattern.Thorns; primary = new Color(.72f, .32f, .82f); secondary = new Color(.95f, .35f, .58f); break;
                    case ItemEffect.Revive: pattern = MonsterEnergyPattern.Revival; primary = new Color(1, .73f, .3f); secondary = new Color(1, .98f, .82f); break;
                    case ItemEffect.RestoreSkills: pattern = MonsterEnergyPattern.Renewal; primary = new Color(.3f, .67f, 1); secondary = new Color(.84f, .57f, 1); break;
                    case ItemEffect.Cleanse: pattern = MonsterEnergyPattern.Purify; primary = new Color(.54f, 1, .92f); secondary = new Color(1, .98f, .85f); break;
                    case ItemEffect.Shield: pattern = MonsterEnergyPattern.Barrier; primary = new Color(.23f, .74f, 1); secondary = new Color(.88f, .94f, 1); break;
                    default: throw new InvalidOperationException("Author an energy design for " + item.Id);
                }
                float tier = item.DurationTurns > 3 ? 1 : item.Percent / 100f;
                var style = Style(item.Id, pattern, Color.Lerp(primary, secondary, tier * .18f), secondary,
                    .18f + tier * .12f, .8f + tier * .3f, 7 + Mathf.RoundToInt(tier * 7), 3);
                style.Hold = .2f + tier * .14f; style.Fade = .38f + tier * .12f;
                style.Phase = (index++ * .73f) % 6.28f;
                styles.Add(style);
            }
            // Resumed saves intentionally contain status counters, not presentation IDs. These are visual fallbacks only.
            string[] fallbacks = { "Shield", "Empower", "Guard", "Focus", "Weaken", "Poison", "Sunder" };
            foreach (string fallback in fallbacks)
            {
                var source = styles.Find(s => s.Id == (fallback == "Shield" || fallback == "Guard" ? "aegis-tonic" :
                    fallback == "Weaken" || fallback == "Poison" || fallback == "Sunder" ? "weakening-vial" :
                    fallback == "Focus" ? "skill-renewal-tonic" : "empower-tonic"));
                var copy = JsonUtility.FromJson<MonsterEnergyCatalog.Style>(JsonUtility.ToJson(source));
                copy.Id = "status-" + fallback; copy.ParticleMaterial = source.ParticleMaterial; styles.Add(copy);
            }
            catalog.Styles = styles.ToArray(); AssetDatabase.CreateAsset(catalog, CatalogPath); return catalog;
        }

        /// <summary>
        /// Narrow, additive: appends a designed style for each active support skill that has none, leaving every saved style
        /// untouched. Venomglass Dart (Poison debuff) joined the supports after the catalog was first authored, so its bound
        /// rig found no style and drew nothing. Its palette is sampled from its own atlas: acid green over dark violet.
        /// </summary>
        [MenuItem("Tools/Aevareth/Skills/Add Missing Support Energy Styles")]
        public static void AddMissingSupportStyles()
        {
            RequireCleanBatch();
            var catalog = AssetDatabase.LoadAssetAtPath<MonsterEnergyCatalog>(CatalogPath);
            if (catalog == null) throw new InvalidOperationException("Author the foundation first.");
            var styles = new List<MonsterEnergyCatalog.Style>(catalog.Styles);
            int added = 0;
            foreach (var skill in BattleSkills.All.Where(SkillStatusPresentation.Supports))
            {
                if (catalog.Find(skill.Id) != null) continue;
                MonsterEnergyCatalog.Style style;
                switch (skill.Id)
                {
                    case "poison-venomglass-dart":
                        // Rising spores that creep slowly (Bloom pattern), unlike Thornbind's falling violet thorns.
                        style = Style(skill.Id, MonsterEnergyPattern.Bloom, new Color(.55f, .86f, .16f), new Color(.45f, .22f, .66f), .26f, .55f, 9, 4);
                        style.Hold = .3f; style.Fade = .42f; style.Phase = 2.4f; style.ParticleRise = .18f;
                        break;
                    default: throw new InvalidOperationException("Design an energy style for " + skill.Id);
                }
                styles.Add(style); added++;
            }
            if (added == 0) { Debug.Log("MONSTER_ENERGY_SUPPORT_STYLES: none missing."); return; }
            catalog.Styles = styles.ToArray();
            EditorUtility.SetDirty(catalog); AssetDatabase.SaveAssets();
            Debug.Log("MONSTER_ENERGY_SUPPORT_STYLES_ADDED: " + added);
        }

        private static MonsterEnergyCatalog.Style Style(string id, MonsterEnergyPattern pattern, Color primary, Color secondary,
            float buildup, float speed, int particles, float ambient)
        {
            int shape = pattern == MonsterEnergyPattern.Thorns || pattern == MonsterEnergyPattern.Barrier ? 2 :
                pattern == MonsterEnergyPattern.Renewal || pattern == MonsterEnergyPattern.Revival ? 3 : 0;
            string path = Root + "Art/VFX/Cinematic/Materials/MonsterEnergyParticle" + shape + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                var shader = Shader.Find("Aevareth/Skill Impact Particles");
                if (shader == null) throw new InvalidOperationException("Existing procedural particle shader is required.");
                material = new Material(shader) { name = "Monster energy particles " + shape };
                material.SetFloat("_Shape", shape); material.SetFloat("_DstBlend", 10); AssetDatabase.CreateAsset(material, path);
            }
            return new MonsterEnergyCatalog.Style { Id = id, Pattern = pattern, Primary = primary, Secondary = secondary,
                Rim = .85f, Aura = .7f,
                Buildup = buildup, Speed = speed, ActivationParticles = particles, AmbientRate = ambient, ParticleMaterial = material,
                ParticleRise = pattern == MonsterEnergyPattern.Thorns ? -.24f : pattern == MonsterEnergyPattern.Revival ? .6f : .3f,
                ParticleStretch = pattern == MonsterEnergyPattern.Thorns ? new Vector2(.55f, 1.7f) :
                    pattern == MonsterEnergyPattern.Revival ? new Vector2(.6f, 2.2f) : Vector2.one };
        }

        private static SpriteRenderer SpriteChild(GameObject root, string name, Material material)
        {
            var child = new GameObject(name, typeof(SpriteRenderer)); child.layer = root.layer; child.transform.SetParent(root.transform, false);
            var renderer = child.GetComponent<SpriteRenderer>(); renderer.sharedMaterial = material; renderer.enabled = false;
            renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off; renderer.reflectionProbeUsage = ReflectionProbeUsage.Off; return renderer;
        }

        private static ParticleSystem ParticleChild(GameObject root)
        {
            var child = new GameObject("Pooled magical motes", typeof(ParticleSystem)); child.layer = root.layer; child.transform.SetParent(root.transform, false);
            var system = child.GetComponent<ParticleSystem>(); system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main; main.playOnAwake = false; main.loop = true; main.duration = 2;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.5f, .85f); main.startSpeed = new ParticleSystem.MinMaxCurve(.06f, .16f);
            main.startSize3D = true; main.startSize = .045f; main.maxParticles = 28;
            main.useUnscaledTime = true; main.simulationSpace = ParticleSystemSimulationSpace.Local; main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var shape = system.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = .46f; shape.radiusThickness = .12f;
            var emission = system.emission; emission.enabled = true; emission.rateOverTime = 4;
            var velocity = system.velocityOverLifetime; velocity.enabled = true; velocity.space = ParticleSystemSimulationSpace.Local;
            velocity.x = 0; velocity.y = .3f; velocity.z = 0;
            var colors = system.colorOverLifetime; colors.enabled = true;
            var gradient = new Gradient(); gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(.65f, .16f), new GradientAlphaKey(.35f, .55f), new GradientAlphaKey(0, 1) });
            colors.color = gradient;
            var size = system.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1,
                new AnimationCurve(new Keyframe(0, .25f), new Keyframe(.2f, 1), new Keyframe(1, 0)));
            var renderer = system.GetComponent<ParticleSystemRenderer>(); renderer.alignment = ParticleSystemRenderSpace.View;
            renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
            system.useAutoRandomSeed = false; system.randomSeed = 137; return system;
        }
    }
}
