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
    /// <summary>Nightraven Volley (Dark, ranged): rules, registration, a stationary caster, a flock that reaches the enemy, art and audio quality.</summary>
    public sealed class NightravenVolleyAssetTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private static BattleSkillPresentation Presentation() =>
            AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(NightravenVolleyAuthoring.Prefab);

        [Test]
        public void IsADarkRangedAttackWithTheStandardRangedCap()
        {
            var skill = BattleSkills.Find(NightravenVolleyAuthoring.Id);
            Assert.That(skill, Is.Not.Null);
            Assert.That(skill.DisplayName, Is.EqualTo("Nightraven Volley"));
            Assert.That(skill.Element, Is.EqualTo(MapElement.Dark));
            Assert.That(skill.Kind, Is.EqualTo(SkillKind.Ranged));
            Assert.That(skill.Type, Is.EqualTo(SkillType.Attack));
            Assert.That(skill.PowerPercent, Is.EqualTo(160));
            Assert.That(skill.MaxUses, Is.EqualTo(25));
            Assert.That(skill.EnergyCost, Is.Zero);
            Assert.That(skill.Status, Is.EqualTo(StatusKind.None), "Three ravens are visual: one hit resolves.");
        }

        [Test]
        public void IsRegisteredAndOnEveryMonsterExactlyOnce()
        {
            var presentation = Presentation();
            Assert.That(presentation, Is.Not.Null);
            var catalog = AssetDatabase.LoadAssetAtPath<BattleSkillPresentationCatalog>(ElementalSkillAssetBuilder.CatalogPath);
            Assert.That(catalog.Find(NightravenVolleyAuthoring.Id), Is.SameAs(presentation));
            Assert.That(catalog.Count, Is.EqualTo(BattleSkills.All.Count));
            Assert.That(AssetDatabase.LoadAssetAtPath<SkillRuneLibrary>(Root + "Resources/Aevareth/SkillRunes.asset").Find(NightravenVolleyAuthoring.Id), Is.Not.Null);
            Assert.That(AssetDatabase.LoadAssetAtPath<AevarethUiTheme>(Root + "Resources/Aevareth/UI/AevarethUiTheme.asset").FindSprite("rune_" + NightravenVolleyAuthoring.Id), Is.Not.Null);
            var skill = BattleSkills.Find(NightravenVolleyAuthoring.Id);
            var files = Directory.GetFiles(Root + "Data/Adventure/Monsters", "*.asset");
            Assert.That(files.Length, Is.EqualTo(80));
            foreach (string path in files)
            {
                var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(path);
                Assert.That(monster.SkillProgression.Count(id => id == NightravenVolleyAuthoring.Id), Is.EqualTo(1), monster.Id);
                Assert.That(SkillLearning.UnlockLevel(monster, skill), Is.EqualTo(55), monster.Id);
            }
        }

        [Test]
        public void ThePhasesAreOrderedAndTheCastIsNotLong()
        {
            var cast = Presentation();
            Assert.That(cast.Duration, Is.InRange(1.8f, 2.8f));
            Assert.That(cast.PreparationTime, Is.LessThan(cast.ReleaseTime));
            Assert.That(cast.ReleaseTime, Is.LessThan(cast.ContactTime));
            Assert.That(cast.ContactTime, Is.LessThan(cast.RecoveryTime));
            Assert.That(cast.ContactTime, Is.InRange(.45f, .88f));
        }

        [Test]
        public void TheMonsterStaysAtItsAnchorAndFullyVisibleWhileTheFlockFliesAnArchingPath()
        {
            var cast = Presentation();
            var score = cast.AuthoredSequence;
            Assert.That(score.CasterAnimatesAfterContact, Is.False, "A ranged caster has no travel to finish after contact.");
            for (float t = 0; t <= 1.0001f; t += .01f)
            {
                Assert.That(score.CasterAdvance.Evaluate(t), Is.EqualTo(0).Within(.0001f), "The caster never travels toward the enemy.");
                Assert.That(score.CasterOpacity.Evaluate(t), Is.EqualTo(1).Within(.0001f), "The caster is never faded.");
                Assert.That(score.CasterLift.Evaluate(t), Is.InRange(-20f, 30f), "Only a small local hop.");
                Assert.That(Mathf.Abs(score.CasterLean.Evaluate(t)), Is.LessThan(10f));
            }
            foreach (var curve in new[] { score.CasterLift, score.CasterLean, score.CameraShake, score.CameraPanX, score.CameraPanY, score.CameraTilt })
            { Assert.That(curve.Evaluate(0), Is.EqualTo(0).Within(.001f)); Assert.That(curve.Evaluate(1), Is.EqualTo(0).Within(.001f)); }
            foreach (var curve in new[] { score.CasterScaleX, score.CasterScaleY, score.CameraZoom })
            { Assert.That(curve.Evaluate(0), Is.EqualTo(1).Within(.001f)); Assert.That(curve.Evaluate(1), Is.EqualTo(1).Within(.001f)); }
            Assert.That(score.ProjectileArc, Is.GreaterThan(30f), "The flock arches toward the enemy instead of sliding straight.");
            Assert.That(score.EmissionOffset, Is.EqualTo(NightravenVolleyAuthoring.Emission), "The flock leaves from the sigil.");
        }

        [Test]
        public void TheSigilFormsAtTheCasterTheFlockFliesAndTheBurstsLandOnTheEnemy()
        {
            var cast = Presentation();
            var tracks = cast.AuthoredSequence.Sprites;
            var sigil = tracks.Single(track => track.Image.name == "Eclipse sigil winds up");
            var flight = tracks.Where(track => track.Anchor == SkillAuthoredSequence.Anchor.Projectile).OrderBy(track => track.Start).ToArray();
            var impact = tracks.Where(track => track.Anchor == SkillAuthoredSequence.Anchor.Target).OrderBy(track => track.Start).ToArray();
            Assert.That(sigil.Anchor, Is.EqualTo(SkillAuthoredSequence.Anchor.Caster));
            Assert.That(sigil.End, Is.LessThanOrEqualTo(cast.ReleaseTime), "The sigil is complete before the flock is released.");
            Assert.That(sigil.Offset, Is.EqualTo(Vector2.zero), "The caster anchor already includes the emission offset.");
            Assert.That(flight.Length, Is.GreaterThanOrEqualTo(2));
            Assert.That(flight.First().Start, Is.GreaterThanOrEqualTo(cast.ReleaseTime - .03f));
            Assert.That(flight.Last().End, Is.EqualTo(cast.ContactTime).Within(.001f), "Flight ends exactly at the contact marker.");
            Assert.That(flight.All(track => track.Aim), Is.True, "The flock points along its path.");
            Assert.That(impact.First().Start, Is.EqualTo(cast.ContactTime).Within(.001f), "No burst before the flock arrives.");
            Assert.That(impact.Length, Is.GreaterThanOrEqualTo(2));
            Assert.That(impact.Max(track => track.End), Is.LessThan(1f), "All effects are gone before the cast ends.");
        }

        [Test]
        public void EveryTrackUsesItsOwnSixteenFrameSheetAndShowsEveryFrame()
        {
            var sheet = AssetDatabase.LoadAllAssetsAtPath(NightravenVolleyAuthoring.Sheet).OfType<Sprite>().ToArray();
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
            var atlas = Load(NightravenVolleyAuthoring.Sheet);
            Assert.That(atlas.width, Is.EqualTo(2048));
            var pixels = atlas.GetPixels32();
            int faint = 0;
            foreach (var pixel in pixels) if (pixel.a > 0 && pixel.a <= 25) faint++;
            Assert.That(faint / (float)pixels.Length, Is.LessThan(.12f), "No wash of near-invisible alpha across the sheet.");
            for (int cell = 0; cell < 16; cell++)
            {
                int x0 = cell % 4 * 512, y0 = cell / 4 * 512;
                for (int i = 0; i < 512; i++)
                    foreach (var p in new[] { (x0 + i, y0), (x0 + i, y0 + 511), (x0, y0 + i), (x0 + 511, y0 + i) })
                        Assert.That(pixels[p.Item2 * 2048 + p.Item1].a, Is.LessThanOrEqualTo(8), "Frame " + cell + " does not touch its cell edge.");
            }
            foreach (var path in new[] { NightravenVolleyAuthoring.Icon, NightravenVolleyAuthoring.SmallIcon })
            {
                var icon = Load(path);
                Assert.That(icon.GetPixel(0, 0).a, Is.Zero); Assert.That(icon.GetPixel(icon.width - 1, icon.height - 1).a, Is.Zero);
                Assert.That(icon.GetPixel(icon.width / 2, icon.height / 2).a, Is.EqualTo(1).Within(.01f));
            }
        }

        [Test]
        public void TheFiveCuesAreOriginalMonoCleanAndDistinct()
        {
            var clips = NightravenVolleyAuthoring.Phases.Select(phase => AssetDatabase.LoadAssetAtPath<AudioClip>(NightravenVolleyAuthoring.AudioRoot + phase + ".wav")).ToArray();
            Assert.That(clips.All(clip => clip != null), Is.True);
            Assert.That(clips.Distinct().Count(), Is.EqualTo(5));
            for (int i = 0; i < clips.Length; i++)
            {
                var clip = clips[i];
                Assert.That(clip.channels, Is.EqualTo(1)); Assert.That(clip.frequency, Is.EqualTo(48000), "48 kHz masters (tools/audio/render-skill-sfx.py).");
                Assert.That(clip.length, Is.InRange(.4f, 1.5f), NightravenVolleyAuthoring.Phases[i]);
                var data = new float[clip.samples]; clip.GetData(data, 0);
                Assert.That(data.Max(Mathf.Abs), Is.InRange(.3f, .9f), NightravenVolleyAuthoring.Phases[i] + " is audible and never clips.");
                Assert.That(Mathf.Abs(data[0]), Is.LessThan(.01f)); Assert.That(Mathf.Abs(data[data.Length - 1]), Is.LessThan(.01f));
                double energy = 0, high = 0;
                for (int s = 1; s < data.Length; s++) { float d = data[s] - data[s - 1]; energy += data[s] * data[s]; high += d * d; }
                Assert.That(high / (energy * 4 + 1e-9), Is.LessThan(.35), NightravenVolleyAuthoring.Phases[i] + " is not harsh.");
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
