using System;
using System.Collections;
using System.Globalization;
using System.Linq;
using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Serialization;

namespace Aevareth.UI
{
    /// <summary>Binds the saved Draw Hub and reveals only rewards that WorldSession has committed.</summary>
    public sealed class WayfarerDrawView : MonoBehaviour
    {
        [SerializeField] private Button _shopEntry, _back, _useTicket, _useCrystals, _draw, _skip, _done;
        [SerializeField] private Button[] _modes = Array.Empty<Button>();
        [SerializeField] private GameObject[] _modeIndicators = Array.Empty<GameObject>();
        [SerializeField] private GameObject _paymentControls, _result, _sealedReward, _revealedReward;
        [SerializeField] private RectTransform _sealMotion;
        [SerializeField] private CanvasGroup _rewardFade;
        [SerializeField] private Image _rewardArt;
        [SerializeField] private Text _odds, _minimumReward, _status, _tickets, _crystals, _drawLabel, _rewardText;
        [SerializeField, Min(.1f)] private float _revealSeconds = 1.3f;
        [Header("Home modal")]
        [SerializeField] private bool _usesHomeModal;
        [SerializeField] private GameObject _selection, _detailsPanel, _ticketSelected, _crystalSelected;
        [SerializeField] private Button _details, _detailsBack;
        [SerializeField] private Text _modeLabel, _costLabel, _balanceLabel;
        [SerializeField] private Image _costIcon, _balanceIcon;
        [SerializeField] private Image[] _previewIcons = Array.Empty<Image>();
        [SerializeField] private Text[] _previewQuantities = Array.Empty<Text>();
        [SerializeField] private Text[] _previewLabels = Array.Empty<Text>();
        [SerializeField] private Image[] _previewBonusIcons = Array.Empty<Image>();
        [SerializeField] private Text[] _previewBonusQuantities = Array.Empty<Text>();
        [Header("Reward reveal")]
        [FormerlySerializedAs("_rarityGlow")]
        [SerializeField] private Image _revealGlow;
        [SerializeField] private Color _revealColor = new Color(1f, .95f, .84f, .45f);
        [SerializeField] private string _revealCue = "sfx_inventory_pickup";
        [SerializeField, Range(0f, .5f)] private float _revealPop = .08f;
        [SerializeField, Range(0f, 1f), Tooltip("How much a companion reward's element colours its glow.")]
        private float _elementTint = .45f;
        [Tooltip("Elemental rings and motes that gather during the seal and spread when the reward appears.")]
        [SerializeField] private ProgressionCelebrationGraphic _revealEffects;
        [SerializeField, Tooltip("Element badge shown on a companion reward.")] private Image _rewardElement;
        [SerializeField, Range(0f, 3f), Tooltip("Seconds the effect keeps spreading after the reward appears; Continue is ready at once.")]
        private float _followThroughSeconds = 1f;
        [SerializeField, Tooltip("Element whose motes celebrate items and currency.")] private MapElement _itemRevealElement = MapElement.Light;
        [SerializeField] private Color _divineRevealColor = new Color(1f, .84f, .45f, .55f);
        [SerializeField] private string _anticipationCue = "sfx_realm_seal_glow";
        [SerializeField] private string _companionRevealCue = "sfx_summon_complete";
        [SerializeField] private string _divineRevealCue = "sfx_codex_discovery";

        private static readonly DrawMode[] Modes =
            { DrawMode.Item, DrawMode.Monster, DrawMode.Mixed, DrawMode.DailySpin, DrawMode.WeeklySpecial };
        private WorldSession _session;
        private CommerceCatalog _catalog;
        private CommerceUiTheme _theme;
        private MapDefinition[] _maps;
        private MonsterDefinition[] _monsters;
        private string _starter;
        private Action _closed, _changed;
        private DrawMode _mode;
        private DrawPayment _paidPayment;
        private Coroutine _reveal;
        private Vector3 _sealScale, _rewardArtScale = Vector3.one;
        private Quaternion _sealRotation;
        private bool _controlsBound;
        private bool _drawing;
        private float _nextRefresh;
        private int _lastDrawFrame = -1;
        private Color _glowColor;
        private MonsterDefinition _revealedMonster;
        private Coroutine _indicatorPop;
        private Transform _poppingIndicator;
        public bool UsesHomeModal => _usesHomeModal;
        public bool CanOfferAdBonus => IsPaid && !_drawing && !HasResult && !HasDetails;
        private MonsterArtworkSlot _rewardArtSlot;
        private MonsterArtworkSlot[] _previewArtSlots;

