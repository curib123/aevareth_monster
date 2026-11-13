using System;
using System.Collections;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.PlayMode
{
    public sealed class SkillComboSfxPlaybackTests
    {
        private GameObject _root;
        private BattleCinematicPlayer _player;
        private BattleSkillPresentation _prototype;
        private BattleSkillPresentationCatalog _catalog;
        private BattleSkill _skill;
        private Image _caster, _target;
        private AudioSource[] _voices;
        private AudioClip[] _clips;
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
            _root = new GameObject("Combo cue playback", typeof(RectTransform), typeof(Canvas), typeof(AudioListener));
            var arena = Rect("Arena", _root.transform); arena.sizeDelta = new Vector2(1080, 1920);
            _caster = Rect("Caster", arena).gameObject.AddComponent<Image>();
            _target = Rect("Target", arena).gameObject.AddComponent<Image>();
            _caster.rectTransform.anchoredPosition = new Vector2(300, 850);
            _target.rectTransform.anchoredPosition = new Vector2(800, 1300);
            _clips = new AudioClip[6];
            for (int i = 0; i < _clips.Length; i++) _clips[i] = AudioClip.Create("Phase " + i, 48000, 1, 48000, false);
            _skill = BattleSkills.Find("grass-leaf-dart");
            _prototype = Rect("Test presentation", _root.transform).gameObject.AddComponent<BattleSkillPresentation>();
            _prototype.Configure(_skill, null, null, null, _clips[0], _clips[1], _clips[2], 1f, _clips[3], _clips[4]);
            _prototype.gameObject.SetActive(false);
            _catalog = ScriptableObject.CreateInstance<BattleSkillPresentationCatalog>();
            _catalog.Configure(new[] { _prototype });
            _voices = new AudioSource[3];
            for (int i = 0; i < _voices.Length; i++)
            {
                _voices[i] = Rect("Voice " + i, _root.transform).gameObject.AddComponent<AudioSource>();
                _voices[i].playOnAwake = false; _voices[i].volume = .5f;
            }
            _player = _root.AddComponent<BattleCinematicPlayer>();
            var flags = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(BattleCinematicPlayer).GetField("_voices", flags).SetValue(_player, _voices);
            typeof(BattleCinematicPlayer).GetField("_audio", flags).SetValue(_player, _voices[0]);
            _player.Configure(_catalog, arena, Rect("Effects", arena), false);
            _player.Muted = false; _player.ReducedMotion = true;
        }

        [TearDown] public void TearDown()
        {
            if (_player != null) _player.ResetPresentation();
            Object.DestroyImmediate(_root); Object.DestroyImmediate(_catalog);
            if (_clips != null) foreach (var clip in _clips) Object.DestroyImmediate(clip);
            AevarethUiPreferences.Muted = _muted; AevarethUiPreferences.WorldSfxVolume = _volume;
        }

        private void ConfigureCombo() => _prototype.ConfigureComboImpactCue(_clips[5]);

        private IEnumerator Cast(int damage, bool combo, Func<BattleCinematicPlayer.ImpactResult> resolver = null, bool enemy = false) =>
            _player.PlaySkill(_skill, _caster, _target, null, enemy, damage, false, resolver, combo);

        private IEnumerator ExpectImpact(IEnumerator cast, AudioClip expected)
        {
            int contacts = 0;
            AudioClip last = null;
            while (cast.MoveNext())
            {
                if (_voices[2].clip != null && _voices[2].clip != last)
                {
                    contacts++;
                    Assert.That(_player.HasImpacted, Is.True);
                    Assert.That(_player.NormalizedTime, Is.EqualTo(_prototype.ContactTime).Within(1e-4f));
                    Assert.That(_voices[2].clip, Is.SameAs(expected));
                    Assert.That(_voices[2].pitch, Is.EqualTo(1f));
                    Assert.That(_voices[2].volume, Is.EqualTo(.5f * BattleSoundMix.Sample(_skill, expected == _clips[3] ? 3 : 2, false).y).Within(1e-5f));
                    Assert.That(_root.GetComponentsInChildren<AudioSource>(true).Length, Is.EqualTo(3));
                }
                last = _voices[2].clip;
                yield return cast.Current;
            }
            Assert.That(contacts, Is.EqualTo(1));
            foreach (var voice in _voices) { Assert.That(voice.isPlaying, Is.False); Assert.That(voice.clip, Is.Null); }
        }

        [UnityTest] public IEnumerator ContactResultSelectsComboNormalOrBlockedWithoutAddingAVoice()
        {
            ConfigureCombo();
            foreach (var outcome in new[] { (damage: 12, combo: true, initial: false), (damage: 12, combo: false, initial: true), (damage: 0, combo: true, initial: true) })
            {
                int resolutions = 0;
                var cast = Cast(0, outcome.initial, () =>
                {
                    resolutions++;
                    return new BattleCinematicPlayer.ImpactResult(true, outcome.damage, false, outcome.combo);
                });
                yield return ExpectImpact(cast, outcome.damage == 0 ? _clips[3] : outcome.combo ? _clips[5] : _clips[2]);
                Assert.That(resolutions, Is.EqualTo(1));
            }
        }

        [UnityTest] public IEnumerator ResolvedEnemyComboUsesTheOptionalImpact()
        {
            ConfigureCombo();
            yield return ExpectImpact(Cast(12, true, enemy: true), _clips[5]);
        }

        [UnityTest] public IEnumerator AnOlderPresentationWithoutAComboCueUsesItsNormalImpact()
        {
            yield return ExpectImpact(Cast(12, true), _clips[2]);
        }

        [UnityTest] public IEnumerator CancellingAComboSilencesItsVoiceAndTheNextNormalCastStartsCleanly()
        {
            ConfigureCombo();
            var cast = Cast(12, true);
            while (cast.MoveNext() && !_player.HasImpacted) yield return cast.Current;
            Assert.That(_voices[2].clip, Is.SameAs(_clips[5]));
            _player.ResetPresentation();
            foreach (var voice in _voices) { Assert.That(voice.isPlaying, Is.False); Assert.That(voice.clip, Is.Null); }
            Assert.That(cast.MoveNext(), Is.False);
            yield return ExpectImpact(Cast(12, false), _clips[2]);
        }
    }
}
