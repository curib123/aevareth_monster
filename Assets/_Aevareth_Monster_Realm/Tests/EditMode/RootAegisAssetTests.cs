using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class RootAegisAssetTests
    {
        [Test]
        public void RootAegisBindsGuardPoseAndSharedGrassArtworkAcrossBothDepthLayers()
        {
            var owner = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(RootAegisAuthoring.Prefab);
            Assert.That(owner, Is.Not.Null);
            var cast = owner.AuthoredSequence;
            Assert.That(owner.Duration, Is.EqualTo(2.5f));
            Assert.That(owner.ContactTime * owner.Duration, Is.EqualTo(1.8f).Within(.001f));
            Assert.That(cast.CasterScaleY.Evaluate(.5f), Is.LessThan(1f));
            Assert.That(cast.CasterScaleY.Evaluate(1f), Is.EqualTo(1f));
            Assert.That(cast.Particles.Sum(track => track.System.main.maxParticles), Is.LessThanOrEqualTo(40));

            var status = owner.GetComponentInChildren<SkillStatusPresentation>(true);
            Assert.That(status, Is.Not.Null);
            Assert.That(status.IsShield, Is.True);
            Assert.That(status.Artwork, Is.Null);
            Assert.That(status.Energy, Is.Null);
            var orbit = status.Aura;
            Assert.That(orbit, Is.Not.Null);
            Assert.That(orbit.HasShieldOrbit, Is.True);
            Assert.That(orbit.FollowMonsterHead, Is.False);
            Assert.That(orbit.Voice, Is.Not.Null);
            Assert.That(orbit.HitCue, Is.Not.Null);
            Assert.That(orbit.ExitCue, Is.Not.Null);

            var style = orbit.FrontRibbon.Style;
            Assert.That(style, Is.Not.Null);
            Assert.That(style.Element, Is.EqualTo(MapElement.Grass));
            Assert.That(style.Master, Is.Not.Null);
            Assert.That(AssetDatabase.GetAssetPath(style.Master),
                Does.EndWith("/Art/VFX/ElementalShields/grass.png").IgnoreCase);
            Assert.That(orbit.RearRibbon.Style, Is.SameAs(style));
            Assert.That(orbit.FrontRibbon.Rear, Is.False);
            Assert.That(orbit.RearRibbon.Rear, Is.True);
            var front = orbit.FrontRibbon.GetComponent<Canvas>();
            var rear = orbit.RearRibbon.GetComponent<Canvas>();
            Assert.That(front, Is.Not.Null);
            Assert.That(rear, Is.Not.Null);
            Assert.That(front.overrideSorting && rear.overrideSorting, Is.True);
            Assert.That(front.sortingOrder, Is.GreaterThan(rear.sortingOrder));
            Assert.That(orbit.FrontRibbon.raycastTarget || orbit.RearRibbon.raycastTarget, Is.False);

            var formations = cast.Sprites.Where(track => !track.Suppressed).ToArray();
            Assert.That(formations, Is.Not.Empty);
            foreach (var formation in formations)
            {
                Assert.That(formation.Frames, Has.Length.EqualTo(1));
                Assert.That(formation.Frames[0].texture, Is.SameAs(style.Master));
                Assert.That(formation.Anchor, Is.EqualTo(SkillAuthoredSequence.Anchor.Caster));
                Assert.That(formation.Start, Is.LessThan(owner.ContactTime));
            }
            Assert.That(formations.Any(track => track.EndAtContact), Is.True);
            Assert.That(cast.AnchorCasterSpritesAboveMonster, Is.False);
            Assert.That(cast.UseParticleImpacts, Is.True);
            Assert.That(cast.ImpactParticles.All(track => !track.AboveCaster &&
                track.Anchor == SkillAuthoredSequence.Anchor.Caster), Is.True,
                "Activation splashes must follow the protected monster.");
        }

        [Test]
        public void RootAegisOrbitsSmallMediumAndLargeMonsterSilhouettesWithinArenaEdges()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(RootAegisAuthoring.Prefab);
            var instance = Object.Instantiate(prefab.gameObject);
            var target = new GameObject("Shield size fixture", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            try
            {
                var aura = instance.GetComponentInChildren<SkillStatusPresentation>(true).Aura;
                var populate = typeof(SkillShieldRibbon).GetMethod("OnPopulateMesh", BindingFlags.Instance | BindingFlags.NonPublic,
                    null, new[] { typeof(VertexHelper) }, null);
                Assert.That(populate, Is.Not.Null);
                aura.SetCounter(BattleSkills.Find("grass-root-aegis").DurationHits);
                const float leftEdge = -480f, rightEdge = 480f;
                float previousWidth = 0f;
                foreach (float height in new[] { 160f, 400f, 640f })
                {
                    var visible = new Rect(50f - height * .34f, 0f, height * .68f, height);
                    aura.FitShieldOrbit(target.GetComponent<Image>(), visible, leftEdge, rightEdge);
                    aura.RestartShieldOrbit();
                    aura.Sample(0f, false, false);
                    aura.Sample(aura.FrontRibbon.Style.GatherSeconds + .25f, false, false);
                    var nearBounds = MeshBounds(populate, aura.FrontRibbon);
                    var farBounds = MeshBounds(populate, aura.RearRibbon);
                    float torsoY = height * aura.ShieldCenterHeight;
                    Assert.That(nearBounds.min.y, Is.LessThan(torsoY));
                    Assert.That(farBounds.max.y, Is.GreaterThan(torsoY));
                    nearBounds.Encapsulate(farBounds);
                    Assert.That(nearBounds.min.x, Is.InRange(leftEdge, visible.center.x));
                    Assert.That(nearBounds.max.x, Is.InRange(visible.center.x, rightEdge));
                    Assert.That(nearBounds.size.x, Is.GreaterThan(previousWidth));
                    previousWidth = nearBounds.size.x;
                }
            }
            finally
            {
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(instance);
            }
        }

        private static Bounds MeshBounds(MethodInfo populate, SkillShieldRibbon layer)
        {
            using var vertices = new VertexHelper();
            populate.Invoke(layer, new object[] { vertices });
            Assert.That(vertices.currentVertCount, Is.EqualTo(4).Or.EqualTo(8));
            var vertex = new UIVertex();
            vertices.PopulateUIVertex(ref vertex, 0);
            var bounds = new Bounds(vertex.position, Vector3.zero);
            for (int i = 1; i < vertices.currentVertCount; i++)
            {
                vertices.PopulateUIVertex(ref vertex, i);
                bounds.Encapsulate(vertex.position);
            }
            return bounds;
        }
    }
}