        internal Button ShopEntry => _shopEntry;
        internal Transform ActiveModal => UsesHomeModal ? transform : HasResult ? _result.transform : null;

        private bool IsPaid => _mode != DrawMode.DailySpin && _mode != DrawMode.WeeklySpecial;
        private DrawPayment Payment => IsPaid ? _paidPayment : DrawPayment.Free;
        internal bool HasResult => _result != null && _result.activeSelf;
        internal bool HasDetails => UsesHomeModal && _detailsPanel != null && _detailsPanel.activeSelf;

        internal void Open(WorldSession session, string starter, MapDefinition[] maps, MonsterDefinition[] monsters,
            CommerceCatalog catalog, CommerceUiTheme theme, Action closed, Action changed)
        {
            _session = session;
            _starter = starter;
            _maps = maps;
            _monsters = monsters;
            _catalog = catalog;
            _theme = theme;
            _closed = closed;
            _changed = changed;
            _mode = DrawMode.Item;
            _paidPayment = session.Progress.GetItemCount(WayfarerDrawCatalog.DrawTicketId) > 0
                ? DrawPayment.Ticket : DrawPayment.Crystals;
            BindControls();
            ResetResult();
            if (UsesHomeModal)
            {
                _selection.SetActive(true);
                _detailsPanel.SetActive(false);
            }
            Refresh();
            CommerceUi.Navigate(transform);
            CommerceUi.Focus(_modes[0]);
        }

        private void BindControls()
        {
            if (_controlsBound) return;
            for (int i = 0; i < _modes.Length; i++)
            {
                DrawMode mode = Modes[i];
                _modes[i].onClick.AddListener(() => SelectMode(mode));
            }
            _useTicket.onClick.AddListener(() => SelectPayment(DrawPayment.Ticket));
            _useCrystals.onClick.AddListener(() => SelectPayment(DrawPayment.Crystals));
            _draw.onClick.AddListener(ConfirmDraw);
            _back.onClick.AddListener(() => _closed?.Invoke());
            _skip.onClick.AddListener(SkipReveal);
            _done.onClick.AddListener(CloseResult);
            if (_details != null) _details.onClick.AddListener(OpenDetails);
            if (_detailsBack != null) _detailsBack.onClick.AddListener(CloseDetails);
            _sealScale = _sealMotion.localScale;
            _sealRotation = _sealMotion.localRotation;
            _rewardArtScale = _rewardArt.rectTransform.localScale;
            _previewArtSlots = new MonsterArtworkSlot[_previewIcons.Length];
            _controlsBound = true;
        }

        private void Update()
        {
            if (_session == null || IsPaid || HasResult || _drawing || Time.unscaledTime < _nextRefresh) return;
            _nextRefresh = Time.unscaledTime + 1f;
            bool wasAvailable = _draw.interactable;
            Refresh();
            if (wasAvailable != _draw.interactable) CommerceUi.Navigate(transform);
        }

        private void SelectMode(DrawMode mode)
        {
            if (_session == null || HasResult || HasDetails || _drawing || _mode == mode) return;
            _mode = mode;
            AevarethUiRuntime.PlayCue("sfx_ui_tab_switch");
            Refresh();
            PopIndicator(_modeIndicators[Array.IndexOf(Modes, mode)]);
            CommerceUi.Navigate(transform);
        }

        private void SelectPayment(DrawPayment payment)
        {
            if (_session == null || !IsPaid || HasResult || HasDetails || _drawing || _paidPayment == payment) return;
            _paidPayment = payment;
            Refresh();
            PopIndicator(payment == DrawPayment.Ticket ? _ticketSelected : _crystalSelected);
            CommerceUi.Navigate(transform);
        }

