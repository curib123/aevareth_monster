using System;
using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Presentation only: all HP and recovery checkpoints belong to WorldSession.</summary>
    public sealed class MonsterRestCard : MonoBehaviour
    {
        [SerializeField] private MonsterCardPanel _panel;
        private bool _initialSelected;
        [SerializeField] private Image _portrait, _hpFill, _glow;
        [SerializeField] private Text _name, _hp, _condition, _eta, _zzz;
        private WorldSession _session;
        private MonsterDefinition _monster;
        private Vector3 _baseScale;
        private Quaternion _baseRotation;
        private Vector2 _zzzPosition;
        private float _nextRefresh, _fillTarget;
        private bool _sleeping;
        public MonsterDefinition Monster => _monster;
        public void SetSelected(bool selected) { _initialSelected = selected; Refresh(); }
        public bool IsSleeping => _panel != null ? _panel.IsSleeping : _sleeping;

        public void Bind(WorldSession session, MonsterDefinition monster, bool selected = false)
        {
            _session = session; _monster = monster;
            _initialSelected = selected;
            if (_panel != null) { Refresh(); return; }
            _baseScale = _portrait.rectTransform.localScale;
            _baseRotation = _portrait.rectTransform.localRotation;
            _zzzPosition = _zzz.rectTransform.anchoredPosition;
            Refresh(); _hpFill.fillAmount = _fillTarget;
        }
        public void Refresh()
        {
            if (_session == null || _monster == null) return;
            if (_panel != null)
            {
                _panel.ShowOwned(_session, _monster, _initialSelected);
                return;
            }
            int level = _session.Progress.GetMonsterLevel(_monster.Id);
            int hp = _session.Progress.GetMonsterHp(_monster), maximum = _session.Progress.GetMonsterStats(_monster).MaxHp;
            bool inBattle = _session.IsMonsterInBattle(_monster.Id);
            _sleeping = !inBattle && hp < maximum;
            _portrait.sprite = _monster.GetFrontForLevel(level);
            _portrait.enabled = _portrait.sprite != null;
            _name.text = _monster.DisplayName + "  ·  Lv. " + level;
            _hp.text = "HP " + hp + " / " + maximum;
            _condition.text = inBattle ? "In battle" : _sleeping ? "Sleeping" : "Ready";
            _condition.color = _sleeping ? new Color(.72f, .83f, 1f) : new Color(.55f, .94f, .74f);
            double seconds = Math.Ceiling(_session.RecoverySecondsRemaining(_monster));
            _eta.text = inBattle ? "Recovery paused" : _sleeping ?
                (hp == 0 ? "Fainted · " : string.Empty) + (seconds >= 1 ? TimeSpan.FromSeconds(seconds).ToString(@"m\:ss") + " until full" : "Waking up…") : "Fully recovered";
            _fillTarget = maximum > 0 ? (float)hp / maximum : 0;
            _zzz.enabled = _sleeping;
            _glow.enabled = _sleeping && hp > 0;
            _glow.rectTransform.anchorMax = new Vector2(_fillTarget, 1f);
        }
        private void LateUpdate()
        {
            if (_session == null) return;
            if (Time.unscaledTime >= _nextRefresh) { _nextRefresh = Time.unscaledTime + .25f; Refresh(); }
            if (_panel != null) return;
            bool reduced = AevarethUiPreferences.ReducedMotion;
            float time = Time.unscaledTime;
            float breath = reduced ? 0 : Mathf.Sin(time * (_sleeping ? 1.8f : 1.4f)) * (_sleeping ? .025f : .008f);
            _portrait.rectTransform.localRotation = _baseRotation * Quaternion.Euler(0, 0, _sleeping ? -9f : 0f);
            _portrait.rectTransform.localScale = Vector3.Scale(_baseScale,
                new Vector3(1f - breath * .35f, (_sleeping ? .90f : 1f) + breath, 1f));
            _hpFill.fillAmount = reduced ? _fillTarget : Mathf.Lerp(_hpFill.fillAmount, _fillTarget, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 7f));
            if (!_sleeping) return;
            float drift = reduced ? .3f : Mathf.Repeat(time * .23f, 1f);
            _zzz.rectTransform.anchoredPosition = _zzzPosition + new Vector2(drift * 10f, drift * 35f);
            Color z = _zzz.color; z.a = reduced ? .7f : Mathf.Sin(drift * Mathf.PI) * .9f; _zzz.color = z;
            Color glow = _glow.color; glow.a = reduced ? .15f : .12f + (Mathf.Sin(time * 2.5f) + 1f) * .07f; _glow.color = glow;
        }
        private void OnDisable()
        {
            if (_session == null || _portrait == null) return;
            _portrait.rectTransform.localScale = _baseScale;
            _portrait.rectTransform.localRotation = _baseRotation;
            _zzz.rectTransform.anchoredPosition = _zzzPosition;
        }
    }
}
