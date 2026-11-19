using System;
using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Read-only Home presentation and tab state. WorldSession owns progression.</summary>
    [ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(Canvas))]
    public sealed partial class HomeHubScreen : MonoBehaviour
    {
        [SerializeField] private HomeScreen _home;
        [SerializeField] private SanctuaryScreen _farm;
        [SerializeField] private RectTransform _safeRoot, _hub, _farmRoot, _header, _dock, _background;
        [SerializeField] private RectTransform _settingsSlot, _eyebrow, _nameplate, _quest, _error;
        [SerializeField] private RectTransform _titleButton;
        [SerializeField] private Button _homeButton, _sanctuaryButton, _adventureButton, _continueButton;
        [SerializeField] private Button[] _chrome = Array.Empty<Button>();
        [SerializeField] private Image _hero, _hpFill, _shadow;
        [SerializeField] private Text _coins, _heroMeta, _objective;
        [SerializeField] private Text _heroSleepZzz;
        [Tooltip("Silhouette-to-colour recovery reveal on the hero portrait (shared material).")]
        [SerializeField] private MonsterRecoveryReveal _heroReveal;
        [Tooltip("Authored Zzz glyphs, recovery motes, burst, +HP and full-recovery confirmation over the hero.")]
        [SerializeField] private SleepRecoveryFx _heroFx;
        private Rect _heroVisible = new Rect(0f, 0f, 1f, 1f);
        [SerializeField] private Sprite[] _sprites = Array.Empty<Sprite>();
        [SerializeField] private Rect[] _visibleRects = Array.Empty<Rect>();
        [SerializeField] private RectTransform _collection;
        private WorldSession _world;
        private MonsterDefinition _active;
        private float _nextRefresh;
        private bool _heroSleeping;
        private readonly SleepPresentation _heroSleep = new SleepPresentation();
        private Canvas _canvas;
        private Vector2 _lastSize, _lastDisplay;
        private Rect _lastSafe;
        private bool _isSanctuary, _allowed = true, _needsRecovery;
        private int _inputRestoredFrame = -1;
        private Sprite _lastSprite;
        private Vector2 _heroZzzPosition;
        public bool IsSanctuary => _isSanctuary;
        public RectTransform SettingsSlot => _settingsSlot;
        /// <summary>Current visible header action for the inline collection's upper focus edge.</summary>
        public Button HeaderNavigationButton
        {
            get
            {
                if(_header==null)return null;
                foreach(var button in _chrome)
                    if(button!=null&&button.isActiveAndEnabled&&button.IsInteractable()&&button.transform.IsChildOf(_header))return button;
                foreach(var button in _header.GetComponentsInChildren<Button>())
                    if(button.isActiveAndEnabled&&button.IsInteractable())return button;
                return null;
            }
        }
        public bool OwnsControl(Button button) => Array.IndexOf(_chrome, button) >= 0;

        private void OnEnable()
        {
            if (_heroSleepZzz != null) _heroZzzPosition = _heroSleepZzz.rectTransform.anchoredPosition;
            // Hide the obsolete authored Home page heading until the scene is rebuilt.
            if (_eyebrow != null && _eyebrow.TryGetComponent(out Text heading) && heading.text == "Home")
                _eyebrow.gameObject.SetActive(false);
            // Older authored Home scenes still contain the decorative divider.
            Transform titleDivider = _hub != null ? _hub.Find("Gilded Home Divider") : null;
            if (titleDivider != null) titleDivider.gameObject.SetActive(false);
            Bind();
            SetTab(false, false);
            ApplyLayout();
        }
        private void Start()
        {
            if (!Application.isPlaying) return;
            _home?.RefreshParty();
            if (_needsRecovery && _farmRoot != null) SetTab(true, false);
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject((_needsRecovery && _farmRoot != null ? _sanctuaryButton : _continueButton)?.gameObject);
        }
        private void OnDisable()
        {
            Unbind();
            if (_hero != null) { var restored = _hero.color; restored.a = 1f; _hero.color = restored; }
            if (_heroSleepZzz != null) _heroSleepZzz.rectTransform.anchoredPosition = _heroZzzPosition;
        }
        private void Bind()
        {
            Unbind();
            if (_homeButton != null) _homeButton.onClick.AddListener(ShowHome);
            if (_sanctuaryButton != null) _sanctuaryButton.onClick.AddListener(ShowSanctuary);
            if (_adventureButton != null) _adventureButton.onClick.AddListener(Explore);
            BindSleepControl();
        }
        private void Unbind()
        {
            if (_homeButton != null) _homeButton.onClick.RemoveListener(ShowHome);
            if (_sanctuaryButton != null) _sanctuaryButton.onClick.RemoveListener(ShowSanctuary);
            if (_adventureButton != null) _adventureButton.onClick.RemoveListener(Explore);
            UnbindSleepControl();
        }
        private void Explore() => _home?.OpenWorldAtlas();
        public void ShowHome() { Bind(); SetTab(false, true); }
        public void ShowSanctuary() => SetTab(true, true);
        private void SetTab(bool sanctuary, bool focus)
        {
            if (focus && _home != null && !_home.CanOpenPresentationSettings) return;
            sanctuary = sanctuary && _farmRoot != null;
            _isSanctuary = sanctuary;
            if (_farm != null && _farm.Scroll != null) _farm.Scroll.StopMovement();
            if (_hub != null) _hub.gameObject.SetActive(!sanctuary);
            if (_farmRoot != null) _farmRoot.gameObject.SetActive(sanctuary);
            MarkTab(_homeButton, !sanctuary);
            MarkTab(_sanctuaryButton, sanctuary);
            if (Application.isPlaying && focus) _home?.RefreshParty();
            if (focus && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject((sanctuary ? _sanctuaryButton : _homeButton)?.gameObject);
        }
        private static void MarkTab(Button button, bool active)
        {
            if (button == null) return;
            Transform marker = button.transform.Find("Active Destination");
            if (marker != null) marker.gameObject.SetActive(active);
        }
        public void SetControlsInteractable(bool allowed)
        {
            if (!_allowed && allowed) _inputRestoredFrame = Time.frameCount;
            _allowed = allowed;
            foreach (Button control in _chrome) if (control != null) control.interactable = allowed;
            RefreshSleepControl();
        }
        private void LateUpdate()
        {
            if (_canvas == null) _canvas = GetComponent<Canvas>();
            PortraitResponsiveLayout.GetDisplayBounds(_canvas, out Vector2 display, out Rect safe);
            Vector2 size = ((RectTransform)transform).rect.size;
            if (size != _lastSize || display != _lastDisplay || safe != _lastSafe || (_hero != null && _hero.sprite != _lastSprite)) ApplyLayout();
            bool allowed = _home == null || _home.CanOpenPresentationSettings;
            if (allowed != _allowed) SetControlsInteractable(allowed);
            if (!Application.isPlaying) return;
            if (_world != null && Time.unscaledTime >= _nextRefresh)
            { _nextRefresh = Time.unscaledTime + .5f; RefreshParty(_world, _active); }
            // Falling asleep and waking ease over half a second; the front/back artwork swaps at the midpoint, inside the fade.
            if (_heroSleep.Tick(Time.unscaledDeltaTime, AevarethUiPreferences.ReducedMotion) && _world != null) RefreshParty(_world, _active);
            float blend = _heroSleep.Blend;
            if (_hero != null && !_isSanctuary)
            {
                float breath = MonsterIdleMotion.SampleScale(Time.unscaledTime, 1.5f/(2f*Mathf.PI), Mathf.Lerp(.004f, .012f, blend), 0f, AevarethUiPreferences.ReducedMotion).y - 1f;
                _hero.rectTransform.localScale = new Vector3(1f - breath * .2f, Mathf.Lerp(1f, .94f, blend) + breath, 1f);
                _hero.rectTransform.localRotation = Quaternion.Euler(0, 0, -7f * blend);
                var heroColor = _hero.color; heroColor.a = _heroSleep.SpriteAlpha; _hero.color = heroColor;
            }
            if (_heroSleepZzz != null && !_heroSleeping && blend <= .01f && _heroSleepZzz.enabled) _heroSleepZzz.enabled = false;
            if (_heroSleepZzz != null && blend > .01f && !_isSanctuary)
            {
                bool reduced = AevarethUiPreferences.ReducedMotion;
                float phase = reduced ? .3f : Mathf.Repeat(Time.unscaledTime * .23f, 1f);
                // A gentle bob for the Zzz anchor; its glyphs rise on their own loop.
                _heroSleepZzz.rectTransform.anchoredPosition = _heroZzzPosition + (reduced ? Vector2.zero : new Vector2(0f, Mathf.Sin(Time.unscaledTime * 1.7f) * 6f));
                Color color = _heroSleepZzz.color;
                color.a = (reduced ? .8f : .7f + .25f * Mathf.Sin(phase * Mathf.PI)) * blend;
                _heroSleepZzz.color = color;
            }
            PresentHeroRecovery(blend);
            if (_isSanctuary && allowed && _inputRestoredFrame != Time.frameCount && EventSystem.current?.currentInputModule is InputSystemUIInputModule input &&
                input.cancel?.action != null && input.cancel.action.WasPerformedThisFrame()) ShowHome();
        }

        /// <summary>Silhouette reveal, Zzz, motes and recovery feedback; visual only, driven by the real sleep and HP state.</summary>
        private void PresentHeroRecovery(float blend)
        {
            float now = Time.unscaledTime;
            bool reducedMotion = AevarethUiPreferences.ReducedMotion, reducedFlash = AevarethUiPreferences.ReducedFlash;
            bool shown = !_isSanctuary && _hero != null && _hero.enabled;
            bool hasEvent = _heroSleep.TryTakeRecoveryEvent(out int gained, out bool recovered);
            if (_heroReveal != null)
            {
                float pulse = _heroSleep.Flash(now) * (reducedFlash ? .5f : 1f);
                if (shown) _heroReveal.Present(blend, _heroSleep.Reveal, pulse, _heroVisible); else _heroReveal.Clear();
            }
            if (_heroFx == null) return;
            if (!shown) { _heroFx.Hide(); return; }
            if (hasEvent) _heroFx.Pulse(gained, recovered, now);
            if (blend <= .01f && !_heroSleeping && !_heroFx.HasRecoveryFeedback(now)) { _heroFx.Hide(); return; }
            _heroFx.Present(blend, _heroSleep.Reveal, _heroVisible, now, reducedMotion, reducedFlash);
        }

        public void RefreshParty(WorldSession world, MonsterDefinition active)
        {
            if (world == null) return;
            _world = world; _active = active;
            _heroSleeping = active != null && world.IsMonsterSleeping(active);
            if (active != null)
                _heroSleep.Observe(active.Id, _heroSleeping, world.Progress.GetMonsterHp(active), world.Progress.GetMonsterStats(active).MaxHp,
                    Time.unscaledTime, AevarethUiPreferences.ReducedMotion, isActiveAndEnabled && Application.isPlaying);
            else _heroSleep.Forget();
            if (_heroSleepZzz != null) _heroSleepZzz.enabled = _heroSleeping || _heroSleep.Blend > .01f;
            if (_hero != null && active != null)
            {
                int level = world.Progress.GetMonsterLevel(active.Id);
                _hero.sprite = _heroSleep.VisualSleeping ? active.GetBackForLevel(level) : active.GetFrontForLevel(level);
                _hero.enabled = _hero.sprite != null;
            }
            if (_coins != null) _coins.text = world != null ? world.Progress.Coins.ToString() : "0";
            if (_objective != null) _objective.text = world.GetQuestObjective();
            if (_heroMeta != null)
            {
                if (active == null) _heroMeta.text = "Choose a companion in Companions";
                else
                {
                    int level = world.Progress.GetMonsterLevel(active.Id);
                    int hp = world.Progress.GetMonsterHp(active), maximum = world.Progress.GetMonsterStats(active).MaxHp;
                    bool hasMoves = false, hasUsableMove = false;
                    foreach (BattleSkill move in world.Progress.GetEquippedSkills(active))
                    {
                        if (move == null) continue;
                        hasMoves = true;
                        if (world.Progress.GetSkillUses(active.Id, move) > 0) hasUsableMove = true;
                    }
                    _needsRecovery = hp <= 0 || (hasMoves && !hasUsableMove);
                    string element = active.Element == MapElement.Grass ? "Land" : active.Element.ToString();
                    _heroMeta.text = "Lv. " + level + "  ·  " + element + "  ·  HP " + hp + "/" + maximum + "  /  " + (_heroSleeping ? "Sleeping · Recovering" : world.IsMonsterInBattle(active.Id) ? "In battle" : hp <= 0 ? "Fainted" : "Ready");
                    if (_hpFill != null) _hpFill.fillAmount = maximum > 0 ? Mathf.Clamp01((float)hp / maximum) : 0f;
                }
            }
            RefreshGildedMetadata(world, active);
            RefreshElementTerrace(active);
            ApplyHeroLayout();
            RefreshSleepControl();
        }

        public void ApplyLayout()
        {
            if (_gildedLayout != null) { ApplyGildedLayout(); return; }
            if (_safeRoot == null) return;
            if (_canvas == null) _canvas = GetComponent<Canvas>();
            PortraitResponsiveLayout.GetDisplayBounds(_canvas, out Vector2 display, out Rect safe);
            Vector2 size = ((RectTransform)transform).rect.size;
            var metrics = PortraitResponsiveLayout.Calculate(size, display, safe);
            if (metrics.LogicalSize.x <= 0 || metrics.LogicalSize.y <= 0) return;
            PortraitResponsiveLayout.ApplyRoot(_safeRoot, metrics);
            float w = metrics.LogicalSize.x, h = metrics.LogicalSize.y;
            Place(_header, w * .5f, h - 104f, w - 56f, 152f);
            Place(_dock, w * .5f, 90f, w, 180f);
            Place(_eyebrow, w * .5f, h * .815f, w - 200f, 64f);
            Place(_nameplate, w * .5f, NameplateY(h), Mathf.Min(w - 112f, 920f), 154f);
            Place(_quest, w * .5f, _collection != null ? 430f : 530f, w - 96f, _collection != null ? 112f : 220f);
            Place(_collection, w * .5f, 700f, w - 64f, 410f);
            Place(_continueButton != null ? (RectTransform)_continueButton.transform : null, w * .5f, 300f, w - 96f, 132f);
            Place(_error, w * .5f, 204f, w - 96f, 48f);
            Place(_titleButton, w - 110f, h - 226f, 156f, 64f);
            if (_background != null)
            {
                Sprite sprite = _background.GetComponent<Image>().sprite;
                float aspect = sprite != null ? sprite.rect.width / sprite.rect.height : 9f / 16f;
                float width = Mathf.Max(w, h * aspect);
                Place(_background, w * .5f, h * .5f, width, width / aspect);
            }
            ApplyHeroLayout();
            RectTransform companions = _home != null && _home.CollectionView != null
                ? _home.CollectionView.transform.Find("CompanionCollectionPanel") as RectTransform : null;
            PortraitResponsiveLayout.FitPanel(companions, metrics.ContentRect, metrics.Scale,
                metrics.LogicalSize - Vector2.one * 64f);
            PortraitResponsiveLayout.LayoutCollectionPanel(companions);
            _farm?.ApplyLayout();
            _lastSize = size; _lastDisplay = display; _lastSafe = safe;
        }
        private void ApplyHeroLayout()
        {
            if (_safeRoot == null || _hero == null) return;
            float w = _safeRoot.rect.width, h = _safeRoot.rect.height;
            Sprite sprite = _hero.sprite;
            Rect visible = new Rect(0, 0, 1, 1);
            for (int i = 0; i < Mathf.Min(_sprites.Length, _visibleRects.Length); i++)
                if (_sprites[i] == sprite) { visible = _visibleRects[i]; break; }
            if (_heroSleepZzz != null)
            {
                Vector2 anchor = new Vector2(Mathf.Clamp01(visible.xMax), Mathf.Clamp01(visible.yMax));
                _heroSleepZzz.rectTransform.anchorMin = _heroSleepZzz.rectTransform.anchorMax = anchor;
            }
            _heroVisible = visible;
            if (_gildedLayout != null) { FitGildedHero(visible); return; }
            // Reserve the collection strip first; compact hosts reduce the hero rather than overlap HP/status text.
            float feet = _collection != null ? NameplateY(h) + 110f : h * .49f;
            // Keep the monster below the top chrome while exposing the larger battle-sized body.
            float height = _collection != null ? Mathf.Clamp(Mathf.Min(h - 48f, h * .985f - 15f) - feet, 160f, h * .44f) : h * .44f;
            Vector2 portraitMaximum = MonsterStageSizing.BattleReferencePortraitMaximum(
                new Vector2(w, h), new Vector2(w - 80f, height));
            MonsterSilhouetteLayout.FitHero(_hero, sprite, visible, new Vector2(w * .5f, feet), portraitMaximum, MonsterSizeContext.Home);
            float shadowScale = _collection != null ? Mathf.Clamp(height / 430f, .55f, 1f) : 1f;
            if (_shadow != null) Place(_shadow.rectTransform, w * .5f, feet, 370f * shadowScale, 65f * shadowScale);
            _lastSprite = sprite;
        }
        private float NameplateY(float height) => _collection != null ? Mathf.Max(height * .53f, 1006f) : height * .43f;
        private static void Place(RectTransform rect, float x, float y, float width, float height) =>
            PortraitResponsiveLayout.Place(rect, x, y, width, height);
    }
}