        /// <summary>The selected underline grows from its centre; the authored width is the rest state.</summary>
        private void PopIndicator(GameObject indicator)
        {
            SettleIndicator();
            if (!Application.isPlaying || indicator == null || !isActiveAndEnabled || AevarethUiPreferences.ReducedMotion) return;
            _poppingIndicator = indicator.transform;
            _indicatorPop = StartCoroutine(GrowIndicator(_poppingIndicator));
        }

        private void SettleIndicator()
        {
            if (_indicatorPop != null) StopCoroutine(_indicatorPop);
            _indicatorPop = null;
            if (_poppingIndicator != null) _poppingIndicator.localScale = Vector3.one;
            _poppingIndicator = null;
        }

        private IEnumerator GrowIndicator(Transform indicator)
        {
            yield return AevarethMotion.GrowX(indicator, .18f);
            _indicatorPop = null;
            SettleIndicator();
        }

        internal void Refresh()
        {
            var quote = _session.GetDrawQuote(_mode, Payment, _starter, _maps, _monsters);
            for (int i = 0; i < _modeIndicators.Length; i++)
                _modeIndicators[i].SetActive(_mode == Modes[i]);
            _paymentControls.SetActive(IsPaid);
            if (IsPaid)
            {
                DrawPayment otherPayment = Payment == DrawPayment.Ticket ? DrawPayment.Crystals : DrawPayment.Ticket;
                var other = _session.GetDrawQuote(_mode, otherPayment, _starter, _maps, _monsters);
                int ticketCost = Payment == DrawPayment.Ticket ? quote.Cost : other.Cost;
                int crystalCost = Payment == DrawPayment.Crystals ? quote.Cost : other.Cost;
                _tickets.text = UsesHomeModal ? ticketCost.ToString(CultureInfo.InvariantCulture) :
                    ticketCost + (ticketCost == 1 ? " Ticket" : " Tickets") + "  ·  " +
                    _session.Progress.GetItemCount(WayfarerDrawCatalog.DrawTicketId) + " owned";
                _crystals.text = UsesHomeModal ? crystalCost.ToString(CultureInfo.InvariantCulture) :
                    crystalCost + " Crystals  ·  " + _session.Progress.Crystals + " owned";
            }
            if (!UsesHomeModal || HasDetails) BindOdds(quote);
            _drawLabel.text = UsesHomeModal ? (IsPaid ? "Draw" : "Free") : Payment == DrawPayment.Free ? ModeAction() :
                "Draw with " + quote.Cost + (Payment == DrawPayment.Ticket ? (quote.Cost == 1 ? " Ticket" : " Tickets") : " Crystals");
            _draw.interactable = quote.Available && !_drawing;
            _status.text = QuoteStatus(quote);
            if (UsesHomeModal) RefreshHomeModal(quote);
        }

        private void RefreshHomeModal(DrawQuote quote)
        {
            _modeLabel.text = _mode == DrawMode.DailySpin ? "Daily Spin" : _mode == DrawMode.WeeklySpecial ? "Weekly Special" : _mode + " Draw";
            _ticketSelected.SetActive(IsPaid && Payment == DrawPayment.Ticket);
            _crystalSelected.SetActive(IsPaid && Payment == DrawPayment.Crystals);
            Sprite currency = Payment == DrawPayment.Ticket ? _catalog.FindItem(WayfarerDrawCatalog.DrawTicketId)?.Icon : _theme.Crystal;
            _costIcon.sprite = _balanceIcon.sprite = currency;
            _costIcon.gameObject.SetActive(IsPaid);
            _costIcon.enabled = _balanceIcon.enabled = IsPaid && currency != null;
            _costLabel.gameObject.SetActive(IsPaid);
            _costLabel.text = quote.Cost.ToString(CultureInfo.InvariantCulture);
            _balanceLabel.gameObject.SetActive(IsPaid);
            _balanceLabel.text = (Payment == DrawPayment.Ticket ? _session.Progress.GetItemCount(WayfarerDrawCatalog.DrawTicketId) :
                _session.Progress.Crystals).ToString("N0", CultureInfo.InvariantCulture);
            BindPreviews(quote);
        }

