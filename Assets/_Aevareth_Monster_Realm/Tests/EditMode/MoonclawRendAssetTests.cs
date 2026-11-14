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
    /// <summary>Moonclaw Rend (Dark, direct): rules, registration, choreography restoration, artwork and audio quality.</summary>
    public sealed class MoonclawRendAssetTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private static BattleSkillPresentation Presentation() =>
            AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(MoonclawRendAuthoring.Prefab);

        [Test]
        public void IsADarkDirectStrikeWithUsesAndNoEnergyCost()
        {
            var skill = BattleSkills.Find(MoonclawRendAuthoring.Id);
            Assert.That(skill, Is.Not.Null);
            Assert.That(skill.DisplayName, Is.EqualTo("Moonclaw Rend"));
            Assert.That(skill.Element, Is.EqualTo(MapElement.Dark));
            Assert.That(skill.Kind, Is.EqualTo(SkillKind.Direct));
            Assert.That(skill.Type, Is.EqualTo(SkillType.Attack));
            Assert.That(skill.PowerPercent, Is.EqualTo(180), "One damaging hit; Dark's lifesteal strike trades 20 points of power for Drain.");
            Assert.That(skill.Behavior, Is.EqualTo(SkillBehavior.Drain));
            Assert.That(skill.MaxUses, Is.EqualTo(15));
            Assert.That(skill.EnergyCost, Is.Zero);
            Assert.That(skill.Status, Is.EqualTo(StatusKind.None), "No status: the claw flurry is visual and resolves as one hit.");
        }

        [Test]
        public void IsRegisteredEverywhereASkillMustBe()
        {
            var presentation = Presentation();
            Assert.That(presentation, Is.Not.Null);
            Assert.That(presentation.SkillId, Is.EqualTo(MoonclawRendAuthoring.Id));
            var catalog = AssetDatabase.LoadAssetAtPath<BattleSkillPresentationCatalog>(ElementalSkillAssetBuilder.CatalogPath);
            Assert.That(catalog.Find(MoonclawRendAuthoring.Id), Is.SameAs(presentation));
            Assert.That(catalog.Count, Is.EqualTo(BattleSkills.All.Count));
            Assert.That(AssetDatabase.LoadAssetAtPath<SkillRuneLibrary>(Root + "Resources/Aevareth/SkillRunes.asset").Find(MoonclawRendAuthoring.Id), Is.Not.Null);
            var theme = AssetDatabase.LoadAssetAtPath<AevarethUiTheme>(Root + "Resources/Aevareth/UI/AevarethUiTheme.asset");
            Assert.That(theme.FindSprite("rune_" + MoonclawRendAuthoring.Id), Is.Not.Null);
        }

        [Test]
        public void IsOnEveryMonsterProgressionExactlyOnceAtItsElementalLearnsetSlot()
        {
            var files = Directory.GetFiles(Root + "Data/Adventure/Monsters", "*.asset");
            Assert.That(files.Length, Is.EqualTo(80));
            var skill = BattleSkills.Find(MoonclawRendAuthoring.Id);
            foreach (string path in files)
            {
                var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(path);
                Assert.That(monster.SkillProgression.Distinct().Count(), Is.EqualTo(monster.SkillProgression.Length), monster.Id + " has no duplicates.");
                // Learn level follows the elemental learnset slot (Dark monsters learn it early); see ElementalLearnsetTests.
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
        public void TheMonsterBecomesAShadowWolfThenReturnsToItsExactOriginalPose()
        {
            var cast = Presentation();
            var score = cast.AuthoredSequence;
            Assert.That(score, Is.Not.Null);
            Assert.That(score.CasterAnimatesAfterContact, Is.True, "The hidden monster must travel home and reappear before the cast ends.");
            // Visible at the start, hidden while the wolf stands in for it, fully back well before the cast ends.
            Assert.That(score.CasterOpacity.Evaluate(0), Is.EqualTo(1).Within(.001f));
            Assert.That(score.CasterOpacity.Evaluate(.5f), Is.LessThan(.01f), "Hidden while the shadow wolf attacks.");
            for (float t = .95f; t <= 1.0001f; t += .01f)
                Assert.That(score.CasterOpacity.Evaluate(t), Is.EqualTo(1).Within(.001f), "Restored before the end, at t=" + t);
            // The transformation never overlaps two solid forms: when the wolf is solid the monster is gone, and the reverse.
            var wolves = score.Sprites.Where(track => track.Image != null).ToArray();
            for (float t = 0; t <= 1.0001f; t += .01f)
            {
                float monster = score.CasterOpacity.Evaluate(t);
                float wolf = wolves.Where(track => t >= track.Start && t < track.End)
                    .Select(track => track.Opacity.Evaluate(Mathf.InverseLerp(track.Start, track.End, t))).DefaultIfEmpty(0).Max();
                Assert.That(monster + wolf, Is.LessThanOrEqualTo(1.35f), "Monster and wolf are never both solid, t=" + t);
            }
            // Every motion track is neutral at both ends, so a cast (or a repeated cast) leaves no offset behind.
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
            Assert.That(score.CasterAdvance.Evaluate(cast.ContactTime), Is.GreaterThan(.5f), "It really travels to the enemy for the contact.");
            Assert.That(score.CasterAdvance.Evaluate(.89f), Is.LessThanOrEqualTo(.01f), "Home again, unseen, before the monster reappears.");
            Assert.That(score.CasterAdvance.Evaluate(.5f * (cast.ReleaseTime + .5f)), Is.InRange(0f, score.CasterAdvance.Evaluate(.5f)), "It runs forward, not back.");
        }

        [Test]
        public void OnlyTheSkillsThatChoreographTheirCasterAfterContactOptIn()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<BattleSkillPresentationCatalog>(ElementalSkillAssetBuilder.CatalogPath);
            // Promoted pipeline Direct skills opt in by template: their caster animates its return after contact.
            var optedIn = new[] { MoonclawRendAuthoring.Id, OrbitfallBreakerAuthoring.Id, VenomRuptureAuthoring.Id }
                .Concat(BattleSkillPipeline.Promoted.Where(id => BattleSkills.Find(id).Kind == SkillKind.Direct)).ToArray();
            foreach (var skill in BattleSkills.All)
                Assert.That(catalog.Find(skill.Id).AuthoredSequence.CasterAnimatesAfterContact, Is.EqualTo(optedIn.Contains(skill.Id)),
                    skill.Id + ": every other skill keeps holding its at-contact pose, exactly as before.");
        }

        [Test]
        public void TheEnemyOnlyReactsAfterTheContactMarkerAndSettlesBack()
        {
            var cast = Presentation();
            var score = cast.AuthoredSequence;
            Assert.That(score.AuthoredTargetReaction, Is.True);
            foreach (var curve in new[] { score.TargetRecoil, score.TargetLift, score.TargetLean })
            {
                for (float t = 0; t < cast.ContactTime - .002f; t += .01f) Assert.That(curve.Evaluate(t), Is.EqualTo(0).Within(.001f), "No reaction before contact, t=" + t);
                Assert.That(curve.Evaluate(1), Is.EqualTo(0).Within(.001f), "Settled back.");
            }
            Assert.That(score.TargetRecoil.Evaluate(.65f), Is.GreaterThan(score.TargetRecoil.Evaluate(cast.ContactTime)), "The finishing slam hits hardest.");
        }

        [Test]
        public void EveryTrackUsesItsOwnSixteenFrameSheetAndStaysInsideTheCast()
        {
            var sheet = AssetDatabase.LoadAllAssetsAtPath(MoonclawRendAuthoring.Sheet).OfType<Sprite>().ToArray();
            Assert.That(sheet.Length, Is.EqualTo(16));
            foreach (var sprite in sheet)
            {
                Assert.That(sprite.rect.width, Is.EqualTo(512)); Assert.That(sprite.rect.height, Is.EqualTo(512));
                Assert.That(sprite.pivot, Is.EqualTo(new Vector2(256, 256)), "Centred pivots, so every frame lines up.");
            }
            var tracks = Presentation().AuthoredSequence.Sprites;
            Assert.That(tracks.Length, Is.GreaterThanOrEqualTo(3));
            foreach (var track in tracks)
            {
                Assert.That(track.Frames.All(frame => sheet.Contains(frame)), Is.True, track.Image.name + " uses only the Moonclaw Rend sheet.");
                Assert.That(track.Start, Is.InRange(0f, 1f)); Assert.That(track.End, Is.InRange(0f, 1f)); Assert.That(track.End, Is.GreaterThan(track.Start));
                Assert.That(track.Loop, Is.False);
                // Every frame is shown: the frame rate covers the whole track.
                Assert.That(track.FramesPerSecond * (track.End - track.Start) * Presentation().Duration, Is.EqualTo(track.Frames.Length).Within(.05f), track.Image.name);
            }
            Assert.That(tracks.SelectMany(track => track.Frames).Distinct().Count(), Is.EqualTo(16), "All sixteen frames are used.");
        }

        [Test]
        public void TheAtlasHasCleanTransparentFramesAndTheRuneIsACleanCircle()
        {
            var atlas = Load(MoonclawRendAuthoring.Sheet);
            Assert.That(atlas.width, Is.EqualTo(2048)); Assert.That(atlas.height, Is.EqualTo(2048));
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
            foreach (var path in new[] { MoonclawRendAuthoring.Icon, MoonclawRendAuthoring.SmallIcon })
            {
                var icon = Load(path);
                Assert.That(icon.GetPixel(0, 0).a, Is.Zero, path + " corner is transparent.");
                Assert.That(icon.GetPixel(icon.width - 1, icon.height - 1).a, Is.Zero);
                Assert.That(icon.GetPixel(icon.width / 2, icon.height / 2).a, Is.EqualTo(1).Within(.01f));
                Assert.That(icon.GetPixel(icon.width / 2, 2).a, Is.LessThan(.9f), "The circle's edge is feathered, not a hard square.");
            }
        }

        [Test]
        public void TheFiveCuesAreOriginalMonoCleanAndDistinct()
        {
            var clips = MoonclawRendAuthoring.Phases.Select(phase => AssetDatabase.LoadAssetAtPath<AudioClip>(MoonclawRendAuthoring.AudioRoot + phase + ".wav")).ToArray();
            Assert.That(clips.All(clip => clip != null), Is.True);
            Assert.That(clips.Distinct().Count(), Is.EqualTo(5));
            for (int i = 0; i < clips.Length; i++)
            {
                var clip = clips[i];
                Assert.That(clip.channels, Is.EqualTo(1)); Assert.That(clip.frequency, Is.EqualTo(48000), "48 kHz masters (tools/audio/render-skill-sfx.py).");
                Assert.That(clip.length, Is.InRange(.4f, 1.5f), MoonclawRendAuthoring.Phases[i]);
                var data = new float[clip.samples]; clip.GetData(data, 0);
                float peak = data.Max(Mathf.Abs);
                Assert.That(peak, Is.InRange(.3f, .9f), MoonclawRendAuthoring.Phases[i] + " is loud enough and never clips.");
                Assert.That(Mathf.Abs(data[0]), Is.LessThan(.01f), "No click at the start."); Assert.That(Mathf.Abs(data[data.Length - 1]), Is.LessThan(.01f), "No click at the end.");
                double energy = 0, high = 0;
                for (int s = 1; s < data.Length; s++) { float d = data[s] - data[s - 1]; energy += data[s] * data[s]; high += d * d; }
                Assert.That(high / (energy * 4 + 1e-9), Is.LessThan(.35), MoonclawRendAuthoring.Phases[i] + " is not harsh or hissy.");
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
