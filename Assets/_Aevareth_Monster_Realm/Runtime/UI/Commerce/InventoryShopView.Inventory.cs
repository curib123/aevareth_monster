using System;
using System.Collections.Generic;
using System.Linq;
using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    public sealed partial class InventoryShopView
    {
        [Header("Inventory order")]
        [SerializeField] private Button _inventorySort;
        [SerializeField] private Text _inventorySortLabel;
        private bool _sortByQuantity;

        private IEnumerable<(ItemDefinition item, int count)> VisibleItems()
        {
            var items = _catalog.Items.Where(item => item != null && ShowsItem(item))
                .Select(item => (item, count: _session.Progress.GetItemCount(item.Id)));
            if (_shop) return items;
            var owned = items.Where(entry => entry.count > 0);
            if (_inventorySort == null) return owned;
            return _sortByQuantity
                ? owned.OrderByDescending(entry => entry.count).ThenBy(entry => entry.item.DisplayName, StringComparer.OrdinalIgnoreCase)
                : owned.OrderBy(entry => entry.item.DisplayName, StringComparer.OrdinalIgnoreCase);
        }

        private void ToggleInventorySort()
        {
            _sortByQuantity = !_sortByQuantity;
            RefreshProducts();
            CommerceUi.Focus(_inventorySort);
        }

        [Header("Companion item use")]
        [SerializeField] private GameObject _monsterItemPanel;
        [SerializeField] private ScrollRect _monsterItemTargets;
        [SerializeField] private Button _monsterItemOpen, _monsterItemBack, _monsterItemConfirm, _inventoryItemClose;
        [SerializeField] private RectTransform _inventoryItemFullCloseBounds, _inventoryItemSplitCloseBounds;
        [SerializeField] private Text _monsterItemTitle, _monsterItemSummary;
        [SerializeField, Min(1)] private float _monsterItemRowHeight = 150f;
        [SerializeField, Min(0)] private float _monsterItemRowGap = 10f;
        private readonly List<Button> _monsterItemRows = new List<Button>();
        private MonsterDefinition _monsterItemTarget;

        private void LayoutInventoryProducts()
        {
            LayoutCatalogTiles(_inventoryTileAspect,false);
            if(_inventoryModalRoot==null)return;
            var overlay=(RectTransform)_inventoryModalRoot.transform;
            PortraitResponsiveLayout.FitPanel(_detail,new Rect(Vector2.zero,overlay.rect.size),1f,_inventoryModalSize,36f);
            RefitMonsterItemRows();
        }

        // The portraits fit their sockets, which only have their final size once the rows are placed or the sheet is resized.
        private void RefitMonsterItemRows()
        {
            foreach (var row in _monsterItemRows)
                if (row.gameObject.activeInHierarchy) row.GetComponent<MonsterItemTargetRow>().Refit();
        }

        private void BindInventoryMonsterItems()
        {
            if (_monsterItemPanel == null) return;
            _monsterItemPanel.SetActive(false);
            _monsterItemTarget = null;
            bool hasTargets = _item != null && WorldSession.IsMonsterItem(_item.Id);
            _monsterItemOpen.gameObject.SetActive(hasTargets);
            _inventoryItemClose.gameObject.SetActive(true);
            var bounds = hasTargets ? _inventoryItemSplitCloseBounds : _inventoryItemFullCloseBounds;
            var close = (RectTransform)_inventoryItemClose.transform;
            close.anchorMin = bounds.anchorMin;
            close.anchorMax = bounds.anchorMax;
            close.offsetMin = bounds.offsetMin;
            close.offsetMax = bounds.offsetMax;
            _monsterItemOpen.onClick.RemoveListener(OpenMonsterItemTargets);
            _monsterItemOpen.onClick.AddListener(OpenMonsterItemTargets);
        }

        private void OpenMonsterItemTargets()
        {
            if (_shop || _item == null || !WorldSession.IsMonsterItem(_item.Id)) return;
            _monsterItemOpen.gameObject.SetActive(false);
            _inventoryItemClose.gameObject.SetActive(false);
            _monsterItemPanel.SetActive(true);
            _monsterItemTitle.text = _item.DisplayName;
            _monsterItemSummary.text = "Choose a companion.";
            _monsterItemTarget = null;
            _monsterItemConfirm.interactable = false;
            _monsterItemConfirm.onClick.RemoveListener(ConfirmMonsterItemUse);
            _monsterItemConfirm.onClick.AddListener(ConfirmMonsterItemUse);
            _monsterItemBack.onClick.RemoveListener(BackFromMonsterItemTargets);
            _monsterItemBack.onClick.AddListener(BackFromMonsterItemTargets);

            if (_targetTemplate.GetComponent<MonsterItemTargetRow>() == null)
                throw new InvalidOperationException("Inventory requires its saved companion rows. Run explicit commerce authoring.");
            var owned = _session.GetOwnedMonsters(_starter, _monsters);
            for (int index = 0; index < owned.Count; index++)
            {
                if (index == _monsterItemRows.Count) _monsterItemRows.Add(Instantiate(_targetTemplate, _monsterItemTargets.content));
                Button row = _monsterItemRows[index];
                MonsterDefinition companion = owned[index];
                string error = _session.MonsterItemUseError(_item, companion.Id, _starter, _monsters);
                row.name = "Inventory Item Target " + companion.Id;
                BindMonsterItemRow(row.GetComponent<MonsterItemTargetRow>(), companion, error);
                row.onClick.RemoveAllListeners();
                row.onClick.AddListener(() => SelectMonsterItemTarget(companion));
                row.gameObject.SetActive(true);
                row.interactable = error.Length == 0;
                CommerceUi.GridCell((RectTransform)row.transform, index, 1, 1f, _monsterItemRowHeight, _monsterItemRowGap);
            }
            for (int i = owned.Count; i < _monsterItemRows.Count; i++) _monsterItemRows[i].gameObject.SetActive(false);
            _monsterItemTargets.content.sizeDelta = new Vector2(0f, Mathf.Max(0f,
                owned.Count * (_monsterItemRowHeight + _monsterItemRowGap) - _monsterItemRowGap));
            RefitMonsterItemRows();
            _monsterItemTargets.StopMovement();
            _monsterItemTargets.verticalNormalizedPosition = 1f;
            CommerceUi.Navigate(_monsterItemPanel.transform);
            CommerceUi.Focus(_monsterItemBack);
        }

        private void SelectMonsterItemTarget(MonsterDefinition companion)
        {
            if (!_monsterItemPanel.activeInHierarchy || _item == null) return;
            _monsterItemTarget = companion;
            _transaction = Guid.NewGuid().ToString("N");
            foreach (var row in _monsterItemRows) row.GetComponent<MonsterItemTargetRow>().SetSelected(row.name == "Inventory Item Target " + companion.Id);
            string error = _session.MonsterItemUseError(_item, companion.Id, _starter, _monsters);
            _monsterItemConfirm.interactable = error.Length == 0;
            _monsterItemSummary.text = error.Length == 0 ? CurrentFormName(companion) + " · " + MonsterItemPreview(companion) : error;
            CommerceUi.Navigate(_monsterItemPanel.transform);
            if (_monsterItemConfirm.interactable) CommerceUi.Focus(_monsterItemConfirm);
        }

        private string CurrentFormName(MonsterDefinition companion) => companion.GetFormName(_session.Progress.GetMonsterStage(companion));

        private void BindMonsterItemRow(MonsterItemTargetRow view, MonsterDefinition companion, string error)
        {
            var progress = _session.Progress;
            int experience = progress.GetMonsterExperience(companion.Id), gain = _session.GetMonsterItemExperience(_item, companion);
            int span = MonsterGrowth.ExperienceToNextLevel(experience), element = (int)companion.Element;
            bool track = error.Length == 0 && gain > 0 && span > 0;
            view.Show(companion, progress.GetMonsterLevel(companion.Id), progress.GetMonsterStage(companion),
                element >= 0 && element < _monsterElementIcons.Length ? _monsterElementIcons[element] : null,
                error.Length == 0 ? MonsterItemPreview(companion) : error, error.Length == 0,
                track ? (float)MonsterGrowth.ExperienceIntoLevel(experience) / span : -1f, track ? (float)gain / span : 0f);
        }

        private string MonsterItemPreview(MonsterDefinition companion)
        {
            int gain = _session.GetMonsterItemExperience(_item, companion);
            if (gain == 0) return _session.Progress.GetAllocation(companion.Id).Total + " stat points returned";
            int before = _session.Progress.GetMonsterExperience(companion.Id);
            int level = MonsterGrowth.LevelFromExperience(before);
            int next = MonsterGrowth.LevelFromExperience(before + gain);
            string preview = next > level ? $"+{gain} EXP · Lv. {level} → {next}" : $"+{gain} EXP";
            return _session.Progress.GetMonsterStage(companion, next) > _session.Progress.GetMonsterStage(companion) ? preview + " · Evolves" : preview;
        }

        private void ConfirmMonsterItemUse()
        {
            if (!_monsterItemPanel.activeInHierarchy || _item == null || _monsterItemTarget == null ||
                !_monsterItemConfirm.IsInteractable() || _lastActionFrame == Time.frameCount) return;
            _lastActionFrame = Time.frameCount;
            string outcome = CurrentFormName(_monsterItemTarget) + " · " + MonsterItemPreview(_monsterItemTarget);
            if (!_session.TryUseMonsterItem(_catalog, _item.Id, _monsterItemTarget.Id, _starter, _monsters, _transaction))
            {
                _monsterItemSummary.text = _session.LastError;
                AevarethUiRuntime.PlayCue("ui_error");
                return;
            }

            AevarethUiRuntime.PlayCue("ui_confirm");
            _changed?.Invoke();
            _monsterItemPanel.SetActive(false);
            var host = GetComponentInParent<CommerceHost>();
            if (_session.HasPendingProgression && host != null) host.Close();
            else DismissAfterWrite(() => _status.text = outcome);
        }

        private void BackFromMonsterItemTargets() => CancelMonsterItemTargets();

        private bool CancelMonsterItemTargets()
        {
            if (_monsterItemPanel == null || !_monsterItemPanel.activeInHierarchy) return false;
            ShowDetail();
            CommerceUi.Focus(_monsterItemOpen);
            return true;
        }
    }
}