        private void BindPreviews(DrawQuote quote)
        {
            for (int i = 0; i < _previewIcons.Length; i++)
            {
                var icon = _previewIcons[i];
                bool present = quote.Odds != null && i < quote.Odds.Count;
                icon.transform.parent.gameObject.SetActive(present);
                if (!present) continue;
                var row = quote.Odds[i];
                var preview = row.Preview;
                bool companion = row.EligibleMonsters != null && row.EligibleMonsters.Count > 0;
                var item = _catalog.FindItem(preview.ItemId);
                int quantity;
                if (companion)
                {
                    icon.sprite = row.EligibleMonsters[0].GetFrontForLevel(1);
                    quantity = 1;
                }
                else if (preview.ItemCount > 0) { icon.sprite = item?.Icon; quantity = preview.ItemCount; }
                else if (preview.Tickets > 0) { icon.sprite = _catalog.FindItem(WayfarerDrawCatalog.DrawTicketId)?.Icon; quantity = preview.Tickets; }
                else if (preview.Crystals > 0) { icon.sprite = _theme.Crystal; quantity = preview.Crystals; }
                else { icon.sprite = _theme.Coin; quantity = preview.Coins; }
                icon.enabled = icon.sprite != null;
                FitPreviewArt(i);
                // The chance sits under each reward; names and per-companion shares stay in the Odds details.
                _previewLabels[i].text = row.WeightPercent.ToString("0.##", CultureInfo.InvariantCulture) + "%";
                _previewQuantities[i].text = "×" + quantity;
                bool bonus = preview.Coins > 0 && (preview.ItemCount > 0 || preview.Tickets > 0);
                if (i < _previewBonusIcons.Length && _previewBonusIcons[i] != null)
                {
                    _previewBonusIcons[i].sprite = _theme.Coin;
                    _previewBonusIcons[i].gameObject.SetActive(bonus);
                }
                if (i < _previewBonusQuantities.Length && _previewBonusQuantities[i] != null)
                {
                    _previewBonusQuantities[i].text = "+" + preview.Coins;
                    _previewBonusQuantities[i].gameObject.SetActive(bonus);
                }
            }
        }

        private void BindOdds(DrawQuote quote)
        {
            _odds.text = quote.Odds == null ? string.Empty : string.Join(UsesHomeModal ? "\n\n" : "\n", quote.Odds.Select(row =>
            {
                string line = row.WeightPercent.ToString("0.##", CultureInfo.InvariantCulture) + "%   " + row.Label;
                if (!UsesHomeModal || row.EligibleMonsters == null || row.EligibleMonsters.Count == 0) return line;
                string chance = (row.WeightPercent / row.EligibleMonsters.Count).ToString("0.####", CultureInfo.InvariantCulture) + "%";
                return line + "\n" + string.Join("\n", row.EligibleMonsters.Select(monster => monster.DisplayName + "  " + chance));
            }));
            _minimumReward.text = string.IsNullOrEmpty(quote.MinimumReward) ? string.Empty : "Minimum reward  " + quote.MinimumReward;
        }

        private void OpenDetails()
        {
            if (!UsesHomeModal || _session == null || HasResult || _drawing) return;
            _selection.SetActive(false);
            _detailsPanel.SetActive(true);
            Refresh();
            var scroll = _detailsPanel.GetComponentInChildren<ScrollRect>();
            if (scroll != null) { scroll.StopMovement(); scroll.verticalNormalizedPosition = 1f; }
            CommerceUi.Navigate(transform);
            CommerceUi.Focus(_detailsBack);
        }

        private void CloseDetails()
        {
            if (_session == null || !HasDetails) return;
            AevarethCardEntrance.Dismiss(_detailsPanel.transform, ReturnFromDetails);
        }

        private void ReturnFromDetails()
        {
            _detailsPanel.SetActive(false);
            _selection.SetActive(true);
            Refresh();
            CommerceUi.Navigate(transform);
            CommerceUi.Focus(_details);
        }

        private string ModeAction() => _mode == DrawMode.DailySpin ? "Free Daily Spin" : "Weekly Special Draw";

