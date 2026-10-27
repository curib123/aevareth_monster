using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using Aevareth.Adventure;
using Aevareth.Editor;
using NUnit.Framework;
using UnityEditor;

namespace Aevareth.Tests.EditMode
{
    public sealed class SkillSoundPolishTests
    {
        [Test]
        public void EveryPhaseHasDistinctAudibleUnclippedMonoAudioWithQuietBoundaries()
        {
            var hashes = new HashSet<string>(StringComparer.Ordinal);
            using (var digest = SHA256.Create())
            foreach (var skill in BattleSkills.All)
            foreach (string phase in new[] { "charge", "release", "impact", "block", "recovery" })
            {
                string path = ElementalSkillAssetBuilder.AudioRoot + "/V2/" + skill.Id + "-" + phase + ".wav";
                var clip = AssetDatabase.LoadAssetAtPath<UnityEngine.AudioClip>(path);
                Assert.That(clip, Is.Not.Null, path);
                Assert.That(clip.channels, Is.EqualTo(1), path);
                Assert.That(clip.frequency, Is.EqualTo(22050), path);
                byte[] bytes = File.ReadAllBytes(path);
                Assert.That(hashes.Add(Convert.ToBase64String(digest.ComputeHash(bytes))), Is.True, "Duplicate skill sound: " + path);
                // Authored PCM WAV, with no additional chunks. Inspect actual delivered audio.
                int frames = (bytes.Length - 44) / 2;
                Assert.That(frames, Is.InRange(4000, 15000), path);
                double energy = 0, sum = 0, peak = 0;
                for (int i = 0; i < frames; i++)
                {
                    double sample = BitConverter.ToInt16(bytes, 44 + i * 2) / 32768.0;
                    energy += sample * sample; sum += sample; peak = Math.Max(peak, Math.Abs(sample));
                    if (i == 0 || i == frames - 1) Assert.That(sample, Is.Zero, "A pooled cue must start/end quietly: " + path);
                }
                Assert.That(peak, Is.InRange(.15, .57), "Skill cue headroom: " + path);
                Assert.That(Math.Sqrt(energy / frames), Is.GreaterThan(.008), "Silent/inaudible cue: " + path);
                Assert.That(Math.Abs(sum / frames), Is.LessThan(.035), "DC bias: " + path);
            }
            Assert.That(hashes.Count, Is.EqualTo(600));
        }
    }
}
