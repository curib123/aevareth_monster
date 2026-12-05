using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class SkillParticleImpactTests
    {
        private static string[] ActiveSkills => BattleSkills.All.Select(skill => skill.Id).ToArray();

        [TestCaseSource(nameof(ActiveSkills))]
        public void SavedContactUsesElementalSurfacesAndBoundedNativeParticles(string id)
        {
            var owner = Load(id);
            var score = owner.AuthoredSequence;
            Assert.That(score.UseParticleImpacts, Is.True, id);
            if (score.ShowContactGlints)
            {
                Assert.That(score.ImpactGraph, Is.Not.Null);
                Assert.That(AssetDatabase.GetAssetPath(score.ImpactGraph.Effect.visualEffectAsset), Is.EqualTo(SkillImpactGraphAuthoring.GraphPath));
            }
            var skill = BattleSkills.Find(id);
            bool shield = skill.Kind == SkillKind.Shield;
            bool grounded = id is "wood-heartwood-cadence" or "glass-clearvault-ward" or "electric-thunderhead-verdict"
                or "air-hurricane-eye" or "air-spirewind-tornado" or "fire-molten-fault" or "water-breakwater-tsunami"
                or "ice-iceberg-rise" or "ice-whitecrag-avalanche" or "ice-needlestorm-rain" or "mythic-meteor-crown"
                or "water-undertow-collapse";
            var anchor = grounded ? SkillAuthoredSequence.Anchor.TargetGround :
                shield ? SkillAuthoredSequence.Anchor.Caster : SkillAuthoredSequence.Anchor.Target;
            Assert.That(score.ImpactParticles.Length, Is.GreaterThanOrEqualTo(4));
            Assert.That(score.ImpactParticles.Any(t => t.Essential), Is.True, "Quiet contact remains readable with reduced motion.");
            Assert.That(score.ImpactParticles.Any(t => t.Bright), Is.True);
            if (skill.DealsDamage || skill.Kind == SkillKind.Debuff)
                Assert.That(score.ImpactParticles.Any(t => t.OnlyWhenBlocked && t.Essential), Is.True);
            Assert.That(score.Particles.Concat(score.ImpactParticles).Sum(t => t.System.main.maxParticles), Is.LessThanOrEqualTo(160));
            Assert.That(score.ImpactParticles.Count(t => AssetDatabase.GetAssetPath(t.System.GetComponent<ParticleSystemRenderer>()
                .sharedMaterial.shader) == SkillImpactSurfaces.VaporGraph), Is.EqualTo(1));
            foreach (var track in score.ImpactParticles)
            {
                Assert.That(track.System, Is.Not.Null);
                Assert.That(track.Impact, Is.True);
                Assert.That(track.Suppressed, Is.False);
                Assert.That(track.AboveCaster, Is.False, id);
                Assert.That(track.Anchor, Is.EqualTo(anchor), id);
                if (shield) Assert.That(track.Offset.y, Is.EqualTo(-35f), id);
                Assert.That(track.Start, Is.EqualTo(owner.ContactTime).Within(.0001f));
                Assert.That(track.End, Is.GreaterThan(track.Start).And.LessThanOrEqualTo(1));
                Assert.That(track.System.main.playOnAwake, Is.False);
                Assert.That(track.System.main.loop, Is.False);
                Assert.That(track.System.main.maxParticles, Is.InRange(1, 48));
                var renderer = track.System.GetComponent<ParticleSystemRenderer>();
                Assert.That(renderer, Is.Not.Null);
                Assert.That(renderer.sharedMaterial, Is.Not.Null);
                Assert.That(renderer.sharedMaterial.shader, Is.Not.Null);
                Assert.That(AssetDatabase.GetAssetPath(renderer.sharedMaterial.shader),
                    Is.EqualTo(SkillImpactSurfaces.MarkGraph).Or.EqualTo(SkillImpactSurfaces.VaporGraph));
                Assert.That(track.System.textureSheetAnimation.enabled, Is.False);
            }
        }

        [Test]
        public void AShieldedNonDamagingDebuffShowsOnlyItsQuietGuard()
        {
            var instance = Object.Instantiate(Load("fire-smoke-screen-hex"));
            try
            {
                var score = instance.AuthoredSequence;
                score.Sample(Vector2.zero, new Vector2(120, 200), instance.ContactTime, instance.Duration,
                    instance.ReleaseTime, instance.ContactTime, true, true, true);
                Assert.That(score.ImpactParticles.Where(t => t.System.particleCount != 0)
                    .Select(t => t.System.name), Is.EquivalentTo(new[] { "Guard contact" }));
            }
            finally { Object.DestroyImmediate(instance.gameObject); }
        }

        [Test]
        public void RepeatingParticleImpactAuthoringPreservesSavedInspectorTuningAndAssetMetadata()
        {
            var prefabs = ActiveSkills.Select(SkillPresentationPolishAuthoring.PrefabPath);
            string materialDir = Path.GetDirectoryName(AssetDatabase.GetAssetPath(Load("grass-leaf-dart").AuthoredSequence
                .ImpactParticles[0].System.GetComponent<ParticleSystemRenderer>().sharedMaterial));
            var materials = Directory.GetFiles(materialDir, "*.mat");
            Assert.That(materials.Length, Is.GreaterThanOrEqualTo(13));
            string[] paths = prefabs.Concat(materials).Append(SkillImpactGraphAuthoring.GraphPath)
                .SelectMany(path => new[] { path, path + ".meta" }).ToArray();
            string Hash(string path)
            {
                using var stream = File.OpenRead(path);
                using var hash = System.Security.Cryptography.SHA256.Create();
                return System.Convert.ToBase64String(hash.ComputeHash(stream));
            }
            var before = paths.ToDictionary(path => path, Hash);
            SkillPresentationPolishAuthoring.AuthorParticleImpacts();
            foreach (string path in paths)
                Assert.That(Hash(path), Is.EqualTo(before[path]), "An explicit rerun must preserve Inspector and graph edits: " + path);
        }

        [Test]
        public void EachAcceptedStrikeRestartsContactAndARejectedStrikeProducesNoNewPulse()
        {
            var instance = Object.Instantiate(Load("fire-emberfist-flurry"));
            try
            {
                var score = instance.AuthoredSequence;
                Assert.That(score.StrikeMarkers.Length, Is.EqualTo(4));
                ((RectTransform)instance.transform).sizeDelta = new Vector2(1080, 1920);
                var crest = score.ImpactParticles.First(t => t.Bright && t.System.main.maxParticles == 1);
                float Age()
                {
                    var particles = Particles(crest.System);
                    return particles.Length == 0 ? float.PositiveInfinity : particles[0].startLifetime - particles[0].remainingLifetime;
                }
                void Hit(int marker, int accepted, bool blocked)
                {
                    score.LastResolvedStrike = accepted;
                    score.Sample(Vector2.zero, new Vector2(360, 400), score.StrikeMarkers[marker], instance.Duration,
                        instance.ReleaseTime, instance.ContactTime, false, false, blocked);
                }
                Hit(0, 0, false);
                Assert.That(Age(), Is.LessThan(.003f));
                float firstScale = crest.System.transform.localScale.x;
                Hit(1, 1, true);
                Assert.That(crest.System.particleCount, Is.Zero);
                Assert.That(score.ImpactParticles.Where(t => t.OnlyWhenBlocked).Sum(t => t.System.particleCount), Is.Positive);
                Hit(2, 2, false);
                Assert.That(Age(), Is.LessThan(.003f), "The third hit starts a fresh attack crest after the shield breaks.");
                Hit(3, 2, false);
                Assert.That(Age(), Is.GreaterThan(.01f), "An early knockout cannot emit a fourth crest.");
                Hit(3, 3, false);
                Assert.That(Age(), Is.LessThan(.003f));
                Assert.That(crest.System.transform.localScale.x, Is.GreaterThan(firstScale));
            }
            finally { Object.DestroyImmediate(instance.gameObject); }
        }

        [TestCaseSource(typeof(SkillPresentationPolishAuthoring), nameof(SkillPresentationPolishAuthoring.SkillIds))]
        public void ContactParticlesHaveExactOnsetStableHoldAndDeterministicPoolReuse(string id)
        {
            var instance = Object.Instantiate(Load(id));
            try
            {
                var root = (RectTransform)instance.transform;
                root.sizeDelta = new Vector2(1080, 1920);
                var score = instance.AuthoredSequence;
                Vector2 from = new Vector2(300, 850), to = new Vector2(800, 1300);
                void Sample(float time, bool reduced = false, bool flash = false, bool blocked = false) =>
                    score.Sample(from, to, time, instance.Duration, instance.ReleaseTime, instance.ContactTime, reduced, flash, blocked);
                Sample(instance.ContactTime - .0001f);
                Assert.That(score.ImpactParticles.Sum(t => t.System.particleCount), Is.Zero, id + " anticipates without hitting early.");
                Sample(instance.ContactTime);
                Assert.That(score.ImpactParticles.Where(t => !t.OnlyWhenBlocked).Sum(t => t.System.particleCount), Is.GreaterThan(0),
                    id + " must show contact during the frozen first hit frame.");
                Assert.That(score.Sprites.Where(t => t.Suppressed || t.EndAtContact).All(t => !t.Image.enabled), Is.True);
                float contact = instance.ContactTime + .04f / instance.Duration;
                Sample(contact);
                var snapshot = score.ImpactParticles.Select(t => Particles(t.System)).ToArray();
                Sample(contact);
                AssertSnapshot(score, snapshot, "Contact hold cannot advance the simulation.");
                score.ResetEffect();
                Assert.That(score.Particles.Concat(score.ImpactParticles).Sum(t => t.System.particleCount), Is.Zero);
                Sample(instance.ContactTime - .0001f);
                Sample(instance.ContactTime);
                Sample(contact);
                AssertSnapshot(score, snapshot, "Reusing a pooled cast must restart the same authored burst.");
                Sample(1);
                Assert.That(score.ImpactParticles.Sum(t => t.System.particleCount), Is.Zero, "No lingering particles after recovery.");
            }
            finally { Object.DestroyImmediate(instance.gameObject); }
        }

        [TestCaseSource(typeof(SkillPresentationPolishAuthoring), nameof(SkillPresentationPolishAuthoring.SkillIds))]
        public void ReducedAndBlockedImpactsKeepQuietContactWithoutDamageDebris(string id)
        {
            var instance = Object.Instantiate(Load(id));
            try
            {
                ((RectTransform)instance.transform).sizeDelta = new Vector2(1080, 1920);
                var score = instance.AuthoredSequence;
                foreach (bool blocked in new[] { false, true })
                {
                    score.ResetEffect();
                    score.Sample(new Vector2(300, 850), new Vector2(800, 1300), instance.ContactTime + .025f / instance.Duration,
                        instance.Duration, instance.ReleaseTime, instance.ContactTime, true, true, blocked);
                    var quiet = score.ImpactParticles.Where(t => t.Essential && !t.Bright &&
                        (!t.OnlyWhenBlocked || blocked) && (!t.SuppressWhenBlocked || !blocked));
                    Assert.That(quiet.Sum(t => t.System.particleCount), Is.GreaterThan(0), id + " quiet contact must remain visible.");
                    foreach (var track in score.ImpactParticles)
                        if (!track.Essential || track.Bright || (track.OnlyWhenBlocked && !blocked) || (track.SuppressWhenBlocked && blocked))
                            Assert.That(track.System.particleCount, Is.Zero, track.System.name);
                }
                score.ResetEffect();
                score.Sample(new Vector2(300, 850), new Vector2(800, 1300), instance.ContactTime + .025f / instance.Duration,
                    instance.Duration, instance.ReleaseTime, instance.ContactTime, false, false, true);
                Assert.That(score.ImpactParticles.Where(t => t.OnlyWhenBlocked).Sum(t => t.System.particleCount), Is.GreaterThan(0));
                Assert.That(score.ImpactParticles.Where(t => t.SuppressWhenBlocked).Sum(t => t.System.particleCount), Is.Zero);
            }
            finally { Object.DestroyImmediate(instance.gameObject); }
        }

        [TestCase("grass-leaf-dart")]
        [TestCase("water-pressure-needle")]
        public void ContactAnchorsMirrorAtBothPortraitSizes(string id)
        {
            var instance = Object.Instantiate(Load(id));
            try
            {
                var root = (RectTransform)instance.transform;
                var score = instance.AuthoredSequence;
                foreach (Vector2 size in new[] { new Vector2(1080, 1920), new Vector2(720, 1600) })
                foreach (bool enemy in new[] { false, true })
                {
                    root.sizeDelta = size;
                    score.ResetEffect();
                    score.ConfigureCasterMotion(Vector2.zero, Vector2.zero, enemy);
                    Vector2 from = enemy ? new Vector2(800, 1300) : new Vector2(300, 850);
                    Vector2 to = enemy ? new Vector2(300, 850) : new Vector2(800, 1300);
                    score.Sample(from, to, instance.ContactTime + .02f / instance.Duration, instance.Duration,
                        instance.ReleaseTime, instance.ContactTime, false, false);
                    foreach (var track in score.ImpactParticles.Where(t => t.Anchor == SkillAuthoredSequence.Anchor.Target && !t.OnlyWhenBlocked))
                    {
                        Vector2 point = to + new Vector2(track.Offset.x * (enemy ? -1 : 1), track.Offset.y);
                        Vector2 expected = root.rect.min + Vector2.Scale(point / new Vector2(1080, 1920), root.rect.size);
                        Assert.That(Vector2.Distance(track.System.transform.localPosition, expected), Is.LessThan(.001f),
                            id + "/" + track.System.name + " must contact the target in either portrait layout.");
                    }
                }
            }
            finally { Object.DestroyImmediate(instance.gameObject); }
        }

        private static BattleSkillPresentation Load(string id)
        {
            var owner = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(SkillPresentationPolishAuthoring.PrefabPath(id));
            Assert.That(owner, Is.Not.Null, id);
            Assert.That(owner.AuthoredSequence, Is.Not.Null, id);
            return owner;
        }

        private static ParticleSystem.Particle[] Particles(ParticleSystem system)
        {
            var particles = new ParticleSystem.Particle[system.particleCount];
            system.GetParticles(particles);
            return particles;
        }

        private static void AssertSnapshot(SkillAuthoredSequence score, ParticleSystem.Particle[][] expected, string message)
        {
            for (int track = 0; track < score.ImpactParticles.Length; track++)
            {
                var actual = Particles(score.ImpactParticles[track].System);
                Assert.That(actual.Length, Is.EqualTo(expected[track].Length), message);
                for (int i = 0; i < actual.Length; i++)
                {
                    Assert.That(Vector3.Distance(actual[i].position, expected[track][i].position), Is.LessThan(.001f), message);
                    Assert.That(actual[i].remainingLifetime, Is.EqualTo(expected[track][i].remainingLifetime).Within(.0001f), message);
                    Assert.That(actual[i].randomSeed, Is.EqualTo(expected[track][i].randomSeed), message);
                }
            }
        }
    }
}
