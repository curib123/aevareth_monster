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
                BattleSkill skill = BattleSkills.NativeLearnset(MapElement.Grass)[index];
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
            IEnumerator cast = _player.PlaySkill(BattleSkills.ForElement(MapElement.Grass)[0],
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
            BattleSkill skill = BattleSkills.ForElement(MapElement.Grass)[0];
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
                IEnumerator cast = _player.PlaySkill(BattleSkills.ForElement(MapElement.Grass)[1],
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
        public IEnumerator CriticalContactBrieflyHoldsPresentationWithoutChangingGlobalTime()
        {
            float originalScale = Time.timeScale;
            IEnumerator cast = _player.PlaySkill(BattleSkills.ForElement(MapElement.Grass)[0],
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
                IEnumerator cast = _player.PlaySkill(BattleSkills.NativeLearnset(MapElement.Grass)[skillIndex],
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
            var skill = BattleSkills.ForElement(MapElement.Grass)[0];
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
            var skill = BattleSkills.ForElement(MapElement.Grass)[0];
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
