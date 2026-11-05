using System.Collections;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Aevareth.Tests.PlayMode
{
    public sealed class AuthoredSkillCinematicTests
    {
        private GameObject _root;
        private BattleSkillPresentationCatalog _catalog;
        private BattleCinematicPlayer _player;
        private Image _caster, _target;
        private RectTransform _arena;
        private Texture2D _texture;
        private Sprite _sprite;
        private BattleSkill _skill;

        [SetUp] public void SetUp()
        {
            _root = new GameObject("Authored cinematic runtime", typeof(RectTransform), typeof(Canvas));
            ((RectTransform)_root.transform).sizeDelta = new Vector2(1080, 1920);
            _arena = Rect("Arena", _root.transform); _arena.sizeDelta = new Vector2(1080, 1920);
            _caster = Rect("Arbitrary caster", _arena).gameObject.AddComponent<Image>();
            _target = Rect("Arbitrary target", _arena).gameObject.AddComponent<Image>();
            _caster.rectTransform.anchoredPosition = new Vector2(300, 850);
            _target.rectTransform.anchoredPosition = new Vector2(800, 1300);
            _texture = new Texture2D(8, 8); _sprite = Sprite.Create(_texture, new Rect(0, 0, 8, 8), Vector2.one * .5f);
            _caster.sprite = _target.sprite = _sprite;
            _skill = BattleSkills.NativeLearnset(MapElement.Grass)[1];
            var prototype = Rect("Standalone shared skill", _root.transform).gameObject.AddComponent<BattleSkillPresentation>();
            prototype.Configure(_skill, prototype.gameObject.AddComponent<BattleSkillGraphic>(), null, null, null, null, null, 1f);
            prototype.ConfigureSequence(null, .09f, .35f, .64f, .84f, .8f, .08f);
            var ribbon = Rect("Cut in", prototype.transform).gameObject.AddComponent<SkillCinematicCutIn>();
            ribbon.Configure(SkillCinematicProfiles.For(_skill), Rect("Runtime portrait", ribbon.transform).gameObject.AddComponent<Image>(), null, null, null);
            prototype.ConfigureCinematic(ribbon); prototype.gameObject.SetActive(false);
            _catalog = ScriptableObject.CreateInstance<BattleSkillPresentationCatalog>(); _catalog.Configure(new[] { prototype });
            _player = _root.AddComponent<BattleCinematicPlayer>();
            _player.Configure(_catalog, _arena, Rect("Effects", _arena), false); _player.Muted = true; _player.ReducedMotion = false;
        }
        [TearDown] public void TearDown()
        {
            Object.DestroyImmediate(_root); Object.DestroyImmediate(_catalog); Object.DestroyImmediate(_sprite); Object.DestroyImmediate(_texture);
        }

        private SkillAuthoredSequence ConfigureMotionScore(float cameraStrength)
        {
            var prototype = _catalog.Find(_skill.Id);
            var score = prototype.gameObject.AddComponent<SkillAuthoredSequence>();
            score.CameraZoom = AnimationCurve.Linear(0, 1.12f, 1, 1.12f);
            score.CameraPanX = AnimationCurve.Linear(0, 24, 1, 24);
            score.CameraPanY = AnimationCurve.Linear(0, 12, 1, 12);
            score.CameraTilt = AnimationCurve.Linear(0, 2, 1, 2);
            score.CameraShake = AnimationCurve.Linear(0, 7, 1, 7);
            score.CasterAdvance = AnimationCurve.Linear(0, 0, 1, .3f);
            score.AuthoredTargetReaction = true;
            score.TargetRecoil = AnimationCurve.Linear(0, 30, 1, 30);
            score.TargetLift = AnimationCurve.Linear(0, 12, 1, 12);
            score.TargetLean = AnimationCurve.Linear(0, -6, 1, -6);
            score.TargetScaleX = AnimationCurve.Linear(0, 1.06f, 1, 1.06f);
            score.TargetScaleY = AnimationCurve.Linear(0, .94f, 1, .94f);
            prototype.ConfigureAuthoredSequence(score);
            prototype.ConfigureSequence(null, .09f, .35f, .64f, .84f, cameraStrength, .08f);
            return score;
        }

        [UnityTest] public IEnumerator AuthoredCameraStrengthZeroSuppressesEveryCameraChannelWithoutSuppressingImpact()
        {
            ConfigureMotionScore(0);
            int commits = 0;
            bool reacted = false;
            Vector2 home = _target.rectTransform.anchoredPosition;
            var cast = _player.PlaySkill(_skill, _caster, _target, null, false, 12, true,
                () => { commits++; return new BattleCinematicPlayer.ImpactResult(true, 12, true); });
            try
            {
                while (cast.MoveNext())
                {
                    Assert.That(_arena.localScale, Is.EqualTo(Vector3.one));
                    Assert.That(_arena.anchoredPosition, Is.EqualTo(Vector2.zero));
                    Assert.That(_arena.localRotation, Is.EqualTo(Quaternion.identity));
                    if (_player.HasImpacted) reacted |= _target.rectTransform.anchoredPosition.x > home.x + 20;
                    else Assert.That(_target.rectTransform.anchoredPosition, Is.EqualTo(home));
                    yield return cast.Current;
                }
                Assert.That(commits, Is.EqualTo(1));
                Assert.That(reacted, Is.True);
                Assert.That(_target.rectTransform.anchoredPosition, Is.EqualTo(home));
                Assert.That(_target.rectTransform.localScale, Is.EqualTo(Vector3.one));
                Assert.That(_target.rectTransform.localRotation, Is.EqualTo(Quaternion.identity));
            }
            finally { (cast as System.IDisposable)?.Dispose(); }
        }

        [UnityTest] public IEnumerator AuthoredRecoilMirrorsAndBlockedHitsStaySmallWhileCancellationRestoresPoses()
        {
            ConfigureMotionScore(1);
            foreach (bool enemy in new[] { false, true })
            foreach (bool blocked in new[] { false, true })
            {
                var source = enemy ? _target : _caster;
                var receiver = enemy ? _caster : _target;
                Vector2 sourceHome = source.rectTransform.anchoredPosition, receiverHome = receiver.rectTransform.anchoredPosition;
                int commits = 0;
                var cast = _player.PlaySkill(_skill, source, receiver, null, enemy, blocked ? 0 : 12, false,
                    () => { commits++; return new BattleCinematicPlayer.ImpactResult(true, blocked ? 0 : 12, false); });
                bool impacted = false;
                try
                {
                    while (cast.MoveNext())
                    {
                        if (_player.HasImpacted)
                        {
                            impacted = true;
                            float recoil = (receiver.rectTransform.anchoredPosition.x - receiverHome.x) * (enemy ? -1 : 1);
                            Assert.That(recoil, Is.EqualTo(blocked ? 5.4f : 30).Within(.01f));
                            Assert.That(receiver.rectTransform.localScale.y, Is.LessThan(1));
                            _player.ResetPresentation();
                            Assert.That(receiver.rectTransform.anchoredPosition, Is.EqualTo(receiverHome));
                            Assert.That(source.rectTransform.anchoredPosition, Is.EqualTo(sourceHome));
                            Assert.That(receiver.rectTransform.localScale, Is.EqualTo(Vector3.one));
                            Assert.That(receiver.rectTransform.localRotation, Is.EqualTo(Quaternion.identity));
                            Assert.That(_arena.localScale, Is.EqualTo(Vector3.one));
                            Assert.That(_arena.anchoredPosition, Is.EqualTo(Vector2.zero));
                            Assert.That(cast.MoveNext(), Is.False);
                            break;
                        }
                        Assert.That(receiver.rectTransform.anchoredPosition, Is.EqualTo(receiverHome));
                        yield return cast.Current;
                    }
                    Assert.That(impacted, Is.True);
                    Assert.That(commits, Is.EqualTo(1));
                }
                finally { (cast as System.IDisposable)?.Dispose(); }
            }
        }

        [UnityTest] public IEnumerator EnablingReducedMotionDuringAuthoredCastRestoresAllPosesAndStillCommitsOnce()
        {
            ConfigureMotionScore(1);
            Vector2 casterHome = _caster.rectTransform.anchoredPosition, targetHome = _target.rectTransform.anchoredPosition;
            int commits = 0;
            bool toggled = false;
            var cast = _player.PlaySkill(_skill, _caster, _target, null, false, 12, true,
                () => { commits++; return new BattleCinematicPlayer.ImpactResult(true, 12, true); });
            try
            {
                while (cast.MoveNext())
                {
                    if (!toggled && _player.NormalizedTime >= .2f)
                    {
                        Assert.That(_arena.localScale.x, Is.GreaterThan(1));
                        _player.ReducedMotion = true;
                        toggled = true;
                    }
                    if (toggled)
                    {
                        Assert.That(_arena.localScale, Is.EqualTo(Vector3.one));
                        Assert.That(_arena.anchoredPosition, Is.EqualTo(Vector2.zero));
                        Assert.That(_arena.localRotation, Is.EqualTo(Quaternion.identity));
                        Assert.That(_caster.rectTransform.anchoredPosition, Is.EqualTo(casterHome));
                        Assert.That(_target.rectTransform.anchoredPosition, Is.EqualTo(targetHome));
                        Assert.That(_target.rectTransform.localScale, Is.EqualTo(Vector3.one));
                        Assert.That(_target.rectTransform.localRotation, Is.EqualTo(Quaternion.identity));
                    }
                    yield return cast.Current;
                }
                Assert.That(toggled, Is.True);
                Assert.That(commits, Is.EqualTo(1));
            }
            finally { (cast as System.IDisposable)?.Dispose(); }
        }

        [UnityTest] public IEnumerator ProfileMovesInBothDirectionsButImpactKeepsAuthoredTimingAndInterruptionRestoresEverything()
        {
            float timeScale = Time.timeScale;
            for (int direction = 0; direction < 2; direction++)
            {
                var source = direction == 0 ? _caster : _target;
                var receiver = direction == 0 ? _target : _caster;
                Vector2 sourceHome = source.rectTransform.anchoredPosition, targetHome = receiver.rectTransform.anchoredPosition;
                var cast = _player.PlaySkill(_skill, source, receiver, null, direction != 0, 12, true);
                bool sawRibbon = false, sawImpact = false;
                try
                {
                    while (cast.MoveNext())
                    {
                        var instance = _arena.GetComponentInChildren<BattleSkillPresentation>();
                        if (instance.CinematicCutIn.Opacity > .05f)
                        {
                            sawRibbon = true;
                            Assert.That(instance.CinematicCutIn.CasterPortrait.sprite, Is.SameAs(_sprite));
                            Assert.That(_arena.anchoredPosition.x * (direction == 0 ? 1 : -1), Is.LessThan(0));
                        }
                        if (_player.NormalizedTime < .64f) Assert.That(_player.HasImpacted, Is.False);
                        if (_player.HasImpacted)
                        {
                            sawImpact = true;
                            Assert.That(_player.NormalizedTime, Is.EqualTo(.64f).Within(.001f));
                            Assert.That(instance.CinematicCutIn.Opacity, Is.Zero);
                            _player.ResetPresentation();
                            Assert.That(instance.CinematicCutIn.CasterPortrait.sprite, Is.Null);
                            Assert.That(instance.CinematicCutIn.Opacity, Is.Zero);
                            Assert.That(source.rectTransform.anchoredPosition, Is.EqualTo(sourceHome));
                            Assert.That(receiver.rectTransform.anchoredPosition, Is.EqualTo(targetHome));
                            Assert.That(_arena.anchoredPosition, Is.EqualTo(Vector2.zero));
                            Assert.That(_arena.localScale, Is.EqualTo(Vector3.one));
                            Assert.That(_arena.localRotation, Is.EqualTo(Quaternion.identity));
                            Assert.That(receiver.color, Is.EqualTo(Color.white));
                            Assert.That(cast.MoveNext(), Is.False);
                            break;
                        }
                        Assert.That(Time.timeScale, Is.EqualTo(timeScale));
                        yield return cast.Current;
                    }
                    Assert.That(sawRibbon && sawImpact, Is.True);
                }
                finally { (cast as System.IDisposable)?.Dispose(); }
            }
        }

        [UnityTest] public IEnumerator AuthoredDirectCastLeapsOnReleaseAndInterruptionRestoresThePose()
        {
            Vector2 home = _caster.rectTransform.anchoredPosition;
            Vector2 delta = _target.rectTransform.anchoredPosition - home;
            Vector2 strike = delta.normalized * Mathf.Min(delta.magnitude * .78f, Mathf.Max(0f, delta.magnitude - 150f));
            float greatestLift = 0f;
            var cast = _player.PlaySkill(_skill, _caster, _target, null, false, 12, false);
            try
            {
                while (cast.MoveNext())
                {
                    float time = _catalog.Find(_skill.Id).CanonicalTime(_player.NormalizedTime);
                    if (time > BattleCinematicPlayer.ReleaseTime && time < BattleCinematicPlayer.ContactTime)
                    {
                        float progress = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(
                            BattleCinematicPlayer.ReleaseTime, BattleCinematicPlayer.ContactTime, time));
                        greatestLift = Mathf.Max(greatestLift, _caster.rectTransform.anchoredPosition.y - home.y - strike.y * progress);
                    }
                    if (_player.HasImpacted) break;
                    yield return cast.Current;
                }
                Assert.That(greatestLift, Is.GreaterThan(6f));
                _player.ResetPresentation();
                Assert.That(_caster.rectTransform.anchoredPosition, Is.EqualTo(home));
                Assert.That(_caster.rectTransform.localScale, Is.EqualTo(Vector3.one));
                Assert.That(_caster.rectTransform.localRotation, Is.EqualTo(Quaternion.identity));
                Assert.That(cast.MoveNext(), Is.False);
            }
            finally { (cast as System.IDisposable)?.Dispose(); }
        }

        [UnityTest] public IEnumerator ReducedMotionAndFlashPreserveQuietIdentityAndExactImpactWithoutPoseOrTintChanges()
        {
            string key = AevarethUiPreferences.ReducedFlashKey;
            bool hadPreference = PlayerPrefs.HasKey(key); int preference = PlayerPrefs.GetInt(key);
            PlayerPrefs.SetInt(key, 1); _player.ReducedMotion = true;
            Vector2 casterHome = _caster.rectTransform.anchoredPosition, targetHome = _target.rectTransform.anchoredPosition;
            var cast = _player.PlaySkill(_skill, _caster, _target, null, false, 12, true);
            bool readable = false, impact = false;
            try
            {
                while (cast.MoveNext())
                {
                    var instance = _arena.GetComponentInChildren<BattleSkillPresentation>();
                    float opacity = instance.CinematicCutIn.Opacity;
                    if (opacity > .1f) readable = true;
                    Assert.That(opacity, Is.InRange(0, .46f));
                    Assert.That(_arena.localScale, Is.EqualTo(Vector3.one));
                    Assert.That(_arena.anchoredPosition, Is.EqualTo(Vector2.zero));
                    Assert.That(_caster.rectTransform.anchoredPosition, Is.EqualTo(casterHome));
                    Assert.That(_target.rectTransform.anchoredPosition, Is.EqualTo(targetHome));
                    Assert.That(_caster.color, Is.EqualTo(Color.white)); Assert.That(_target.color, Is.EqualTo(Color.white));
                    if (_player.HasImpacted) impact = true;
                    yield return cast.Current;
                }
                Assert.That(readable && impact, Is.True);
            }
            finally
            {
                (cast as System.IDisposable)?.Dispose();
                if (hadPreference) PlayerPrefs.SetInt(key, preference); else PlayerPrefs.DeleteKey(key);
            }
        }
        [UnityTest] public IEnumerator ASlowFrameBeforeCastCannotPrepayItsPresentationClock()
        {
            // Simulate synchronous scene/import work before this cast exists, then enter the
            // following frame with a large unscaledDeltaTime. That interval belongs to the host.
            System.Threading.Thread.Sleep(800);
            yield return null;
            Assert.That(Time.unscaledDeltaTime, Is.GreaterThan(.7f), "Exercise a genuinely slow preceding host frame.");
            var cast = _player.PlaySkill(_skill, _caster, _target, null, false, 12, false);
            double admitted = Time.realtimeSinceStartupAsDouble;
            try
            {
                Assert.That(cast.MoveNext(), Is.True);
                Assert.That(_player.NormalizedTime, Is.Zero);
                Assert.That(cast.MoveNext(), Is.True);
                Assert.That(_player.HasImpacted, Is.False, "Work before cast admission must never skip its anticipation/release.");
                Assert.That(_player.NormalizedTime, Is.LessThanOrEqualTo((float)(Time.realtimeSinceStartupAsDouble - admitted) / _catalog.Find(_skill.Id).Duration + .001f));
                _target.gameObject.SetActive(false);
                Assert.That(cast.MoveNext(), Is.False, "Target loss still cancels after the first resumed sample.");
                Assert.That(_player.IsPlaying, Is.False);
                Assert.That(_arena.localScale, Is.EqualTo(Vector3.one));
            }
            finally { _target.gameObject.SetActive(true); (cast as System.IDisposable)?.Dispose(); }
        }

        [UnityTest] public IEnumerator PhaseEnvelopesDuckPreparationKeepImpactIndependentAndMuteAllThreeVoices()
        {
            var audio = Rect("Owned skill voice", _root.transform).gameObject.AddComponent<AudioSource>();
            audio.playOnAwake = false; audio.volume = .2f;
            var authoredVoices=new AudioSource[]{audio,
                Rect("Release skill voice",audio.transform).gameObject.AddComponent<AudioSource>(),
                Rect("Impact skill voice",audio.transform).gameObject.AddComponent<AudioSource>()};
            foreach(var voice in authoredVoices){voice.playOnAwake=false;voice.spatialBlend=0;}
            typeof(BattleCinematicPlayer).GetField("_voices", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(_player, authoredVoices);
            typeof(BattleCinematicPlayer).GetField("_audio", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(_player, audio);
            var charge = AudioClip.Create("Test charge", 22050, 1, 22050, false);
            var release = AudioClip.Create("Test release", 22050, 1, 22050, false);
            var impact = AudioClip.Create("Test impact", 22050, 1, 22050, false);
            var recovery = AudioClip.Create("Test recovery", 22050, 1, 22050, false);
            var prototype = _catalog.Find(_skill.Id);
            prototype.Configure(_skill, prototype.Graphic, null, null, charge, release, impact, 1f, null, recovery);
            _player.Muted = false;
            var cast = _player.PlaySkill(_skill, _caster, _target, null, false, 12, false);
            bool recovered = false;
            try
            {
                while (cast.MoveNext())
                {
                    if (_player.NormalizedTime >= .64f && _player.NormalizedTime < .84f)
                        Assert.That(audio.volume, Is.Zero.Within(.00001f), "Charge yields its headroom at exact contact.");
                    if (_player.NormalizedTime >= .84f)
                    {
                        recovered = true;
                        var voices = _root.GetComponentsInChildren<AudioSource>(true);
                        Assert.That(voices.Length, Is.EqualTo(3));
                        Assert.That(audio.clip, Is.SameAs(recovery));
                        AudioSource impactVoice = null;
                        foreach (var voice in voices) if (voice.clip == impact) impactVoice = voice;
                        Assert.That(impactVoice, Is.Not.Null, "Recovery must not replace the independent contact voice.");
                        Assert.That(impactVoice.volume, Is.GreaterThan(0));
                        _player.Muted = true;
                        foreach (var voice in voices) { Assert.That(voice.mute, Is.True); Assert.That(voice.isPlaying, Is.False); }
                        _player.ResetPresentation();
                        foreach (var voice in voices) { Assert.That(voice.clip, Is.Null); Assert.That(voice.pitch, Is.EqualTo(1)); }
                        Assert.That(audio.volume, Is.EqualTo(.2f).Within(.00001f));
                        break;
                    }
                    yield return cast.Current;
                }
                Assert.That(recovered, Is.True);
            }
            finally
            {
                (cast as System.IDisposable)?.Dispose();
                Object.DestroyImmediate(charge); Object.DestroyImmediate(release); Object.DestroyImmediate(impact); Object.DestroyImmediate(recovery);
            }
        }

        [UnityTest] public IEnumerator InterruptedPostImpactIteratorCannotResetANewerCast()
        {
            var first = _player.PlaySkill(_skill, _caster, _target, null, false, 12, false);
            IEnumerator next = null;
            try
            {
                while (first.MoveNext() && !_player.HasImpacted) yield return first.Current;
                Assert.That(_player.HasImpacted, Is.True, "Exercise cancellation after contact and before recovery.");
                next = _player.PlaySkill(_skill, _caster, _target, null, false, 12, false);
                Assert.That(next.MoveNext(), Is.True);
                Assert.That(_player.IsPlaying, Is.True);
                Assert.That(first.MoveNext(), Is.False, "The suspended old cast must exit without dereferencing the reset presentation.");
                Assert.That(_player.IsPlaying, Is.True, "The old iterator must not reset the replacement cast.");
                Assert.That(next.MoveNext(), Is.True);
            }
            finally
            {
                (first as System.IDisposable)?.Dispose();
                (next as System.IDisposable)?.Dispose();
            }
        }

        [UnityTest] public IEnumerator ALongFrameStillPresentsEachAuthoredCueAtItsOwnPhase()
        {
            var audio = Rect("Hitch test voice", _root.transform).gameObject.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            var voices = new[] { audio, Rect("Release voice", audio.transform).gameObject.AddComponent<AudioSource>(),
                Rect("Impact voice", audio.transform).gameObject.AddComponent<AudioSource>() };
            typeof(BattleCinematicPlayer).GetField("_voices", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(_player, voices);
            typeof(BattleCinematicPlayer).GetField("_audio", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(_player, audio);
            var charge = AudioClip.Create("Hitch charge", 22050, 1, 22050, false);
            var release = AudioClip.Create("Hitch release", 22050, 1, 22050, false);
            var impact = AudioClip.Create("Hitch impact", 22050, 1, 22050, false);
            var recovery = AudioClip.Create("Hitch recovery", 22050, 1, 22050, false);
            var prototype = _catalog.Find(_skill.Id);
            prototype.Configure(_skill, prototype.Graphic, null, null, charge, release, impact, 1f, null, recovery);
            _player.Muted = false;
            var cast = _player.PlaySkill(_skill, _caster, _target, null, false, 12, false);
            try
            {
                Assert.That(cast.MoveNext(), Is.True);
                yield return new WaitForSecondsRealtime(1.1f);
                Assert.That(cast.MoveNext(), Is.True, "A stall longer than the cast must not skip its release.");
                Assert.That(_player.NormalizedTime, Is.EqualTo(prototype.ReleaseTime).Within(.0001f));
                Assert.That(_player.HasImpacted, Is.False);
                Assert.That(voices[1].clip, Is.SameAs(release));

                yield return new WaitForSecondsRealtime(1.1f);
                Assert.That(cast.MoveNext(), Is.True);
                Assert.That(_player.NormalizedTime, Is.EqualTo(prototype.ContactTime).Within(.0001f));
                Assert.That(_player.HasImpacted, Is.True);
                Assert.That(voices[2].clip, Is.SameAs(impact));

                yield return new WaitForSecondsRealtime(1.1f);
                Assert.That(cast.MoveNext(), Is.True);
                Assert.That(_player.NormalizedTime, Is.EqualTo(prototype.RecoveryTime).Within(.0001f));
                Assert.That(voices[0].clip, Is.SameAs(recovery));
            }
            finally
            {
                (cast as System.IDisposable)?.Dispose();
                Object.DestroyImmediate(charge); Object.DestroyImmediate(release);
                Object.DestroyImmediate(impact); Object.DestroyImmediate(recovery);
            }
        }

        [UnityTest] public IEnumerator WorldSfxVolumeChangesImmediatelyScaleActiveSkillVoicesWithoutUnmuting()
        {
            string key = AevarethUiPreferences.WorldSfxVolumeKey;
            bool existed = PlayerPrefs.HasKey(key); float previous = PlayerPrefs.GetFloat(key);
            string muteKey = AevarethUiPreferences.MutedKey;
            bool muteExisted = PlayerPrefs.HasKey(muteKey); int previousMute = PlayerPrefs.GetInt(muteKey);
            var audio = Rect("Skill volume test", _root.transform).gameObject.AddComponent<AudioSource>();
            audio.playOnAwake = false; audio.volume = .5f;
            var voices = new[] { audio, Rect("Release voice", audio.transform).gameObject.AddComponent<AudioSource>(),
                Rect("Impact voice", audio.transform).gameObject.AddComponent<AudioSource>() };
            typeof(BattleCinematicPlayer).GetField("_voices", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(_player, voices);
            typeof(BattleCinematicPlayer).GetField("_audio", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(_player, audio);
            var charge = AudioClip.Create("Volume charge", 22050, 1, 22050, false);
            var prototype = _catalog.Find(_skill.Id);
            prototype.Configure(_skill, prototype.Graphic, null, null, charge, null, null, 1f);
            IEnumerator cast = null;
            try
            {
                AevarethUiPreferences.WorldSfxVolume = 1f;
                _player.Muted = false;
                cast = _player.PlaySkill(_skill, _caster, _target, null, false, 12, false);
                Assert.That(cast.MoveNext(), Is.True);
                float fullVolume = .5f * BattleSoundMix.Sample(_skill, 0, false).y;
                Assert.That(audio.volume, Is.EqualTo(fullVolume).Within(.00001f));
                AevarethUiPreferences.WorldSfxVolume = .25f;
                Assert.That(audio.volume, Is.EqualTo(fullVolume * .25f).Within(.00001f), "Changing settings affects a cue already playing.");
                AevarethUiPreferences.WorldSfxVolume = 0f;
                Assert.That(audio.volume, Is.Zero.Within(.00001f));
                AevarethUiPreferences.WorldSfxVolume = .6f;
                Assert.That(audio.volume, Is.EqualTo(fullVolume * .6f).Within(.00001f));
                _player.Muted = true;
                AevarethUiPreferences.WorldSfxVolume = 1f;
                foreach (var voice in voices) Assert.That(voice.mute, Is.True, "Adjusting volume must not unmute the voices.");
                _player.Configure(_catalog, _arena, _arena, true);
                AevarethUiPreferences.Muted = false;
                foreach (var voice in voices) Assert.That(voice.mute, Is.False, "The shared sound setting reaches the skill voices.");
                AevarethUiPreferences.Muted = true;
                foreach (var voice in voices) Assert.That(voice.mute, Is.True);
                yield return null;
            }
            finally
            {
                (cast as System.IDisposable)?.Dispose();
                _player.ResetPresentation();
                Object.DestroyImmediate(charge);
                AevarethUiPreferences.WorldSfxVolume = existed ? previous : .8f;
                if (!existed) PlayerPrefs.DeleteKey(key);
                AevarethUiPreferences.Muted = muteExisted && previousMute != 0;
                if (!muteExisted) PlayerPrefs.DeleteKey(muteKey);
                PlayerPrefs.Save();
            }
        }

#if UNITY_EDITOR
        [UnityTest] public IEnumerator FirstCastPreloadsOnlyItsOwnImportedCuesBeforeTheClockStarts()
        {
            const string root = "Assets/_Aevareth_Monster_Realm/Audio/Skills/V2/";
            var selected = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(root + "grass-leaf-dart-release.wav");
            var unrelated = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(root + "fire-ember-shot-release.wav");
            Assert.That(selected, Is.Not.Null);
            Assert.That(unrelated, Is.Not.Null);
            bool selectedWasLoaded = selected.loadState == AudioDataLoadState.Loaded;
            bool unrelatedWasLoaded = unrelated.loadState == AudioDataLoadState.Loaded;
            var audio = Rect("Preload voice", _root.transform).gameObject.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            var voices = new[] { audio, Rect("Release voice", audio.transform).gameObject.AddComponent<AudioSource>(),
                Rect("Impact voice", audio.transform).gameObject.AddComponent<AudioSource>() };
            typeof(BattleCinematicPlayer).GetField("_voices", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(_player, voices);
            typeof(BattleCinematicPlayer).GetField("_audio", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(_player, audio);
            IEnumerator cast = null;
            try
            {
                if (selectedWasLoaded) selected.UnloadAudioData();
                if (unrelatedWasLoaded) unrelated.UnloadAudioData();
                Assert.That(selected.loadState, Is.EqualTo(AudioDataLoadState.Unloaded));
                Assert.That(unrelated.loadState, Is.EqualTo(AudioDataLoadState.Unloaded));
                var prototype = _catalog.Find(_skill.Id);
                prototype.Configure(_skill, prototype.Graphic, null, null, null, selected, null, 1f);
                _player.Muted = true;
                var mutedCast = _player.PlaySkill(_skill, _caster, _target, null, false, 12, false);
                try
                {
                    Assert.That(mutedCast.MoveNext(), Is.True);
                    Assert.That(selected.loadState, Is.EqualTo(AudioDataLoadState.Unloaded), "Muted casts do not load audio data.");
                }
                finally { (mutedCast as System.IDisposable)?.Dispose(); }
                _player.Muted = false;
                cast = _player.PlaySkill(_skill, _caster, _target, null, false, 12, false);
                Assert.That(cast.MoveNext(), Is.True);
                Assert.That(selected.loadState, Is.EqualTo(AudioDataLoadState.Loaded), "The release clip is ready before its phase begins.");
                Assert.That(unrelated.loadState, Is.EqualTo(AudioDataLoadState.Unloaded), "Other skills are not preloaded.");
                Assert.That(_player.NormalizedTime, Is.Zero);
                yield return null;
            }
            finally
            {
                (cast as System.IDisposable)?.Dispose();
                _player.ResetPresentation();
                if (selectedWasLoaded) selected.LoadAudioData(); else selected.UnloadAudioData();
                if (unrelatedWasLoaded) unrelated.LoadAudioData(); else unrelated.UnloadAudioData();
            }
        }
#endif

        [UnityTest] public IEnumerator ImpactCommandRunsOnceAndCancellationBeforeContactSpendsNothing()
        {
            int commits = 0;
            System.Func<BattleCinematicPlayer.ImpactResult> resolve = () =>
            {
                commits++;
                return new BattleCinematicPlayer.ImpactResult(true, 17, false);
            };
            var cancelled = _player.PlaySkill(_skill, _caster, _target, null, false, 0, false, resolve);
            Assert.That(cancelled.MoveNext(), Is.True);
            _player.ResetPresentation();
            Assert.That(cancelled.MoveNext(), Is.False);
            Assert.That(commits, Is.Zero);
            (cancelled as System.IDisposable)?.Dispose();
            var cast = _player.PlaySkill(_skill, _caster, _target, null, false, 0, false, resolve);
            try
            {
                while (cast.MoveNext())
                {
                    Assert.That(commits, Is.EqualTo(_player.HasImpacted ? 1 : 0));
                    yield return cast.Current;
                }
                Assert.That(commits, Is.EqualTo(1));
                Assert.That(_player.IsPlaying, Is.False);
            }
            finally { (cast as System.IDisposable)?.Dispose(); }
        }

        [UnityTest] public IEnumerator RejectedImpactCommandRestoresPosesWithoutFeedbackOrRetry()
        {
            int attempts = 0;
            Vector2 home = _caster.rectTransform.anchoredPosition;
            var cast = _player.PlaySkill(_skill, _caster, _target, null, false, 0, false, () =>
            {
                attempts++;
                return new BattleCinematicPlayer.ImpactResult(false, 0, false);
            });
            try { while (cast.MoveNext()) { Assert.That(_player.HasImpacted, Is.False); yield return cast.Current; } }
            finally { (cast as System.IDisposable)?.Dispose(); }
            Assert.That(attempts, Is.EqualTo(1));
            Assert.That(_caster.rectTransform.anchoredPosition, Is.EqualTo(home));
            Assert.That(_arena.localScale, Is.EqualTo(Vector3.one));
            Assert.That(_player.IsPlaying, Is.False);
        }

        private static RectTransform Rect(string name, Transform parent)
        {
            var child = new GameObject(name, typeof(RectTransform)); var rect = (RectTransform)child.transform;
            rect.SetParent(parent, false); return rect;
        }
    }
}
