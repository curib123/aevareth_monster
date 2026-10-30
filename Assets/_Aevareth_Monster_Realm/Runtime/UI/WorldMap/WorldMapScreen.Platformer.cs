using System;
using UnityEngine;
using System.Collections.Generic;
using Aevareth.Adventure;

namespace Aevareth.UI
{
    public sealed partial class WorldMapScreen
    {
        [SerializeField] private PlatformerAdventureView _verdantCourse;
        [SerializeField] private int _platformerCanvasSortingOrder = 100;
        private PlatformerAdventureView _platformerView;
        private Canvas _platformerCanvas;
        private Camera _previousCanvasCamera;
        private bool _previousCameraEnabled;
        private int _previousCanvasSortingOrder;
        private GameObject _previousCanvasBackground;
        private bool _previousCanvasBackgroundActive;
        private bool _resumeCourse;
        private Vector3 _resumeCourseCamera;

        public bool CanOfferPlatformerCourse => _verdantCourse != null && _session != null && _currentMap != null &&
            _verdantCourse.SupportsLocation(_currentMap.Id, _session.GetCurrentNode(_currentMap)?.Id);

        public bool CanEnterPlatformerWorld(MapDefinition map)
        {
            if (map == null || map.Nodes == null || map.Nodes.Length == 0 || _verdantCourse == null ||
                _verdantCourse.CourseCamera == null) return false;
            var location = _session != null ? _session.GetCurrentNode(map) : map.Nodes[0];
            return location != null && _verdantCourse.SupportsLocation(map.Id, location.Id);
        }

        private bool HasPlatformerCheckpointCoverage(MapDefinition map)
        {
            if (_verdantCourse == null || _verdantCourse.CourseCamera == null || map == null ||
                map.Nodes == null || map.Nodes.Length == 0) return false;
            foreach (var node in map.Nodes)
                if (node == null || string.IsNullOrWhiteSpace(node.Id) ||
                    !_verdantCourse.SupportsLocation(map.Id, node.Id)) return false;
            return true;
        }

        public void OpenPlatformerCourse()
        {
            if (IsModalOpen) return;
            OpenExploration();
        }

        private void OpenPlatformerCourse(bool returningFromBattle)
        {
            if (!Application.isPlaying || !isActiveAndEnabled || _isLoading || IsTravelling ||
                !CanOfferPlatformerCourse || _verdantCourse.gameObject.activeSelf) return;
            var canvas = GetComponent<Canvas>();
            var camera = _verdantCourse.CourseCamera;
            if (canvas == null || camera == null) { ShowFeedback("The walking route is unavailable."); return; }
            if (!PrepareExplorationEntry(returningFromBattle)) { ShowFeedback(_session.LastError); return; }
            ActivatePlatformerCourse(canvas, camera);
            if (_verdantCourse.TryRestoreSavedLocation()) return;
            ClosePlatformerCourse();
            OpenWorldSelection();
            ShowFeedback("The walking route could not restore your location.");
        }

        private void ActivatePlatformerCourse(Canvas canvas, Camera camera)
        {
            _platformerCanvas = canvas;
            _previousCanvasCamera = canvas.worldCamera;
            _previousCameraEnabled = _previousCanvasCamera != null && _previousCanvasCamera.enabled;
            _previousCanvasSortingOrder = canvas.sortingOrder;
            var frame = canvas.GetComponent<PortraitFrame>();
            _previousCanvasBackground = frame != null && frame.Background != null ? frame.Background.gameObject : null;
            _previousCanvasBackgroundActive = _previousCanvasBackground != null && _previousCanvasBackground.activeSelf;
            if (_previousCanvasBackground != null) _previousCanvasBackground.SetActive(false);
            _worldSelection?.Close();
            if (_previousCanvasCamera != null && _previousCanvasCamera != camera) _previousCanvasCamera.enabled = false;
            canvas.worldCamera = camera;
            canvas.sortingOrder = Mathf.Max(canvas.sortingOrder, _platformerCanvasSortingOrder);
            _verdantCourse.Bind(this);
            _verdantCourse.gameObject.SetActive(true);
        }

        private void SuspendPlatformerCourse()
        {
            _resumeCourse = IsPlatformerOpen;
            if (_resumeCourse) _resumeCourseCamera = _verdantCourse.CourseCamera.transform.position;
            ClosePlatformerCourse();
        }

        private void ResumePlatformerCourse()
        {
            if (!_resumeCourse) return;
            _resumeCourse = false;
            var canvas = GetComponent<Canvas>();
            var camera = _verdantCourse != null ? _verdantCourse.CourseCamera : null;
            if (canvas == null || camera == null) return;
            ActivatePlatformerCourse(canvas, camera);
            camera.transform.position = _resumeCourseCamera;
            foreach (var parallax in _verdantCourse.GetComponentsInChildren<PlatformerParallax>()) parallax.RebaseCamera();
        }

        private void ClosePlatformerCourse()
        {
            if (_verdantCourse != null && _verdantCourse.gameObject.activeSelf) _verdantCourse.gameObject.SetActive(false);
            if (_platformerCanvas != null)
            {
                _platformerCanvas.worldCamera = _previousCanvasCamera;
                _platformerCanvas.sortingOrder = _previousCanvasSortingOrder;
                if (_previousCanvasBackground != null) _previousCanvasBackground.SetActive(_previousCanvasBackgroundActive);
            }
            if (_previousCanvasCamera != null) _previousCanvasCamera.enabled = _previousCameraEnabled;
            _platformerCanvas = null;
            _previousCanvasCamera = null;
            _previousCanvasBackground = null;
        }

