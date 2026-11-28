using System;
using System.Collections;
using Aevareth.Adventure;
using UnityEngine;

namespace Aevareth.UI
{
    public sealed partial class WorldMapScreen
    {
        private FirstJourneyFlow _realmCinematic;
        private PlatformerCamera _arrivalCamera;
        private Coroutine _cinematicRelease;
        private bool _endingAttempted;

        private void TryPlayRealmArrival()
        {
            if (IsFirstJourneyBlocking || _session.Encounter != null ||
                !_session.HasPendingRealmArrival(_currentMap)) return;

            _realmCinematic = FirstJourneyFlow.CreateOverlay();
            if (_realmCinematic == null) return;
            var map = _currentMap;
            var scene = FindCourseScene(map);
            _arrivalCamera = _activeCourse.CourseCamera.GetComponent<PlatformerCamera>();
            _arrivalCamera?.BeginArrivalReveal(scene?.ArrivalCameraOffset ?? new Vector2(1.1f, .45f));
            int index = Array.IndexOf(_maps, map);
            string chapter = "Chapter " + (index + 1) + (map.IsEndless ? " · Endless Adventure" : string.Empty);
            _realmCinematic.Introduction.PlayArrival(map.DisplayName, chapter,
                map.Element, scene?.ArrivalSeconds ?? 3f,
                string.IsNullOrWhiteSpace(scene?.ArrivalSound) ? "sfx_world_route_confirm" : scene.ArrivalSound,
                progress => _arrivalCamera?.SampleArrivalReveal(progress),
                () =>
                {
                    if (!_session.TryAcknowledgeAdventurePresentation(WorldSession.RealmArrivalReceipt(map)))
                        ShowFeedback("The realm introduction could not be marked as seen.");
                    _cinematicRelease = StartCoroutine(ReleaseRealmCinematic());
                }, CanPlayRealmCinematic);
        }

        private bool TryPlayCampaignEnding(MapDefinition unlocked)
        {
            if (_endingAttempted || unlocked?.IsEndless != true || !_session.CampaignCompleted ||
                !_session.IsPostgameAdventureAvailable || _session.IsPostgameAdventureActive ||
                _session.HasAdventurePresentation("campaign-ending")) return false;

            _realmCinematic = FirstJourneyFlow.CreateOverlay();
            if (_realmCinematic == null) return false;
            _endingAttempted = true;
            _realmCinematic.Introduction.Play(() =>
            {
                if (!_session.TryAcknowledgeAdventurePresentation("campaign-ending"))
                    ShowFeedback("The campaign ending could not be marked as seen.");
                _cinematicRelease = StartCoroutine(ReleaseRealmCinematic());
            }, CanPlayRealmCinematic, ending: true);
            return true;
        }

        private bool CanPlayRealmCinematic() => isActiveAndEnabled && !GildedLoadingScreen.IsVisible;

        private IEnumerator ReleaseRealmCinematic()
        {
            yield return null;
            _cinematicRelease = null;
            CancelRealmCinematic();
            if (IsPlatformerOpen) _platformerView?.RestoreFocus();
            else if (IsWorldSelectionOpen) _worldSelection.RestoreFocus();
            TryPresentPendingWorldUnlock();
        }

        private void CancelRealmCinematic()
        {
            if (_cinematicRelease != null) StopCoroutine(_cinematicRelease);
            _cinematicRelease = null;
            if (_arrivalCamera != null) _arrivalCamera.EndArrivalReveal();
            _arrivalCamera = null;
            if (_realmCinematic != null)
            {
                if (_realmCinematic.Introduction.IsPlaying && _endingAttempted) _endingAttempted = false;
                Destroy(_realmCinematic.gameObject);
                _realmCinematic = null;
            }
        }
    }
}
