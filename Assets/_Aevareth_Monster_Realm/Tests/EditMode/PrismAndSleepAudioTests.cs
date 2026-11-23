using System;
using System.Collections.Generic;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    /// <summary>The Prism capture, summon and sleep cues: every id the code plays is authored, original, level-matched and unclipped.</summary>
    public sealed class PrismAndSleepAudioTests
    {
        private static readonly string[] CaptureAndSummon =
        {
            PrismCues.Throw, PrismCues.Open, PrismCues.Absorb, PrismCues.Close, PrismCues.Land,
            PrismCues.Shake(0), PrismCues.Shake(1), PrismCues.Shake(2),
            PrismCues.CaptureSuccess, PrismCues.CaptureFailure, PrismCues.SummonMaterialize, PrismCues.SummonComplete
        };
        private static readonly string[] Sleep =
            { SleepPresentation.StartCue, SleepPresentation.PulseCue, SleepPresentation.RecoveredCue, SleepPresentation.WakeCue };

        private static NonSkillSfxCatalog Catalog() =>
            JsonUtility.FromJson<NonSkillSfxCatalog>(Resources.Load<TextAsset>(NonSkillSfxPlayer.CatalogResource).text);

        private static IEnumerable<string> AllIds() => CaptureAndSummon.Concat(Sleep)
            .Concat(Enum.GetValues(typeof(MapElement)).Cast<MapElement>().Select(PrismCues.Element)).Distinct();

        private static float[] Samples(AudioClip clip)
        {
            Assert.That(clip.LoadAudioData(), Is.True, clip.name);
            var data = new float[clip.samples * clip.channels];
            Assert.That(clip.GetData(data, 0), Is.True);
            return data;
        }

        [Test] public void EveryCueTheCodePlaysIsAuthoredInTheCatalogAsAWorldCue()
        {
            var catalog = Catalog().cues.ToDictionary(cue => cue.id);
            foreach (string id in AllIds())
            {
                Assert.That(catalog.ContainsKey(id), Is.True, id + " is missing from the catalog.");
                Assert.That(catalog[id].ui, Is.False, id + " is a world cue, mixed with the world SFX volume.");
                Assert.That(Resources.Load<AudioClip>(catalog[id].resource), Is.Not.Null, id);
            }
            Assert.That(AllIds().Count(), Is.EqualTo(35));
        }

        [Test] public void CuesAreUnclippedLevelMatchedAndNotSilent()
        {
            var catalog = Catalog().cues.ToDictionary(cue => cue.id);
            foreach (string id in AllIds())
            {
                var data = Samples(Resources.Load<AudioClip>(catalog[id].resource));
                float peak = data.Max(Mathf.Abs);
                double rms = Math.Sqrt(data.Select(v => (double)v * v).Average());
                Assert.That(20 * Math.Log10(peak), Is.InRange(-12.0, -2.0), id + " peak dBFS (no clipping, not quiet)");
                Assert.That(20 * Math.Log10(rms), Is.InRange(-27.0, -17.0), id + " RMS dBFS (matched loudness)");
                Assert.That(Math.Abs(data[0]), Is.LessThan(.02f), id + " starts at zero");
                Assert.That(Math.Abs(data[data.Length - 1]), Is.LessThan(.01f), id + " ends at zero");
                Assert.That(Math.Abs(data.Average()), Is.LessThan(.01f), id + " has no DC offset");
            }
        }

        [Test] public void EveryCueIsDistinctSoNoFinishedSoundIsReusedForAnotherEvent()
        {
            var catalog = Catalog().cues.ToDictionary(cue => cue.id);
            var fingerprints = new Dictionary<string, string>();
            foreach (string id in AllIds())
            {
                var data = Samples(Resources.Load<AudioClip>(catalog[id].resource));
                string fingerprint = data.Length + ":" + string.Join(",", Enumerable.Range(0, 64).Select(i => Mathf.RoundToInt(data[i * data.Length / 64] * 4000)));
                Assert.That(fingerprints.TryGetValue(fingerprint, out string other), Is.False, id + " duplicates " + other);
                fingerprints[fingerprint] = id;
            }
        }

        [Test] public void ShakeTensionRisesAndEachElementHasItsOwnReleaseLayer()
        {
            float Brightness(string id)
            {
                var data = Samples(Resources.Load<AudioClip>("Aevareth/Audio/Sfx/" + id));
                double diff = 0, energy = 0;
                for (int i = 1; i < data.Length; i++) { diff += Math.Abs(data[i] - data[i - 1]); energy += Math.Abs(data[i]); }
                return (float)(diff / Math.Max(1e-9, energy));
            }
            Assert.That(Brightness(PrismCues.Shake(2)), Is.GreaterThan(Brightness(PrismCues.Shake(0))), "The third shake is more tense than the first.");
            var layers = Enum.GetValues(typeof(MapElement)).Cast<MapElement>().Select(PrismCues.Element).ToArray();
            Assert.That(layers.Distinct().Count(), Is.EqualTo(Elements.All.Count));
            Assert.That(layers.Select(id => Math.Round(Brightness(id), 2)).Distinct().Count(), Is.GreaterThanOrEqualTo(7), "Element layers are tonally different.");
        }

        [Test] public void CuesStayInsideTheVoiceBudgetAndTheirEventWindows()
        {
            float Length(string id) => Resources.Load<AudioClip>("Aevareth/Audio/Sfx/" + id).length;
            Assert.That(Length(PrismCues.Throw), Is.LessThanOrEqualTo(.6f), "Throw fits its 0.55 s flight.");
            Assert.That(Length(PrismCues.Absorb), Is.LessThanOrEqualTo(1.1f));
            Assert.That(Length(PrismCues.SummonMaterialize), Is.LessThanOrEqualTo(.8f), "Materialize follows the 0.42 s reveal.");
            foreach (string id in AllIds()) Assert.That(Length(id), Is.InRange(.08f, 2f), id);
            Assert.That(NonSkillSfxPlayer.VoiceLimit, Is.EqualTo(6), "Layered cues share the existing six-voice budget.");
        }
    }
}
