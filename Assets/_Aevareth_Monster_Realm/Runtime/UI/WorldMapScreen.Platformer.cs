using System;
using UnityEngine;

namespace Aevareth.UI
{
    public sealed partial class WorldMapScreen
    {
        private PlatformerAdventureView _platformerView;

        internal void RegisterPlatformerView(PlatformerAdventureView view) => _platformerView = view;
        internal void UnregisterPlatformerView(PlatformerAdventureView view)
        {
            if (_platformerView == view) _platformerView = null;
        }

        public bool CanProcessPlatformerStory => _session != null && _currentMap != null && !_isLoading &&
            !IsTravelling && !IsModalOpen && (!Application.isPlaying || _lastNodeCommandFrame != Time.frameCount);

        public bool TryGetPlatformerLocation(out string worldId, out string locationId)
        {
            worldId = _currentMap != null ? _currentMap.Id : null;
            locationId = _session != null && _currentMap != null ? _session.GetCurrentNode(_currentMap)?.Id : null;
            return !string.IsNullOrEmpty(worldId) && !string.IsNullOrEmpty(locationId);
        }

        /// <summary>Commits a reached platformer location and dispatches its existing adventure interaction.</summary>
        public bool TryEnterPlatformerLocation(string locationId) => TryEnterPlatformerLocation(locationId, null);

        public bool TryEnterPlatformerLocation(string locationId, string alternativeLocationId)
        {
            if (!CanProcessPlatformerStory) return false;
            var node = FindNode(locationId);
            if (node == null) { ShowFeedback("This location is unavailable."); return false; }
            try
            {
                var previous = _session.GetCurrentNode(_currentMap);
                var alternative = string.IsNullOrWhiteSpace(alternativeLocationId) ? null : FindNode(alternativeLocationId);
                if (alternative != null && (previous == alternative ||
                    !_session.CanReachPlatformerLocation(_currentMap, node, out _)) &&
                    _session.CanReachPlatformerLocation(_currentMap, alternative, out _)) node = alternative;
                if (!_session.CanReachPlatformerLocation(_currentMap, node, out string reason))
                {
                    ShowFeedback(reason);
                    return false;
                }
                bool arrived = previous != node;
                if (arrived)
                {
                    if (!_session.TryBeginPlatformerTravel(_currentMap, node.Id) || !_session.ArriveAtNode())
                    {
                        ShowFeedback(_session.LastError);
                        return false;
                    }
                    CancelFocus();
                    if (previous != null) _encounterSeeds.Remove(_currentMap.Id + "/" + previous.Id);
                    RefreshPresentation();
                }
                if (Application.isPlaying) _lastNodeCommandFrame = Time.frameCount;
                DispatchNode(node, arrived);
                return true;
            }
            catch (Exception exception)
            {
                ShowFeedback("This location could not open: " + exception.Message);
                return false;
            }
        }
    }
}
