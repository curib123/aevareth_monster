using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    public sealed partial class HomeHubScreen
    {
        [SerializeField] private GildedLayout _gildedLayout;
        [SerializeField] private Text _gildedLevel, _gildedHealth, _gildedCondition;
        [SerializeField] private Image _gildedElement;
        [SerializeField] private Text _gildedQuestTitle,_gildedQuestGoal;
        [SerializeField] private Image _gildedConditionBackground;
        [SerializeField] private Sprite[] _gildedElements;
        private void ApplyGildedLayout()
        {
            _gildedLayout.ApplyLayout(); ApplyHeroLayout();
            if(_collection!=null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(_collection);
                foreach(var card in _collection.GetComponentsInChildren<MonsterCardPanel>())card.FitPortrait();
            }
            if (_canvas == null) _canvas = GetComponent<Canvas>();
            PortraitResponsiveLayout.GetDisplayBounds(_canvas, out _lastDisplay, out _lastSafe);
            _lastSize = ((RectTransform)transform).rect.size;
            var metrics=PortraitResponsiveLayout.Calculate(_lastSize,_lastDisplay,_lastSafe);
            var legacy=_home!=null&&_home.CollectionView!=null?_home.CollectionView.transform.Find("CompanionCollectionPanel") as RectTransform:null;
            PortraitResponsiveLayout.FitPanel(legacy,metrics.ContentRect,metrics.Scale,metrics.LogicalSize-Vector2.one*64);
            PortraitResponsiveLayout.LayoutCollectionPanel(legacy);
        }
        private void FitGildedHero(Rect visible)
        {
            Vector2 size = _safeRoot.rect.size;
            MonsterSilhouetteLayout.Fit(_hero, _hero.sprite, visible,
                new Vector2(size.x * .5f, size.y * (1f - 734f / 1672f)),
                new Vector2(size.x * .59f, size.y * 405f / 1672f));
            if (_shadow != null) PortraitResponsiveLayout.Place(_shadow.rectTransform, size.x * .5f, size.y * .562f, size.x * .40f, size.y * .025f);
            _lastSprite = _hero.sprite;
        }
        private void RefreshGildedMetadata(WorldSession world, MonsterDefinition monster)
        {
            if (_gildedLayout == null || monster == null) return;
            int current = world.Progress.GetMonsterHp(monster), maximum = world.Progress.GetMonsterStats(monster).MaxHp;
            if (_gildedLevel != null) _gildedLevel.text = "Lv. " + world.Progress.GetMonsterLevel(monster.Id);
            if (_gildedHealth != null) _gildedHealth.text = current + "/" + maximum + " HP";
            if (_gildedCondition != null) _gildedCondition.text = world.IsMonsterInBattle(monster.Id) ? "In battle" : current < maximum ? "Sleeping" : "Ready";
            if(_gildedConditionBackground!=null)_gildedConditionBackground.color=current<maximum?new Color(.64f,.75f,.77f):new Color(.67f,.78f,.52f);
            string objective=world.GetQuestObjective();int divider=objective.IndexOf(" — ",System.StringComparison.Ordinal);
            if(divider<0)divider=objective.IndexOf(" · ",System.StringComparison.Ordinal);
            if(_gildedQuestTitle!=null)_gildedQuestTitle.text=divider>=0?objective.Substring(0,divider):objective;
            if(_gildedQuestGoal!=null)_gildedQuestGoal.text=divider>=0?objective.Substring(divider+3):string.Empty;
            int element = (int)monster.Element;
            if (_gildedElement != null && _gildedElements != null && element < _gildedElements.Length)
            { _gildedElement.sprite = _gildedElements[element]; _gildedElement.color = MapElementGraphic.ElementColor(monster.Element); }
        }
    }
}
