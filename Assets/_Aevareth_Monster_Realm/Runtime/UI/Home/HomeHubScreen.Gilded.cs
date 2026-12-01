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
        [SerializeField] private MonsterHealthPanel _monsterHealthPanel;
        [SerializeField] private Text _gildedQuestTitle,_gildedQuestGoal;
        [SerializeField] private Image _gildedConditionBackground;
        [SerializeField] private Sprite[] _gildedElements;
        [Header("Element scenery")]
        [Tooltip("Home terrace variants indexed by MapElement. Each keeps the base terrace's size, glyph circle and parchment, so only the scenery changes. Missing or null entries keep the authored terrace.")]
        [SerializeField] private Sprite[] _elementTerraces = System.Array.Empty<Sprite>();
        [Tooltip("Center of the painted floor circle, measured from the bottom left of the Home terrace.")]
        [SerializeField] private Vector2 _terraceCircleCenter = new Vector2(.5f, .57f);
        [Tooltip("Top-anchored terrace zoom for the final form. Lowers the circle toward the nameplate to give the portrait more sky.")]
        [SerializeField, Range(1f, 1.07f)] private float _finalFormTerraceZoom = 1.05f;
        private Sprite _baseTerrace;

        /// <summary>Presentation only: shows the active companion's element scenery behind the unchanged Home layout.</summary>
        private void RefreshElementTerrace(MonsterDefinition monster)
        {
            var image = _background != null ? _background.GetComponent<Image>() : null;
            if (image == null) return;
            if (_baseTerrace == null) _baseTerrace = image.sprite;
            int element = monster != null ? (int)monster.Element : -1;
            Sprite variant = element >= 0 && _elementTerraces != null && element < _elementTerraces.Length ? _elementTerraces[element] : null;
            Sprite target = variant != null ? variant : _baseTerrace;
            if (target == null || image.sprite == target) return;
            Sprite previous = image.sprite;
            image.sprite = target;
            // The variants share the base terrace's aspect, so the existing placement already fits; only re-place on a mismatch.
            if (previous == null || !Mathf.Approximately(previous.rect.width * target.rect.height, target.rect.width * previous.rect.height))
                ApplyLayout();
        }
        private void ApplyGildedLayout()
        {
            // Shared reference placements adapt inside the existing safe-area root.
            _gildedLayout.SetReferencePlacement(_nameplate, new Rect(82, 774, 777, 156));
            _gildedLayout.SetReferencePlacement(_collection, new Rect(32, 950, 877, 292));
            _gildedLayout.SetReferencePlacement(_quest, new Rect(32, 1258, 877, 112));
            _gildedLayout.SetReferencePlacement(_continueButton != null ? (RectTransform)_continueButton.transform : null,
                new Rect(32, 1386, 877, 106));
            _gildedLayout.ApplyLayout();
            if(_monsterHealthPanel!=null)_monsterHealthPanel.ApplyLayout();
            ApplyHeroLayout();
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
            var artParent = (RectTransform)_hero.rectTransform.parent;
            var terrace = _background != null ? _background.GetComponent<Image>() : null;
            var sizing = MonsterStageSizing.Load();
            float zoom = sizing != null && sizing.TryGetForm(_hero.sprite, out var form) && form.Stage == MonsterGrowth.MaxEvolutionStage
                ? _finalFormTerraceZoom : 1f;
            const float referenceWidth = 941f, referenceHeight = 1672f;
            GildedLayout.Place(_background, new Rect((1f - zoom) * referenceWidth * .5f, 0f,
                referenceWidth * zoom, referenceHeight * zoom), size);
            Vector2 ground = terrace != null && terrace.sprite != null
                ? MonsterSilhouetteLayout.PaintedPoint(terrace, _terraceCircleCenter, artParent)
                : Vector2.Scale(size, _terraceCircleCenter);
            float top = _header != null
                ? artParent.InverseTransformPoint(_header.TransformPoint(_header.rect.min)).y - artParent.rect.yMin
                : size.y;
            float bottom = _nameplate != null
                ? artParent.InverseTransformPoint(_nameplate.TransformPoint(_nameplate.rect.max)).y - artParent.rect.yMin
                : 0f;
            Rect clearance = Rect.MinMaxRect(8f, bottom, size.x - 8f, top - 8f);
            Vector2 referenceMaximum = MonsterStageSizing.BattleReferencePortraitMaximum(size, new Vector2(size.x * .90f, size.y * .42f));
            MonsterSilhouetteLayout.FitHero(_hero, _hero.sprite, visible, ground, referenceMaximum, clearance, MonsterSizeContext.Home);
            if (_shadow != null) PortraitResponsiveLayout.Place(_shadow.rectTransform, ground.x, ground.y, size.x * .40f, size.y * .025f);
            _lastSprite = _hero.sprite;
        }
        private void RefreshGildedMetadata(WorldSession world, MonsterDefinition monster)
        {
            if (_gildedLayout == null || monster == null) return;
            int current = world.Progress.GetMonsterHp(monster), maximum = world.Progress.GetMonsterStats(monster).MaxHp;
            if (_monsterHealthPanel != null)
            {
                _monsterHealthPanel.SetIdentity(monster, world.Progress.GetMonsterLevel(monster.Id), world.Progress.GetMonsterStage(monster));
                _monsterHealthPanel.SetHealth(current, maximum);
            }
            else
            {
                if (_gildedLevel != null) _gildedLevel.text = "Lv. " + world.Progress.GetMonsterLevel(monster.Id);
                if (_gildedHealth != null) _gildedHealth.text = current + "/" + maximum + " HP";
            }
            if (_gildedCondition != null) _gildedCondition.text = world.IsMonsterInBattle(monster.Id) ? "In battle" : _heroSleeping ? "Sleeping · Recovering" : world.Progress.GetMonsterHp(monster) <= 0 ? "Fainted" : "Ready";
            if(_gildedConditionBackground!=null)_gildedConditionBackground.color=_heroSleeping?new Color(.64f,.75f,.77f):new Color(.67f,.78f,.52f);
            string objective=world.GetQuestObjective();int divider=objective.IndexOf(" — ",System.StringComparison.Ordinal);
            if(divider<0)divider=objective.IndexOf(" · ",System.StringComparison.Ordinal);
            if(_gildedQuestTitle!=null)_gildedQuestTitle.text=divider>=0?objective.Substring(0,divider):objective;
            if(_gildedQuestGoal!=null)
            {
                string action=divider>=0?objective.Substring(divider+3):string.Empty;
                int sentence=action.IndexOf(". ",System.StringComparison.Ordinal);
                _gildedQuestGoal.text=sentence>=0?action.Substring(0,sentence+1):action;
                _gildedQuestGoal.fontSize=_gildedQuestGoal.resizeTextMaxSize=36;
                _gildedQuestGoal.resizeTextMinSize=32;
            }
            int element = (int)monster.Element;
            if (_monsterHealthPanel == null && _gildedElement != null && _gildedElements != null && element >= 0 && element < _gildedElements.Length)
            { _gildedElement.sprite = _gildedElements[element]; _gildedElement.color = MapElementGraphic.ElementColor(monster.Element); }
        }
    }
}
