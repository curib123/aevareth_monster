using System;
using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Presentation only: all HP and recovery checkpoints belong to WorldSession.</summary>
    public sealed class MonsterRestCard : MonoBehaviour
    {
        [SerializeField] private Image _portrait, _hpFill, _glow;
        [SerializeField] private Text _name, _hp, _condition, _eta, _zzz;
        [SerializeField] private Text _skillCharges;
        [SerializeField] private MonsterCardPanel _panel;
        [SerializeField] private HomeScreen _home;
        [SerializeField] private Button _detailsButton;
        [Tooltip("Silhouette-to-colour recovery reveal on this card's portrait (shared material).")]
        [SerializeField] private MonsterRecoveryReveal _reveal;
        [Tooltip("Authored Zzz glyphs, recovery motes, burst, +HP and full-recovery confirmation over the portrait.")]
        [SerializeField] private SleepRecoveryFx _fx;
        private Rect _visible = new Rect(0f, 0f, 1f, 1f);
        private Sprite _visibleSprite;
        private static MonsterStageSizing _sizing;
        private static CommerceUiTheme _theme;
        public Button DetailsButton=>_detailsButton;
        private void OnEnable(){if(_detailsButton!=null)_detailsButton.onClick.AddListener(OpenDetails);}
        private void OpenDetails(){if(_monster!=null&&_home!=null)_home.OpenMonsterDetails(_monster.Id);}
        private WorldSession _session;
        private MonsterDefinition _monster;
        private Vector3 _baseScale;
        private Quaternion _baseRotation;
        private RectTransform _motionPortrait;
        private MonsterArtworkSlot _portraitSlot;
        private Vector2 _zzzPosition;
        private float _nextRefresh, _fillTarget;
        private bool _sleeping, _selected;
        private readonly SleepPresentation _sleep = new SleepPresentation();
        private int _shownPanelLevel = -1, _shownPanelStage;
        private string _shownPanelCondition;
        public MonsterDefinition Monster => _monster;
        public bool IsSleeping => _sleeping;
        public void SetSelected(bool selected) { _selected = selected; _panel?.SetSelected(selected); }

        public void Bind(WorldSession session, MonsterDefinition monster)
        {
            _session = session; _monster = monster;
            _shownPanelLevel = -1; _shownPanelStage = 0; _shownPanelCondition = null;
            if (_panel != null) _portrait = _panel.Portrait;
            if (_motionPortrait != _portrait.rectTransform)
            {
                _motionPortrait = _portrait.rectTransform;
                _baseScale = _motionPortrait.localScale;
                _baseRotation = _motionPortrait.localRotation;
                _zzzPosition = _zzz.rectTransform.anchoredPosition;
            }
            _motionPortrait.localRotation = _baseRotation;
            _zzz.rectTransform.anchoredPosition = _zzzPosition;
            if (_panel != null) { _panel.SetHomeCollectionCard(true); _panel.Show(monster, session.Progress.GetMonsterLevel(monster.Id), true, false,
                stage: session.Progress.GetMonsterStage(monster)); }
            Refresh(); if (_hpFill != null) _hpFill.fillAmount = _fillTarget;
        }
        public void Refresh()
        {
            if (_session == null || _monster == null) return;
            int level = _session.Progress.GetMonsterLevel(_monster.Id);
            int stage = _session.Progress.GetMonsterStage(_monster);
            int hp = _session.Progress.GetMonsterHp(_monster), maximum = _session.Progress.GetMonsterStats(_monster).MaxHp;
            bool inBattle = _session.IsMonsterInBattle(_monster.Id);
            _sleeping = _session.IsMonsterSleeping(_monster);
            _sleep.Observe(_monster.Id, _sleeping, hp, maximum, Time.unscaledTime, AevarethUiPreferences.ReducedMotion, isActiveAndEnabled,
                !_session.Progress.NeedsRecovery(_monster));
            if (_name != null) _name.text = _monster.GetFormName(stage) + "  ·  Lv. " + level;
            if (_hp != null) _hp.text = "HP " + hp + " / " + maximum;
            if (_skillCharges != null) _skillCharges.text = FarmRecoverySummary.UsesLabel(_session.Progress, _monster);
            string condition = inBattle ? "In battle" : _sleeping ? "Sleeping · Recovering" : hp <= 0 ? "Fainted" : "Ready";
            if (_panel == null) _condition.text = condition;
            if (_panel == null || !_panel.IsGilded)
                _condition.color = _sleeping ? new Color(.72f, .83f, 1f) : new Color(.55f, .94f, .74f);
            double seconds = Math.Ceiling(_session.RecoverySecondsRemaining(_monster));
            string eta = inBattle ? "Recovery paused" : !_sleeping ?
                (_session.Progress.NeedsRecovery(_monster) ? "Recover HP and skills" : "Fully recovered") : _session.Progress.NeedsRecovery(_monster) ?
                (seconds >= 1 ? TimeSpan.FromSeconds(seconds).ToString(@"m\:ss") + " until full" : "Recovering…") : "Resting";
            if (_eta != null && _panel == null) _eta.text = eta;
            if (_panel != null)
            {
                // Show clears health for shared details; only rebind that static presentation when it changes.
                if (_shownPanelLevel != level || _shownPanelStage != stage || _shownPanelCondition != condition)
                {
                    _panel.Show(_monster, level, true, _selected, "Lv. " + level + " · " + condition, stage);
                    _shownPanelLevel = level; _shownPanelStage = stage; _shownPanelCondition = condition;
                }
                _portrait.sprite = _sleep.VisualSleeping ? _monster.GetBackForStage(stage) : _monster.GetFrontForStage(stage);
                _portrait.enabled = _portrait.sprite != null;
                // Health layout fits the actual front/back sprite, after the sleep-facing swap.
                _panel.SetHealth(hp, maximum, eta);
                _panel.SetRecoveryCaption("Lv. " + level + " · " + (_sleeping ? TimeSpan.FromSeconds(seconds).ToString(@"m\:ss") :
                    inBattle ? "In battle" : _session.IsReadyForBattle(_monster) ? "Ready" : "Recover"));
            }
            else
            {
                _portrait.sprite = _sleep.VisualSleeping ? _monster.GetBackForStage(stage) : _monster.GetFrontForStage(stage);
                _portrait.enabled = _portrait.sprite != null;
                MonsterSilhouetteLayout.FitInRect(_portrait, _portrait.sprite, new Rect(0, 0, 1, 1),
                    _portraitSlot.Resolve(_portrait.rectTransform), MonsterSizeContext.Card);
            }
            // Sizing owns sizeDelta; motion always starts from the authored transform, never a previous breath.
            _portrait.rectTransform.localScale = _baseScale;
            if (_portrait.sprite != _visibleSprite)
            {
                // The reveal follows the visible body of the shown front/back sprite, never its transparent padding.
                _visibleSprite = _portrait.sprite;
                if (_sizing == null) _sizing = MonsterStageSizing.Load();
                if (_theme == null) _theme = CommerceUiTheme.Load();
                Rect fallback = _theme != null ? _theme.VisibleBounds(_visibleSprite) : new Rect(0f, 0f, 1f, 1f);
                _visible = _sizing != null ? _sizing.VisibleBounds(_visibleSprite, fallback) : fallback;
            }
            _fillTarget = maximum > 0 ? (float)hp / maximum : 0;
            _zzz.enabled = _sleeping || _sleep.Blend > .01f;
            if (_glow != null) { _glow.enabled = (_sleeping || _sleep.Blend > .01f) && hp > 0; _glow.rectTransform.anchorMax = new Vector2(_fillTarget, 1f); }
        }
        private void LateUpdate()
        {
            if (_session == null) return;
            if (Time.unscaledTime >= _nextRefresh) { _nextRefresh = Time.unscaledTime + .25f; Refresh(); }
            bool reduced = AevarethUiPreferences.ReducedMotion;
            float time = Time.unscaledTime;
            // Falling asleep and waking ease over half a second; the front/back artwork swaps at the midpoint, hidden inside the fade.
            if (_sleep.Tick(Time.unscaledDeltaTime, reduced)) Refresh();
            float blend = _sleep.Blend;
            float breath = MonsterIdleMotion.SampleScale(time,Mathf.Lerp(1.4f,1.8f,blend)/(2f*Mathf.PI),Mathf.Lerp(.008f,.025f,blend),0f,reduced).y-1f;
            _portrait.rectTransform.localRotation = _baseRotation * Quaternion.Euler(0, 0, -9f * blend);
            _portrait.rectTransform.localScale = Vector3.Scale(_baseScale,
                new Vector3(1f - breath * .35f, Mathf.Lerp(1f, .90f, blend) + breath, 1f));
            var portraitColor = _portrait.color; portraitColor.a = _sleep.SpriteAlpha; _portrait.color = portraitColor;
            if (_hpFill != null) _hpFill.fillAmount = reduced ? _fillTarget : Mathf.Lerp(_hpFill.fillAmount, _fillTarget, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 7f));
            float flash = _sleep.Flash(time);
            if (_glow != null && _glow.enabled)
            {
                Color glow = _glow.color;
                glow.a = (reduced ? .15f : .12f + (Mathf.Sin(time * 2.5f) + 1f) * .07f) * blend + (reduced ? 0f : flash * .45f);
                _glow.color = glow;
            }
            PresentRecovery(blend, time, reduced);
            if (blend <= .01f) { if (!_sleeping && _zzz.enabled) _zzz.enabled = false; return; }
            // A gentle bob for the Zzz anchor; its glyphs rise on their own loop.
            _zzz.rectTransform.anchoredPosition = _zzzPosition + (reduced ? Vector2.zero : new Vector2(0f, Mathf.Sin(time * 1.7f) * 4f));
            Color z = _zzz.color; z.a = (reduced ? .7f : .85f) * blend; _zzz.color = z;
        }

        /// <summary>Silhouette reveal, Zzz, motes and recovery feedback; visual only, driven by the real sleep and HP state.</summary>
        private void PresentRecovery(float blend, float now, bool reducedMotion)
        {
            bool reducedFlash = AevarethUiPreferences.ReducedFlash;
            bool hasEvent = _sleep.TryTakeRecoveryEvent(out int gained, out bool recovered);
            if (_reveal != null) _reveal.Present(blend, _sleep.Reveal, _sleep.Flash(now) * (reducedFlash ? .5f : 1f), _visible);
            if (_fx == null) return;
            if (hasEvent) _fx.Pulse(gained, recovered, now);
            if (blend <= .01f && !_sleeping && !_fx.HasRecoveryFeedback(now)) { _fx.Hide(); return; }
            _fx.Present(blend, _sleep.Reveal, _visible, now, reducedMotion, reducedFlash);
        }
        private void OnDisable()
        {
            if(_detailsButton!=null)_detailsButton.onClick.RemoveListener(OpenDetails);
            if (_session == null || _portrait == null) return;
            _portrait.rectTransform.localScale = _baseScale;
            _portrait.rectTransform.localRotation = _baseRotation;
            var restored = _portrait.color; restored.a = 1f; _portrait.color = restored;
            _zzz.rectTransform.anchoredPosition = _zzzPosition;
            if (_reveal != null) _reveal.Clear();
            if (_fx != null) _fx.Hide();
            _sleep.Forget();
        }
    }
}