        internal void RegisterPlatformerView(PlatformerAdventureView view) => _platformerView = view;
        internal void UnregisterPlatformerView(PlatformerAdventureView view)
        {
            if (_platformerView == view) _platformerView = null;
        }

        private bool PrepareExplorationEntry(bool returningFromBattle) =>
            _session != null && _currentMap != null && (returningFromBattle || _session.TryEnterWorld(_currentMap));

        public bool CanProcessPlatformerStory => _session != null && _currentMap != null && !_isLoading &&
            !IsTravelling && !IsModalOpen && (!Application.isPlaying || _lastNodeCommandFrame != Time.frameCount);

        public WorldProgress PlatformerProgress => _session?.Progress;

        public bool TryGetPlatformerActorState(string worldId, string locationId, out bool visible, out bool triggerNeeded)
        {
            visible = triggerNeeded = false;
            if (_session == null || _currentMap == null || _currentMap.Id != worldId) return false;
            var node = FindNode(locationId);
            if (node == null) return false;
            var activity = _session.GetAdventureActivity(_currentMap, node);
            bool camp = activity?.Kind == AdventureKind.Camp;
            bool available = _session.Progress.HasCompleted(worldId, node.Id) || _session.IsUnlocked(_currentMap, node);
            visible = available && (camp || (node.Trigger == NodeTrigger.Wild
                ? _session.HasNodeEvent(_currentMap, node)
                : ExplorationGuidance.HasUnfinishedInteraction(_session, _currentMap, node)));
            triggerNeeded = camp || node.Trigger == NodeTrigger.Wild || node.Trigger == NodeTrigger.Portal ||
                !_session.Progress.HasCompleted(worldId, node.Id) || visible;
            return true;
        }

        public bool TryGetPlatformerLocation(out string worldId, out string locationId)
        {
            worldId = _currentMap != null ? _currentMap.Id : null;
            locationId = _session != null && _currentMap != null ? _session.GetCurrentNode(_currentMap)?.Id : null;
            return !string.IsNullOrEmpty(worldId) && !string.IsNullOrEmpty(locationId);
        }

        public bool IsPlatformerTreasureCollected(string worldId, string locationId) =>
            _session != null && _currentMap != null && _currentMap.Id == worldId &&
            FindNode(locationId)?.Trigger == NodeTrigger.Treasure && _session.Progress.HasCompleted(worldId, locationId);

        /// <summary>Opens the existing treasure event and reports only rewards committed by its save transaction.</summary>
        public bool TryCollectPlatformerTreasure(string locationId, out bool collected, out string title, out string rewards)
        {
            collected = false;
            title = rewards = string.Empty;
            if (!CanProcessPlatformerStory) return false;
            var node = FindNode(locationId);
            if (node == null || node.Trigger != NodeTrigger.Treasure) return false;
            var before = _session.Progress;
            bool wasComplete = before.HasCompleted(_currentMap.Id, node.Id);
            int coins = before.Coins;
            int vital = before.GetItemCount(ItemIds.VitalDraught);
            int greater = before.GetItemCount(ItemIds.GreaterVitalDraught);
            if (!TryEnterPlatformerLocation(locationId) || !_session.Progress.HasCompleted(_currentMap.Id, node.Id))
                return false;
            title = node.Title;
            collected = !wasComplete;
            if (!collected) return true;
            var after = _session.Progress;
            var lines = new List<string>();
            if (after.Coins > coins) lines.Add("+" + (after.Coins - coins) + " coins");
            if (after.GetItemCount(ItemIds.VitalDraught) > vital)
                lines.Add("Vital Draught ×" + (after.GetItemCount(ItemIds.VitalDraught) - vital));
            if (after.GetItemCount(ItemIds.GreaterVitalDraught) > greater)
                lines.Add("Greater Vital Draught ×" + (after.GetItemCount(ItemIds.GreaterVitalDraught) - greater));
            rewards = lines.Count > 0 ? string.Join("\n", lines) : "Treasure collected.";
            return true;
        }

        /// <summary>Commits a reached platformer location and dispatches its existing adventure interaction.</summary>
        public bool TryEnterPlatformerLocation(string locationId) => TryEnterPlatformerLocation(locationId, null);

        public bool TryEnterPlatformerLocation(string locationId, string alternativeLocationId) =>
            TryEnterPlatformerLocation(locationId, alternativeLocationId, out _);

        public bool TryEnterPlatformerLocation(string locationId, string alternativeLocationId, out bool interaction)
        {
            interaction = false;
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
                    if (previous != null) _encounterSeeds.Remove(_currentMap.Id + "/" + previous.Id);
                    RefreshPresentation();
                }
                if (Application.isPlaying) _lastNodeCommandFrame = Time.frameCount;
                var activity = _session.GetAdventureActivity(_currentMap, node);
                bool wildEncounter = node.Trigger == NodeTrigger.Wild && _session.HasNodeEvent(_currentMap, node);
                if (node.Trigger == NodeTrigger.Portal || activity?.Kind == AdventureKind.Camp || wildEncounter ||
                    ExplorationGuidance.HasUnfinishedInteraction(_session, _currentMap, node))
                {
                    DispatchNode(node, arrived && node.Trigger != NodeTrigger.Portal && !wildEncounter);
                    interaction = node.Trigger != NodeTrigger.None || activity != null;
                }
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
