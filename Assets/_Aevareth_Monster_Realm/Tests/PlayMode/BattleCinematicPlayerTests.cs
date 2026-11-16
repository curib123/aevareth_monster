using System.Collections;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Aevareth.Tests.PlayMode
{
    public sealed class BattleCinematicPlayerTests
    {
        // Stable role fixtures: learnset ordering changes with authored progression.
        private static readonly BattleSkill[] FixtureSkills = {
            BattleSkills.Find("grass-leaf-dart"), BattleSkills.Find("electric-lightning-dash"),
            BattleSkills.Find("grass-grovebark-bulwark"), BattleSkills.Find("grass-root-aegis"),
            BattleSkills.Find("grass-thornbind"), BattleSkills.Find("grass-seed-lance") };
        private GameObject _root;
        private BattleSkillPresentationCatalog _catalog;
        private BattleCinematicPlayer _player;
        private Image _caster;
        private Image _target;
        private RectTransform _arena;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("Cinematic test", typeof(RectTransform), typeof(Canvas));
            _arena = Child("Arena");
            _arena.sizeDelta = new Vector2(1080, 1920);
            _caster = Child("Caster", _arena).gameObject.AddComponent<Image>();
            _target = Child("Target", _arena).gameObject.AddComponent<Image>();
            _caster.rectTransform.anchoredPosition = new Vector2(300, 850);
            _target.rectTransform.anchoredPosition = new Vector2(800, 1300);
            RectTransform effectRoot = Child("Effects", _arena);
            _catalog = ScriptableObject.CreateInstance<BattleSkillPresentationCatalog>();
            var prototypes = new BattleSkillPresentation[6];
            for (int index = 0; index < prototypes.Length; index++)
            {
                BattleSkill skill = FixtureSkills[index];
                var prototype = Child("Skill prototype " + index).gameObject.AddComponent<BattleSkillPresentation>();
                var graphic = prototype.gameObject.AddComponent<BattleSkillGraphic>();
                prototype.Configure(skill, graphic, null, null, null, null, null, 1.2f);
                prototype.gameObject.SetActive(false);
                prototypes[index] = prototype;
            }
            _catalog.Configure(prototypes);
            _player = _root.AddComponent<BattleCinematicPlayer>();
            _player.Configure(_catalog, _arena, effectRoot, false);
            _player.Muted = true;
            _player.ReducedMotion = false;
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_root);
            Object.DestroyImmediate(_catalog);
        }

        [UnityTest]
        public IEnumerator ResetCancelsAnExternallyOwnedIteratorAndRestoresArenaAndFighters()
        {
            Vector2 casterOrigin = _caster.rectTransform.anchoredPosition;
            Vector2 targetOrigin = _target.rectTransform.anchoredPosition;
            Vector3 arenaScale = _arena.localScale;
            IEnumerator cast = _player.PlaySkill(FixtureSkills[0],
                _caster, _target, null, false, 12, true);
            Assert.That(cast.MoveNext(), Is.True);
            yield return null;
            Assert.That(_player.IsPlaying, Is.True);
            _player.ResetPresentation();
            Assert.That(_player.IsPlaying, Is.False);
            Assert.That(_caster.rectTransform.anchoredPosition, Is.EqualTo(casterOrigin));
            Assert.That(_target.rectTransform.anchoredPosition, Is.EqualTo(targetOrigin));
            Assert.That(_arena.localScale, Is.EqualTo(arenaScale));
            Assert.That(_target.color, Is.EqualTo(Color.white));
            Assert.That(cast.MoveNext(), Is.False, "A stale caller must not restart effects after reset.");
            Assert.That(_player.GetComponentsInChildren<BattleSkillPresentation>(false), Is.Empty);
        }

        [UnityTest]
        public IEnumerator RecastingUsesTheSamePrefabInstanceAndDisableCleansIt()
        {
            BattleSkill skill = FixtureSkills[0];
            IEnumerator first = _player.PlaySkill(skill, _caster, _target, null, false, 4, false);
            first.MoveNext();
            yield return null;
            BattleSkillPresentation effect = _root.GetComponentInChildren<BattleSkillPresentation>(false);
            Assert.That(effect, Is.Not.Null);
            _player.ResetPresentation();
            IEnumerator second = _player.PlaySkill(skill, _target, _caster, null, true, 0, false);
            second.MoveNext();
            Assert.That(_root.GetComponentInChildren<BattleSkillPresentation>(false), Is.SameAs(effect));
            _player.enabled = false;
            Assert.That(_player.IsPlaying, Is.False);
            Assert.That(effect.gameObject.activeSelf, Is.False);
            Assert.That(second.MoveNext(), Is.False);
        }

        [UnityTest]
        public IEnumerator DirectStrikeClosesTheDistanceForEitherCasterAndReturnsHome()
        {
            for (int direction = 0; direction < 2; direction++)
            {
                Image caster = direction == 0 ? _caster : _target;
                Image target = direction == 0 ? _target : _caster;
                Vector2 origin = caster.rectTransform.anchoredPosition;
                Vector2 defender = target.rectTransform.anchoredPosition;
                float initialDistance = Vector2.Distance(origin, defender);
                bool contacted = false;
                IEnumerator cast = _player.PlaySkill(FixtureSkills[1],
                    caster, target, null, direction != 0, 12, false);
                try
                {
                    while (cast.MoveNext())
                    {
                        if (!contacted && _player.NormalizedTime >= 0.53f)
                        {
                            contacted = true;
                            Assert.That(Vector2.Distance(caster.rectTransform.anchoredPosition, defender),
                                Is.LessThan(initialDistance * 0.45f), "A contact strike must reach the defender.");
                        }
                        yield return cast.Current;
                    }
                    Assert.That(contacted, Is.True);
                    Assert.That(caster.rectTransform.anchoredPosition, Is.EqualTo(origin));
                    Assert.That(target.rectTransform.anchoredPosition, Is.EqualTo(defender));
                }
                finally { (cast as System.IDisposable)?.Dispose(); }
            }
        }

        [UnityTest]
        public IEnumerator PlayerDirectStrikeMatchesDistanceDepthAndRestoresWhileRangedStaysUnscaled()
        {
            var texture = new Texture2D(64, 64);
            var sprite = Sprite.Create(texture, new Rect(0, 0, 64, 64), Vector2.one * .5f);
            var layout = _root.AddComponent<BattleStageLayout>();
            _caster.sprite = _target.sprite = sprite;
            _caster.rectTransform.sizeDelta = new Vector2(190f, 190f);
            _target.rectTransform.sizeDelta = new Vector2(170f, 170f);
            try
            {
                BattleSkill direct = FixtureSkills[1];
                Assert.That(direct.Kind, Is.EqualTo(SkillKind.Direct));
                Vector2 origin = _caster.rectTransform.anchoredPosition;
                Vector2 strike = layout.DirectStrikeDisplacement(_caster, _target);
                Assert.That(strike.sqrMagnitude, Is.GreaterThan(1f));
                bool approached = false, impacted = false, recovered = false;
                IEnumerator cast = _player.PlaySkill(direct, _caster, _target, layout, false, 12, false);
                try
                {
                    while (cast.MoveNext())
                    {
                        if (_player.IsPlaying && _player.NormalizedTime >= _catalog.Find(direct.Id).ReleaseTime)
                        {
                            float advance = Mathf.Clamp01(Vector2.Dot(
                                _caster.rectTransform.anchoredPosition - origin, strike) / strike.sqrMagnitude);
                            float depth = Mathf.Lerp(1f, layout.DirectStrikeFarScale,
                                Mathf.SmoothStep(0f, 1f, advance));
                            Assert.That(_caster.rectTransform.localScale.x, Is.EqualTo(depth).Within(.03f),
                                "The monster's size follows its traveled distance, not a fixed animation time.");
                            Assert.That(_caster.rectTransform.localScale.y, Is.EqualTo(depth).Within(.03f),
                                "Perspective remains uniform so the artwork is not stretched.");
                            if (!_player.HasImpacted && advance > .15f && advance < .9f) approached = true;
                            if (_player.HasImpacted && !impacted)
                            {
                                impacted = true;
                                Assert.That(advance, Is.GreaterThan(.9f));
                                Assert.That(_caster.rectTransform.localScale.x,
                                    Is.EqualTo(layout.DirectStrikeFarScale).Within(.03f),
                                    "At contact the foreground player matches the authored far-plane depth.");
                            }
                            if (impacted && advance > .05f && advance < .85f) recovered = true;
                        }
                        yield return cast.Current;
                    }
                }
                finally { (cast as System.IDisposable)?.Dispose(); }
                Assert.That(approached, Is.True, "The approach should animate through intermediate scales.");
                Assert.That(impacted, Is.True, "The far-plane size should be reached at impact.");
                Assert.That(recovered, Is.True, "The recovery should grow the player on the way home.");
                Assert.That(_caster.rectTransform.anchoredPosition, Is.EqualTo(origin));
                Assert.That(_caster.rectTransform.localScale, Is.EqualTo(Vector3.one));

                BattleSkill ranged = FixtureSkills[0];
                Assert.That(ranged.Kind, Is.EqualTo(SkillKind.Ranged));
                IEnumerator shot = _player.PlaySkill(ranged, _caster, _target, layout, false, 12, false);
                try
                {
                    while (shot.MoveNext())
                    {
                        Assert.That(_caster.rectTransform.localScale.x, Is.InRange(.96f, 1.04f),
                            "Ranged skills must not inherit direct-attack depth scaling.");
                        yield return shot.Current;
                    }
                }
                finally { (shot as System.IDisposable)?.Dispose(); }
                Assert.That(_caster.rectTransform.localScale, Is.EqualTo(Vector3.one));
            }
            finally
            {
                _caster.sprite = _target.sprite = null;
                Object.DestroyImmediate(sprite);
                Object.DestroyImmediate(texture);
            }
        }

        [UnityTest]
        public IEnumerator DirectStrikeKeepsVisibleMonstersApartForBothDirectionsAndSizes()
        {
            var texture = new Texture2D(64, 64);
            var sprite = Sprite.Create(texture, new Rect(0, 0, 64, 64), Vector2.one * .5f);
            var layout = _root.AddComponent<BattleStageLayout>();
            _caster.sprite = _target.sprite = sprite;
            try
            {
                foreach (Vector2 sizes in new[] { new Vector2(420, 320), new Vector2(500, 300) })
                {
                    _caster.rectTransform.sizeDelta = new Vector2(sizes.x, 400);
                    _target.rectTransform.sizeDelta = new Vector2(sizes.y, 300);
                    foreach (bool enemy in new[] { false, true })
                    {
                        Image caster = enemy ? _target : _caster;
                        Image target = enemy ? _caster : _target;
                        Vector2 home = caster.rectTransform.anchoredPosition;
                        float startDistance = Mathf.Abs(target.rectTransform.anchoredPosition.x - home.x);
                        bool impact = false;
                        var cast = _player.PlaySkill(FixtureSkills[1],
                            caster, target, layout, enemy, 12, false);
                        try
                        {
                            while (cast.MoveNext())
                            {
                                if (_player.HasImpacted)
                                {
                                    impact = true;
                                    float gap = Mathf.Abs(target.rectTransform.anchoredPosition.x - caster.rectTransform.anchoredPosition.x) -
                                        (caster.rectTransform.rect.width * Mathf.Abs(caster.rectTransform.localScale.x) +
                                         target.rectTransform.rect.width * Mathf.Abs(target.rectTransform.localScale.x)) * .5f;
                                    Assert.That(gap, Is.GreaterThan(0f), "The visible monsters must not overlap at contact.");
                                    Assert.That(Mathf.Abs(caster.rectTransform.anchoredPosition.x - home.x), Is.GreaterThan(40f),
                                        "The caster should still visibly approach when there is room.");
                                    Assert.That(Mathf.Abs(target.rectTransform.anchoredPosition.x - caster.rectTransform.anchoredPosition.x),
                                        Is.LessThan(startDistance));
                                    break;
                                }
                                yield return cast.Current;
                            }
                            Assert.That(impact, Is.True);
                        }
                        finally { (cast as System.IDisposable)?.Dispose(); }
                        Assert.That(caster.rectTransform.anchoredPosition, Is.EqualTo(home));
                    }
                }
            }
            finally { Object.DestroyImmediate(sprite); Object.DestroyImmediate(texture); }
        }

        [Test]
        public void DirectStrikeRespectsAuthoredVisibleBoundsAndDoesNotWorsenExistingOverlap()
        {
            var texture = new Texture2D(64, 64);
            var sprite = Sprite.Create(texture, new Rect(0, 0, 64, 64), Vector2.one * .5f);
            var layout = _root.AddComponent<BattleStageLayout>();
            _caster.sprite = _target.sprite = sprite;
            _caster.rectTransform.sizeDelta = _target.rectTransform.sizeDelta = new Vector2(500, 300);
            try
            {
                Assert.That(layout.DirectStrikeDisplacement(_caster, _target), Is.EqualTo(Vector2.zero),
                    "Already-touching full silhouettes should not be pushed further together.");
                layout.ConfigureSpriteBounds(new[] { sprite }, new[] { new Rect(.25f, 0f, .5f, 1f) });
                Vector2 move = layout.DirectStrikeDisplacement(_caster, _target);
                Assert.That(move.x, Is.GreaterThan(200f), "Transparent sprite padding must not prevent an approach.");
                float remaining = Mathf.Abs(_target.rectTransform.anchoredPosition.x - _caster.rectTransform.anchoredPosition.x - move.x);
                Assert.That(remaining, Is.GreaterThanOrEqualTo(265.999f));
            }
            finally { Object.DestroyImmediate(sprite); Object.DestroyImmediate(texture); }
        }

        [UnityTest]
        public IEnumerator SkillReleaseMovesTheCasterAccordingToItsRoleAndRestoresItsPose()
        {
            // Exercise real coroutine playback: ranged recoil, direct leap, and
            // calm support lift must all happen before the impact event.
            foreach (int index in new[] { 0, 1, 2, 3, 5 })
            {
                BattleSkill skill = FixtureSkills[index];
                Vector2 origin = _caster.rectTransform.anchoredPosition;
                Vector2 target = _target.rectTransform.anchoredPosition;
                Vector2 delta = target - origin;
                Vector2 strike = delta.normalized * Mathf.Min(delta.magnitude * .78f, Mathf.Max(0f, delta.magnitude - 150f));
                float greatest = 0f;
                var cast = _player.PlaySkill(skill, _caster, _target, null, false, 12, false);
                try
                {
                    while (cast.MoveNext())
                    {
                        float time = _catalog.Find(skill.Id).CanonicalTime(_player.NormalizedTime);
                        if (time > BattleCinematicPlayer.ReleaseTime && time < BattleCinematicPlayer.ContactTime)
                        {
                            Vector2 movement = _caster.rectTransform.anchoredPosition - origin;
                            if (skill.Kind == SkillKind.Direct)
                            {
                                float progress = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(
                                    BattleCinematicPlayer.ReleaseTime, BattleCinematicPlayer.ContactTime, time));
                                greatest = Mathf.Max(greatest, movement.y - strike.y * progress);
                            }
                            else if (skill.Kind == SkillKind.Buff || skill.Kind == SkillKind.Shield)
                                greatest = Mathf.Max(greatest, movement.y);
                            else greatest = Mathf.Max(greatest, -movement.x);
                        }
                        yield return cast.Current;
                    }
                    Assert.That(greatest, Is.GreaterThan(6f), skill.Id + " needs a visible release motion.");
                    Assert.That(_caster.rectTransform.anchoredPosition, Is.EqualTo(origin), skill.Id);
                    Assert.That(_caster.rectTransform.localRotation, Is.EqualTo(Quaternion.identity), skill.Id);
                    Assert.That(_caster.rectTransform.localScale, Is.EqualTo(Vector3.one), skill.Id);
                    Assert.That(_target.rectTransform.anchoredPosition, Is.EqualTo(target), skill.Id);
                }
                finally { (cast as System.IDisposable)?.Dispose(); }
            }
        }

        [UnityTest]
        public IEnumerator CriticalHitsHaveStrongerDirectionalFighterRecoilThanNormalHits()
        {
            foreach (bool enemy in new[] { false, true })
            {
                Image caster = enemy ? _target : _caster;
                Image defender = enemy ? _caster : _target;
                Vector2 home = defender.rectTransform.anchoredPosition;
                float normalRecoil = 0f, criticalRecoil = 0f;
                foreach (bool critical in new[] { false, true })
                {
                    var cast = _player.PlaySkill(FixtureSkills[0],
                        caster, defender, null, enemy, 12, critical);
                    try
                    {
                        while (cast.MoveNext())
                        {
                            if (_player.HasImpacted)
                            {
                                float directed = (defender.rectTransform.anchoredPosition.x - home.x) * (enemy ? -1f : 1f);
                                if (critical) criticalRecoil = directed; else normalRecoil = directed;
                                break;
                            }
                            yield return cast.Current;
                        }
                    }
                    finally { (cast as System.IDisposable)?.Dispose(); }
                    Assert.That(defender.rectTransform.anchoredPosition, Is.EqualTo(home));
                }
                Assert.That(normalRecoil, Is.GreaterThan(0f));
                Assert.That(criticalRecoil, Is.GreaterThan(normalRecoil + 5f));
                Assert.That(criticalRecoil, Is.LessThanOrEqualTo(28f));
            }
        }

        [UnityTest]
        public IEnumerator CriticalContactBrieflyHoldsPresentationWithoutChangingGlobalTime()
        {
            float originalScale = Time.timeScale;
            IEnumerator cast = _player.PlaySkill(FixtureSkills[0],
                _caster, _target, null, false, 20, true);
            try
            {
                while (cast.MoveNext() && _player.NormalizedTime < 0.53f) yield return cast.Current;
                Assert.That(_player.IsPlaying, Is.True);
                float contact = _player.NormalizedTime;
                float started = Time.realtimeSinceStartup;
                do
                {
                    yield return null;
                    Assert.That(cast.MoveNext(), Is.True);
                    Assert.That(_player.NormalizedTime, Is.EqualTo(contact).Within(0.002f),
                        "A heavy impact should remain readable for a brief local hit pause.");
                    Assert.That(Time.timeScale, Is.EqualTo(originalScale));
                } while (Time.realtimeSinceStartup - started < 0.025f);
                _player.ResetPresentation();
                Assert.That(cast.MoveNext(), Is.False, "Reset during the impact hold must cancel the stale cast.");
                Assert.That(_target.color, Is.EqualTo(Color.white));
            }
            finally { (cast as System.IDisposable)?.Dispose(); }
        }

        [UnityTest]
        public IEnumerator ReducedMotionKeepsArenaAndFightersStillDuringTheCast()
        {
            _player.ReducedMotion = true;
            Vector2 casterOrigin = _caster.rectTransform.anchoredPosition;
            Vector2 targetOrigin = _target.rectTransform.anchoredPosition;
            foreach (int skillIndex in new[] { 0, 1, 5 })
            {
                bool contacted = false;
                float previous = -1f;
                IEnumerator cast = _player.PlaySkill(FixtureSkills[skillIndex],
                    _caster, _target, null, false, 8, true);
                try
                {
                    while (cast.MoveNext())
                    {
                        Assert.That(_arena.localScale, Is.EqualTo(Vector3.one));
                        Assert.That(_arena.anchoredPosition, Is.EqualTo(Vector2.zero));
                        Assert.That(_caster.rectTransform.anchoredPosition, Is.EqualTo(casterOrigin));
                        Assert.That(_target.rectTransform.anchoredPosition, Is.EqualTo(targetOrigin));
                        Assert.That(_target.color, Is.EqualTo(Color.white));
                        if (_player.HasImpacted)
                        {
                            contacted = true;
                            if (previous >= BattleCinematicPlayer.ContactTime)
                                Assert.That(_player.NormalizedTime, Is.GreaterThan(previous),
                                    "Reduced motion must not hold the presentation clock at impact.");
                        }
                        previous = _player.NormalizedTime;
                        yield return cast.Current;
                    }
                    Assert.That(contacted, Is.True, "Exercise release, contact and recovery for each move kind.");
                    Assert.That(_player.IsPlaying, Is.False);
                }
                finally { (cast as System.IDisposable)?.Dispose(); }
            }
        }

        [UnityTest]
        public IEnumerator CustomPrefabTimingControlsTheLiveImpactMarker()
        {
            var skill = FixtureSkills[0];
            _catalog.Find(skill.Id).ConfigureSequence(null, .1f, .4f, .7f, .85f, .5f, .1f);
            IEnumerator cast = _player.PlaySkill(skill, _caster, _target, null, false, 12, false);
            bool impact = false;
            try
            {
                while (cast.MoveNext())
                {
                    if (_player.NormalizedTime < .7f) Assert.That(_player.HasImpacted, Is.False);
                    if (_player.HasImpacted && !impact)
                    {
                        impact = true;
                        Assert.That(_player.NormalizedTime, Is.EqualTo(.7f).Within(.001f));
                        Assert.That(_player.ActiveGraphic.NormalizedTime, Is.EqualTo(.53f).Within(.001f));
                    }
                    yield return cast.Current;
                }
                Assert.That(impact, Is.True);
            }
            finally { (cast as System.IDisposable)?.Dispose(); }
        }

        [UnityTest]
        public IEnumerator DisabledTargetClearsAnticipationAndTheCachedCastCanBeReused()
        {
            var skill = FixtureSkills[0];
            var prototype = _catalog.Find(skill.Id);
            var screen = Child("Anticipation", prototype.transform).gameObject.AddComponent<ArenaAnticipationGraphic>();
            prototype.ConfigureSequence(screen, .08f, .27f, .53f, .76f, .5f, .1f);
            IEnumerator cast = _player.PlaySkill(skill, _caster, _target, null, false, 12, false);
            try
            {
                while (cast.MoveNext() && _player.NormalizedTime < .2f) yield return cast.Current;
                var active = _root.GetComponentsInChildren<BattleSkillPresentation>(false)[0];
                Assert.That(active.Anticipation.Opacity, Is.GreaterThan(0f));
                _target.gameObject.SetActive(false);
                Assert.That(cast.MoveNext(), Is.False);
                Assert.That(active.Anticipation.Opacity, Is.Zero);
                Assert.That(_player.IsPlaying, Is.False);
                _target.gameObject.SetActive(true);
                IEnumerator next = _player.PlaySkill(skill, _caster, _target, null, false, 12, false);
                try
                {
                    Assert.That(next.MoveNext(), Is.True);
                    Assert.That(_root.GetComponentsInChildren<BattleSkillPresentation>(false)[0], Is.SameAs(active));
                }
                finally { (next as System.IDisposable)?.Dispose(); }
            }
            finally { (cast as System.IDisposable)?.Dispose(); }
        }

        private RectTransform Child(string name, Transform parent = null)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent != null ? parent : _root.transform, false);
            return rect;
        }
    }
}
