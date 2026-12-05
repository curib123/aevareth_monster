using NUnit.Framework;
using System.Linq;
using System.Reflection;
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
        public void CatalogCoversEveryUsableItemAndShieldEnergyRig()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<MonsterEnergyCatalog>(Root + "Data/Adventure/Skills/MonsterEnergyStyles.asset");
            Assert.That(catalog, Is.Not.Null);
            var shields = BattleSkills.All.Where(skill => skill.Kind == SkillKind.Shield)
                .Where(skill => AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(Root + "Prefabs/Skills/" + skill.Id + ".prefab")
                    .GetComponentInChildren<SkillStatusPresentation>(true).Energy != null).ToArray();
            var ids = CommerceCatalog.Load().Items.Where(i => i.Effect != ItemEffect.Capture && !i.IsFieldOnly).Select(i => i.Id)
                .Concat(shields.Select(s => s.Id)).ToArray();
            foreach (string id in ids)
            {
                var style = catalog.Find(id);
                Assert.That(style, Is.Not.Null, id);
                Assert.That(style.Duration, Is.InRange(.65f, 1.6f), id);
                Assert.That(style.ActivationParticles, Is.InRange(1, 20), id);
                Assert.That(style.ParticleMaterial, Is.Not.Null, id);
            }
            foreach (var skill in shields)
            {
                if (skill.Id is "grass-root-aegis" or "grass-thornbind") continue;
                var style = catalog.Find(skill.Id);
                Assert.That(style.Aura, Is.InRange(.04f, .2f), skill.Id + " persistent perimeter");
                Assert.That(style.AmbientRate, Is.InRange(.5f, 2f), skill.Id + " persistent motes");
                Assert.That(style.ActivationParticles, Is.InRange(1, 5), skill.Id + " activation budget");
            }
            Assert.That(catalog.Styles.Select(s => s.Id).Distinct().Count(), Is.EqualTo(catalog.Styles.Length));
            Assert.That(ids.Select(id => JsonUtility.ToJson(catalog.Find(id)).Replace(id, "")).Distinct().Count(), Is.EqualTo(ids.Length));
        }

        [Test]
        public void ActiveSupportTemplatesAndFallbackOwnEnergyOrLayeredAuraBindings()
        {
            var paths = BattleSkills.All.Where(SkillStatusPresentation.Supports).Select(s => Root + "Prefabs/Skills/" + s.Id + ".prefab")
                .Append(Root + "Resources/Aevareth/UI/SkillStatusFallback.prefab");
            foreach (string path in paths)
            {
                var status = AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentInChildren<SkillStatusPresentation>(true);
                Assert.That(status, Is.Not.Null, path);
                Assert.That(status.GetComponentInChildren<MonsterEnergyVfx>(true) != null || status.Aura?.HasShieldOrbit == true, Is.True, path);
            }
        }

        [Test]
        public void ItemShieldCoexistsWithAnAttackPassiveWithoutAnimatingTheBuff()
        {
            var root = new GameObject("Status energy fixture", typeof(RectTransform), typeof(Canvas), typeof(SkillStatusController));
            var player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "Data/Adventure/Monsters/sparkit.asset"));
            player.Passive = PassiveKind.None;
            var enemy = ScriptableObject.CreateInstance<MonsterDefinition>(); enemy.Id = "enemy"; enemy.Passive = PassiveKind.None;
            try
            {
                Image Art(string name)
                {
                    var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(BattleMonsterVisual));
                    go.transform.SetParent(root.transform, false);
                    var image = go.GetComponent<Image>(); image.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "Art/VFX/Cinematic/Textures/Circle.png");
                    image.rectTransform.sizeDelta = new Vector2(200, 300);
                    var sprite = new GameObject("Canonical", typeof(SpriteRenderer)); sprite.transform.SetParent(go.transform, false);
                    go.GetComponent<BattleMonsterVisual>().ConfigureRenderer(sprite.GetComponent<SpriteRenderer>()); return image;
                }
                var view = root.GetComponent<SkillStatusController>();
                view.Configure(AssetDatabase.LoadAssetAtPath<BattleSkillPresentationCatalog>(Root + "Data/Adventure/Skills/ElementalSkillPresentations.asset"), Art("Player"), Art("Enemy"));
                var skills = new[] { BattleSkills.Find("electric-tidecall-arc") };
                player.SkillProgression = new[] { skills[0].Id };
                player.SkillUnlockLevels = new[] { 1 };
                player.Attack = 20;
                enemy.SkillProgression = new[] { "grass-leaf-dart" }; enemy.Attack = 1;
                var battle = new BattleState(player, enemy, false, 1, 100, 100, null, new MonsterStats(100000, 20, 10, 0), skills,
                    enemyStats: new MonsterStats(100000, 1, 100, 0), enemyEquipment: new[] { BattleSkills.Find("grass-leaf-dart") });
                view.Synchronize(battle); Assert.That(battle.TryUseSkill(0), Is.True);
                view.PresentActivation(battle, skills[0], false);
                var buff = view.Find(false, StatusKind.Empower);
                Assert.That(buff, Is.Not.Null);
                Assert.That(buff.Energy, Is.Null);
                var item = CommerceCatalog.Load().FindItem(ItemIds.AegisTonic);
                var use = typeof(BattleState).GetMethod("TryUseItem", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(ItemDefinition), typeof(int) }, null);
                Assert.That((bool)use.Invoke(battle, new object[] { item, 0 }), Is.True);
                Assert.That(view.Find(false, StatusKind.Empower), Is.SameAs(buff), "Atomic state must not reveal the item before its activation.");
                view.PresentItemActivation(battle, item, 0);
                Assert.That(view.Find(false, StatusKind.Empower), Is.SameAs(buff));
                var shield = view.Find(false, StatusKind.None);
                Assert.That(shield.Energy.StyleId, Is.EqualTo(item.Id));
                Assert.That(shield.RemainingTurns, Is.EqualTo(battle.StatusAfterPlayerAction(false).ShieldTurns));
                view.Synchronize(battle);
                Assert.That(view.Find(false, StatusKind.None).Energy.StyleId, Is.EqualTo(item.Id));
                Assert.That(view.Find(false, StatusKind.None).RemainingTurns, Is.EqualTo(battle.PlayerShieldTurns));
                view.Sample(10000, false, false); Assert.That(view.ActiveCount, Is.EqualTo(2));
                for (int i = 0; i < 3; i++) { battle.Attack(false); view.Synchronize(battle); }
                Assert.That(view.Find(false, StatusKind.None), Is.Null);
                view.Clear(); Assert.That(root.GetComponentsInChildren<MonsterEnergyVfx>(true).All(v => !v.Rim.enabled && v.Particles.particleCount == 0), Is.True);
            }
            finally { Object.DestroyImmediate(root); Object.DestroyImmediate(player); Object.DestroyImmediate(enemy); }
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
                rig.SampleAge(rig.Duration - .2f, false, false);
                Assert.That(rig.Particles.particleCount, Is.GreaterThan(0), "Existing motes must fade naturally through the tail.");
                var particleProperties = new MaterialPropertyBlock();
                rig.Particles.GetComponent<ParticleSystemRenderer>().GetPropertyBlock(particleProperties);
                Assert.That(particleProperties.GetFloat("_Opacity"), Is.EqualTo(rig.Opacity).Within(.001f));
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