        private string QuoteStatus(DrawQuote quote)
        {
            string result = quote.Available ? string.Empty : quote.Error;
            if (_mode == DrawMode.WeeklySpecial && quote.WeeklyRequired > 0)
                result = JoinLine(result, quote.WeeklyProgress + " of " + quote.WeeklyRequired + " daily gift claims this week");
            if (quote.AvailableIn > TimeSpan.Zero)
            {
                int hours = (int)quote.AvailableIn.TotalHours;
                string time = hours > 0 ? hours + "h " + quote.AvailableIn.Minutes + "m" :
                    quote.AvailableIn.Minutes + "m " + quote.AvailableIn.Seconds + "s";
                result = JoinLine(result, "Resets in " + time);
            }
            return result;
        }

        private void ConfirmDraw()
        {
            if (_session == null || HasResult || HasDetails || _drawing || _lastDrawFrame == Time.frameCount ||
                AevarethCardEntrance.IsDismissing(this)) return;
            _lastDrawFrame = Time.frameCount;
            _drawing = true;
            _draw.interactable = false;
            try
            {
                if (!_session.TryDraw(_mode, Payment, _starter, _maps, _monsters, Guid.NewGuid().ToString("N"), out var reward))
                {
                    _drawing = false;
                    Refresh();
                    _status.text = _session.LastError;
                    return;
                }
                _changed?.Invoke();
                Refresh();
                BindReward(reward);
                _sealedReward.SetActive(true);
                _revealedReward.SetActive(false);
                _skip.gameObject.SetActive(true);
                _done.gameObject.SetActive(false);
                if (UsesHomeModal) _selection.SetActive(false);
                _result.SetActive(true);
                AevarethUiRuntime.PlayCue("ui_confirm");
                if (AevarethUiPreferences.ReducedMotion) ShowReward(false);
                else
                {
                    CommerceUi.Navigate(_result.transform);
                    CommerceUi.Focus(_skip);
                    _reveal = StartCoroutine(Reveal());
                }
            }
            finally { _drawing = false; }
        }

        private void BindReward(DrawResult reward)
        {
            var item = _catalog.FindItem(reward.ItemId);
            var monster = _monsters.FirstOrDefault(candidate => candidate != null && !candidate.IsRetired && candidate.Id == reward.MonsterId);
            var ticket = _catalog.FindItem(WayfarerDrawCatalog.DrawTicketId);
            _rewardText.text = string.Empty;
            Sprite artwork = item?.Icon;
            if (monster != null)
            {
                bool owned = _session != null && (_starter == monster.Id || _session.Progress.CapturedMonsterIds.Contains(monster.Id));
                int stage = owned ? _session.Progress.GetMonsterStage(monster) : monster.GetEvolutionStage(Mathf.Max(1, reward.MonsterLevel));
                string name = monster.GetFormName(stage);
                _rewardText.text = UsesHomeModal ? name + " · Lv. " + reward.MonsterLevel : name + " joined your collection.";
                artwork = monster.GetFrontForStage(stage);
            }
            else if (artwork == null && reward.Tickets > 0) artwork = ticket?.Icon;
            else if (artwork == null && reward.Coins > 0) artwork = _theme.Coin;
            else if (artwork == null && reward.Crystals > 0) artwork = _theme.Crystal;
            if (reward.ItemCount > 0) AddReward(reward.ItemCount + " × " + (item?.DisplayName ?? reward.ItemId));
            if (reward.Coins > 0) AddReward(reward.Coins + " Coins");
            if (reward.Crystals > 0) AddReward(reward.Crystals + " Crystals");
            if (reward.Tickets > 0) AddReward(reward.Tickets + (reward.Tickets == 1 ? " Draw Ticket" : " Draw Tickets"));
            _rewardArt.sprite = artwork;
            _rewardArt.enabled = _rewardArt.sprite != null;
            _revealedMonster = monster;
            if (_rewardElement != null)
            {
                _rewardElement.sprite = monster != null ? AevarethUiRuntime.ResolveTheme()?.FindSprite("element_" + Elements.AssetKey(monster.Element)) : null;
                _rewardElement.enabled = _rewardElement.sprite != null;
                _rewardElement.gameObject.SetActive(_rewardElement.enabled);
            }
            bool divine = monster != null && monster.Kind == MonsterKind.Divine;
            _glowColor = divine ? _divineRevealColor : _revealColor;
            if (monster != null)
            {
                // A companion's glow leans toward its element; a Divine arrival stays mostly gold.
                Color element = MapElementGraphic.ElementColor(monster.Element);
                float tint = divine ? _elementTint * .5f : _elementTint;
                _glowColor = new Color(Mathf.Lerp(_glowColor.r, element.r, tint),
                    Mathf.Lerp(_glowColor.g, element.g, tint), Mathf.Lerp(_glowColor.b, element.b, tint), _glowColor.a);
            }
            SetGlow(0f, 1f);
        }

