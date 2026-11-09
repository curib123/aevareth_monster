using System;
using System.Text;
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

        private GameObject _returnFocus;
        private float _nextRefresh;
        private CommerceCatalog _catalog;
        private int _openedFrame = -1;

        public bool IsOpen => _overlay != null && _overlay.gameObject.activeSelf;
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
            if (IsOpen) _overlay.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (!Application.isPlaying || Time.unscaledTime < _nextRefresh) return;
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
            var focus = _claimDaily != null && _claimDaily.interactable ? _claimDaily : _close;
            if (EventSystem.current != null && focus != null) EventSystem.current.SetSelectedGameObject(focus.gameObject);
        }

        public void Close()
        {
            if (!IsOpen) return;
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

        private WorldSession World => AppRoot.Instance != null ? AppRoot.Instance.World : null;

        private void ClaimDaily() => Claim(PeriodicRewardKind.Daily);
        private void ClaimWeekly() => Claim(PeriodicRewardKind.Weekly);

        private void Claim(PeriodicRewardKind kind)
        {
            var world = World;
            if (world == null) return;
            var before = world.GetPeriodicRewardStatus();
            var reward = kind == PeriodicRewardKind.Daily ? before.DailyReward : before.WeeklyReward;
            if (world.TryClaimPeriodicReward(kind, Guid.NewGuid().ToString("N")))
            {
                if (_result != null) _result.text = "You received " + Describe(reward) + ".";
                AevarethUiRuntime.PlayCue("ui_purchase");
                _home?.RefreshParty();
                if (_home != null) foreach (var header in _home.GetComponentsInChildren<CelestialHeader>(true)) header.RefreshBalances();
            }
            else if (_result != null) _result.text = world.LastError;
            Refresh();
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
            for (int i = 0; i < _days.Length && i < table.Daily.Length; i++)
            {
                var tile = _days[i];
                var reward = table.Daily[i];
                if (tile.Label != null) tile.Label.text = "Day " + (i + 1);
                if (tile.Amount != null) tile.Amount.text = Short(reward);
                if (tile.Icon != null) { tile.Icon.sprite = IconFor(reward); tile.Icon.enabled = tile.Icon.sprite != null; }
                if (tile.ClaimedPlate != null) tile.ClaimedPlate.SetActive(i + 1 <= completed);
                bool today = !status.DailyClaimedToday && i + 1 == status.DailyDay;
                if (tile.Highlight != null) tile.Highlight.gameObject.SetActive(today);
                if (tile.Plate != null) tile.Plate.color = today ? new Color(1f, .92f, .68f) : Color.white;
            }

            if (_runLabel != null)
                _runLabel.text = status.DailyClaimedToday ? "Day " + status.DailyDay + " collected" + Streak(status.DailyStreak)
                                                          : "Day " + status.DailyDay + " of 7" + Streak(status.DailyStreak);
            if (_claimDaily != null) _claimDaily.interactable = status.DailyAvailable;
            if (_dailyButtonLabel != null) _dailyButtonLabel.text = status.DailyAvailable ? "Claim Day " + status.DailyDay : "Collected today";
            if (_status != null)
                _status.text = status.DailyAvailable ? "Today: " + Describe(status.DailyReward) : "Next gift in " + Countdown(status.UntilDailyReset);

            if (_weeklyLabel != null) _weeklyLabel.text = Math.Min(status.WeekClaims, status.WeeklyRequiredClaims) + " of " + status.WeeklyRequiredClaims + " days this week";
            if (_weeklyFill != null) _weeklyFill.anchorMax = new Vector2(Mathf.Clamp01(status.WeekClaims / (float)Mathf.Max(1, status.WeeklyRequiredClaims)), 1f);
            if (_weeklyReward != null) _weeklyReward.text = Describe(status.WeeklyReward);
            if (_claimWeekly != null) _claimWeekly.interactable = status.WeeklyAvailable;
            if (_weeklyButtonLabel != null)
                _weeklyButtonLabel.text = status.WeeklyClaimed ? "Chest opened" : status.WeeklyAvailable ? "Open the chest" :
                    "Collect " + Math.Max(1, status.WeeklyRequiredClaims - status.WeekClaims) + " more " + (status.WeeklyRequiredClaims - status.WeekClaims == 1 ? "day" : "days");
            if (_footer != null)
                _footer.text = status.DeviceClockChanged
                    ? "Your phone's clock changed. Rewards follow the game's own clock."
                    : "A new day begins at " + table.ResetHourUtc.ToString("00") + ":00 UTC. A week starts on Monday.";
            if (_launcherBadge != null) _launcherBadge.SetActive(status.DailyAvailable || status.WeeklyAvailable);
        }

        private Sprite IconFor(PeriodicReward reward)
        {
            if (reward.HasItem && _catalog != null) return _catalog.FindItem(reward.ItemId)?.Icon;
            return _coinSprite;
        }

        private string ItemName(string id) => _catalog?.FindItem(id)?.DisplayName ?? id;

        /// <summary>A few words under a day tile.</summary>
        private string Short(PeriodicReward reward)
        {
            if (_catalog == null) _catalog = CommerceCatalog.Load();
            if (reward.HasItem) return (reward.ItemCount > 1 ? reward.ItemCount + " x " : string.Empty) + ItemName(reward.ItemId) + (reward.Coins > 0 ? " +" + reward.Coins : string.Empty);
            return reward.Coins + " coins";
        }

        /// <summary>A full sentence fragment: "20 coins and a Vital Draught".</summary>
        private string Describe(PeriodicReward reward)
        {
            if (_catalog == null) _catalog = CommerceCatalog.Load();
            var text = new StringBuilder();
            if (reward.Coins > 0) text.Append(reward.Coins).Append(" coins");
            if (reward.HasItem)
            {
                if (text.Length > 0) text.Append(" and ");
                text.Append(reward.ItemCount > 1 ? reward.ItemCount + " " : "a ").Append(ItemName(reward.ItemId));
            }
            return text.ToString();
        }

        private static string Streak(int streak) => streak > 1 ? " · " + streak + " days in a row" : string.Empty;

        private static string Countdown(TimeSpan span)
        {
            if (span < TimeSpan.Zero) span = TimeSpan.Zero;
            int hours = (int)span.TotalHours;
            return hours > 0 ? hours + "h " + span.Minutes.ToString("00") + "m" : Math.Max(1, span.Minutes) + " min";
        }
    }
}
