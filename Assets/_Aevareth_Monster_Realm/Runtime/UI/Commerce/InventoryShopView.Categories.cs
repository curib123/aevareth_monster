using System;
using System.Collections;
using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    public sealed partial class InventoryShopView
    {
        /// <summary>Presentation groups for the catalog grid. They never change an item's identity, price or effect.</summary>
        public enum CatalogCategory { All, Recovery, Battle, Capture, Growth, Companions }

        [Header("Categories")]
        [SerializeField, Tooltip("Icon tabs in CatalogCategory order. The Inventory leaves out Companions.")]
        private Button[] _categoryTabs = Array.Empty<Button>();
        [SerializeField, Tooltip("The selected tab's underline, one per tab.")]
        private GameObject[] _categoryIndicators = Array.Empty<GameObject>();
        [SerializeField, Min(0f)] private float _categorySeconds = .2f;
        private CatalogCategory _category;
        private bool _categoriesBound;
        private Coroutine _categoryTransition;
        private Transform _growingIndicator;

        public CatalogCategory Category => _category;
        private bool HasCategories => _categoryTabs != null && _categoryTabs.Length > 0;
        private bool ShowsCompanions => _category == CatalogCategory.All || _category == CatalogCategory.Companions;
        private bool ShowsItem(ItemDefinition item) => _category == CatalogCategory.All || CategoryOf(item) == _category;

        public static CatalogCategory CategoryOf(ItemDefinition item)
        {
            switch (item != null ? item.Effect : ItemEffect.Heal)
            {
                case ItemEffect.Capture: return CatalogCategory.Capture;
                case ItemEffect.Empower: case ItemEffect.Weaken: case ItemEffect.Shield: return CatalogCategory.Battle;
                case ItemEffect.MonsterExperience: case ItemEffect.LearnSkill: case ItemEffect.ResetTraining:
                case ItemEffect.DrawTicket: return CatalogCategory.Growth;
                default: return CatalogCategory.Recovery;
            }
        }

        public void ShowCategory(CatalogCategory category)
        {
            if (!HasCategories || (int)category >= _categoryTabs.Length) return;
            bool changed = _category != category;
            _category = category;
            _monsterTab = category == CatalogCategory.Companions;
            ResetSelection(); RefreshProducts(); ShowDetail();
            CommerceUi.Focus(_categoryTabs[(int)category]);
            if (!changed) return;
            AevarethUiRuntime.PlayCue("sfx_ui_tab_switch");
            StartCategoryTransition();
        }

        private void BindCategories()
        {
            if (_categoriesBound || !HasCategories) return;
            if (_inventorySort != null) _inventorySort.onClick.AddListener(ToggleInventorySort);
            for (int i = 0; i < _categoryTabs.Length; i++)
            {
                var category = (CatalogCategory)i;
                if (_categoryTabs[i] != null) _categoryTabs[i].onClick.AddListener(() => ShowCategory(category));
            }
            _categoriesBound = true;
        }

        private void RefreshCategoryTabs()
        {
            for (int i = 0; i < _categoryIndicators.Length; i++)
                if (_categoryIndicators[i] != null) _categoryIndicators[i].SetActive(i == (int)_category);
        }

        /// <summary>The new underline grows from its centre while the filtered grid fades in.</summary>
        private void StartCategoryTransition()
        {
            SettleCategoryTransition();
            int index = (int)_category;
            if (!Application.isPlaying || !isActiveAndEnabled || AevarethUiPreferences.ReducedMotion || _categorySeconds <= 0f) return;
            _growingIndicator = index < _categoryIndicators.Length && _categoryIndicators[index] != null ? _categoryIndicators[index].transform : null;
            _categoryTransition = StartCoroutine(CategoryTransition(_scroll != null ? _scroll.GetComponent<CanvasGroup>() : null));
        }

        private IEnumerator CategoryTransition(CanvasGroup grid)
        {
            for (float elapsed = 0f; elapsed < _categorySeconds; elapsed += Time.unscaledDeltaTime)
            {
                float eased = AevarethMotion.EaseOutCubic(elapsed / _categorySeconds);
                if (_growingIndicator != null) _growingIndicator.localScale = new Vector3(eased, 1f, 1f);
                if (grid != null) grid.alpha = Mathf.Lerp(.25f, 1f, eased);
                yield return null;
            }
            _categoryTransition = null;
            SettleCategoryTransition();
        }

        private void SettleCategoryTransition()
        {
            if (_categoryTransition != null) StopCoroutine(_categoryTransition);
            _categoryTransition = null;
            if (_growingIndicator != null) _growingIndicator.localScale = Vector3.one;
            _growingIndicator = null;
            var grid = _scroll != null ? _scroll.GetComponent<CanvasGroup>() : null;
            if (grid != null) grid.alpha = 1f;
        }
    }
}
