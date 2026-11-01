using System.Collections.Generic;
using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Inline horizontal Home gallery; the existing collection retains training and management.</summary>
    public sealed class MonsterRestCollection : MonoBehaviour
    {
        [SerializeField] private HomeScreen _home;
        [SerializeField] private ScrollRect _scroll;
        [SerializeField] private MonsterRestCard _template;
        [SerializeField] private Text _empty;
        private readonly List<MonsterRestCard> _cards = new List<MonsterRestCard>();
        private WorldSession _session;
        private string _starterId;
        private MonsterDefinition[] _catalog;
        private GameObject _lastFocus;
        private bool _allowed = true;

        public void SetControlsInteractable(bool allowed)
        {
            _allowed = allowed; _scroll.enabled = allowed;
            foreach (var card in _cards) {card.GetComponent<Button>().interactable = allowed;if(card.DetailsButton!=null)card.DetailsButton.interactable=allowed;}
            if (!allowed) _scroll.StopMovement();
        }

        public void Bind(WorldSession session, string starter, MonsterDefinition[] catalog)
        {
            bool sessionChanged = !ReferenceEquals(_session, session);
            _session = session; _starterId = starter; _catalog = catalog;
            var owned = session.GetEquippedMonsters(starter, catalog);
            bool same = !sessionChanged && owned.Count == _cards.Count;
            for (int i = 0; same && i < owned.Count; i++) same = owned[i] == _cards[i].Monster;
            if (!same)
            {
                foreach (var card in _cards) { card.gameObject.SetActive(false); if (Application.isPlaying) Destroy(card.gameObject); else DestroyImmediate(card.gameObject); }
                _cards.Clear();
                foreach (var monster in owned)
                {
                    var card = Instantiate(_template, _scroll.content, false);
                    card.name = "Rest_" + monster.Id;
                    card.Bind(session, monster);
                    string id = monster.Id;
                    card.GetComponent<Button>().onClick.AddListener(() => Select(id));
                    card.gameObject.SetActive(true); _cards.Add(card);
                }
                LayoutRebuilder.ForceRebuildLayoutImmediate(_scroll.content);
                for (int i = 0; i < _cards.Count; i++)
                {
                    var button = _cards[i].GetComponent<Button>();
                    button.navigation = new Navigation { mode = Navigation.Mode.Explicit,
                        selectOnLeft = i > 0 ? _cards[i - 1].GetComponent<Button>() : null,
                        selectOnRight = i + 1 < _cards.Count ? _cards[i + 1].GetComponent<Button>() : null,
                        selectOnDown = _cards[i].DetailsButton!=null?_cards[i].DetailsButton:_home.CollectionLowerButton, selectOnUp = _home.CollectionUpperButton };
                    if(_cards[i].DetailsButton!=null)_cards[i].DetailsButton.navigation=new Navigation{mode=Navigation.Mode.Explicit,selectOnUp=button,selectOnDown=_home.CollectionLowerButton,
                        selectOnLeft=i>0?_cards[i-1].DetailsButton:null,selectOnRight=i+1<_cards.Count?_cards[i+1].DetailsButton:null};
                }
            }
            MonsterDefinition active = session.GetActiveMonster(starter, catalog);
            foreach (var card in _cards) { card.SetSelected(card.Monster == active); card.Refresh(); }
            if (_cards.Count > 0 && _home.CollectionLowerButton != null)
            {
                var navigation = _home.CollectionLowerButton.navigation;
                navigation.mode = Navigation.Mode.Explicit;
                navigation.selectOnUp = _cards[0].GetComponent<Button>();
                navigation.selectOnDown = _home.CollectionLaunchButton;
                _home.CollectionLowerButton.navigation = navigation;
            }
            _empty.gameObject.SetActive(owned.Count == 0);
        }
        private void Select(string id)
        {
            if (!_allowed) return;
            if (_session.TrySetActiveMonster(id, _starterId, _catalog)) _home.RefreshParty();
            else _home.ReportRecoveryError(_session.LastError);
        }
        private void LateUpdate()
        {
            bool allowed = _home == null || _home.CanOpenPresentationSettings;
            if (allowed != _allowed)
            {
                SetControlsInteractable(allowed);
            }
            if (!allowed || EventSystem.current == null) return;
            GameObject focus = EventSystem.current.currentSelectedGameObject;
            if (focus == _lastFocus) return;
            _lastFocus = focus;
            foreach (var card in _cards) if (focus != null && (focus == card.gameObject || focus.transform.IsChildOf(card.transform))) { Reveal((RectTransform)card.transform); break; }
        }
        private void Reveal(RectTransform card)
        {
            float width = _scroll.viewport.rect.width, contentWidth = _scroll.content.rect.width;
            if (contentWidth <= width) return;
            float left = card.anchoredPosition.x - card.rect.width * card.pivot.x;
            float offset = -_scroll.content.anchoredPosition.x;
            if (left < offset) offset = left;
            else if (left + card.rect.width > offset + width) offset = left + card.rect.width - width;
            _scroll.StopMovement(); _scroll.content.anchoredPosition = new Vector2(-Mathf.Clamp(offset, 0, contentWidth - width), 0);
        }
    }
}
