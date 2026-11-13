using NUnit.Framework;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class MonsterEnergyVfxTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        [Test]
        public void SavedReusableEnergyRigUsesShaderGraphAndBoundParticles()
        {
            const string root = "Assets/_Aevareth_Monster_Realm/";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(root + "Prefabs/Skills/MonsterEnergyVfx.prefab");
            Assert.That(prefab, Is.Not.Null, "Monster energy must be an authored, reusable prefab.");
            Assert.That(prefab.GetComponentsInChildren<SpriteRenderer>(true).Length, Is.EqualTo(2));
            var particles = prefab.GetComponentInChildren<ParticleSystem>(true);
            Assert.That(particles, Is.Not.Null);
            Assert.That(particles.main.maxParticles, Is.LessThanOrEqualTo(32));
            foreach (var renderer in prefab.GetComponentsInChildren<SpriteRenderer>(true))
            {
                Assert.That(renderer.sharedMaterial, Is.Not.Null);
                Assert.That(AssetDatabase.GetAssetPath(renderer.sharedMaterial.shader), Does.EndWith(".shadergraph"));
                Assert.That(ShaderUtil.ShaderHasError(renderer.sharedMaterial.shader), Is.False);
            }
        }

        [Test]
        public void CatalogCoversEveryUsableItemAndActiveSupportWithBoundedDistinctDesigns()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<MonsterEnergyCatalog>(Root + "Data/Adventure/Skills/MonsterEnergyStyles.asset");
            Assert.That(catalog, Is.Not.Null);
            var ids = CommerceCatalog.Load().Items.Where(i => i.Effect != ItemEffect.Capture).Select(i => i.Id)
                .Concat(BattleSkills.All.Where(SkillStatusPresentation.Supports).Select(s => s.Id)).ToArray();
            foreach (string id in ids)
            {
                var style = catalog.Find(id);
                Assert.That(style, Is.Not.Null, id);
                Assert.That(style.Duration, Is.InRange(.65f, 1.6f), id);
                Assert.That(style.ActivationParticles, Is.InRange(1, 20), id);
                Assert.That(style.ParticleMaterial, Is.Not.Null, id);
            }
            Assert.That(catalog.Styles.Select(s => s.Id).Distinct().Count(), Is.EqualTo(catalog.Styles.Length));
            Assert.That(ids.Select(id => JsonUtility.ToJson(catalog.Find(id)).Replace(id, "")).Distinct().Count(), Is.EqualTo(ids.Length));
        }

        [Test]
        public void RigFollowsFacingScaleAndOpacityWithoutChangingSourceAndTemporaryEffectsEnd()
        {
            var holder = new GameObject("Energy test", typeof(RectTransform), typeof(Canvas));
            var actor = new GameObject("Actor", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(BattleMonsterVisual));
            actor.transform.SetParent(holder.transform, false);
            var image = actor.GetComponent<Image>();
            image.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "Art/VFX/Cinematic/Textures/Circle.png");
            image.rectTransform.sizeDelta = new Vector2(200, 360);
            var source = new GameObject("Canonical Sprite", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
            source.transform.SetParent(actor.transform, false);
            var visual = actor.GetComponent<BattleMonsterVisual>(); visual.ConfigureRenderer(source);
            var prefab = AssetDatabase.LoadAssetAtPath<MonsterEnergyVfx>(Root + "Prefabs/Skills/MonsterEnergyVfx.prefab");
            var rig = Object.Instantiate(prefab, holder.transform);
            try
            {
                var originalMaterial = source.sharedMaterial;
                rig.Bind(image, ItemIds.VitalDraught, false); rig.SampleAge(.4f, false, false);
                Assert.That(rig.Opacity, Is.GreaterThan(.9f));
                visual.SetFacing(true); actor.transform.localScale = new Vector3(.7f, 1.2f, 1);
                actor.transform.localPosition = new Vector3(45, 70, 0); visual.Synchronize(); rig.SampleAge(.45f, false, false);
                Assert.That(rig.Rim.flipX, Is.True);
                Assert.That(Vector3.Distance(rig.transform.position, source.transform.position), Is.LessThan(.001f));
                Assert.That(Vector3.Distance(rig.transform.lossyScale, source.transform.lossyScale), Is.LessThan(.001f));
                Assert.That(source.sharedMaterial, Is.SameAs(originalMaterial));
                Assert.That(source.sprite, Is.SameAs(image.sprite));
                rig.SampleAge(rig.Duration + .1f, false, false);
                Assert.That(rig.Finished, Is.True); Assert.That(rig.Rim.enabled || rig.Aura.enabled, Is.False);
                Assert.That(rig.Particles.particleCount, Is.Zero);

                rig.Bind(image, "grass-root-aegis", true); rig.SampleAge(10000, false, false);
                Assert.That(rig.Finished, Is.False, "A persistent status has no independent duration timer.");
                Assert.That(rig.Rim.enabled, Is.True);
                rig.SampleAge(10001, true, true); Assert.That(rig.Particles.particleCount, Is.Zero);
                image.color = new Color(1, 1, 1, 0); visual.Synchronize(); rig.SampleAge(10002, false, false);
                Assert.That(rig.Opacity, Is.Zero); Assert.That(rig.Rim.enabled || rig.Aura.enabled, Is.False);
            }
            finally { Object.DestroyImmediate(holder); }
        }
    }
}
