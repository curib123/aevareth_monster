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
            BattleSkill skill = BattleSkills.ForElement(MapElement.Grass)[0];
            var prototype = Child("Skill prototype").gameObject.AddComponent<BattleSkillPresentation>();
            var graphic = prototype.gameObject.AddComponent<BattleSkillGraphic>();
            prototype.Configure(skill, graphic, null, null, null, null, null, 1.2f);
            prototype.gameObject.SetActive(false);
            _catalog = ScriptableObject.CreateInstance<BattleSkillPresentationCatalog>();
            _catalog.Configure(new[] { prototype });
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
        public IEnumerator ReducedMotionKeepsArenaAndFightersStillDuringTheCast()
        {
            _player.ReducedMotion = true;
            Vector2 casterOrigin = _caster.rectTransform.anchoredPosition;
            Vector2 targetOrigin = _target.rectTransform.anchoredPosition;
            _player.StartCoroutine(_player.PlaySkill(BattleSkills.ForElement(MapElement.Grass)[0],
                _caster, _target, null, false, 8, true));
            for (int i = 0; i < 12; i++)
            {
                yield return null;
                Assert.That(_arena.localScale, Is.EqualTo(Vector3.one));
                Assert.That(_arena.anchoredPosition, Is.EqualTo(Vector2.zero));
                Assert.That(_caster.rectTransform.anchoredPosition, Is.EqualTo(casterOrigin));
                Assert.That(_target.rectTransform.anchoredPosition, Is.EqualTo(targetOrigin));
                Assert.That(_target.color, Is.EqualTo(Color.white));
            }
        }

        private RectTransform Child(string name, Transform parent = null)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent != null ? parent : _root.transform, false);
            return rect;
        }
    }
}
