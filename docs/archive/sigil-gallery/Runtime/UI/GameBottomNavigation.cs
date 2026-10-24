using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace Aevareth.UI
{
    /// <summary>Destination feedback; existing Home buttons retain all navigation and modal authority.</summary>
    public sealed class GameBottomNavigation : MonoBehaviour
    {
        [SerializeField] private HomeScreen _home;
        [SerializeField] private Image[] _icons = Array.Empty<Image>();
        [SerializeField] private Image[] _medallions = Array.Empty<Image>();
        [SerializeField] private GameObject[] _markers = Array.Empty<GameObject>();
        [SerializeField] private Text[] _labels = Array.Empty<Text>();
        [SerializeField] private Outline[] _focusOutlines = Array.Empty<Outline>();
        private int _last = -1;
        public int SelectedDestination => _last;
        private void OnEnable() { _last = -1; Refresh(); }
        private void LateUpdate()
        {
            Refresh();
            var focus=EventSystem.current!=null?EventSystem.current.currentSelectedGameObject:null;
            for(int i=0;i<_focusOutlines.Length;i++)_focusOutlines[i].enabled=focus==_icons[i].transform.parent.gameObject;
        }
        public void Refresh()
        {
            int selected = _home != null ? _home.NavigationDestination : 0;
            if (_last == selected) return;
            _last = selected;
            for(int i=0;i<_icons.Length;i++)
            {
                bool active=i==selected;
                _icons[i].color=active?new Color(1f,.86f,.5f):new Color(.76f,.73f,.63f);
                _labels[i].color=active?new Color(1f,.96f,.84f):new Color(.78f,.81f,.83f);
                _markers[i].SetActive(active);_medallions[i].gameObject.SetActive(active);
            }
        }
    }
}
