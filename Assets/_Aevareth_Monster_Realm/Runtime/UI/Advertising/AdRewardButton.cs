using System;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.Core.Advertising;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    public enum AdRewardSurface { Home, Victory, Shop, Inventory, Draw, Periodic }
    /// <summary>Binds one authored optional action. No hierarchy creation, popup or style writes during refresh.</summary>
    public sealed class AdRewardButton : MonoBehaviour
    {
        [SerializeField] private AdRewardSurface _surface;
        [SerializeField] private GameObject _content;
        [SerializeField] private Button _button;
        [SerializeField] private Text _label;
        [SerializeField] private Image _icon;
        [SerializeField] private Sprite _coin, _recovery;
        [SerializeField] private RectTransform _normalAction;
        [SerializeField] private Vector2 _normalAloneMin, _normalAloneMax, _normalWithAdMin, _normalWithAdMax;
        [SerializeField] private HomeScreen _home;
        [SerializeField] private BattleScreen _battle;
        [SerializeField] private CommerceHost _commerce;
        [SerializeField] private WayfarerDrawView _draw;
        [SerializeField] private PeriodicRewardsView _periodic;
        private AdvertisingService _service;
        private AdOpportunity _kind;
        private string _offer, _seen;
        private bool _accepted;
        private float _refreshAt;
        private static readonly AdOpportunity[] HomeOffers = { AdOpportunity.WorldCompletion, AdOpportunity.OriginReward,
            AdOpportunity.EndlessReward, AdOpportunity.QuestCompletion, AdOpportunity.ExplorationChest, AdOpportunity.Recovery };
        private void OnEnable() { if (_button != null) _button.onClick.AddListener(Watch); Attach(); Refresh(); }
        private void Attach()
        {
            var service = AdvertisingService.Instance;
            if (service == _service) return;
            if (_service != null) _service.RewardsChanged -= Granted;
            _service = service;
            if (_service != null) _service.RewardsChanged += Granted;
        }
        private void Update()
        { if (Time.unscaledTime < _refreshAt) return; _refreshAt = Time.unscaledTime + .5f; Attach(); Refresh(); }
        private bool SafeSurface => _surface switch
        {
            AdRewardSurface.Home => _home != null && _home.CanOpenPresentationSettings && !_home.IsNavigating,
            AdRewardSurface.Victory => _battle != null && _battle.CanOfferAdBonus,
            AdRewardSurface.Shop => _commerce != null && _commerce.PageName == "Shop" && !_commerce.AdDetailOpen,
            AdRewardSurface.Inventory => _commerce != null && _commerce.PageName == "Inventory" && !_commerce.AdDetailOpen,
            AdRewardSurface.Draw => _commerce != null && _commerce.PageName == "Draws" && _draw != null && _draw.CanOfferAdBonus,
            AdRewardSurface.Periodic => _periodic != null && _periodic.CanOfferAdBonus,
            _ => false
        };
        public void Refresh()
        {
            bool lesson = _home != null && (_home.GetComponent<MonsterManagementTutorialController>()?.IsRunning ?? false);
            if (_content == null || _service == null || !_service.CanOfferReward || !SafeSurface || lesson || AppRoot.Instance == null)
            { Show(false); return; }
            var world = AppRoot.Instance.World; var config = _service.Configuration;
            var monster = _home != null ? _home.ActiveMonster : world.AdActiveMonster;
            _kind = _surface == AdRewardSurface.Victory ? AdOpportunity.BattleVictory :
                _surface == AdRewardSurface.Shop ? AdOpportunity.ShopBonus : _surface == AdRewardSurface.Inventory ? AdOpportunity.CaptureBonus :
                _surface == AdRewardSurface.Draw ? AdOpportunity.DrawTicket : AdOpportunity.DailyReward;
            if (_surface == AdRewardSurface.Home)
            {
                bool found = false;
                foreach (var kind in HomeOffers)
                    if (world.CanPrepareAdReward(kind, config, monster)) { _kind = kind; found = true; break; }
                if (!found) { Show(false); return; }
            }
            else if (_surface == AdRewardSurface.Periodic && world.AdRewardOfferId(AdOpportunity.WeeklyReward, config) != null) _kind = AdOpportunity.WeeklyReward;
            if (!world.CanPrepareAdReward(_kind, config, monster)) { Show(false); return; }
            _offer = world.AdRewardOfferId(_kind, config);
            var offer = world.GetAdRewardOffer(_offer);
            var rule = AdPlacementRegistry.Find(config, _kind);
            string item = offer?.item ?? (_kind == AdOpportunity.CaptureBonus && monster != null ? ItemIds.Prism(monster.Element) : rule.ItemId);
            int coins = offer?.coins ?? rule.Coins, hp = offer?.hp ?? (_kind == AdOpportunity.Recovery ? rule.RecoveryPercent : 0);
            int xp = offer?.Experience ?? 0;
            int count = offer?.count ?? (_kind == AdOpportunity.CaptureBonus ? 1 : rule.ItemCount);
            if (_icon != null) { _icon.sprite = hp > 0 ? _recovery : count > 0 ? CommerceCatalog.Load()?.FindItem(item)?.Icon : _coin; _icon.enabled = _icon.sprite != null; }
            if (_label != null) _label.text = "AD  " + (hp > 0 ? "+" + hp + "% HP" : count > 0 ? "+" + count : "+" + coins) + (xp > 0 ? " · +" + xp + " EXP" : "");
            _button.interactable = true; Show(true);
            string seen = _offer ?? _kind.ToString();
            if (_seen != seen) { _seen = seen; _accepted = false; _service.OfferShown(_kind.ToString()); }
        }
        private void Show(bool shown)
        {
            if (_content != null && _content.activeSelf != shown) _content.SetActive(shown);
            if (_normalAction == null) return;
            var minimum = shown ? _normalWithAdMin : _normalAloneMin; var maximum = shown ? _normalWithAdMax : _normalAloneMax;
            if (_normalAction.anchorMin != minimum || _normalAction.anchorMax != maximum)
                CommerceUi.Region(_normalAction, minimum.x, minimum.y, maximum.x, maximum.y);
        }
        private void Watch()
        {
            if (_service == null || !_service.CanOfferReward || !SafeSurface || AppRoot.Instance == null) return;
            var world = AppRoot.Instance.World;
            var monster = _home != null ? _home.ActiveMonster : world.AdActiveMonster;
            if (!world.CanPrepareAdReward(_kind, _service.Configuration, monster)) { Refresh(); return; }
            if (_offer == null && !world.TryPrepareAdReward(_kind, _service.Configuration, monster, out _offer)) return;
            _accepted = true; _button.interactable = false;
            if (!_service.TryReward(_kind, _offer, true)) { _accepted = false; Refresh(); }
            else Show(false);
        }
        private void Granted()
        {
            if (_home != null) _home.RefreshParty();
            _periodic?.Refresh();
            _draw?.Refresh();
            foreach (var header in transform.root.GetComponentsInChildren<CelestialHeader>(true)) header.RefreshBalances();
            Refresh();
        }
        private void OnDisable()
        {
            if (_button != null) _button.onClick.RemoveListener(Watch);
            if (_service != null)
            {
                _service.RewardsChanged -= Granted;
                if (_seen != null && !_accepted && _content != null && _content.activeSelf) _service.OfferDeclined(_kind.ToString());
            }
            _seen = null; _service = null; Show(false);
        }
    }
}
