using System;
using System.Collections;
using Aevareth.Adventure;
using Aevareth.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>
    /// The daily and weekly rewards screen. It only binds the saved state and the claim command of the existing WorldSession;
    /// the fixed layout is authored in the Home scene. Times come from the protected game clock, never the phone's date.
    /// A claim is saved before its celebration starts; the celebration only animates the authored tile or chest.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PeriodicRewardsView : MonoBehaviour, ICancelHandler
    {
        [Serializable]
        public sealed class DayTile
        {
            public Text Label, Amount;
            public Image Icon, Highlight, Plate;
            public GameObject ClaimedPlate;
            [Tooltip("Coin beside the amount when the gift adds coins to an item.")] public Image Coin;
            [Tooltip("Item quantity badge; empty for a single item.")] public Text Count;
            [Tooltip("Collected mark that stamps in after a claim.")] public RectTransform Check;
        }

        [SerializeField] private HomeScreen _home;
        [SerializeField] private RectTransform _overlay;
        [SerializeField] private Button _launcher, _close, _claimDaily, _claimWeekly;
        [SerializeField] private GameObject _launcherBadge;
        [SerializeField] private Text _runLabel, _status, _result, _weeklyLabel, _weeklyReward, _dailyButtonLabel, _weeklyButtonLabel, _footer;
        [SerializeField] private RectTransform _weeklyFill;
        [SerializeField] private DayTile[] _days = Array.Empty<DayTile>();
        [SerializeField] private Sprite _coinSprite;
        [SerializeField, Min(.2f)] private float _refreshSeconds = 1f;

        [Header("Weekly chest")]
        [SerializeField] private Image _weeklyChest;
        [SerializeField] private Sprite _chestClosed, _chestOpening, _chestOpen;
        [SerializeField] private Image _weeklyRewardCoin, _weeklyRewardItem;
        [SerializeField] private Text _weeklyRewardCount;

        [Header("Claim presentation")]
        [SerializeField] private ProgressionCelebrationGraphic _claimEffects;
        [SerializeField] private MapElement _celebrationElement = MapElement.Light;
        [SerializeField, Min(.1f)] private float _celebrationSeconds = .9f;
        [SerializeField, Range(1f, 3f), Tooltip("Burst size relative to the claimed tile or chest.")]
        private float _effectsScale = 1.7f;
        [SerializeField, Range(0f, .5f), Tooltip("How far today's ring breathes; zero keeps it still.")]
        private float _todayPulse = .3f;
        [SerializeField] private string _dailyClaimCue = "sfx_quest_claim";
        [SerializeField] private string _weeklyClaimCue = "sfx_world_treasure_open";

        private GameObject _returnFocus;
        private float _nextRefresh;
        private CommerceCatalog _catalog;
        private int _openedFrame = -1;
        private CanvasGroup _todayGlow;
        private Coroutine _celebration;
        private Action _restoreCelebration;

        public bool IsOpen => _overlay != null && _overlay.gameObject.activeSelf;
        public bool CanOfferAdBonus => IsOpen && _celebration == null && !AevarethCardEntrance.IsDismissing(_overlay);
        public Button Launcher => _launcher;

        private void OnEnable()
        {
            if (_launcher != null) _launcher.onClick.AddListener(Open);
            if (_close != null) _close.onClick.AddListener(Close);
            if (_claimDaily != null) _claimDaily.onClick.AddListener(ClaimDaily);
            if (_claimWeekly != null) _claimWeekly.onClick.AddListener(ClaimWeekly);
            _nextRefresh = 0f;
        }

        private void OnDisable()
        {
            if (_launcher != null) _launcher.onClick.RemoveListener(Open);
            if (_close != null) _close.onClick.RemoveListener(Close);
            if (_claimDaily != null) _claimDaily.onClick.RemoveListener(ClaimDaily);
            if (_claimWeekly != null) _claimWeekly.onClick.RemoveListener(ClaimWeekly);
            StopCelebration();
            if (IsOpen) _overlay.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (!Application.isPlaying) return;
            if (_todayGlow != null && IsOpen)
                _todayGlow.alpha = AevarethUiPreferences.ReducedMotion ? 1f :
                    1f - _todayPulse * (.5f + .5f * Mathf.Sin(Time.unscaledTime * 2.4f));
            if (Time.unscaledTime < _nextRefresh) return;
            _nextRefresh = Time.unscaledTime + _refreshSeconds;
            if (AppRoot.Instance == null) return;
            if (IsOpen) Refresh(); else RefreshBadge();
        }

        public void Open()
        {
            if (IsOpen || _overlay == null || AppRoot.Instance == null) return;
            if (_home != null && !_home.CanOpenPresentationSettings) return;   // another modal owns the screen, or a scene is loading
            _returnFocus = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            _overlay.gameObject.SetActive(true);
            _overlay.SetAsLastSibling();
            _openedFrame = Time.frameCount;
            if (_result != null) _result.text = string.Empty;
            Refresh();
            _home?.RefreshPresentationModalState();
            AevarethUiRuntime.PlayCue("sfx_ui_modal_open");
            FocusNextAction();
        }

        public void Close()
        {
            if (!IsOpen) return;
            AevarethCardEntrance.Dismiss(_overlay, FinishClose);
        }

        private void FinishClose()
        {
            StopCelebration();
            _overlay.gameObject.SetActive(false);
            AevarethUiRuntime.PlayCue("sfx_ui_modal_close");
            _home?.RefreshPresentationModalState();
            RefreshBadge();
            if (EventSystem.current != null && _returnFocus != null && _returnFocus.activeInHierarchy) EventSystem.current.SetSelectedGameObject(_returnFocus);
        }

        public void OnCancel(BaseEventData data)
        {
            if (_openedFrame != Time.frameCount) Close();
            data.Use();
        }

#if UNITY_EDITOR
        private WorldSession _previewWorld;
        public void Preview(WorldSession world)
        {
            if (Application.isPlaying) return;
            _previewWorld = world;
            if (_overlay != null) _overlay.gameObject.SetActive(true);
            Refresh();
        }
#endif
        private WorldSession World
        {
            get
            {
#if UNITY_EDITOR
                if (!Application.isPlaying && _previewWorld != null) return _previewWorld;
#endif
                return AppRoot.Instance != null ? AppRoot.Instance.World : null;
            }
        }

        private void ClaimDaily() => Claim(PeriodicRewardKind.Daily);
        private void ClaimWeekly() => Claim(PeriodicRewardKind.Weekly);

        private void Claim(PeriodicRewardKind kind)
        {
            var world = World;
            if (world == null || !IsOpen || AevarethCardEntrance.IsDismissing(_overlay)) return;
            var before = world.GetPeriodicRewardStatus();
            bool daily = kind == PeriodicRewardKind.Daily;
            var reward = daily ? before.DailyReward : before.WeeklyReward;
            if (!world.TryClaimPeriodicReward(kind, Guid.NewGuid().ToString("N")))
            {
                if (_result != null) _result.text = world.LastError;
                Refresh();
                return;
            }
            if (_result != null) _result.text = Summary(reward);
            _home?.RefreshParty();
            if (_home != null) foreach (var header in _home.GetComponentsInChildren<CelestialHeader>(true)) header.RefreshBalances();
            Refresh();
            AevarethUiRuntime.PlayCue(daily ? _dailyClaimCue : _weeklyClaimCue);
            int index = before.DailyDay - 1;
            if (daily) Celebrate(index >= 0 && index < _days.Length ? CelebrateDay(_days[index]) : null);
            else Celebrate(CelebrateChest());
            FocusNextAction();
        }

        public void RefreshBadge()
        {
            if (_launcherBadge == null || World == null) return;
            var status = World.GetPeriodicRewardStatus();
            _launcherBadge.SetActive(status.DailyAvailable || status.WeeklyAvailable);
        }

        public void Refresh()
        {
            var world = World;
            if (world == null) return;
            var status = world.GetPeriodicRewardStatus();
            if (_catalog == null) _catalog = CommerceCatalog.Load();
            var table = PeriodicRewardTable.Load();

            int completed = status.DailyClaimedToday ? status.DailyDay : status.DailyDay - 1;
            _todayGlow = null;
            for (int i = 0; i < _days.Length && i < table.Daily.Length; i++)
            {
                var tile = _days[i];
                if (tile.Label != null) tile.Label.text = "Day " + (i + 1);
                BindDay(tile, table.Daily[i]);
                if (tile.ClaimedPlate != null) tile.ClaimedPlate.SetActive(i + 1 <= completed);
                bool today = !status.DailyClaimedToday && i + 1 == status.DailyDay;
                if (tile.Highlight == null) continue;
                tile.Highlight.gameObject.SetActive(today);
                if (today) _todayGlow = tile.Highlight.GetComponent<CanvasGroup>();
            }

            if (_runLabel != null)
                _runLabel.text = status.DailyClaimedToday ? "Day " + status.DailyDay + " collected" + Streak(status.DailyStreak)
                                                          : "Day " + status.DailyDay + " of 7" + Streak(status.DailyStreak);
            if (_claimDaily != null)
            {
                // The action appears only while a gift waits; the countdown takes its place afterwards.
                _claimDaily.interactable = status.DailyAvailable;
                _claimDaily.gameObject.SetActive(status.DailyAvailable);
            }
            if (_dailyButtonLabel != null) _dailyButtonLabel.text = "Claim";
            if (_status != null) _status.text = status.DailyAvailable ? string.Empty : "Next gift in " + Countdown(status.UntilDailyReset);

            int required = Mathf.Max(1, status.WeeklyRequiredClaims);
            if (_weeklyLabel != null)
                _weeklyLabel.text = status.WeeklyClaimed ? "New chest in " + Countdown(status.UntilWeekReset)
                                                         : Math.Min(status.WeekClaims, required) + "/" + required;
            if (_weeklyFill != null) _weeklyFill.anchorMax = new Vector2(Mathf.Clamp01(status.WeekClaims / (float)required), 1f);
            BindWeekly(status);
            if (_claimWeekly != null)
            {
                _claimWeekly.interactable = status.WeeklyAvailable;
                _claimWeekly.gameObject.SetActive(!status.WeeklyClaimed);
            }
            if (_weeklyButtonLabel != null) _weeklyButtonLabel.text = "Open";
            if (_footer != null)
                _footer.text = status.DeviceClockChanged ? "Your phone's clock changed. Rewards follow the game's own clock." : string.Empty;
            if (_launcherBadge != null) _launcherBadge.SetActive(status.DailyAvailable || status.WeeklyAvailable);
        }

        private void BindDay(DayTile tile, PeriodicReward reward)
        {
            if (tile.Icon != null)
            {
                tile.Icon.sprite = reward.HasItem ? ItemIcon(reward.ItemId) : _coinSprite;
                tile.Icon.enabled = tile.Icon.sprite != null;
            }
            bool bonus = reward.HasItem && reward.Coins > 0;
            if (tile.Amount != null) tile.Amount.text = bonus || !reward.HasItem ? reward.Coins.ToString() : string.Empty;
            if (tile.Coin != null) tile.Coin.gameObject.SetActive(bonus);
            if (tile.Count != null) tile.Count.text = reward.HasItem && reward.ItemCount > 1 ? "×" + reward.ItemCount : string.Empty;
        }

        private void BindWeekly(PeriodicRewardStatus status)
        {
            var reward = status.WeeklyReward;
            if (_weeklyReward != null) _weeklyReward.text = reward.Coins > 0 ? reward.Coins.ToString() : string.Empty;
            if (_weeklyRewardCoin != null) _weeklyRewardCoin.gameObject.SetActive(reward.Coins > 0);
            if (_weeklyRewardItem != null)
            {
                _weeklyRewardItem.sprite = reward.HasItem ? ItemIcon(reward.ItemId) : null;
                _weeklyRewardItem.enabled = _weeklyRewardItem.sprite != null;
                _weeklyRewardItem.gameObject.SetActive(_weeklyRewardItem.enabled);
            }
            if (_weeklyRewardCount != null) _weeklyRewardCount.text = reward.HasItem && reward.ItemCount > 1 ? "×" + reward.ItemCount : string.Empty;
            if (_weeklyChest != null && _celebration == null)
            {
                var chest = status.WeeklyClaimed ? _chestOpen : _chestClosed;
                if (chest != null) _weeklyChest.sprite = chest;
            }
        }

        private void FocusNextAction()
        {
            if (EventSystem.current == null) return;
            Button next = Ready(_claimDaily) ? _claimDaily : Ready(_claimWeekly) ? _claimWeekly : _close;
            if (next != null) EventSystem.current.SetSelectedGameObject(next.gameObject);
        }

        private static bool Ready(Button button) => button != null && button.isActiveAndEnabled && button.interactable;

        private void Celebrate(IEnumerator routine)
        {
            StopCelebration();
            if (routine == null || !Application.isPlaying || AevarethUiPreferences.ReducedMotion || !isActiveAndEnabled) return;
            _celebration = StartCoroutine(routine);
        }

        private void StopCelebration()
        {
            if (_celebration != null) StopCoroutine(_celebration);
            _celebration = null;
            var restore = _restoreCelebration;
            _restoreCelebration = null;
            restore?.Invoke();
        }

        /// <summary>The claimed gift jumps, the collected mark stamps in and a short burst plays around the tile.</summary>
        private IEnumerator CelebrateDay(DayTile tile)
        {
            var icon = tile.Icon != null ? tile.Icon.rectTransform : null;
            var check = tile.Check;
            var stamp = tile.ClaimedPlate != null ? tile.ClaimedPlate.GetComponent<CanvasGroup>() : null;
            Vector3 iconRest = icon != null ? icon.localScale : Vector3.one;
            Vector3 checkRest = check != null ? check.localScale : Vector3.one;
            float resultAlpha = _result != null ? _result.color.a : 1f;
            _restoreCelebration = () =>
            {
                if (icon != null) icon.localScale = iconRest;
                if (check != null) check.localScale = checkRest;
                if (stamp != null) stamp.alpha = 1f;
                SetAlpha(_result, resultAlpha);
                if (_claimEffects != null) _claimEffects.gameObject.SetActive(false);
            };
            PlaceEffects(tile.Plate != null ? tile.Plate.rectTransform : icon);
            for (float elapsed = 0f; elapsed < _celebrationSeconds; elapsed += Time.unscaledDeltaTime)
            {
                float t = elapsed / _celebrationSeconds;
                if (_claimEffects != null) _claimEffects.SetFrame(_celebrationElement, t, false, false);
                if (icon != null) icon.localScale = iconRest * (1f + .18f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / .4f)));
                float landed = AevarethMotion.EaseOutCubic(Mathf.InverseLerp(.18f, .42f, t));
                if (stamp != null) stamp.alpha = landed;
                if (check != null) check.localScale = checkRest * Mathf.Lerp(1.7f, 1f, landed);
                SetAlpha(_result, resultAlpha * Mathf.InverseLerp(.08f, .32f, t));
                yield return null;
            }
            _celebration = null;
            StopCelebration();
        }

        /// <summary>The chest squashes, opens through its three authored frames and settles with a burst.</summary>
        private IEnumerator CelebrateChest()
        {
            if (_weeklyChest == null) yield break;
            var chest = _weeklyChest.rectTransform;
            Vector3 rest = chest.localScale;
            float resultAlpha = _result != null ? _result.color.a : 1f;
            _restoreCelebration = () =>
            {
                chest.localScale = rest;
                if (_chestOpen != null) _weeklyChest.sprite = _chestOpen;
                SetAlpha(_result, resultAlpha);
                if (_claimEffects != null) _claimEffects.gameObject.SetActive(false);
            };
            PlaceEffects(chest);
            for (float elapsed = 0f; elapsed < _celebrationSeconds; elapsed += Time.unscaledDeltaTime)
            {
                float t = elapsed / _celebrationSeconds;
                var frame = t < .08f ? _chestClosed : t < .18f ? _chestOpening : _chestOpen;
                if (frame != null) _weeklyChest.sprite = frame;
                chest.localScale = rest * Mathf.LerpUnclamped(.86f, 1f, AevarethMotion.EaseOutBack(t / .45f));
                if (_claimEffects != null) _claimEffects.SetFrame(_celebrationElement, t, false, false);
                SetAlpha(_result, resultAlpha * Mathf.InverseLerp(.08f, .32f, t));
                yield return null;
            }
            _celebration = null;
            StopCelebration();
        }

        private void PlaceEffects(RectTransform target)
        {
            if (_claimEffects == null || target == null) return;
            var effects = _claimEffects.rectTransform;
            effects.gameObject.SetActive(true);
            effects.position = target.TransformPoint(target.rect.center);
            float size = Mathf.Max(target.rect.width, target.rect.height) * _effectsScale;
            effects.sizeDelta = new Vector2(size, size);
        }

        private static void SetAlpha(Graphic graphic, float alpha)
        {
            if (graphic == null) return;
            var color = graphic.color;
            color.a = alpha;
            graphic.color = color;
        }

        private Sprite ItemIcon(string id) => _catalog?.FindItem(id)?.Icon;

        private string ItemName(string id) => _catalog?.FindItem(id)?.DisplayName ?? id;

        /// <summary>One short line after a claim, for example "+20 coins · +1 Growth Berry".</summary>
        private string Summary(PeriodicReward reward)
        {
            if (_catalog == null) _catalog = CommerceCatalog.Load();
            string coins = reward.Coins > 0 ? "+" + reward.Coins + " coins" : string.Empty;
            if (!reward.HasItem) return coins;
            string item = "+" + reward.ItemCount + " " + ItemName(reward.ItemId);
            return coins.Length > 0 ? coins + "  ·  " + item : item;
        }

        private static string Streak(int streak) => streak > 1 ? " · " + streak + " days in a row" : string.Empty;

        private static string Countdown(TimeSpan span)
        {
            if (span < TimeSpan.Zero) span = TimeSpan.Zero;
            if (span.TotalDays >= 1) return (int)span.TotalDays + "d " + span.Hours + "h";
            int hours = (int)span.TotalHours;
            return hours > 0 ? hours + "h " + span.Minutes.ToString("00") + "m" : Math.Max(1, span.Minutes) + " min";
        }
    }
}
