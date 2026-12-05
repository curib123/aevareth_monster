using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;

namespace Aevareth.Tests.EditMode
{
    public sealed class SkillSoundPolishTests
    {
        /// <summary>The shipped bytes of every live skill cue: a canonical 48 kHz mono 16-bit PCM WAV with no extra
        /// chunks, silent first and last samples, headroom, and no two cues alike.</summary>
        [Test]
        public void EveryPhaseHasDistinctAudibleUnclippedMonoAudioWithQuietBoundaries()
        {
            var hashes = new HashSet<string>(StringComparer.Ordinal);
            var clips = SkillCueImportAuthoring.LiveCues();
            using (var digest = SHA256.Create())
            foreach (var clip in clips)
            {
                string path = AssetDatabase.GetAssetPath(clip);
                byte[] bytes = File.ReadAllBytes(path);
                Assert.That(Encoding.ASCII.GetString(bytes, 0, 4), Is.EqualTo("RIFF"), path);
                Assert.That(Encoding.ASCII.GetString(bytes, 36, 4), Is.EqualTo("data"), "No extra chunks: " + path);
                Assert.That(BitConverter.ToInt16(bytes, 20), Is.EqualTo(1), "PCM: " + path);
                Assert.That(BitConverter.ToInt16(bytes, 22), Is.EqualTo(1), "Mono: " + path);
                Assert.That(BitConverter.ToInt32(bytes, 24), Is.EqualTo(48000), "48 kHz: " + path);
                Assert.That(BitConverter.ToInt16(bytes, 34), Is.EqualTo(16), "16-bit: " + path);
                Assert.That(hashes.Add(Convert.ToBase64String(digest.ComputeHash(bytes))), Is.True, "Duplicate skill sound: " + path);
                int frames = (bytes.Length - 44) / 2;
                Assert.That(clip.samples, Is.EqualTo(frames), path);
                if (path == AbyssalOrbAuthoring.AudioRoot + "recovery.wav")
                    Assert.That(frames, Is.EqualTo((int)Math.Round(48000 * AbyssalOrbAuthoring.Duration * (1 - AbyssalOrbAuthoring.Recovery))), path);
                else if (path.EndsWith("/wood-bark-palisade-recovery.wav", StringComparison.Ordinal))
                {
                    var owner = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(
                        SkillPresentationPolishAuthoring.PrefabPath("wood-bark-palisade"));
                    Assert.That(owner.RecoveryCue, Is.SameAs(clip), path);
                    Assert.That(frames, Is.EqualTo((int)Math.Round(48000 * owner.Duration * (1 - owner.RecoveryTime))), path);
                }
                else if (path.Contains("-impact-hit-") || path.Contains("-block-hit-"))
                    Assert.That(frames, Is.InRange(3360, 48000), path);
                else Assert.That(frames, Is.InRange(9600, 48000 * 3), path);
                double peak = 0;
                for (int i = 0; i < frames; i++)
                {
                    double sample = BitConverter.ToInt16(bytes, 44 + i * 2) / 32768.0;
                    peak = Math.Max(peak, Math.Abs(sample));
                    if (i == 0 || i == frames - 1) Assert.That(sample, Is.Zero, "A pooled cue must start/end quietly: " + path);
                }
                Assert.That(peak, Is.InRange(.2, .71), "Skill cue headroom: " + path);
            }
            Assert.That(hashes.Count, Is.EqualTo(clips.Count));
        }
    }
}
