using System.Collections;
using System.IO;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        [UnityTest, Timeout(300000)]
        public IEnumerator WorldAtlasNativeWheelAndPinchKeepTheirAnchorsWithoutSelectingOrSaving()
        {
            yield return LoadScene(MapPath);
            var atlas = SceneComponent<WorldSelectionView>();
            var viewport = atlas.Scroll.viewport;
            var terrain = atlas.Scroll.content;
            var canvas = atlas.GetComponentInParent<Canvas>();
            var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            atlas.SetAtlasZoom(atlas.AtlasDefaultZoom);
            atlas.RestoreCamera(viewport.rect.size * .5f - terrain.rect.size * (.5f * atlas.AtlasZoom));
            Vector2 localCursor = viewport.rect.center + Vector2.Scale(viewport.rect.size, new Vector2(.14f, .09f));
            Vector2 cursor = RectTransformUtility.WorldToScreenPoint(camera, viewport.TransformPoint(localCursor));
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = cursor });
            yield return null;
            string save = File.ReadAllText(WorldPath);
            float startingZoom = atlas.AtlasZoom;
            Vector2 wheelAnchor = (localCursor - viewport.rect.min - terrain.anchoredPosition) / startingZoom;
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = cursor, scroll = new Vector2(0f, 120f) });
            yield return WaitFor(() => atlas.AtlasZoom > startingZoom, "Wheel input zooms the map.");
            Assert.That(Vector2.Distance(localCursor - viewport.rect.min,
                terrain.anchoredPosition + wheelAnchor * atlas.AtlasZoom), Is.LessThan(2f), "The cursor stays over its terrain point.");
            atlas.SetAtlasZoom(100f);
            Assert.That(atlas.AtlasZoom, Is.EqualTo(atlas.AtlasMaximumZoom).Within(.001f));
            atlas.SetAtlasZoom(.001f);
            Assert.That(atlas.AtlasZoom, Is.EqualTo(atlas.AtlasMinimumZoom).Within(.001f));

            var maps = WorldMaps();
            var target = maps[maps.Length / 2];
            atlas.SetAtlasZoom(atlas.AtlasDefaultZoom);
            atlas.FocusRealm(target);
            _scrollTouch ??= InputSystem.AddDevice<Touchscreen>();
            yield return null;
            Vector2 first = RectTransformUtility.WorldToScreenPoint(camera, atlas.GetNode(target).transform.position);
            Vector2 second = first + new Vector2(50f, 35f);
            Vector2 midpoint = AtlasPoint(viewport, camera, (first + second) * .5f);
            startingZoom = atlas.AtlasZoom;
            Vector2 pinchAnchor = (midpoint - terrain.anchoredPosition) / startingZoom;
            atlas.Inspect(maps[0]);
            QueueAtlasTouch(1, first, TouchPhase.Began);
            yield return null;
            QueueAtlasTouch(2, second, TouchPhase.Began);
            yield return null;
            Vector2 moved = second + new Vector2(23f, 16f);
            QueueAtlasTouch(2, moved, TouchPhase.Moved);
            yield return WaitFor(() => atlas.AtlasZoom > startingZoom, "Two touch contacts zoom the map.");
            Vector2 liveMidpoint = AtlasPoint(viewport, camera, (first + moved) * .5f);
            Vector2 available = viewport.rect.size - terrain.rect.size * atlas.AtlasZoom;
            Vector2 expected = liveMidpoint - pinchAnchor * atlas.AtlasZoom;
            expected = new Vector2(available.x < 0f ? Mathf.Clamp(expected.x, available.x, 0f) : available.x * .5f,
                available.y < 0f ? Mathf.Clamp(expected.y, available.y, 0f) : available.y * .5f);
            Assert.That(Vector2.Distance(expected, terrain.anchoredPosition), Is.LessThan(2f), "The pinch follows the two-finger midpoint.");
            QueueAtlasTouch(2, moved, TouchPhase.Ended);
            yield return null;
            QueueAtlasTouch(1, first, TouchPhase.Ended);
            yield return null;
            Assert.That(atlas.InspectedMap, Is.SameAs(maps[0]), "The realm under a pinching finger stays unselected.");
            Assert.That(CurrentMapScreen().IsSelectingWorld, Is.False);
            Assert.That(File.ReadAllText(WorldPath), Is.EqualTo(save));
            yield return CaptureAtlasIfRequested("atlas-native-pinch");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator WorldAtlasWheelOverviewFitsTheRouteAndAdventureDockFocusesCurrent()
        {
            yield return LoadScene(MapPath);
            var atlas = SceneComponent<WorldSelectionView>();
            var maps = WorldMaps();
            atlas.FocusRealm(maps[maps.Length - 1]);
            string save = File.ReadAllText(WorldPath);
            var viewport = atlas.Scroll.viewport;
            var terrain = atlas.Scroll.content;
            var canvas = atlas.GetComponentInParent<Canvas>();
            var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            Vector2 cursor = RectTransformUtility.WorldToScreenPoint(camera, viewport.TransformPoint(viewport.rect.center));
            for (int step = 0; step < 8 && atlas.AtlasZoom > atlas.AtlasMinimumZoom + .001f; step++)
            {
                InputSystem.QueueStateEvent(_mouse, new MouseState { position = cursor, scroll = new Vector2(0f, -480f) });
                yield return null;
            }
            Assert.That(atlas.AtlasZoom, Is.EqualTo(atlas.AtlasMinimumZoom).Within(.001f), "Wheel-out reaches the full-route zoom.");
            yield return null;
            var projected = viewport.InverseTransformPoint(terrain.TransformPoint(terrain.rect.center));
            Assert.That(Vector2.Distance(projected, viewport.rect.center), Is.LessThan(2f));
            foreach (var map in maps)
            {
                Vector2 point = viewport.InverseTransformPoint(atlas.GetNode(map).transform.position);
                Assert.That(viewport.rect.Contains(point), Is.True, map.Id + " is available in the overview.");
            }
            yield return CaptureAtlasIfRequested("atlas-native-overview");

            var target = maps[maps.Length / 2];
            yield return Click(FindButton("WorldNode_" + target.Id));
            yield return WaitFor(() => Mathf.Abs(atlas.AtlasZoom - atlas.AtlasDefaultZoom) < .001f,
                "Tapping an island in the overview restores focused zoom.");
            Assert.That(atlas.InspectedMap, Is.SameAs(target));
            Vector2 previous = terrain.anchoredPosition;
            yield return Click(FindButton("AdventureDockButton"));
            yield return WaitFor(() => atlas.InspectedMap == maps[0] && Vector2.Distance(previous, terrain.anchoredPosition) > 20f,
                "The active Adventure dock focuses the current world.");
            Assert.That(CurrentMapScreen().IsSelectingWorld, Is.False);
            Assert.That(File.ReadAllText(WorldPath), Is.EqualTo(save));
        }

        private static Vector2 AtlasPoint(RectTransform viewport, Camera camera, Vector2 screen)
        {
            Assert.That(RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport, screen, camera, out Vector2 point), Is.True);
            Assert.That(viewport.rect.Contains(point), Is.True);
            return point - viewport.rect.min;
        }

        private void QueueAtlasTouch(int id, Vector2 point, TouchPhase phase) => InputSystem.QueueStateEvent(_scrollTouch,
            new TouchState { touchId = id, position = point, phase = phase });
    }
}
