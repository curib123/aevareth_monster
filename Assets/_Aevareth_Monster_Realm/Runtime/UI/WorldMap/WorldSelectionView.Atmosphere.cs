using System;
using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    public sealed partial class WorldSelectionView
    {
        [SerializeField] private MapRouteGraphic[] _atlasRoutes = Array.Empty<MapRouteGraphic>();
        [SerializeField] private RectTransform[] _atlasClouds = Array.Empty<RectTransform>();
        [SerializeField] private RectTransform _atlasRouteSpark;
        [SerializeField, Min(0f)] private float _atlasCloudDrift = 24f;
        [SerializeField, Range(0f, 5f)] private float _atlasIslandDrift = 4f;
        [SerializeField, Min(.1f)] private float _atlasSparkDuration = 5f;

        private Vector2[] _atlasCloudOrigins;
        private MapDefinition _atlasAtmosphereMap;
        private AtlasContinent _atlasFloatingContinent;
        private MapRouteGraphic _atlasHighlightedRoute;
        private Graphic _atlasSparkGraphic;
        private bool _atlasAtmosphereCinematic;

        private void RefreshAtlasAtmosphere(bool force = false)
        {
            if (!force && _atlasAtmosphereMap == _inspected) return;
            _atlasAtmosphereMap = _inspected;
            if (_atlasFloatingContinent != null) _atlasFloatingContinent.SetAtlasFloat(0f);
            _atlasFloatingContinent = Array.Find(_continents, continent => continent != null && continent.Map == _inspected);
            _atlasHighlightedRoute = null;
            int count = Mathf.Clamp(_nodes.Length - 1, 0, _atlasRoutes.Length);
            bool fromUnlocked = count > 0 && IsUnlocked(_nodes[0]?.Map);
            for (int i = 0; i < count; i++)
            {
                var from = _nodes[i]?.Map;
                var to = _nodes[i + 1]?.Map;
                bool toUnlocked = IsUnlocked(to);
                var route = _atlasRoutes[i];
                if (route != null)
                {
                    bool selected = from == _inspected || to == _inspected;
                    bool reachable = fromUnlocked && toUnlocked;
                    route.SetAtlasOpacity(reachable ? selected ? 1f : .75f : .32f);
                    if (reachable && selected && (_atlasHighlightedRoute == null || from == _inspected))
                        _atlasHighlightedRoute = route;
                }
                fromUnlocked = toUnlocked;
            }
            if (_atlasRouteSpark == null) return;
            if (_atlasSparkGraphic == null) _atlasSparkGraphic = _atlasRouteSpark.GetComponent<Graphic>();
            if (_atlasSparkGraphic != null && _inspected != null)
                _atlasSparkGraphic.color = Color.Lerp(Color.white, MapElementGraphic.ElementColor(_inspected.Element), .48f);
            UpdateAtlasSparkVisibility();
        }

        private void SetAtlasAtmosphereCinematic(bool active)
        {
            _atlasAtmosphereCinematic = active;
            UpdateAtlasSparkVisibility();
        }

        private bool UpdateAtlasSparkVisibility()
        {
            if (_atlasRouteSpark == null) return false;
            bool visible = Application.isPlaying && !_atlasAtmosphereCinematic && _atlasHighlightedRoute != null &&
                !AevarethUiPreferences.ReducedMotion && !AevarethUiPreferences.ReducedFlash;
            if (_atlasRouteSpark.gameObject.activeSelf != visible) _atlasRouteSpark.gameObject.SetActive(visible);
            return visible;
        }

        private void AnimateAtlasAtmosphere()
        {
            float time = Time.unscaledTime;
            bool still = _atlasAtmosphereCinematic || AevarethUiPreferences.ReducedMotion;
            if (_atlasFloatingContinent != null)
                _atlasFloatingContinent.SetAtlasFloat(still ? 0f : Mathf.Sin(time * .92f) * _atlasIslandDrift);
            if (_atlasClouds.Length != 0)
            {
                if (_atlasCloudOrigins == null)
                {
                    _atlasCloudOrigins = new Vector2[_atlasClouds.Length];
                    for (int i = 0; i < _atlasClouds.Length; i++)
                        if (_atlasClouds[i] != null) _atlasCloudOrigins[i] = _atlasClouds[i].anchoredPosition;
                }
                Vector2 parallax = !still && _worldScroll != null && _worldScroll.content != null
                    ? Vector2.ClampMagnitude(-_worldScroll.content.anchoredPosition / Mathf.Max(.01f, _worldScroll.content.localScale.x) * .018f, 52f)
                    : Vector2.zero;
                for (int i = 0; i < _atlasClouds.Length; i++)
                    if (_atlasClouds[i] != null)
                    {
                        float phase = time * .16f + i * 1.7f;
                        Vector2 drift = still ? Vector2.zero : new Vector2(Mathf.Sin(phase), Mathf.Cos(phase) * .35f) * _atlasCloudDrift;
                        _atlasClouds[i].anchoredPosition = _atlasCloudOrigins[i] + drift + parallax;
                    }
            }
            if (UpdateAtlasSparkVisibility())
            {
                float progress = Mathf.Repeat(time / Mathf.Max(.1f, _atlasSparkDuration), 1f);
                _atlasRouteSpark.anchoredPosition = _atlasHighlightedRoute.AtlasPosition(progress);
                if (_atlasSparkGraphic != null) _atlasSparkGraphic.canvasRenderer.SetAlpha(Mathf.Sin(progress * Mathf.PI) * .75f);
            }
        }
    }
}
