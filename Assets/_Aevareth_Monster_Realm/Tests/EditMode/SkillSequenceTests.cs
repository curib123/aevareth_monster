using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class SkillSequenceTests
    {
        [Test]
        public void SplitLeavesReachTheBodyOnTheirOwnStrikeFromEitherSide()
        {
            var saved = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(
                SkillPresentationPolishAuthoring.PrefabPath("grass-leafsplit-volley"));
            var view = Object.Instantiate(saved);
            try
            {
                var root = (RectTransform)view.transform;
                root.sizeDelta = new Vector2(1080, 1920);
                var score = view.AuthoredSequence;
                var leaves = score.Sprites.Where(t => t.Anchor == SkillAuthoredSequence.Anchor.Projectile).ToArray();
                Assert.That(leaves.Length, Is.EqualTo(3));
                foreach (bool enemy in new[] { false, true })
                {
                    Vector2 from = new Vector2(enemy ? 830 : 230, 970), to = new Vector2(enemy ? 230 : 830, 1260);
                    score.ConfigureCasterMotion(Vector2.zero, Vector2.zero, enemy);
                    for (int i = 0; i < leaves.Length; i++)
                    {
                        var leaf = leaves[i];
                        Assert.That(leaf.IndependentFlight, Is.True);
                        float beat = view.StrikeTime(i, leaves.Length);
                        Assert.That(leaf.End, Is.EqualTo(beat).Within(.0001f));
                        view.Sample(from, to, beat - .0001f, false, false);
                        Vector2 center = leaf.Image.rectTransform.anchoredPosition - root.rect.min;
                        Assert.That(Vector2.Distance(center, to), Is.LessThan(2f), leaf.Image.name);
                        if (i + 1 < leaves.Length)
                        {
                            var next = leaves[i + 1].Image.rectTransform.anchoredPosition - root.rect.min;
                            Assert.That(Vector2.Distance(next, to), Is.GreaterThan(25f), "The next leaf is still flying.");
                        }
                    }
                    view.ResetEffect();
                }
            }
            finally { Object.DestroyImmediate(view.gameObject); }
        }

        [Test]
        public void DirectsRecoverVisiblyAndRangedFlightPathsLandAtTheirBodyAnchor()
        {
            foreach (var skill in BattleSkills.All)
            {
                var owner = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(SkillPresentationPolishAuthoring.PrefabPath(skill.Id));
                var score = owner.AuthoredSequence;
                if (skill.Kind == SkillKind.Direct)
                {
                    Assert.That(score.CasterAnimatesAfterContact, Is.True, skill.Id);
                    Assert.That(score.CasterAdvance.Evaluate(1), Is.Zero.Within(.001f), skill.Id);
                    Assert.That(score.CasterOpacity.Evaluate(1), Is.EqualTo(1f).Within(.001f), skill.Id);
                }
                if (!score.Sprites.Any(t => t.Anchor == SkillAuthoredSequence.Anchor.Projectile)) continue;
                Vector2 from = new Vector2(780, 920), to = new Vector2(280, 1180);
                Assert.That(score.ProjectilePoint(from, to, owner.ReleaseTime, owner.ReleaseTime, owner.ContactTime), Is.EqualTo(from), skill.Id);
                Assert.That(score.ProjectilePoint(from, to, owner.ContactTime, owner.ReleaseTime, owner.ContactTime), Is.EqualTo(to), skill.Id);
                float progress = 0;
                for (int i = 1; i <= 24; i++)
                {
                    float next = score.ProjectileProgress.Evaluate(i / 24f);
                    Assert.That(next, Is.InRange(progress - .001f, 1.001f), skill.Id);
                    progress = next;
                }
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void NeutralSpriteChannelsPreserveUniformScaleFramesAndAuthoredTint(bool missingLegacyCurves)
        {
            WithSpriteTrack((score, track, image) =>
            {
                var authored = new Color(.4f, .6f, .8f, .5f);
                image.color = authored;
                image.preserveAspect = false;
                track.Scale = AnimationCurve.Linear(0, 1, 1, 2);
                if (missingLegacyCurves) track.Rotation = track.ScaleX = track.ScaleY = null;
                score.Sample(new Vector2(200, 800), new Vector2(800, 1200), .5f, 2, .3f, .7f, false, false);
                Assert.That(image.enabled, Is.True);
                Assert.That(image.sprite, Is.SameAs(track.Frames[1]));
                Assert.That(image.rectTransform.localScale, Is.EqualTo(Vector3.one * 1.5f));
                Assert.That(Quaternion.Angle(image.rectTransform.localRotation, Quaternion.identity), Is.LessThan(.001f));
                AssertColor(image.color, new Color(authored.r, authored.g, authored.b, authored.a * .5f));
                Assert.That(image.preserveAspect, Is.False, "Sampling preserves the authored aspect setting.");
                score.Sample(new Vector2(200, 800), new Vector2(800, 1200), 1, 2, .3f, .7f, false, false);
                Assert.That(image.enabled, Is.False, "Extra channels do not extend the track lifetime.");
                score.ResetEffect();
                AssertColor(image.color, authored);
            });
        }

        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        [TestCase(true, true)]
        public void SpriteStretchAndRotationMirrorAndReducedMotionUsesTheirInitialValues(bool reversed, bool aim)
        {
            WithSpriteTrack((score, track, image) =>
            {
                float direction = reversed ? -1 : 1;
                Vector2 from = reversed ? new Vector2(800, 1200) : new Vector2(200, 800);
                Vector2 to = reversed ? new Vector2(200, 800) : new Vector2(800, 1200);
                track.Aim = aim;
                track.Anchor = SkillAuthoredSequence.Anchor.Projectile;
                track.Scale = AnimationCurve.Linear(0, 2, 1, 2);
                track.ScaleX = AnimationCurve.Linear(0, 1, 1, 2);
                track.ScaleY = AnimationCurve.Linear(0, 1, 1, .5f);
                track.Rotation = AnimationCurve.Linear(0, 10, 1, 50);
                score.Sample(from, to, .5f, 2, .3f, .7f, false, false);
                Assert.That(Vector3.Distance(image.rectTransform.localScale, new Vector3(aim ? 3 : 3 * direction, 1.5f, 2)), Is.LessThan(.001f));
                float bearing = aim ? Mathf.Atan2(to.y - from.y, to.x - from.x) * Mathf.Rad2Deg : 0;
                Assert.That(Quaternion.Angle(image.rectTransform.localRotation,
                    Quaternion.Euler(0, 0, bearing + 30 * direction)), Is.LessThan(.1f));

                score.Sample(from, to, .75f, 2, .3f, .7f, true, true);
                Assert.That(Vector3.Distance(image.rectTransform.localScale, new Vector3(aim ? 2 : 2 * direction, 2, 2)), Is.LessThan(.001f));
                Assert.That(Quaternion.Angle(image.rectTransform.localRotation,
                    Quaternion.Euler(0, 0, bearing + 10 * direction)), Is.LessThan(.1f));
                Assert.That(image.sprite, Is.SameAs(track.Frames[1]), "Quiet motion retains the authored frame sequence.");
                Assert.That(image.color.a, Is.EqualTo(.25f * .45f).Within(.00001f));
            });
        }

        [Test] public void SpriteGradientNeverAccumulatesTintAndRestoresAuthoredColorAcrossExplicitResetAndReuse()
        {
            WithSpriteTrack((score, track, image) =>
            {
                var authored = new Color(.8f, .6f, .4f, .75f);
                image.color = authored;
                track.ColorOverLife = new Gradient();
                track.ColorOverLife.SetKeys(new[]
                {
                    new GradientColorKey(new Color(1, .5f, .25f), 0),
                    new GradientColorKey(new Color(.25f, 1, 1), 1)
                }, new[] { new GradientAlphaKey(.8f, 0), new GradientAlphaKey(.4f, 1) });
                Vector2 from = new Vector2(200, 800), to = new Vector2(800, 1200);
                Color expected = authored * track.ColorOverLife.Evaluate(.5f); expected.a *= .5f;
                for (int sample = 0; sample < 5; sample++)
                {
                    score.Sample(from, to, .5f, 2, .3f, .7f, false, false);
                    AssertColor(image.color, expected);
                }
                score.Sample(from, to, .75f, 2, .3f, .7f, false, false);
                score.Sample(from, to, .5f, 2, .3f, .7f, true, true);
                expected.a *= .45f;
                AssertColor(image.color, expected, "Scrubbing and accessibility changes resample the original tint.");
                score.ResetEffect();
                AssertColor(image.color, authored);
                Assert.That(image.enabled, Is.False);

                authored = new Color(.2f, .4f, .7f, .6f);
                image.color = authored;
                score.Sample(from, to, .5f, 2, .3f, .7f, false, false);
                expected = authored * track.ColorOverLife.Evaluate(.5f); expected.a *= .5f;
                AssertColor(image.color, expected, "A new use captures the current authored tint.");
                score.ResetEffect();
                AssertColor(image.color, authored);
                Assert.That(image.enabled, Is.False);
            });
        }

        private static void WithSpriteTrack(Action<SkillAuthoredSequence, SkillAuthoredSequence.SpriteTrack, Image> inspect)
        {
            var root = new GameObject("Sprite channels", typeof(RectTransform), typeof(SkillAuthoredSequence));
            var texture = new Texture2D(8, 8);
            var first = Sprite.Create(texture, new Rect(0, 0, 4, 8), Vector2.one * .5f);
            var second = Sprite.Create(texture, new Rect(4, 0, 4, 8), Vector2.one * .5f);
            try
            {
                ((RectTransform)root.transform).sizeDelta = new Vector2(1080, 1920);
                var image = new GameObject("Authored sprite", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                image.transform.SetParent(root.transform, false);
                var score = root.GetComponent<SkillAuthoredSequence>();
                var track = new SkillAuthoredSequence.SpriteTrack { Image = image, Frames = new[] { first, second }, FramesPerSecond = 1 };
                score.Sprites = new[] { track };
                inspect(score, track, image);
            }
            finally { Object.DestroyImmediate(root); Object.DestroyImmediate(first); Object.DestroyImmediate(second); Object.DestroyImmediate(texture); }
        }

        private static void AssertColor(Color actual, Color expected, string message = null)
        {
            Assert.That(actual.r, Is.EqualTo(expected.r).Within(.00001f), message);
            Assert.That(actual.g, Is.EqualTo(expected.g).Within(.00001f), message);
            Assert.That(actual.b, Is.EqualTo(expected.b).Within(.00001f), message);
            Assert.That(actual.a, Is.EqualTo(expected.a).Within(.00001f), message);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void AuthoredProjectileArcPinsBothEndpointsAndMirrorsWithoutChangingHeight(bool reversed)
        {
            var root = new GameObject("Trajectory", typeof(RectTransform), typeof(SkillAuthoredSequence));
            try
            {
                var score = root.GetComponent<SkillAuthoredSequence>();
                score.ProjectileArc = 80;
                // Even an artist curve whose endpoints are not exactly zero and one
                // must launch at the emission socket and meet the target at contact.
                score.ProjectileProgress = AnimationCurve.Linear(0, .1f, 1, .9f);
                Vector2 from = new Vector2(reversed ? 800 : 200, 900);
                Vector2 to = new Vector2(reversed ? 200 : 800, 900);
                Assert.That(score.ProjectilePoint(from, to, .3f, .3f, .7f), Is.EqualTo(from));
                Assert.That(score.ProjectilePoint(from, to, .7f, .3f, .7f), Is.EqualTo(to));
                Vector2 crest = score.ProjectilePoint(from, to, .5f, .3f, .7f);
                Assert.That(crest.x, Is.EqualTo(500).Within(.001f));
                Assert.That(crest.y, Is.EqualTo(980).Within(.001f));
            }
            finally { Object.DestroyImmediate(root); }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void EmissionFollowsCasterAdvanceWhileFlightKeepsItsReleaseOrigin(bool reversed)
        {
            var root = new GameObject("Moving emission", typeof(RectTransform), typeof(SkillAuthoredSequence));
            var texture = new Texture2D(8, 8);
            var sprite = Sprite.Create(texture, new Rect(0, 0, 8, 8), Vector2.one * .5f);
            try
            {
                var rect = (RectTransform)root.transform;
                rect.sizeDelta = new Vector2(1080, 1920);
                var score = root.GetComponent<SkillAuthoredSequence>();
                score.CasterAdvance = AnimationCurve.Linear(0, 0, 1, 1);
                score.CasterLift = AnimationCurve.Linear(0, 0, 1, 100);
                score.EmissionOffset = new Vector2(20, 0);
                var caster = new GameObject("Caster track", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                var flight = new GameObject("Flight track", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                caster.transform.SetParent(root.transform, false); flight.transform.SetParent(root.transform, false);
                score.Sprites = new[]
                {
                    new SkillAuthoredSequence.SpriteTrack { Image = caster, Frames = new[] { sprite }, Anchor = SkillAuthoredSequence.Anchor.Caster },
                    new SkillAuthoredSequence.SpriteTrack { Image = flight, Frames = new[] { sprite }, Anchor = SkillAuthoredSequence.Anchor.Projectile, Aim = true }
                };
                float direction = reversed ? -1 : 1;
                Vector2 from = new Vector2(reversed ? 800 : 200, 800), to = new Vector2(reversed ? 200 : 800, 1200);
                Vector2 displacement = new Vector2(200 * direction, 100);
                score.ConfigureCasterMotion(displacement, new Vector2(0, 50), reversed);
                Vector2 release = from + displacement * .4f + new Vector2(20 * direction, 40);
                foreach (float time in new[] { .2f, .6f, .7f, .9f })
                {
                    score.Sample(from, to, time, 2, .4f, .8f, false, false);
                    Vector2 emission = from + displacement * time + new Vector2(20 * direction, 100 * time);
                    Assert.That(Vector2.Distance(caster.rectTransform.anchoredPosition - rect.rect.min, emission), Is.LessThan(.001f));
                    Vector2 expectedFlight = time < .4f ? emission : Vector2.Lerp(release, to, Mathf.InverseLerp(.4f, .8f, time));
                    Assert.That(Vector2.Distance(flight.rectTransform.anchoredPosition - rect.rect.min, expectedFlight), Is.LessThan(.001f));
                    Vector2 aim = to - (time < .4f ? emission : release);
                    var expectedRotation = Quaternion.Euler(0, 0, Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg);
                    Assert.That(Quaternion.Angle(flight.rectTransform.localRotation, expectedRotation), Is.LessThan(.1f),
                        "Held and lingering projectiles keep their aim outside the flight interval.");
                }
                score.ResetEffect();
                Assert.That(caster.enabled || flight.enabled, Is.False);
                score.Sample(from, to, .6f, 2, .4f, .8f, true, true);
                Assert.That(Vector2.Distance(caster.rectTransform.anchoredPosition - rect.rect.min,
                    from + new Vector2(20 * direction, 0)), Is.LessThan(.001f), "Quiet presentation does not apply caster motion.");
            }
            finally { Object.DestroyImmediate(root); Object.DestroyImmediate(sprite); Object.DestroyImmediate(texture); }
        }

        [Test] public void ProjectileParticlesInCustomSpaceRemainBehindTheirMovingEmitterAndResetClearsThem()
        {
            var root = new GameObject("Projectile wake", typeof(RectTransform), typeof(SkillAuthoredSequence));
            try
            {
                ((RectTransform)root.transform).sizeDelta = new Vector2(1080, 1920);
                var score = root.GetComponent<SkillAuthoredSequence>();
                var emitter = new GameObject("One stationary wake particle");
                emitter.transform.SetParent(root.transform, false);
                var system = emitter.AddComponent<ParticleSystem>();
                system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = system.main;
                main.playOnAwake = false; main.loop = false; main.duration = 1;
                main.startLifetime = 10; main.startSpeed = 0; main.startSize = 1;
                main.gravityModifier = 0; main.maxParticles = 4;
                main.simulationSpace = ParticleSystemSimulationSpace.Custom;
                main.customSimulationSpace = score.transform;
                var shape = system.shape; shape.enabled = false;
                var emission = system.emission;
                emission.enabled = true; emission.rateOverTime = 0; emission.rateOverDistance = 0;
                emission.SetBursts(new[] { new ParticleSystem.Burst(0, (short)1) });
                system.useAutoRandomSeed = false; system.randomSeed = 41;
                score.Particles = new[]
                {
                    new SkillAuthoredSequence.ParticleTrack
                    { System = system, Anchor = SkillAuthoredSequence.Anchor.Projectile, Start = 0, End = 1 }
                };
                var particles = new ParticleSystem.Particle[4];
                Vector2 from = new Vector2(200, 800), to = new Vector2(800, 1200);
                score.Sample(from, to, .2f, 1, .2f, .8f, false, false);
                Assert.That(system.GetParticles(particles), Is.EqualTo(1));
                Vector3 emittedAt = main.customSimulationSpace.TransformPoint(particles[0].position);
                Assert.That(Vector3.Distance(emittedAt, emitter.transform.position), Is.LessThan(.01f));

                score.Sample(from, to, .5f, 1, .2f, .8f, false, false);
                Assert.That(system.GetParticles(particles), Is.EqualTo(1));
                Vector3 retainedAt = main.customSimulationSpace.TransformPoint(particles[0].position);
                Assert.That(Vector3.Distance(retainedAt, emittedAt), Is.LessThan(.01f),
                    "A zero-speed particle stays at its emission point in the effect root.");
                Assert.That(Vector3.Distance(emitter.transform.position, retainedAt), Is.GreaterThan(300),
                    "The projectile has advanced while its earlier wake remains behind.");
                score.ResetEffect();
                Assert.That(system.particleCount, Is.Zero);
                Assert.That(system.isStopped, Is.True);
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test] public void SimultaneousCasterAndTargetLiftKeepBothShadowsGroundedAndResetWithoutDrift()
        {
            var root = new GameObject("Two lifted monsters", typeof(RectTransform), typeof(BattleStageLayout));
            try
            {
                RectTransform Child(string name)
                {
                    var child = new GameObject(name, typeof(RectTransform));
                    child.transform.SetParent(root.transform, false);
                    return (RectTransform)child.transform;
                }
                var caster = Child("Caster").gameObject.AddComponent<Image>();
                var target = Child("Target").gameObject.AddComponent<Image>();
                var casterShadow = Child("Caster shadow"); var targetShadow = Child("Target shadow");
                var casterHalo = Child("Caster halo"); var targetHalo = Child("Target halo");
                var layout = root.GetComponent<BattleStageLayout>();
                var serialized = new SerializedObject(layout);
                serialized.FindProperty("_playerArt").objectReferenceValue = caster;
                serialized.FindProperty("_enemyArt").objectReferenceValue = target;
                serialized.FindProperty("_playerShadow").objectReferenceValue = casterShadow;
                serialized.FindProperty("_enemyShadow").objectReferenceValue = targetShadow;
                serialized.FindProperty("_playerHalo").objectReferenceValue = casterHalo;
                serialized.FindProperty("_enemyHalo").objectReferenceValue = targetHalo;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                caster.rectTransform.anchoredPosition = new Vector2(300, 920);
                target.rectTransform.anchoredPosition = new Vector2(800, 1312);
                for (int sample = 0; sample < 2; sample++)
                {
                    layout.SyncAirborneGrounding(caster, 20, target, 12);
                    Assert.That(casterShadow.anchoredPosition, Is.EqualTo(new Vector2(300, 900)));
                    Assert.That(targetShadow.anchoredPosition, Is.EqualTo(new Vector2(800, 1300)));
                    Assert.That(casterHalo.anchoredPosition, Is.EqualTo(casterShadow.anchoredPosition));
                    Assert.That(targetHalo.anchoredPosition, Is.EqualTo(targetShadow.anchoredPosition));
                    Assert.That(casterShadow.localScale.x, Is.LessThan(1));
                    Assert.That(targetShadow.localScale.x, Is.LessThan(1));
                }
                caster.rectTransform.anchoredPosition -= Vector2.up * 20;
                target.rectTransform.anchoredPosition -= Vector2.up * 12;
                layout.SyncGrounding();
                Assert.That(casterShadow.anchoredPosition, Is.EqualTo(caster.rectTransform.anchoredPosition));
                Assert.That(targetShadow.anchoredPosition, Is.EqualTo(target.rectTransform.anchoredPosition));
                Assert.That(casterShadow.localScale, Is.EqualTo(Vector3.one));
                Assert.That(targetShadow.localScale, Is.EqualTo(Vector3.one));
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test] public void EverySkillReferencesASeparateRecoveryCueAndTheLightweightRuneLibrary()
        {
            var recovery = typeof(BattleSkillPresentation).GetProperty("RecoveryCue");
            Assert.That(recovery, Is.Not.Null, "Cast recovery needs a synchronized sound phase.");
            var catalog = AssetDatabase.LoadAssetAtPath<BattleSkillPresentationCatalog>(ElementalSkillAssetBuilder.CatalogPath);
            foreach (var skill in BattleSkills.All)
            {
                var prefab = catalog.Find(skill.Id);
                var cue = recovery.GetValue(prefab) as AudioClip;
                Assert.That(cue, Is.Not.Null, skill.Id);
                Assert.That(cue, Is.Not.SameAs(prefab.Cue(2)), "Recovery must have its own tail.");
            }
            var runes = Resources.Load<ScriptableObject>("Aevareth/SkillRunes");
            Assert.That(runes, Is.Not.Null, "Training needs every new rune without rewriting active scenes.");
            Assert.That(AssetDatabase.GetDependencies(AssetDatabase.GetAssetPath(runes)).Any(p => p.EndsWith(".wav") || p.EndsWith(".prefab")),
                Is.False, "The training library must not pull battle effects/audio into Home or World Map.");
        }
        [Test] public void AuthoredPhasesAreOrderedAndRejectNonFinitePresentationStrengths()
        {
            var root = new GameObject("Sequence", typeof(RectTransform), typeof(BattleSkillPresentation));
            try
            {
                var presentation = root.GetComponent<BattleSkillPresentation>();
                presentation.ConfigureSequence(null, .1f, .4f, .7f, .85f, .5f, .1f);
                Assert.That(presentation.CanonicalTime(.4f), Is.EqualTo(.27f).Within(.0001));
                Assert.That(presentation.CanonicalTime(.7f), Is.EqualTo(.53f).Within(.0001));
                Assert.That(presentation.CanonicalTime(.69f), Is.LessThan(.53f));
                Assert.That(presentation.LocalTime(.53f), Is.EqualTo(.7f).Within(.0001));
                Assert.Throws<ArgumentOutOfRangeException>(() => presentation.ConfigureSequence(null, .1f, .4f, .3f, .8f, 1, .1f));
                Assert.Throws<ArgumentOutOfRangeException>(() => presentation.ConfigureSequence(null, .1f, .4f, .7f, .85f, float.NaN, .1f));
            }
            finally { Object.DestroyImmediate(root); }
        }
        [Test] public void ArenaEffectsAreBoundedReducedWithMotionPreferenceAndClearAfterRecoveryOrDisable()
        {
            var root = new GameObject("Anticipation", typeof(RectTransform), typeof(ArenaAnticipationGraphic));
            try
            {
                var screen = root.GetComponent<ArenaAnticipationGraphic>();
                screen.Sample(MapElement.Fire, .26f, 1f, false);
                Assert.That(screen.Opacity, Is.InRange(.1f, .18f));
                Assert.That(screen.raycastTarget, Is.False);
                screen.Sample(MapElement.Fire, .26f, 1f, true);
                Assert.That(screen.Opacity, Is.InRange(0f, .035f));
                screen.Sample(MapElement.Fire, .53f, 1f, false);
                Assert.That(screen.Opacity, Is.Zero);
                screen.Sample(MapElement.Fire, .62f, 1f, false);
                Assert.That(screen.Opacity, Is.GreaterThan(0f), "The arena reacts after contact.");
                Assert.That(screen.Opacity, Is.LessThanOrEqualTo(.18f), "The environmental response remains subdued.");
                screen.Sample(MapElement.Fire, .62f, 1f, true);
                Assert.That(screen.Opacity, Is.Zero, "Reduced motion omits the expanding rings.");
                screen.Sample(MapElement.Fire, .9f, 1f, false);
                Assert.That(screen.Opacity, Is.Zero, "The arena settles before the cast ends.");
                screen.Sample(MapElement.Fire, .26f, 1f, false);
                root.SetActive(false);
                Assert.That(screen.Opacity, Is.Zero);
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test] public void EveryElementImpactReactionStaysWithinBattleStage()
        {
            var root = new GameObject("Arena reaction", typeof(RectTransform), typeof(ArenaAnticipationGraphic));
            var mesh = new Mesh();
            try
            {
                var rect = (RectTransform)root.transform;
                rect.sizeDelta = new Vector2(1080, 1920);
                var effect = root.GetComponent<ArenaAnticipationGraphic>();
                var populate = typeof(ArenaAnticipationGraphic).GetMethod("OnPopulateMesh", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic,
                    null, new[] { typeof(VertexHelper) }, null);
                foreach (MapElement element in Elements.All)
                {
                    effect.Sample(element, .7f, .18f, false);
                    using (var vertices = new VertexHelper())
                    {
                        populate.Invoke(effect, new object[] { vertices });
                        Assert.That(vertices.currentVertCount, Is.InRange(1, 192), element.ToString());
                        vertices.FillMesh(mesh);
                    }
                    foreach (Vector3 vertex in mesh.vertices)
                    {
                        Vector2 logical = (Vector2)vertex - rect.rect.min;
                        Assert.That(logical.x, Is.InRange(30f, 1050f), element.ToString());
                        Assert.That(logical.y, Is.InRange(830f, 1600f), element.ToString());
                    }
                }
            }
            finally { Object.DestroyImmediate(mesh); Object.DestroyImmediate(root); }
        }
    }
}
