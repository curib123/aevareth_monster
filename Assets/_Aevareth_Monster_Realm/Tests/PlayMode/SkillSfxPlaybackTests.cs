#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Aevareth.Tests.PlayMode
{
    /// <summary>
    /// Casts every production skill through the real cast player with its saved prefab and imported cues,
    /// and watches the three skill voices frame by frame: each cue must start on its own presentation
    /// marker, once, on its own voice; the cast end must never stop audible material; blocked hits play the
    /// block cue; interruption silences everything at once and a recast starts cleanly.
    /// </summary>
    public sealed class SkillSfxPlaybackTests
    {
        private const string CatalogPath = "Assets/_Aevareth_Monster_Realm/Data/Adventure/Skills/ElementalSkillPresentations.asset";
        private GameObject _root;
        private BattleCinematicPlayer _player;
        private BattleSkillPresentationCatalog _catalog;
        private Image _caster, _target;
        private RectTransform _arena;
        private AudioSource[] _voices;
        private Texture2D _texture;
        private Sprite _sprite;
        private bool _muted;
        private float _volume;

        private static RectTransform Rect(string name, Transform parent)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }

        [SetUp] public void SetUp()
        {
            _muted = AevarethUiPreferences.Muted; _volume = AevarethUiPreferences.WorldSfxVolume;
            AevarethUiPreferences.Muted = false; AevarethUiPreferences.WorldSfxVolume = 1f;
            _root = new GameObject("Skill sfx playback", typeof(RectTransform), typeof(Canvas), typeof(AudioListener));
            ((RectTransform)_root.transform).sizeDelta = new Vector2(1080, 1920);
            _arena = Rect("Arena", _root.transform); _arena.sizeDelta = new Vector2(1080, 1920);
            _caster = Rect("Caster", _arena).gameObject.AddComponent<Image>();
            _target = Rect("Target", _arena).gameObject.AddComponent<Image>();
            _caster.rectTransform.anchoredPosition = new Vector2(300, 850);
            _target.rectTransform.anchoredPosition = new Vector2(800, 1300);
            _texture = new Texture2D(8, 8); _sprite = Sprite.Create(_texture, new Rect(0, 0, 8, 8), Vector2.one * .5f);
            _caster.sprite = _target.sprite = _sprite;
            var audio = Rect("Skill voice", _root.transform).gameObject.AddComponent<AudioSource>();
            audio.playOnAwake = false; audio.volume = .5f;
            _voices = new[] { audio, Rect("Release voice", audio.transform).gameObject.AddComponent<AudioSource>(),
                Rect("Impact voice", audio.transform).gameObject.AddComponent<AudioSource>() };
            foreach (var voice in _voices) voice.playOnAwake = false;
            _catalog = UnityEditor.AssetDatabase.LoadAssetAtPath<BattleSkillPresentationCatalog>(CatalogPath);
            Assert.That(_catalog, Is.Not.Null);
            _player = _root.AddComponent<BattleCinematicPlayer>();
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            typeof(BattleCinematicPlayer).GetField("_voices", flags).SetValue(_player, _voices);
            typeof(BattleCinematicPlayer).GetField("_audio", flags).SetValue(_player, audio);
            _player.Configure(_catalog, _arena, Rect("Effects", _arena), false);
            _player.Muted = false; _player.ReducedMotion = false;
        }

        [TearDown] public void TearDown()
        {
            if (_player != null) _player.ResetPresentation();
            Object.DestroyImmediate(_root); Object.DestroyImmediate(_sprite); Object.DestroyImmediate(_texture);
            AevarethUiPreferences.Muted = _muted; AevarethUiPreferences.WorldSfxVolume = _volume;
        }

        private struct Start { public int Voice; public AudioClip Clip; public float Time; public bool Impacted; public double At; }

        [System.Serializable] private sealed class SyncBeat { public float normalized, seconds; }
        [System.Serializable] private sealed class SyncCue { public string phase; public SyncBeat[] beats; }
        [System.Serializable] private sealed class SyncSkill { public string skill; public SyncCue[] cues; }
        [System.Serializable] private sealed class SyncFile { public SyncSkill[] skills; }

        private static IEnumerable<string> MultiHitAudioCases()
        {
            foreach (string id in new[]
            {
                "dark-nightclaw-triple", "light-prism-lance-salvo", "poison-venomthorn-spray", "psychic-echo-palm-series",
                "wood-heartwood-cadence", "air-spirewind-tornado", "ice-whitecrag-avalanche", "ice-needlestorm-rain"
            })
            foreach (string mode in new[] { "normal", "critical", "reduced" })
                yield return id + ":" + mode;
        }

        [UnityTest]
        public IEnumerator MultiHitLaterVisualBeatsKeepTheirBakedAudioOffsets([ValueSource(nameof(MultiHitAudioCases))] string castCase)
        {
            string[] parts = castCase.Split(':');
            var skill = BattleSkills.Find(parts[0]);
            var prefab = _catalog.Find(skill.Id);
            var sync = JsonUtility.FromJson<SyncFile>(File.ReadAllText("Assets/_Aevareth_Monster_Realm/Tests/Fixtures/skill-sfx-sync.json"));
            var beats = sync.skills.Single(s => s.skill == skill.Id).cues.Single(c => c.phase == "impact").beats;
            _player.ReducedMotion = parts[1] == "reduced";
            var cast = _player.PlaySkill(skill, _caster, _target, null, false, 12, parts[1] == "critical");
            double contactAt = -1;
            int next = 1;
            try
            {
                while (true)
                {
                    // Sample before MoveNext: the player advances its real clock immediately after resuming.
                    // Removing the current frame's visual overshoot avoids frame-rate/audio-buffer tolerances.
                    double sampledAt = Time.realtimeSinceStartupAsDouble;
                    if (!cast.MoveNext()) break;
                    if (contactAt < 0 && _player.HasImpacted)
                    {
                        contactAt = sampledAt;
                        Assert.That(_voices[2].clip, Is.SameAs(prefab.Cue(2)));
                        Assert.That(_voices[2].isPlaying, Is.True);
                    }
                    while (next < beats.Length && _player.NormalizedTime >= beats[next].normalized)
                    {
                        float overshoot = (_player.NormalizedTime - beats[next].normalized) * prefab.Duration;
                        double offset = sampledAt - contactAt - overshoot;
                        var active = _root.GetComponentsInChildren<BattleSkillPresentation>().Single(p => p.SkillId == skill.Id);
                        Assert.That(active.AuthoredSequence.StrikeMarkers[next], Is.EqualTo(beats[next].normalized).Within(.0001f));
                        Assert.That(active.AuthoredSequence.ImpactParticles.Any(t => t.System != null && t.System.particleCount > 0),
                            Is.True, castCase + " emits a particle accent on the later strike.");
                        Assert.That(offset, Is.EqualTo(beats[next].seconds).Within(.015),
                            castCase + " hit " + (next + 1) + " visual marker must meet its baked audio beat.");
                        next++;
                    }
                    yield return cast.Current;
                }
                Assert.That(next, Is.EqualTo(beats.Length), castCase + " sampled every later impact beat.");
            }
            finally { (cast as System.IDisposable)?.Dispose(); _player.ResetPresentation(); }
        }

        [UnityTest] public IEnumerator MultiHitShieldBreakSwitchesToTheDamagingAccentAtItsAuthoredOffset()
        {
            var skill = BattleSkills.Find("dark-nightclaw-triple");
            var prefab = _catalog.Find(skill.Id);
            int hit = 0;
            var cast = _player.PlaySkill(skill, _caster, _target, null, false, 0, false,
                () => new BattleCinematicPlayer.ImpactResult(true, 0, false),
                resolveNextStrike: index => { hit = index; return new BattleCinematicPlayer.ImpactResult(true, index == 2 ? 12 : 0, false); });
            bool checkedBreak = false;
            try
            {
                while (cast.MoveNext())
                {
                    if (_player.HasImpacted && hit < 2) Assert.That(_voices[2].clip, Is.SameAs(prefab.StrikeCue(true, hit)));
                    if (hit == 2 && !checkedBreak)
                    {
                        Assert.That(_voices[2].clip, Is.SameAs(prefab.StrikeCue(false, 2)), "A damaging later strike cannot keep playing the blocked sequence.");
                        Assert.That(_voices[2].timeSamples / (float)_voices[2].clip.frequency, Is.LessThan(.025),
                            "The saved later accent starts directly, never replaying the opening hit.");
                        checkedBreak = true;
                    }
                    yield return cast.Current;
                }
                Assert.That(checkedBreak, Is.True);
            }
            finally { (cast as System.IDisposable)?.Dispose(); _player.ResetPresentation(); }
        }

        [UnityTest] public IEnumerator MultiHitAudioWaitsForAcceptedMarkersAcrossAStall(
            [Values(false, true)] bool knockout, [Values(false, true)] bool critical, [Values(false, true)] bool reduced)
        {
            var skill = BattleSkills.Find("dark-nightclaw-triple");
            _player.ReducedMotion = reduced;
            int accepted = 0;
            var cast = _player.PlaySkill(skill, _caster, _target, null, false, 0, critical,
                () => { accepted++; return new BattleCinematicPlayer.ImpactResult(true, 12, critical); },
                resolveNextStrike: index => { if (!knockout) accepted++; return new BattleCinematicPlayer.ImpactResult(!knockout, 12, critical); });
            try
            {
                while (cast.MoveNext() && !_player.HasImpacted) yield return cast.Current;
                Assert.That(accepted, Is.EqualTo(1));
                double startDeadline = Time.realtimeSinceStartupAsDouble + .1;
                while (_voices[2].timeSamples == 0 && Time.realtimeSinceStartupAsDouble < startDeadline) yield return null;
                Assert.That(_voices[2].timeSamples, Is.GreaterThan(0), "Begin the stall after Unity has submitted the first sound to its audio thread.");
                Assert.That(_voices[2].clip, Is.SameAs(_catalog.Find(skill.Id).StrikeCue(false, 0)));
                Assert.That(_voices[2].clip.length, Is.LessThan(.2f), "A marker owns only its current accent.");
                double dspBefore = AudioSettings.dspTime;
                int sampleBefore = _voices[2].timeSamples;
                System.Threading.Thread.Sleep(300);
                double dspAfterSleep = AudioSettings.dspTime;
                int sampleAfterSleep = _voices[2].timeSamples;
                // Let Unity synchronize its audio-source status; the cast iterator remains suspended.
                yield return null;
                TestContext.WriteLine("DSP " + dspBefore + " -> " + dspAfterSleep + " -> " + AudioSettings.dspTime +
                    "; samples " + sampleBefore + " -> " + sampleAfterSleep + " -> " + _voices[2].timeSamples);
                Assert.That(accepted, Is.EqualTo(1));
                Assert.That(_voices[2].isPlaying, Is.False, "The audio thread must stop before the unconfirmed second accent, even when the main thread stalls.");
                while (cast.MoveNext()) yield return cast.Current;
                Assert.That(accepted, Is.EqualTo(knockout ? 1 : 3));
            }
            finally { (cast as System.IDisposable)?.Dispose(); _player.ResetPresentation(); }
        }

        [UnityTest] public IEnumerator SlowAcceptedContactDoesNotPrepayTheNextStrike()
        {
            var skill = BattleSkills.Find("dark-nightclaw-triple");
            double contact = -1, next = -1;
            var cast = _player.PlaySkill(skill, _caster, _target, null, false, 0, false,
                () => { System.Threading.Thread.Sleep(100); contact = Time.realtimeSinceStartupAsDouble; return new BattleCinematicPlayer.ImpactResult(true, 12, false); },
                resolveNextStrike: index => { if (index == 1) next = Time.realtimeSinceStartupAsDouble; return new BattleCinematicPlayer.ImpactResult(true, 12, false); });
            try
            {
                while (cast.MoveNext()) yield return cast.Current;
                Assert.That(next - contact, Is.GreaterThanOrEqualTo(_catalog.Find(skill.Id).StrikeCue(false, 0).length - .015),
                    "Saving the accepted turn cannot consume the first impact accent's playback window.");
            }
            finally { (cast as System.IDisposable)?.Dispose(); _player.ResetPresentation(); }
        }

        /// <summary>Drives one cast, recording every cue start and the audio still left in each voice when the cast stops.</summary>
        private IEnumerator Cast(BattleSkill skill, int damage, List<Start> starts, List<string> cut)
        {
            var playing = new AudioClip[3];
            var startedAt = new double[3];
            var cast = _player.PlaySkill(skill, _caster, _target, null, false, damage, false);
            double last = 0;
            while (cast.MoveNext())
            {
                double now = Time.realtimeSinceStartupAsDouble;
                for (int v = 0; v < 3; v++)
                {
                    var clip = _voices[v].isPlaying ? _voices[v].clip : null;
                    if (clip != null && clip != playing[v])
                    {
                        starts.Add(new Start { Voice = v, Clip = clip, Time = _player.NormalizedTime, Impacted = _player.HasImpacted, At = now });
                        startedAt[v] = now;
                    }
                    playing[v] = clip;
                }
                last = now;
                yield return cast.Current;
            }
            // The cast has ended and stopped its voices: whatever each cue had left was cut.
            for (int v = 0; v < 3; v++)
            {
                var clip = playing[v];
                if (clip == null) continue;
                int position = (int)((last - startedAt[v]) * clip.frequency);
                if (position >= clip.samples) continue;
                var data = new float[clip.samples];
                clip.GetData(data, 0);
                double energy = 0;
                for (int i = position; i < data.Length; i++) energy += data[i] * data[i];
                double level = 10 * System.Math.Log10(energy / System.Math.Max(1, data.Length - position) + 1e-14);
                if (level > -36) cut.Add(skill.Id + " voice " + v + " " + clip.name + " cut at " + level.ToString("0.0") + " dBFS");
            }
            foreach (var voice in _voices) Assert.That(voice.isPlaying, Is.False, skill.Id + " left a voice playing after the cast.");
        }

        private static IEnumerable<string> ProductionAudioCases() => BattleSkills.All
            .Where(skill => skill.Readiness != SkillReadiness.ReadyForVisualProduction)
            .Select(skill => skill.Id);

        [UnityTest] public IEnumerator EveryProductionCastStartsEachCueOnItsOwnMarkerOnceAndNeverCutsAudibleSound(
            [ValueSource(nameof(ProductionAudioCases))] string skillId)
        {
            var cut = new List<string>();
            var skill = BattleSkills.Find(skillId);
            var prefab = _catalog.Find(skill.Id);
            Assert.That(prefab, Is.Not.Null, skill.Id);
            foreach (var clip in new[] { prefab.Cue(0), prefab.Cue(1), prefab.Cue(2), prefab.RecoveryCue }) clip.LoadAudioData();
            var starts = new List<Start>();
            double duckBefore = AevarethAudioDirector.LastImpactDuckAt;
            yield return Cast(skill, 12, starts, cut);
            bool support = skill.Kind == SkillKind.Buff || skill.Kind == SkillKind.Shield ||
                skill.Kind == SkillKind.Debuff && skill.PowerPercent == 0;
            if (support)
                Assert.That(AevarethAudioDirector.LastImpactDuckAt, Is.EqualTo(duckBefore), skill.Id + " is not a hit: no music duck.");
            else
                Assert.That(AevarethAudioDirector.LastImpactDuckAt, Is.EqualTo(starts[2].At).Within(.05),
                    skill.Id + " ducks the music on its contact frame.");
            var expected = new[]
            {
                (voice: 0, clip: prefab.Cue(0), time: 0f),
                (voice: 1, clip: prefab.Cue(1), time: prefab.ReleaseTime),
                (voice: 2, clip: prefab.Cue(2), time: prefab.ContactTime),
                (voice: 0, clip: prefab.RecoveryCue, time: prefab.RecoveryTime),
            };
            Assert.That(starts.Count, Is.EqualTo(4), skill.Id + " should start exactly four cues (charge, release, impact, recovery).");
            for (int i = 0; i < expected.Length; i++)
            {
                Assert.That(starts[i].Voice, Is.EqualTo(expected[i].voice), skill.Id + " cue " + i + " voice");
                Assert.That(starts[i].Clip, Is.SameAs(expected[i].clip), skill.Id + " cue " + i + " clip");
                Assert.That(starts[i].Time, Is.EqualTo(expected[i].time).Within(1e-4f),
                    skill.Id + " cue " + i + " must start on its presentation marker frame.");
            }
            Assert.That(starts[2].Impacted, Is.True, skill.Id + " impact plays with the resolved hit.");
            // Real time between two mid-cast cues (both observed after a frame, so equally late): the release
            // cue's baked flight lasts exactly this long, so the impact must not arrive early.
            Assert.That(starts[2].At - starts[1].At, Is.GreaterThanOrEqualTo((prefab.ContactTime - prefab.ReleaseTime) * prefab.Duration - .02),
                skill.Id + " impact came before the release cue's flight ended.");
            Assert.That(cut, Is.Empty, string.Join("\n", cut));
        }


        [UnityTest] public IEnumerator ABlockedAttackPlaysItsBlockCueOnTheContactFrame()
        {
            var skill = BattleSkills.Find("air-skyfang-blitz");
            var prefab = _catalog.Find(skill.Id);
            var starts = new List<Start>();
            var cut = new List<string>();
            double duckBefore = AevarethAudioDirector.LastImpactDuckAt;
            yield return Cast(skill, 0, starts, cut);
            Assert.That(AevarethAudioDirector.LastImpactDuckAt, Is.EqualTo(duckBefore), "A blocked strike does not duck the music.");
            var impact = starts.Find(s => s.Voice == 2);
            Assert.That(impact.Clip, Is.SameAs(prefab.Cue(3)));
            Assert.That(impact.Time, Is.EqualTo(prefab.ContactTime).Within(1e-4f));
            Assert.That(cut, Is.Empty, string.Join("\n", cut));
        }

        [UnityTest] public IEnumerator InterruptionSilencesEveryVoiceAtOnceAndARecastStartsClean()
        {
            var skill = BattleSkills.Find("dark-moonclaw-rend");
            var prefab = _catalog.Find(skill.Id);
            var cast = _player.PlaySkill(skill, _caster, _target, null, false, 12, false);
            while (cast.MoveNext() && !_player.HasImpacted) yield return cast.Current;
            Assert.That(_voices[2].isPlaying, Is.True, "The impact cue should be playing.");
            _player.ResetPresentation();
            foreach (var voice in _voices) { Assert.That(voice.isPlaying, Is.False); Assert.That(voice.clip, Is.Null); }
            Assert.That(cast.MoveNext(), Is.False, "The interrupted cast must not resume.");
            var starts = new List<Start>();
            var cut = new List<string>();
            yield return Cast(skill, 12, starts, cut);
            Assert.That(starts.Count, Is.EqualTo(4));
            Assert.That(starts[0].Clip, Is.SameAs(prefab.Cue(0)));
            Assert.That(starts[0].Time, Is.Zero);
            Assert.That(cut, Is.Empty, string.Join("\n", cut));
        }
    }
}
#endif
