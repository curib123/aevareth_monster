using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    public sealed partial class MonsterCodexView
    {
        [Header("Codex library")]
        [SerializeField] private RectTransform[] _libraryTabIndicators;
        [SerializeField] private Image _libraryBackdrop;
        [SerializeField] private Sprite _wildBackdrop, _divineBackdrop;
        [SerializeField] private CanvasGroup _gridFade;
        [SerializeField, Min(1f)] private float _libraryMinCardWidth = 340f;
        [SerializeField, Min(.5f)] private float _libraryCardAspect = 1.13f;
        [SerializeField, Min(0f)] private float _libraryGap = 16f;
        [SerializeField] private string _discoveryCue = "sfx_codex_discovery";
        [SerializeField] private ProgressionCelebrationGraphic _discoveryFlourish;
        [SerializeField, Min(.1f)] private float _discoverySeconds = .65f;
        private static readonly ConditionalWeakTable<WorldSession, HashSet<string>> JournalSightings = new();
        private Coroutine _sightingMotion;

        // Remember what this journey has shown across scene changes without marking a sighting in the save.
        private void PresentNewSighting()
        {
            if (!Application.isPlaying || _monsterSession == null || _ownedLibrary) return;
            if (!JournalSightings.TryGetValue(_monsterSession, out var known))
            {
                JournalSightings.Add(_monsterSession, new HashSet<string>(_index.Entries.Where(e => e.Discovered).Select(e => e.Id)));
                return;
            }
            for (int i = 0; i < _results.Count; i++)
            {
                var entry = _results[i];
                if (!entry.Discovered || !known.Add(entry.Id)) continue;
                var card = _cards[i];
                Select(card.Button);
                RevealFocus(_monsterScroll, (RectTransform)card.transform);
                AevarethUiRuntime.PlayCue(_discoveryCue);
                if (_discoveryFlourish != null && !AevarethUiPreferences.ReducedMotion)
                    _sightingMotion = StartCoroutine(ShowSighting((RectTransform)card.transform, entry.Monster.Element));
                break;
            }
        }

        private IEnumerator ShowSighting(RectTransform card, MapElement element)
        {
            var fx = _discoveryFlourish.rectTransform;
            fx.SetAsLastSibling();
            fx.sizeDelta = card.rect.size;
            fx.position = card.TransformPoint(card.rect.center);
            fx.gameObject.SetActive(true);
            for (float age = 0f; age < _discoverySeconds && !AevarethUiPreferences.ReducedMotion; age += Time.unscaledDeltaTime)
            {
                _discoveryFlourish.SetFrame(element, age / _discoverySeconds, false, false);
                yield return null;
            }
            fx.gameObject.SetActive(false);
            _sightingMotion = null;
        }

        private void EndSighting()
        {
            if (_sightingMotion != null) StopCoroutine(_sightingMotion);
            _sightingMotion = null;
            if (_discoveryFlourish != null) _discoveryFlourish.gameObject.SetActive(false);
        }

        private void LayoutGildedLibrary(Vector2 size)
        {
            var root = (RectTransform)_library.transform;
            root.GetComponent<GildedLayout>()?.ApplyLayout();
            float width = size.x, height = size.y;
            var search = (RectTransform)_search.transform;
            var filter = (RectTransform)_filterPanel.transform;
            _filterPanel.SetActive(_filtersOpen);
            _discovery.gameObject.SetActive(!_ownedLibrary);
            CommerceUi.Region((RectTransform)_element.transform, 0f, 0f, _ownedLibrary ? 1f : .49f, 1f);
            CommerceUi.Region((RectTransform)_discovery.transform, .51f, 0f, 1f, 1f);
            var lastRow = _filtersOpen ? filter : search;
            float inner = _partyLibraryTabs.rect.width;
            float top = (float)root.InverseTransformPoint(lastRow.TransformPoint(new Vector2(0f, lastRow.rect.yMin))).y
                - root.rect.yMin - _libraryGap;
            top = LayoutOwnedParty(width, top, inner);
            float bottom = height * .105f;
            float available = Mathf.Max(1f, top - bottom);
            PortraitResponsiveLayout.Place((RectTransform)_monsterScroll.transform, width * .5f, bottom + available * .5f, inner, available);
            PortraitResponsiveLayout.Place(_empty.rectTransform, width * .5f, bottom + available * .5f, inner, 120f);
            float gridWidth = Mathf.Max(1f, _monsterScroll.content.rect.width);
            int columns = Mathf.Clamp(Mathf.FloorToInt((gridWidth + _libraryGap) / (_libraryMinCardWidth + _libraryGap)), 2, 4);
            float cardWidth = (gridWidth - (columns - 1) * _libraryGap) / columns;
            float cardHeight = cardWidth / _libraryCardAspect;
            float rowHeight = cardHeight + (_ownedLibrary ? _collectionActionsHeight : 0f);
            int rows = Mathf.CeilToInt((float)_results.Count / columns);
            SetContentSize(_monsterScroll.content, Mathf.Max(1f, rows * (rowHeight + _libraryGap) - _libraryGap));
            for (int i = 0; i < _results.Count; i++)
            {
                PlaceTop((RectTransform)_cards[i].transform, cardWidth * .5f + (i % columns) * (cardWidth + _libraryGap),
                    (i / columns) * (rowHeight + _libraryGap), cardWidth, cardHeight);
                _cards[i].FitPortrait();
            }
        }
    }
}