        private MapElement RevealElement => _revealedMonster != null ? _revealedMonster.Element : _itemRevealElement;

        private void SetEffects(float time)
        {
            if (_revealEffects == null) return;
            _revealEffects.gameObject.SetActive(true);
            _revealEffects.SetFrame(RevealElement, time, true, false);
        }

        private void HideEffects()
        {
            if (_revealEffects != null) _revealEffects.gameObject.SetActive(false);
        }

        /// <summary>Items keep the authored pickup cue; companions layer an arrival cue with their element's voice.</summary>
        private void PlayRevealCues()
        {
            if (_revealedMonster == null) { AevarethUiRuntime.PlayCue(_revealCue); return; }
            AevarethUiRuntime.PlayCue(_revealedMonster.Kind == MonsterKind.Divine ? _divineRevealCue : _companionRevealCue);
            AevarethUiRuntime.PlayCue(PrismCues.Element(_revealedMonster.Element));
        }

        private void SetGlow(float strength, float scale)
        {
            if (_revealGlow == null) return;
            float flash = AevarethUiPreferences.ReducedFlash ? .6f : 1f;
            Color color = _glowColor;
            color.a *= Mathf.Clamp01(strength) * flash;
            _revealGlow.color = color;
            _revealGlow.enabled = color.a > 0f;
            _revealGlow.rectTransform.localScale = Vector3.one * (AevarethUiPreferences.ReducedMotion ? 1f : scale);
        }

        private void OnRectTransformDimensionsChange()
        {
            if (_theme != null && _revealedReward != null && _revealedReward.activeInHierarchy) FitRewardArt();
            if (_previewArtSlots == null || _selection == null || !_selection.activeInHierarchy) return;
            for (int i = 0; i < _previewIcons.Length; i++)
                if (_previewIcons[i].isActiveAndEnabled) FitPreviewArt(i);
        }

        private void FitRewardArt() => FitDrawArt(_rewardArt, ref _rewardArtSlot, MonsterSizeContext.Result);

        private void FitPreviewArt(int index) => FitDrawArt(_previewIcons[index], ref _previewArtSlots[index], MonsterSizeContext.Card);

        private void FitDrawArt(Image image, ref MonsterArtworkSlot slot, MonsterSizeContext context)
        {
            if (!MonsterSilhouetteLayout.FitInRect(image, image.sprite, _theme.VisibleBounds(image.sprite),
                slot.Resolve(image.rectTransform), context)) slot.Restore(image.rectTransform);
        }

        private void AddReward(string text) => _rewardText.text = JoinLine(_rewardText.text, text);
        private static string JoinLine(string existing, string next) =>
            string.IsNullOrEmpty(existing) ? next : existing + "\n" + next;

