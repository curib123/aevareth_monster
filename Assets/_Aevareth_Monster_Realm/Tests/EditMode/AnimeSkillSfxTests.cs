using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    /// <summary>
    /// The redesigned skill score (tools/audio/render-skill-sfx.py) against the saved animation it was
    /// timed to. Beats in Tests/Fixtures/skill-sfx-sync.json are frames of the prefabs; this test re-derives
    /// their real-time offsets from the live prefab timing and the cast player's impact hold, then looks for
    /// the transient in the imported clip. Retiming a prefab without re-rendering its cues fails here.
    /// </summary>
    public sealed class AnimeSkillSfxTests
    {
        private const string Fixture = "Assets/_Aevareth_Monster_Realm/Tests/Fixtures/skill-sfx-sync.json";
        private const int Rate = 48000;
        private const int Frame = 96;       // 2 ms onset frames.

        [Serializable] private sealed class SyncBeat { public string name; public float normalized; public float seconds; }
        [Serializable] private sealed class SyncCue { public string phase; public string path; public SyncBeat[] beats; }
        [Serializable] private sealed class SyncSkill { public string skill; public SyncCue[] cues; }
        [Serializable] private sealed class SyncFile { public float impactHoldSeconds; public SyncSkill[] skills; }

        private static BattleSkillPresentationCatalog Catalog() =>
            AssetDatabase.LoadAssetAtPath<BattleSkillPresentationCatalog>(SkillCueImportAuthoring.CatalogPath);

        private static SyncFile Sync() => JsonUtility.FromJson<SyncFile>(File.ReadAllText(Fixture));

        private static float[] Samples(AudioClip clip)
        {
            Assert.That(clip.LoadAudioData(), Is.True, clip.name);
            var data = new float[clip.samples * clip.channels];
            Assert.That(clip.GetData(data, 0), Is.True, clip.name);
            return data;
        }

        private static bool Attacking(BattleSkill skill) => skill.Kind == SkillKind.Ranged || skill.Kind == SkillKind.Direct ||
            skill.Kind == SkillKind.Debuff && skill.PowerPercent > 0;

        private static AudioClip CueFor(BattleSkillPresentation prefab, string phase)
        {
            switch (phase)
            {
                case "charge": return prefab.Cue(0);
                case "release": return prefab.Cue(1);
                case "impact": return prefab.Cue(2);
                case "combo-impact": return prefab.ComboImpactCue;
                case "block": return prefab.Cue(3);
                case "recovery": return prefab.RecoveryCue;
            }
            var status = prefab.GetComponentInChildren<SkillStatusPresentation>(true);
            var aura = status?.Aura;
            bool hit = phase == "status-hit";
            if (aura != null && (aura.HasShieldOrbit || aura.HasWaterBuff)) return hit ? aura.HitCue : aura.ExitCue;
            var art = prefab.GetComponentsInChildren<SkillPersistentArtwork>(true).Single();
            return hit ? art.HitCue : art.ExitCue;
        }

        private static List<string> CastPhases(BattleSkillPresentation prefab)
        {
            var phases = new List<string> { "charge", "release", "impact", "block", "recovery" };
            if (prefab.ComboImpactCue != null) phases.Add("combo-impact");
            return phases;
        }

        /// <summary>Seconds between a phase's trigger and the end of its phase (no hold assumed).</summary>
        private static float Window(BattleSkillPresentation p, string phase)
        {
            float d = p.Duration;
            switch (phase)
            {
                case "charge": return p.ReleaseTime * d;
                case "release": return (p.ContactTime - p.ReleaseTime) * d;
                case "impact": case "combo-impact": case "block": return (1 - p.ContactTime) * d;
                case "recovery": return (1 - p.RecoveryTime) * d;
            }
            return 2f;   // Status cues are one-shots, not cut by the cast.
        }

        private static float Offset(BattleSkillPresentation p, string phase, float normalized, float hold)
        {
            float trigger = phase == "charge" ? 0 : phase == "release" ? p.ReleaseTime :
                phase == "recovery" ? p.RecoveryTime : p.ContactTime;
            float seconds = (normalized - trigger) * p.Duration;
            if ((phase == "impact" || phase == "combo-impact" || phase == "block") && normalized > trigger + 1e-5f) seconds += hold;
            return seconds;
        }

        /// <summary>The generator's onset measure: high-passed energy rise at the beat, and where it rises most.</summary>
        private static (double rise, double error) Onset(float[] clip, float seconds)
        {
            int pad = (int)(0.04f * Rate);
            var x = new float[clip.Length + pad];
            Array.Copy(clip, 0, x, pad, clip.Length);
            int frames = x.Length / Frame;
            var e = new double[frames];
            for (int f = 0; f < frames; f++)
            {
                double sum = 0;
                for (int i = f * Frame; i < f * Frame + Frame; i++)
                {
                    double d = x[i] - (i > 0 ? x[i - 1] : 0f);
                    sum += d * d;
                }
                e[f] = sum / Frame;
            }
            int k = (int)Math.Round((seconds + 0.04) * Rate / Frame);
            double before = 0; int count = 0;
            for (int f = Math.Max(0, k - 15); f <= Math.Max(0, k - 3); f++) { before += e[f]; count++; }
            before /= Math.Max(1, count);
            double after = 0;
            for (int f = Math.Max(0, k - 1); f <= Math.Min(frames - 1, k + 6); f++) after = Math.Max(after, e[f]);
            int lo = Math.Max(1, k - 8), hi = Math.Min(frames - 1, k + 8), best = k;
            double flux = double.NegativeInfinity;
            for (int f = lo; f <= hi; f++)
                if (e[f] - e[f - 1] > flux) { flux = e[f] - e[f - 1]; best = f; }
            return (10 * Math.Log10((after + 1e-14) / (before + 1e-14)), (best - k) * (double)Frame / Rate);
        }

        [Test]
        public void EveryLiveCueIs48kMonoPcmDecompressedOnLoadAndLoadedPerCast()
        {
            var cues = SkillCueImportAuthoring.LiveCues();
            var scoredPaths = Sync().skills.SelectMany(skill => skill.cues).Select(cue => cue.path).ToArray();
            int strikes = BattleSkills.All.Where(s => (s.Effects?.Hits ?? 1) > 1).Sum(s => s.Effects.Hits * 2);
            Assert.That(cues.Select(AssetDatabase.GetAssetPath), Is.SupersetOf(scoredPaths),
                "Every cast, status and combo cue in the saved score must be available for playback.");
            Assert.That(cues.Count, Is.EqualTo(scoredPaths.Length + strikes),
                "Each accepted multi-hit strike has its own damaging and guarded cue.");
            foreach (var clip in cues)
            {
                string path = AssetDatabase.GetAssetPath(clip);
                Assert.That(clip.frequency, Is.EqualTo(Rate), path);
                Assert.That(clip.channels, Is.EqualTo(1), path);
                Assert.That(SkillCueImportAuthoring.Conforms((AudioImporter)AssetImporter.GetAtPath(path)), Is.True,
                    path + " needs the shared skill-cue import policy (Tools/Aevareth/Skills/Apply Skill Cue Import Settings).");
            }
        }

        [Test]
        public void EveryCastCueFitsTheTimeItCanPlayBeforeItsPhaseOrTheCastEnds()
        {
            var catalog = Catalog();
            foreach (var skill in BattleSkills.All)
            {
                var prefab = catalog.Find(skill.Id);
                foreach (string phase in CastPhases(prefab))
                {
                    var clip = CueFor(prefab, phase);
                    Assert.That(clip.length, Is.LessThanOrEqualTo(Window(prefab, phase) + 0.001f), skill.Id + " " + phase);
                    Assert.That(clip.length, Is.GreaterThan(Window(prefab, phase) * 0.6f), skill.Id + " " + phase + " should fill its phase.");
                }
            }
        }

        [Test]
        public void CuesStartAndEndInSilenceKeepHeadroomAndDecayBeforeTheCastStopsThem()
        {
            var catalog = Catalog();
            foreach (var skill in BattleSkills.All)
            {
                var prefab = catalog.Find(skill.Id);
                var phases = CastPhases(prefab);
                var status = prefab.GetComponentInChildren<SkillStatusPresentation>(true);
                if (status?.Aura?.HasShieldOrbit == true || status?.Aura?.HasWaterBuff == true ||
                    prefab.GetComponentsInChildren<SkillPersistentArtwork>(true).Any())
                    phases.AddRange(new[] { "status-hit", "status-exit" });
                foreach (string phase in phases)
                {
                    string label = skill.Id + " " + phase;
                    var data = Samples(CueFor(prefab, phase));
                    Assert.That(Math.Abs(data[0]), Is.LessThan(.001f), label + " starts with a click.");
                    Assert.That(Math.Abs(data[data.Length - 1]), Is.LessThan(.001f), label + " ends with a click.");
                    float peak = data.Max(Math.Abs);
                    Assert.That(20 * Math.Log10(peak), Is.InRange(-14.0, -3.0), label + " peak (headroom for three voices).");
                    double energy = 0, sum = 0;
                    foreach (float v in data) { energy += v * v; sum += v; }
                    Assert.That(Math.Sqrt(energy / data.Length), Is.GreaterThan(.008), label + " is inaudible.");
                    Assert.That(Math.Abs(sum / data.Length), Is.LessThan(.005), label + " DC offset.");
                    if (phase != "charge" && phase != "release")
                    {
                        // Cues the cast end stops must have decayed: no audible cut.
                        int tail = Rate / 50;
                        double tailEnergy = 0;
                        for (int i = data.Length - tail; i < data.Length; i++) tailEnergy += data[i] * data[i];
                        Assert.That(10 * Math.Log10(tailEnergy / tail + 1e-14), Is.LessThan(-40.0), label + " is still ringing when it is stopped.");
                    }
                }
            }
        }

        [Test]
        public void BakedBeatsLandOnTheirAnimationFramesInTheImportedClips()
        {
            var sync = Sync();
            Assert.That(sync.impactHoldSeconds, Is.EqualTo(BattleCinematicPlayer.ImpactHoldSeconds).Within(1e-6),
                "The cues were rendered against a different impact hold.");
            var catalog = Catalog();
            Assert.That(sync.skills.Select(s => s.skill), Is.EquivalentTo(BattleSkills.All.Select(s => s.Id)));
            int beats = 0;
            foreach (var entry in sync.skills)
            {
                var skill = BattleSkills.Find(entry.skill);
                var prefab = catalog.Find(entry.skill);
                Assert.That(entry.cues.Count(c => c.phase == "combo-impact"),
                    Is.EqualTo(prefab.ComboImpactCue != null ? 1 : 0), entry.skill + " optional combo cue sync coverage.");
                float hold = Attacking(skill) ? BattleCinematicPlayer.ImpactHoldSeconds : 0f;
                foreach (var cue in entry.cues)
                {
                    var clip = CueFor(prefab, cue.phase);
                    Assert.That(AssetDatabase.GetAssetPath(clip), Is.EqualTo(cue.path), entry.skill + " " + cue.phase + " plays another clip.");
                    var data = Samples(clip);
                    foreach (var beat in cue.beats)
                    {
                        string label = entry.skill + " " + cue.phase + " '" + beat.name + "'";
                        float seconds = beat.normalized < 0 ? beat.seconds : Offset(prefab, cue.phase, beat.normalized, hold);
                        Assert.That(seconds, Is.EqualTo(beat.seconds).Within(.002f),
                            label + ": the prefab was retimed; re-render with tools/audio/render-skill-sfx.py.");
                        var (rise, error) = Onset(data, seconds);
                        Assert.That(rise, Is.GreaterThanOrEqualTo(4.0), label + " has no clear transient on its frame.");
                        Assert.That(Math.Abs(error), Is.LessThanOrEqualTo(.0081), label + " transient is off its frame.");
                        beats++;
                    }
                }
                Assert.That(entry.cues.Where(c => c.phase == "impact").SelectMany(c => c.beats)
                    .Any(b => Math.Abs(b.normalized - prefab.ContactTime) < 1e-4f), Is.True, entry.skill + " impact must hit on the contact frame.");
                if (prefab.ComboImpactCue != null)
                    Assert.That(entry.cues.Single(c => c.phase == "combo-impact").beats
                        .Any(b => Math.Abs(b.normalized - prefab.ContactTime) < 1e-4f), Is.True,
                        entry.skill + " combo impact must share the existing contact frame.");
            }
            Assert.That(beats, Is.GreaterThan(100));
        }

        [Test]
        public void SkillCuesPlayAtTheirAuthoredPitchSoBakedBeatsStayOnTheirFrames()
        {
            foreach (var skill in BattleSkills.All)
                for (int phase = 0; phase < 5; phase++)
                {
                    Assert.That(BattleSoundMix.Sample(skill, phase, false).x, Is.EqualTo(1f), skill.Id + " " + phase);
                    Assert.That(BattleSoundMix.Sample(skill, phase, true).x, Is.EqualTo(1f), skill.Id + " " + phase);
                }
        }

        [Test]
        public void ImpactsBrieflyDuckTheMusicThenRestoreItSmoothly()
        {
            Assert.That(AevarethAudioDirector.ImpactDuck(-.01, .72f), Is.EqualTo(1f));
            Assert.That(AevarethAudioDirector.ImpactDuck(.1, .72f), Is.EqualTo(.72f).Within(1e-5f), "Fully ducked while the impact body plays.");
            float total = AevarethAudioDirector.ImpactDuckAttack + AevarethAudioDirector.ImpactDuckHold + AevarethAudioDirector.ImpactDuckRelease;
            Assert.That(total, Is.LessThan(.7f), "The music comes back within a fraction of a second.");
            Assert.That(AevarethAudioDirector.ImpactDuck(total, .72f), Is.EqualTo(1f));
            double releaseStart = AevarethAudioDirector.ImpactDuckAttack + AevarethAudioDirector.ImpactDuckHold;
            float previous = AevarethAudioDirector.ImpactDuck(releaseStart, .72f);
            for (double t = releaseStart; t < total; t += .01)
            {
                float gain = AevarethAudioDirector.ImpactDuck(t, .72f);
                Assert.That(gain, Is.GreaterThanOrEqualTo(previous - 1e-6f), "The release only rises.");
                Assert.That(gain - previous, Is.LessThan(.06f), "No audible step while restoring.");
                previous = gain;
            }
            Assert.That(AevarethAudioDirector.ImpactDuck(.1, .1f), Is.EqualTo(.4f).Within(1e-5f), "Never ducked below -8 dB.");
        }

        [Test]
        public void AuthoredStrikeClipsMatchSilentEndedSlicesOfTheirPhaseMasters()
        {
            var catalog = Catalog(); var sync = Sync();
            foreach (var skill in BattleSkills.All.Where(s => (s.Effects?.Hits ?? 1) > 1))
            {
                var prefab = catalog.Find(skill.Id);
                foreach (bool blocked in new[] { false, true })
                {
                    var clips = blocked ? prefab.BlockStrikeCues : prefab.ImpactStrikeCues;
                    Assert.That(clips.Count, Is.EqualTo(skill.Effects.Hits), skill.Id);
                    var phase = blocked ? "block" : "impact";
                    var beats = sync.skills.Single(s => s.skill == skill.Id).cues.Single(c => c.phase == phase).beats;
                    var master = Samples(prefab.Cue(blocked ? 3 : 2));
                    for (int i = 0; i < clips.Count; i++)
                    {
                        int start = i == 0 ? 0 : Mathf.RoundToInt(beats[i].seconds * Rate);
                        int end = i + 1 == clips.Count ? master.Length : Mathf.RoundToInt(beats[i + 1].seconds * Rate);
                        var data = Samples(clips[i]);
                        Assert.That(data.Length, Is.EqualTo(end - start), skill.Id + " " + phase + " " + i);
                        Assert.That(data[0], Is.EqualTo(0).Within(.00001));
                        Assert.That(data[data.Length - 1], Is.EqualTo(0).Within(.00001));
                        for (int sample = 0; sample < data.Length; sample++)
                            if (Mathf.Abs(data[sample] - master[start + sample]) > .00001f)
                                Assert.Fail(skill.Id + " " + phase + " " + i + " differs from its authored source at " + sample);
                    }
                }
            }
        }

        [Test]
        public void EveryCueIsItsOwnSound()
        {
            var hashes = new HashSet<string>(StringComparer.Ordinal);
            using (var sha = SHA256.Create())
                foreach (var clip in SkillCueImportAuthoring.LiveCues())
                {
                    var data = Samples(clip);
                    var bytes = new byte[data.Length * 4];
                    Buffer.BlockCopy(data, 0, bytes, 0, bytes.Length);
                    Assert.That(hashes.Add(Convert.ToBase64String(sha.ComputeHash(bytes))), Is.True, "Duplicate cue " + clip.name);
                }
        }
    }
}
