using System.Collections;
using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    public sealed partial class AdventureFieldView
    {
        private RealmPanel _nearbyPanel;
        private int _nearbyClosedFrame = -1;
        private Coroutine _nearbyVisit;
        public bool NearbyCoversInput => (_nearbyPanel != null && _nearbyPanel.IsOpen) || _nearbyVisit != null || _nearbyClosedFrame == Time.frameCount;

        private void OpenNearby()
        {
            if (!CanInteract() || _session == null || _map == null || _current == null) return;
            _showNearby = true;
            BuildStops(); RefreshGuidance();
            if (_nearbyPanel == null)
            {
                _nearbyPanel = new GameObject("Nearby Locations", typeof(RectTransform)).AddComponent<RealmPanel>();
                _nearbyPanel.transform.SetParent(_owner.transform, false);
                PortraitResponsiveLayout.Stretch((RectTransform)_nearbyPanel.transform);
            }
            var theme = CommerceUiTheme.Load();
            _nearbyPanel.Open("Nearby locations", theme, NearbyClosed);
            CommerceUi.Text("Nearby Guidance", _nearbyPanel.Body,
                "Choose a connected stop. Your main story stays marked in gold.", theme, .02f,.83f,.98f,.98f,30);
            CommerceUi.Scroll("Nearby Destinations", _nearbyPanel.Body,.015f,.15f,.985f,.82f,out var list);
            int index = 0;
            foreach (var node in _map.Nodes)
            {
                if (node == null || !_session.IsNodeVisible(_map,node) ||
                    (node != _current && !(HasNeighbor(_current,node.Id) && HasNeighbor(node,_current.Id)))) continue;
                if (node == _current && !_session.HasNodeEvent(_map,node)) continue;
                var destination = node;
                bool valid = _session.CanTravelTo(_map,node,out _);
                string type = node == _nextNode ? "Main route" : node == _current ? "Here" : NodeType(node);
                var button = CommerceUi.Button("NearbyStop_" + node.Id,list,
                    CompactStopTitle(node.Title) + "\n" + (valid ? type : "Locked"),theme,0,0,1,1,
                    () => ChooseNearby(destination.Id),node == _nextNode,32);
                CommerceUi.GridCell((RectTransform)button.transform,index++,1,990,150,16);
                button.interactable = valid;
            }
            list.sizeDelta = new Vector2(0,Mathf.Max(300,index*166));
            CommerceUi.Button("NearbyGuidedButton",_nearbyPanel.Body,"GUIDED · return to the story",theme,
                .025f,.005f,.975f,.13f,_nearbyPanel.Close,true,32);
            _nearbyPanel.Ready();
            _owner.RealmModalChanged(true);
            SetInteraction(false);
        }

        private void NearbyClosed()
        {
            _showNearby = false;
            _nearbyClosedFrame = Time.frameCount;
            if (!IsOpen || _owner == null || !_owner.isActiveAndEnabled) return;
            BuildStops(); RefreshGuidance();
            _owner.RealmModalChanged(false);
            SetInteraction(false);
        }

        private void ChooseNearby(string nodeId)
        {
            if (_nearbyPanel == null || !_nearbyPanel.IsOpen || _nearbyVisit != null) return;
            _nearbyPanel.Close();
            if (Application.isPlaying) _nearbyVisit = StartCoroutine(VisitNearbyAfterClose(nodeId));
        }

        private IEnumerator VisitNearbyAfterClose(string nodeId)
        {
            yield return null;
            _nearbyVisit = null;
            if (IsOpen && CanInteract()) _owner.VisitNode(nodeId);
        }

        private void DisableNearby()
        {
            if (_nearbyVisit != null) StopCoroutine(_nearbyVisit);
            _nearbyVisit = null;
            _nearbyPanel?.Close();
        }
    }
}
