using System;
using System.Collections.Generic;
using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>A reusable, stateless cast view. Contains no combat state or damage application.</summary>
    [DisallowMultipleComponent]
    public sealed class BattleSkillPresentation : MonoBehaviour
    {
        [SerializeField] private string _skillId;
        [SerializeField] private MapElement _element;
        [SerializeField] private SkillKind _kind;
        [SerializeField] private int _powerPercent;
        [SerializeField, Range(1f, 1.6f)] private float _duration = 1.3f;
        [SerializeField] private BattleSkillGraphic _graphic;
        [SerializeField] private Image _sigil;
        [SerializeField] private Sprite _artwork;
        [SerializeField] private AudioClip[] _cues = new AudioClip[4];

        public string SkillId => _skillId;
        public float Duration => Mathf.Clamp(_duration, 1f, 1.6f);
        public Sprite Artwork => _artwork;
        public IReadOnlyList<AudioClip> Cues => _cues;
        public BattleSkillGraphic Graphic => _graphic;

        public void Configure(BattleSkill skill, BattleSkillGraphic graphic, Image sigil, Sprite artwork,
            AudioClip charge, AudioClip release, AudioClip impact, float duration, AudioClip block = null)
        {
            if (skill == null) throw new ArgumentNullException(nameof(skill));
            _skillId = skill.Id;
            _element = skill.Element;
            _kind = skill.Kind;
            _powerPercent = skill.PowerPercent;
            _duration = Mathf.Clamp(duration, 1f, 1.6f);
            _graphic = graphic;
            _sigil = sigil;
            _artwork = artwork;
            _cues = new[] { charge, release, impact, block };
            if (_sigil != null)
            {
                _sigil.sprite = artwork;
                _sigil.raycastTarget = false;
            }
            ResetEffect();
        }

        public void Sample(Vector2 from, Vector2 to, float normalizedTime, bool reducedMotion, bool blocked)
        {
            float time = Mathf.Clamp01(normalizedTime);
            if (_graphic != null)
                _graphic.Present(_element, _kind, from, to, time, _powerPercent, reducedMotion, blocked);
            if (_sigil == null) return;
            // The glyph is local artwork, kept below the effects mesh and away from HUD text.
            bool self = _kind == SkillKind.Buff || _kind == SkillKind.Shield;
            float fade = time < 0.27f ? Mathf.Sin(time / 0.27f * Mathf.PI) :
                self ? Mathf.Sin(Mathf.Clamp01((time - 0.27f) / 0.73f) * Mathf.PI) * 0.65f : 0f;
            Vector2 point = self && time > 0.27f ? to : from;
            RectTransform root = (RectTransform)transform;
            _sigil.rectTransform.anchoredPosition = root.rect.min +
                Vector2.Scale(point / new Vector2(1080f, 1920f), root.rect.size);
            _sigil.rectTransform.localRotation = Quaternion.Euler(0, 0, reducedMotion ? 0f : time * 35f);
            _sigil.rectTransform.localScale = Vector3.one * (reducedMotion ? 1f : 0.85f + time * 0.5f);
            _sigil.color = new Color(1f, 1f, 1f, Mathf.Clamp01(fade) * 0.8f);
        }

        public AudioClip Cue(int index) => index >= 0 && index < _cues.Length ? _cues[index] : null;

        public void ResetEffect()
        {
            if (_graphic != null) _graphic.ResetEffect();
            if (_sigil == null) return;
            _sigil.color = Color.clear;
            _sigil.rectTransform.localScale = Vector3.one;
            _sigil.rectTransform.localRotation = Quaternion.identity;
        }

        private void OnDisable() => ResetEffect();
    }
}
