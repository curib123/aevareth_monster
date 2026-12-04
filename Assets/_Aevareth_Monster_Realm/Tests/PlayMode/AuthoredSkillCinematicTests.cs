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
            _skill = BattleSkills.Find("electric-lightning-dash");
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

        [UnityTest] public IEnumerator AuthoredSpriteTintRestoresOnDisableAndRecapturesAfterReenable()
        {
            var effect = Rect("Pooled authored effect", _arena);
            effect.sizeDelta = new Vector2(1080, 1920);
            var score = effect.gameObject.AddComponent<SkillAuthoredSequence>();
            var image = Rect("Tinted illustrated layer", effect).gameObject.AddComponent<Image>();
            var gradient = new Gradient();
            gradient.SetKeys(new[]
            {
                new GradientColorKey(new Color(1, .5f, .25f), 0),
                new GradientColorKey(new Color(.25f, 1, 1), 1)
            }, new[] { new GradientAlphaKey(.8f, 0), new GradientAlphaKey(.4f, 1) });
            score.Sprites = new[]
            {
                new SkillAuthoredSequence.SpriteTrack { Image = image, Frames = new[] { _sprite }, ColorOverLife = gradient }
            };
            foreach (Color authored in new[] { new Color(.8f, .6f, .4f, .75f), new Color(.2f, .4f, .7f, .6f) })
            {
                image.color = authored;
                effect.gameObject.SetActive(true);
                yield return null;
                score.Sample(new Vector2(200, 800), new Vector2(800, 1200), .5f, 2, .3f, .7f, false, false);
                Color expected = authored * gradient.Evaluate(.5f); expected.a *= .5f;
                for (int channel = 0; channel < 4; channel++)
                    Assert.That(image.color[channel], Is.EqualTo(expected[channel]).Within(.00001f));
                Assert.That(image.enabled, Is.True);

                effect.gameObject.SetActive(false);
                yield return null;
                Assert.That(image.color, Is.EqualTo(authored), "Native OnDisable restores the saved Image tint before pooling.");
                Assert.That(image.enabled, Is.False);
            }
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

        [UnityTest] public IEnumerator AuthoredAttacksKeepOpponentWorldPoseStillUntilContactInBothDirections()
        {
            ConfigureMotionScore(1);
            ConfigureNonidentityStagePose();
            foreach (bool enemy in new[] { false, true })
            {
                var source = enemy ? _target : _caster;
                var receiver = enemy ? _caster : _target;
                Vector2 sourceHome = source.rectTransform.anchoredPosition, receiverHome = receiver.rectTransform.anchoredPosition;
                Vector2 arenaHome = _arena.anchoredPosition;
                Vector3 arenaScale = _arena.localScale;
                Quaternion arenaRotation = _arena.localRotation;
                var sourceCorners = WorldCorners(source.rectTransform);
                var receiverCorners = WorldCorners(receiver.rectTransform);
                bool movedCaster = false, reactedTarget = false, accentedCamera = false;
                int commits = 0;
                var cast = _player.PlaySkill(_skill, source, receiver, null, enemy, 12, false,
                    () => { commits++; return new BattleCinematicPlayer.ImpactResult(true, 12, false); });
                try
                {
                    while (cast.MoveNext())
                    {
                        if (!_player.HasImpacted)
                        {
                            AssertWorldCorners(receiver.rectTransform, receiverCorners, "The waiting opponent must not inherit the caster's windup or travel.");
                            AssertPose(receiver.rectTransform, receiverHome, Vector3.one, Quaternion.identity);
                            AssertPose(_arena, arenaHome, arenaScale, arenaRotation);
                            movedCaster |= Vector2.Distance(source.rectTransform.anchoredPosition, sourceHome) > .01f;
                            Assert.That(commits, Is.Zero);
                        }
                        else
                        {
                            Assert.That(_player.NormalizedTime, Is.GreaterThanOrEqualTo(_catalog.Find(_skill.Id).ContactTime));
                            reactedTarget |= Vector2.Distance(receiver.rectTransform.anchoredPosition, receiverHome) > 1f;
                            accentedCamera |= Vector2.Distance(_arena.anchoredPosition, arenaHome) > .01f ||
                                Vector3.Distance(_arena.localScale, arenaScale) > .001f || Quaternion.Angle(_arena.localRotation, arenaRotation) > .1f;
                        }
                        yield return cast.Current;
                    }
                    Assert.That(movedCaster, Is.True, "Removing the shared windup must preserve the caster's own animation.");
                    Assert.That(reactedTarget, Is.True, "An attack still gives the receiver a local reaction after contact.");
                    Assert.That(accentedCamera, Is.False, "An impact belongs to the struck monster alone: the shared arena never moves for a hit.");
                    Assert.That(commits, Is.EqualTo(1));
                    AssertPose(_arena, arenaHome, arenaScale, arenaRotation);
                    AssertWorldCorners(source.rectTransform, sourceCorners, "The caster must return to its original world pose.");
                    AssertWorldCorners(receiver.rectTransform, receiverCorners, "The receiver must return to its original world pose.");
                }
                finally { (cast as System.IDisposable)?.Dispose(); }
            }
        }

        [UnityTest] public IEnumerator AuthoredAttacksHoldTheCasterAtItsContactPoseWhileTheTargetReacts()
        {
            var score = ConfigureMotionScore(1);
            // A curve that keeps changing well past contact: a frozen caster is only
            // provable if its pose genuinely stops tracking this curve after impact.
            score.CasterLift = AnimationCurve.Linear(0, 0, 1, 90);
            ConfigureNonidentityStagePose();
            foreach (bool enemy in new[] { false, true })
            {
                var source = enemy ? _target : _caster;
                var receiver = enemy ? _caster : _target;
                Vector2? frozenPosition = null;
                Quaternion? frozenRotation = null;
                Vector3? frozenScale = null;
                var cast = _player.PlaySkill(_skill, source, receiver, null, enemy, 12, false,
                    () => new BattleCinematicPlayer.ImpactResult(true, 12, false));
                try
                {
                    while (cast.MoveNext())
                    {
                        if (_player.HasImpacted)
                        {
                            if (frozenPosition == null)
                            {
                                frozenPosition = source.rectTransform.anchoredPosition;
                                frozenRotation = source.rectTransform.localRotation;
                                frozenScale = source.rectTransform.localScale;
                            }
                            else
                            {
                                Assert.That(Vector2.Distance(source.rectTransform.anchoredPosition, frozenPosition.Value), Is.LessThan(.001f),
                                    "The attacker must hold its at-contact pose while the struck monster is reacting, not animate alongside it.");
                                Assert.That(Quaternion.Angle(source.rectTransform.localRotation, frozenRotation.Value), Is.LessThan(.01f));
                                Assert.That(Vector3.Distance(source.rectTransform.localScale, frozenScale.Value), Is.LessThan(.0001f));
                            }
                        }
                        yield return cast.Current;
                    }
                    Assert.That(frozenPosition, Is.Not.Null, "The cast must reach its scheduled contact.");
                }
                finally { (cast as System.IDisposable)?.Dispose(); }
            }
        }

        [UnityTest] public IEnumerator AuthoredBuffAndShieldKeepOpponentAndCameraStillThroughoutBothDirections()
        {
            var score = ConfigureMotionScore(1);
            score.CasterLift = AnimationCurve.Linear(0, 0, 1, 16);
            var prototype = _catalog.Find(_skill.Id);
            ConfigureNonidentityStagePose();
            foreach (int skillIndex in new[] { 2, 3 })
            {
                var selfSkill = BattleSkills.Find(skillIndex == 2 ? "grass-grovebark-bulwark" : "grass-root-aegis");
                Assert.That(selfSkill.Kind, Is.EqualTo(skillIndex == 2 ? SkillKind.Buff : SkillKind.Shield));
                prototype.Configure(selfSkill, prototype.Graphic, null, null, null, null, null, 1f);
                foreach (bool enemy in new[] { false, true })
                {
                    var source = enemy ? _target : _caster;
                    var opponent = enemy ? _caster : _target;
                    Vector2 sourceHome = source.rectTransform.anchoredPosition, opponentHome = opponent.rectTransform.anchoredPosition;
                    Vector2 arenaHome = _arena.anchoredPosition;
                    Vector3 arenaScale = _arena.localScale;
                    Quaternion arenaRotation = _arena.localRotation;
                    var sourceCorners = WorldCorners(source.rectTransform);
                    var opponentCorners = WorldCorners(opponent.rectTransform);
                    bool movedCaster = false;
                    int commits = 0;
                    var cast = _player.PlaySkill(selfSkill, source, opponent, null, enemy, 0, false,
                        () => { commits++; return new BattleCinematicPlayer.ImpactResult(true, 0, false); });
                    try
                    {
                        while (cast.MoveNext())
                        {
                            AssertWorldCorners(opponent.rectTransform, opponentCorners, selfSkill.Kind + " must never move the waiting opponent, including after its self-effect applies.");
                            AssertPose(opponent.rectTransform, opponentHome, Vector3.one, Quaternion.identity);
                            AssertPose(_arena, arenaHome, arenaScale, arenaRotation);
                            movedCaster |= Vector2.Distance(source.rectTransform.anchoredPosition, sourceHome) > .01f;
                            yield return cast.Current;
                        }
                        Assert.That(movedCaster, Is.True, "A self-effect still animates its caster.");
                        Assert.That(commits, Is.EqualTo(1));
                        AssertPose(_arena, arenaHome, arenaScale, arenaRotation);
                        AssertWorldCorners(source.rectTransform, sourceCorners, "The self-effect caster must return to its original world pose.");
                        AssertWorldCorners(opponent.rectTransform, opponentCorners, "The opponent must remain in its original world pose.");
                    }
                    finally { (cast as System.IDisposable)?.Dispose(); }
                }
            }
        }

        [UnityTest] public IEnumerator ProfileAttacksKeepOpponentWorldPoseStillBeforeContactAndCancelCleanly()
        {
            yield return AssertPrecontactIndependenceAndCancellation();
        }

        [UnityTest] public IEnumerator FallbackAttacksKeepOpponentWorldPoseStillBeforeContactAndCancelCleanly()
        {
            _catalog.Find(_skill.Id).ConfigureCinematic(null);
            yield return AssertPrecontactIndependenceAndCancellation();
        }

        private IEnumerator AssertPrecontactIndependenceAndCancellation()
        {
            ConfigureNonidentityStagePose();
            foreach (bool enemy in new[] { false, true })
            {
                var source = enemy ? _target : _caster;
                var receiver = enemy ? _caster : _target;
                Vector2 sourceHome = source.rectTransform.anchoredPosition, receiverHome = receiver.rectTransform.anchoredPosition;
                Vector2 arenaHome = _arena.anchoredPosition;
                Vector3 arenaScale = _arena.localScale;
                Quaternion arenaRotation = _arena.localRotation;
                var sourceCorners = WorldCorners(source.rectTransform);
                var receiverCorners = WorldCorners(receiver.rectTransform);
                bool movedCaster = false, cancelled = false;
                int commits = 0;
                var cast = _player.PlaySkill(_skill, source, receiver, null, enemy, 12, false,
                    () => { commits++; return new BattleCinematicPlayer.ImpactResult(true, 12, false); });
                try
                {
                    while (cast.MoveNext())
                    {
                        Assert.That(_player.HasImpacted, Is.False);
                        AssertWorldCorners(receiver.rectTransform, receiverCorners, "The waiting opponent must remain still during pre-contact choreography.");
                        AssertPose(receiver.rectTransform, receiverHome, Vector3.one, Quaternion.identity);
                        AssertPose(_arena, arenaHome, arenaScale, arenaRotation);
                        movedCaster |= Vector2.Distance(source.rectTransform.anchoredPosition, sourceHome) > .01f ||
                            Vector3.Distance(source.rectTransform.localScale, Vector3.one) > .001f;
                        if (_player.NormalizedTime >= _catalog.Find(_skill.Id).ReleaseTime)
                        {
                            _player.ResetPresentation();
                            cancelled = true;
                            AssertPose(_arena, arenaHome, arenaScale, arenaRotation);
                            AssertWorldCorners(source.rectTransform, sourceCorners, "Cancelling before contact must restore the caster.");
                            AssertWorldCorners(receiver.rectTransform, receiverCorners, "Cancelling before contact must preserve the opponent.");
                            Assert.That(cast.MoveNext(), Is.False);
                            break;
                        }
                        yield return cast.Current;
                    }
                    Assert.That(movedCaster, Is.True);
                    Assert.That(cancelled, Is.True);
                    Assert.That(commits, Is.Zero, "Pre-contact cancellation cannot apply the attack.");
                }
                finally { (cast as System.IDisposable)?.Dispose(); }
            }
        }

        private void ConfigureNonidentityStagePose()
        {
            _root.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            _root.transform.localPosition = new Vector3(30, -20, 0);
            _root.transform.localScale = new Vector3(.7f, .8f, 1);
            _root.transform.localRotation = Quaternion.Euler(0, 0, -7);
            _arena.anchoredPosition = new Vector2(17, -23);
            _arena.localScale = new Vector3(.83f, .91f, 1);
            _arena.localRotation = Quaternion.Euler(0, 0, 4);
        }

        private static Vector3[] WorldCorners(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return corners;
        }

        private static void AssertWorldCorners(RectTransform rect, Vector3[] expected, string message)
        {
            var actual = WorldCorners(rect);
            for (int i = 0; i < actual.Length; i++)
                Assert.That(Vector3.Distance(actual[i], expected[i]), Is.LessThan(.001f), message + " Corner " + i);
        }

        private static void AssertPose(RectTransform rect, Vector2 position, Vector3 scale, Quaternion rotation)
        {
            Assert.That(Vector2.Distance(rect.anchoredPosition, position), Is.LessThan(.001f), rect.name + " local position");
            Assert.That(Vector3.Distance(rect.localScale, scale), Is.LessThan(.0001f), rect.name + " local scale");
            Assert.That(Quaternion.Angle(rect.localRotation, rotation), Is.LessThan(.1f), rect.name + " local rotation");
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
                        Assert.That(Vector2.Distance(_caster.rectTransform.anchoredPosition, casterHome), Is.GreaterThan(.01f));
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
                            AssertPose(_arena, Vector2.zero, Vector3.one, Quaternion.identity);
                            Assert.That(Vector2.Distance(source.rectTransform.anchoredPosition, sourceHome), Is.GreaterThan(0));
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
            => QuietCastPreservesIdentityAndExactImpact(_skill);

#if UNITY_EDITOR
        [UnityTest] public IEnumerator CrownwakeRoarRespectsReducedMotionAndFlash()
        {
            const string id = "light-crownwake-roar";
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(
                "Assets/_Aevareth_Monster_Realm/Prefabs/Skills/" + id + ".prefab");
            Assert.That(prefab, Is.Not.Null);
            _catalog.Configure(new[] { prefab });
            yield return QuietCastPreservesIdentityAndExactImpact(BattleSkills.Find(id));
        }
#endif

        private IEnumerator QuietCastPreservesIdentityAndExactImpact(BattleSkill skill)
        {
            string key = AevarethUiPreferences.ReducedFlashKey;
            bool hadPreference = PlayerPrefs.HasKey(key); int preference = PlayerPrefs.GetInt(key);
            PlayerPrefs.SetInt(key, 1); _player.ReducedMotion = true;
            Vector2 casterHome = _caster.rectTransform.anchoredPosition, targetHome = _target.rectTransform.anchoredPosition;
            var cast = _player.PlaySkill(skill, _caster, _target, null, false, 12, true);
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
            var unrelated = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(root + "fire-emberfist-flurry-release.wav");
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

#if UNITY_EDITOR
        [UnityTest] public IEnumerator RazorRefractCandidateCommitsOnceAndRestoresBothDirections()
            => RangedCastCommitsOnceAndRestoresBothDirections("glass-razor-refract");

        [UnityTest] public IEnumerator CrownwakeRoarCommitsOnceAndRestoresBothDirections()
            => RangedCastCommitsOnceAndRestoresBothDirections("light-crownwake-roar");

        private IEnumerator RangedCastCommitsOnceAndRestoresBothDirections(string id)
        {
            var skill = BattleSkillPipeline.Find(id);
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(
                "Assets/_Aevareth_Monster_Realm/Prefabs/Skills/" + id + ".prefab");
            Assert.That(prefab, Is.Not.Null);
            _catalog.Configure(new[] { prefab });
            _player.Configure(_catalog, _arena, Rect("Candidate effects", _arena), false);
            foreach (bool enemyCaster in new[] { false, true })
            {
                var caster = enemyCaster ? _target : _caster;
                var target = enemyCaster ? _caster : _target;
                Vector2 home = caster.rectTransform.anchoredPosition;
                Vector2 targetHome = target.rectTransform.anchoredPosition;
                int contacts = 0;
                BattleCinematicPlayer.ImpactResult Resolve()
                {
                    contacts++;
                    return new BattleCinematicPlayer.ImpactResult(true, 17, false);
                }

                var cancelled = _player.PlaySkill(skill, caster, target, null, enemyCaster, 0, false, Resolve);
                Assert.That(cancelled.MoveNext(), Is.True);
                _player.ResetPresentation();
                Assert.That(cancelled.MoveNext(), Is.False);
                Assert.That(contacts, Is.Zero);

                var cast = _player.PlaySkill(skill, caster, target, null, enemyCaster, 0, false, Resolve);
                try
                {
                    while (cast.MoveNext())
                    {
                        Assert.That(contacts, Is.EqualTo(_player.HasImpacted ? 1 : 0));
                        Assert.That(caster.rectTransform.anchoredPosition, Is.EqualTo(home));
                        if (!_player.HasImpacted) Assert.That(target.rectTransform.anchoredPosition, Is.EqualTo(targetHome));
                        yield return cast.Current;
                    }
                }
                finally { (cast as System.IDisposable)?.Dispose(); }
                Assert.That(contacts, Is.EqualTo(1));
                Assert.That(target.rectTransform.anchoredPosition, Is.EqualTo(targetHome));
                Assert.That(_player.IsPlaying, Is.False);
            }
        }
#endif

        private static RectTransform Rect(string name, Transform parent)
        {
            var child = new GameObject(name, typeof(RectTransform)); var rect = (RectTransform)child.transform;
            rect.SetParent(parent, false); return rect;
        }
    }
}