        /// <summary>
        /// Anticipation, reveal and follow-through on one timeline: the seal swells while elemental motes gather, the
        /// effect's flash lands on the swap, then the reward pops up from its ground line while the motes spread.
        /// Continue is ready as soon as the reward appears; Skip ends the anticipation at once.
        /// </summary>
        private IEnumerator Reveal()
        {
            float anticipation = Mathf.Max(.1f, _revealSeconds), follow = Mathf.Max(0f, _followThroughSeconds);
            const float moment = ProgressionCelebrationGraphic.DefaultEvolutionRevealMoment;
            AevarethUiRuntime.PlayCue(_anticipationCue);
            for (float elapsed = 0; elapsed < anticipation; elapsed += Time.unscaledDeltaTime)
            {
                float progress = Mathf.Clamp01(elapsed / anticipation);
                float swell = Mathf.Sin(Mathf.PI * progress);
                _sealMotion.localScale = _sealScale * (1f + swell * .14f);
                if (_mode == DrawMode.DailySpin)
                    _sealMotion.localRotation = _sealRotation * Quaternion.Euler(0f, 0f,
                        360f * Mathf.SmoothStep(0f, 1f, progress));
                SetGlow(.35f * Mathf.SmoothStep(0f, 1f, progress), 1f + swell * .05f);
                SetEffects(moment * progress);
                yield return null;
            }
            ShowReward(true);
            const float fadeSeconds = .22f, popSeconds = .45f;
            var art = _rewardArt.rectTransform;
            for (float elapsed = 0; elapsed < Mathf.Max(popSeconds, follow); elapsed += Time.unscaledDeltaTime)
            {
                _rewardFade.alpha = Mathf.SmoothStep(.45f, 1f, Mathf.Clamp01(elapsed / fadeSeconds));
                SetGlow(1f, 1f + Mathf.Sin(Mathf.PI * Mathf.Clamp01(elapsed / popSeconds)) * _revealPop);
                art.localScale = _rewardArtScale * Mathf.LerpUnclamped(.8f, 1f, AevarethMotion.EaseOutBack(elapsed / popSeconds));
                if (follow > 0f) SetEffects(moment + (1f - moment) * Mathf.Clamp01(elapsed / follow));
                yield return null;
            }
            art.localScale = _rewardArtScale;
            _rewardFade.alpha = 1f;
            SetGlow(1f, 1f);
            HideEffects();
            _reveal = null;
        }

        private void SkipReveal()
        {
            if (_reveal != null) StopCoroutine(_reveal);
            _reveal = null;
            ShowReward(false);
        }

        private void ShowReward(bool animated)
        {
            if (!HasResult || _revealedReward.activeSelf) return;
            ResetSeal();
            _sealedReward.SetActive(false);
            _revealedReward.SetActive(true);
            FitRewardArt();
            _rewardArt.rectTransform.localScale = _rewardArtScale;
            _rewardFade.alpha = 1f;
            _skip.gameObject.SetActive(false);
            _done.gameObject.SetActive(true);
            SetGlow(1f, 1f);
            if (!animated) HideEffects();
            PlayRevealCues();
            CommerceUi.Navigate(_result.transform);
            CommerceUi.Focus(_done);
        }

        internal bool CancelResult()
        {
            if (AevarethCardEntrance.IsDismissing(this)) return true;
            if (HasDetails) { CloseDetails(); return true; }
            if (!HasResult) return false;
            if (_revealedReward.activeSelf) CloseResult();
            else SkipReveal();
            return true;
        }

        private void CloseResult()
        {
            if (_session == null || !HasResult) return;
            AevarethCardEntrance.Dismiss(_result.transform, ReturnFromResult);
        }

        private void ReturnFromResult()
        {
            ResetResult();
            if (UsesHomeModal) _selection.SetActive(true);
            Refresh();
            CommerceUi.Navigate(transform);
            CommerceUi.Focus(_draw.interactable ? _draw : _modes[Array.IndexOf(Modes, _mode)]);
        }

        private void ResetResult()
        {
            if (_reveal != null) StopCoroutine(_reveal);
            _reveal = null;
            if (!_controlsBound) return;
            ResetSeal();
            SetGlow(0f, 1f);
            _rewardArt.rectTransform.localScale = _rewardArtScale;
            HideEffects();
            _result.SetActive(false);
        }

        private void ResetSeal()
        {
            _sealMotion.localScale = _sealScale;
            _sealMotion.localRotation = _sealRotation;
        }

        private void OnDisable()
        {
            SettleIndicator();
            ResetResult();
            _session = null;
            _closed = null;
            _changed = null;
            _drawing = false;
        }
    }
}
