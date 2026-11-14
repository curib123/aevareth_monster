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
    /// <summary>Orbitfall Breaker (Psychic, direct, 5 uses): rules, registration, choreography, artwork and audio quality.</summary>
    public sealed class OrbitfallBreakerAssetTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private static BattleSkillPresentation Presentation() =>
            AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(OrbitfallBreakerAuthoring.Prefab);

        [Test]
        public void IsAPsychicDirectStrikeWithFiveUsesAndNoEnergyCost()
        {
            var skill = BattleSkills.Find(OrbitfallBreakerAuthoring.Id);
            Assert.That(skill, Is.Not.Null);
            Assert.That(skill.DisplayName, Is.EqualTo("Orbitfall Breaker"));
            Assert.That(skill.Element, Is.EqualTo(MapElement.Psychic));
            Assert.That(skill.Kind, Is.EqualTo(SkillKind.Direct));
            Assert.That(skill.Type, Is.EqualTo(SkillType.Attack));
            Assert.That(skill.PowerPercent, Is.EqualTo(200));
            Assert.That(skill.MaxUses, Is.EqualTo(5));
            Assert.That(skill.EnergyCost, Is.Zero);
            Assert.That(skill.Status, Is.EqualTo(StatusKind.None), "The three strikes are visual; one hit resolves.");
            Assert.That(skill.Behavior, Is.EqualTo(SkillBehavior.Shatter), "Its five uses buy a distinct role: breaking shields.");
            // Venom Rupture and promoted pipeline skills keep the uses of the prototype they were promoted from (see VenomRuptureTests
            // and SkillPipelineTests, which checks every pipeline definition against its lab record).
            foreach (var other in BattleSkills.All.Where(s => s.Id != skill.Id && s.Id != VenomRuptureAuthoring.Id && s.Kind == SkillKind.Direct &&
                         !BattleSkillPipeline.IsPromoted(s.Id)))
                Assert.That(other.MaxUses, Is.EqualTo(15), other.Id + " keeps the standard direct cap.");
        }

        [Test]
        public void IsRegisteredAndOnEveryMonsterExactlyOnce()
        {
            var presentation = Presentation();
            Assert.That(presentation, Is.Not.Null);
            var catalog = AssetDatabase.LoadAssetAtPath<BattleSkillPresentationCatalog>(ElementalSkillAssetBuilder.CatalogPath);
            Assert.That(catalog.Find(OrbitfallBreakerAuthoring.Id), Is.SameAs(presentation));
            Assert.That(catalog.Count, Is.EqualTo(BattleSkills.All.Count));
            Assert.That(AssetDatabase.LoadAssetAtPath<SkillRuneLibrary>(Root + "Resources/Aevareth/SkillRunes.asset").Find(OrbitfallBreakerAuthoring.Id), Is.Not.Null);
            Assert.That(AssetDatabase.LoadAssetAtPath<AevarethUiTheme>(Root + "Resources/Aevareth/UI/AevarethUiTheme.asset").FindSprite("rune_" + OrbitfallBreakerAuthoring.Id), Is.Not.Null);
            var skill = BattleSkills.Find(OrbitfallBreakerAuthoring.Id);
            var files = Directory.GetFiles(Root + "Data/Adventure/Monsters", "*.asset");
            Assert.That(files.Length, Is.EqualTo(80));
            foreach (string path in files)
            {
                var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(path);
                ElementalLearnsetTests.AssertFollowsRule(monster, skill);
            }
        }

        [Test]
        public void ThePhasesAreOrderedAndTheCastIsNotLong()
        {
            var cast = Presentation();
            Assert.That(cast.Duration, Is.InRange(2f, 3f));
            Assert.That(cast.PreparationTime, Is.LessThan(cast.ReleaseTime));
            Assert.That(cast.ReleaseTime, Is.LessThan(cast.ContactTime));
            Assert.That(cast.ContactTime, Is.LessThan(cast.RecoveryTime));
            Assert.That(cast.ContactTime, Is.InRange(.45f, .88f));
        }

        [Test]
        public void TheRealMonsterFadesTravelsACurveStrikesAndReturnsToItsExactPose()
        {
            var cast = Presentation();
            var score = cast.AuthoredSequence;
            Assert.That(score.CasterAnimatesAfterContact, Is.True, "The monster must be free to strike in sequence and travel home after contact.");
            // Opacity falls gradually while the rings gather, never to nothing (the original 3/4 sprite stays visible), and is back by 0.95.
            Assert.That(score.CasterOpacity.Evaluate(0), Is.EqualTo(1).Within(.001f));
            float previous = 1;
            for (float t = .04f; t <= cast.ReleaseTime + .001f; t += .02f)
            {
                float value = score.CasterOpacity.Evaluate(t);
                Assert.That(value, Is.LessThanOrEqualTo(previous + .001f), "Gradual, never flickering back up, t=" + t);
                previous = value;
            }
            for (float t = 0; t <= 1.0001f; t += .01f)
            {
                Assert.That(score.CasterOpacity.Evaluate(t), Is.InRange(.25f, 1.0001f), "Ghosted, never gone, t=" + t);
            }
            for (float t = .95f; t <= 1.0001f; t += .01f)
                Assert.That(score.CasterOpacity.Evaluate(t), Is.EqualTo(1).Within(.001f), "Restored before the end, t=" + t);
            // The path is a curve: forward travel with a rise and fall, not a straight slide.
            Assert.That(score.CasterAdvance.Evaluate(cast.ContactTime), Is.EqualTo(1).Within(.01f), "It reaches melee range.");
            float apex = Enumerable.Range(0, 100).Select(i => score.CasterLift.Evaluate(cast.ReleaseTime + (cast.ContactTime - cast.ReleaseTime) * i / 99f)).Max();
            Assert.That(apex, Is.GreaterThan(60f), "The rush arcs through the air.");
            Assert.That(score.CasterLift.Evaluate(cast.ContactTime), Is.EqualTo(0).Within(.5f), "It lands before the strikes.");
            // Every motion curve is neutral at both ends, so repeated casts leave no offset.
            foreach (var curve in new[] { score.CasterAdvance, score.CasterLift, score.CasterLean, score.CameraShake, score.CameraPanX, score.CameraPanY, score.CameraTilt })
            {
                Assert.That(curve.Evaluate(0), Is.EqualTo(0).Within(.001f));
                Assert.That(curve.Evaluate(1), Is.EqualTo(0).Within(.001f));
            }
            foreach (var curve in new[] { score.CasterScaleX, score.CasterScaleY, score.CameraZoom })
            {
                Assert.That(curve.Evaluate(0), Is.EqualTo(1).Within(.001f));
                Assert.That(curve.Evaluate(1), Is.EqualTo(1).Within(.001f));
            }
            Assert.That(score.CasterAdvance.Evaluate(.95f), Is.LessThanOrEqualTo(.01f), "Home by 0.95, together with its opacity.");
        }

        [Test]
        public void ThreeStrikesLandOnTheEnemyInOrderAndTheEnemyOnlyReactsAfterContact()
        {
            var cast = Presentation();
            var score = cast.AuthoredSequence;
            var strikes = new[] { "Spiral strike", "Crescent sweep", "Gravity smash" }
                .Select(name => score.Sprites.Single(track => track.Image != null && track.Image.name == name)).ToArray();
            foreach (var strike in strikes) Assert.That(strike.Anchor, Is.EqualTo(SkillAuthoredSequence.Anchor.Target), strike.Image.name + " lands on the enemy's body.");
            Assert.That(strikes[0].Start, Is.LessThanOrEqualTo(cast.ContactTime), "The first strike is under way when the hit commits.");
            Assert.That(strikes[0].End, Is.LessThanOrEqualTo(strikes[1].Start + .001f));
            Assert.That(strikes[1].End, Is.LessThanOrEqualTo(strikes[2].Start + .001f));
            Assert.That(strikes[2].End, Is.LessThanOrEqualTo(cast.RecoveryTime + .06f));
            Assert.That(score.AuthoredTargetReaction, Is.True);
            foreach (var curve in new[] { score.TargetRecoil, score.TargetLift, score.TargetLean })
            {
                for (float t = 0; t < cast.ContactTime - .002f; t += .01f) Assert.That(curve.Evaluate(t), Is.EqualTo(0).Within(.001f), "No reaction before contact, t=" + t);
                Assert.That(curve.Evaluate(1), Is.EqualTo(0).Within(.001f));
            }
            Assert.That(score.TargetRecoil.Evaluate(.72f), Is.GreaterThan(score.TargetRecoil.Evaluate(cast.ContactTime)), "The gravity smash hits hardest.");
        }

        [Test]
        public void EveryTrackUsesItsOwnSixteenFrameSheetAndShowsEveryFrame()
        {
            var sheet = AssetDatabase.LoadAllAssetsAtPath(OrbitfallBreakerAuthoring.Sheet).OfType<Sprite>().ToArray();
            Assert.That(sheet.Length, Is.EqualTo(16));
            foreach (var sprite in sheet)
            {
                Assert.That(sprite.rect.size, Is.EqualTo(new Vector2(512, 512)));
                Assert.That(sprite.pivot, Is.EqualTo(new Vector2(256, 256)));
            }
            var tracks = Presentation().AuthoredSequence.Sprites;
            foreach (var track in tracks)
            {
                Assert.That(track.Frames.All(frame => sheet.Contains(frame)), Is.True, track.Image.name);
                Assert.That(track.End, Is.GreaterThan(track.Start)); Assert.That(track.Loop, Is.False);
                Assert.That(track.FramesPerSecond * (track.End - track.Start) * Presentation().Duration, Is.EqualTo(track.Frames.Length).Within(.05f), track.Image.name);
            }
            Assert.That(tracks.SelectMany(track => track.Frames).Distinct().Count(), Is.EqualTo(16));
        }

        [Test]
        public void TheAtlasHasCleanTransparentFramesAndTheRuneIsACleanCircle()
        {
            var atlas = Load(OrbitfallBreakerAuthoring.Sheet);
            Assert.That(atlas.width, Is.EqualTo(2048));
            var pixels = atlas.GetPixels32();
            for (int cell = 0; cell < 16; cell++)
            {
                int x0 = cell % 4 * 512, y0 = cell / 4 * 512;
                for (int i = 0; i < 512; i++)
                    foreach (var p in new[] { (x0 + i, y0), (x0 + i, y0 + 511), (x0, y0 + i), (x0 + 511, y0 + i) })
                        Assert.That(pixels[p.Item2 * 2048 + p.Item1].a, Is.LessThanOrEqualTo(8), "Frame " + cell + " does not touch its cell edge.");
            }
            foreach (var path in new[] { OrbitfallBreakerAuthoring.Icon, OrbitfallBreakerAuthoring.SmallIcon })
            {
                var icon = Load(path);
                Assert.That(icon.GetPixel(0, 0).a, Is.Zero); Assert.That(icon.GetPixel(icon.width - 1, icon.height - 1).a, Is.Zero);
                Assert.That(icon.GetPixel(icon.width / 2, icon.height / 2).a, Is.EqualTo(1).Within(.01f));
            }
        }

        [Test]
        public void TheFiveCuesAreOriginalMonoCleanAndDistinct()
        {
            var clips = OrbitfallBreakerAuthoring.Phases.Select(phase => AssetDatabase.LoadAssetAtPath<AudioClip>(OrbitfallBreakerAuthoring.AudioRoot + phase + ".wav")).ToArray();
            Assert.That(clips.All(clip => clip != null), Is.True);
            Assert.That(clips.Distinct().Count(), Is.EqualTo(5));
            for (int i = 0; i < clips.Length; i++)
            {
                var clip = clips[i];
                Assert.That(clip.channels, Is.EqualTo(1)); Assert.That(clip.frequency, Is.EqualTo(48000), "48 kHz masters (tools/audio/render-skill-sfx.py).");
                Assert.That(clip.length, Is.InRange(.4f, 1.5f), OrbitfallBreakerAuthoring.Phases[i]);
                var data = new float[clip.samples]; clip.GetData(data, 0);
                Assert.That(data.Max(Mathf.Abs), Is.InRange(.3f, .9f), OrbitfallBreakerAuthoring.Phases[i] + " is audible and never clips.");
                Assert.That(Mathf.Abs(data[0]), Is.LessThan(.01f)); Assert.That(Mathf.Abs(data[data.Length - 1]), Is.LessThan(.01f));
                double energy = 0, high = 0;
                for (int s = 1; s < data.Length; s++) { float d = data[s] - data[s - 1]; energy += data[s] * data[s]; high += d * d; }
                Assert.That(high / (energy * 4 + 1e-9), Is.LessThan(.35), OrbitfallBreakerAuthoring.Phases[i] + " is not harsh.");
            }
        }

        private static Texture2D Load(string path)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            Assert.That(texture.LoadImage(File.ReadAllBytes(path)), Is.True, path);
            return texture;
        }
    }
}
