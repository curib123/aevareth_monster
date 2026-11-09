using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Resolves tutorial target ids to live controls. Static authored targets and dynamic row resolvers share one lookup.</summary>
    public static class TutorialTargetRegistry
    {
        private static readonly Dictionary<string, List<TutorialTarget>> Targets = new Dictionary<string, List<TutorialTarget>>(StringComparer.Ordinal);
        private static readonly Dictionary<string, Func<Button>> Resolvers = new Dictionary<string, Func<Button>>(StringComparer.Ordinal);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() { Targets.Clear(); Resolvers.Clear(); }

        public static void Register(TutorialTarget target)
        {
            if (target == null || string.IsNullOrEmpty(target.Id)) return;
            if (!Targets.TryGetValue(target.Id, out var list)) Targets[target.Id] = list = new List<TutorialTarget>();
            if (!list.Contains(target)) list.Add(target);
        }

        public static void Unregister(TutorialTarget target)
        {
            if (target == null || string.IsNullOrEmpty(target.Id)) return;
            if (!Targets.TryGetValue(target.Id, out var list)) return;
            list.Remove(target);
            if (list.Count == 0) Targets.Remove(target.Id);
        }

        /// <summary>Dynamic rows (pooled list entries) provide their live button on demand.</summary>
        public static void RegisterResolver(string id, Func<Button> resolver)
        {
            if (!string.IsNullOrEmpty(id) && resolver != null) Resolvers[id] = resolver;
        }

        public static void UnregisterResolver(string id, Func<Button> resolver)
        {
            if (!string.IsNullOrEmpty(id) && Resolvers.TryGetValue(id, out var current) && current == resolver) Resolvers.Remove(id);
        }

        private static readonly Vector3[] Corners = new Vector3[4];

        /// <summary>True when the rect's centre is inside the screen and inside any scroll mask that clips it.</summary>
        public static bool IsOnScreen(RectTransform rect)
        {
            if (rect == null) return false;
            var canvas = rect.GetComponentInParent<Canvas>();
            if (canvas != null) canvas = canvas.rootCanvas;
            Camera camera = canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            rect.GetWorldCorners(Corners);
            Vector2 centre = RectTransformUtility.WorldToScreenPoint(camera, (Corners[0] + Corners[2]) * .5f);
            PortraitResponsiveLayout.GetDisplayBounds(canvas, out Vector2 display, out _);
            if (centre.x < 0f || centre.y < 0f || centre.x > display.x || centre.y > display.y) return false;
            var clip = rect.GetComponentInParent<RectMask2D>();
            if (clip != null && !Contains(clip.rectTransform, centre, camera)) return false;
            var mask = rect.GetComponentInParent<Mask>();
            return mask == null || !mask.isActiveAndEnabled || Contains(mask.rectTransform, centre, camera);
        }

        private static bool Contains(RectTransform area, Vector2 screenPoint, Camera camera) =>
            RectTransformUtility.ScreenPointToLocalPointInRectangle(area, screenPoint, camera, out var local) && area.rect.Contains(local);

        public static bool TryResolve(IReadOnlyList<string> ids, out RectTransform rect, out Button button)
        {
            rect = null; button = null;
            if (ids == null) return false;
            for (int i = 0; i < ids.Count; i++)
            {
                string id = ids[i];
                if (string.IsNullOrEmpty(id)) continue;
                if (Targets.TryGetValue(id, out var list))
                    for (int t = 0; t < list.Count; t++)
                        if (list[t] != null && list[t].IsAvailable && IsOnScreen(list[t].Rect)) { rect = list[t].Rect; button = list[t].Button; return true; }
                if (Resolvers.TryGetValue(id, out var resolve))
                {
                    var dynamic = resolve();
                    if (dynamic != null && dynamic.isActiveAndEnabled && dynamic.IsInteractable() &&
                        dynamic.transform is RectTransform dynamicRect && dynamicRect.rect.width >= 1f && IsOnScreen(dynamicRect))
                    { rect = dynamicRect; button = dynamic; return true; }
                }
            }
            return false;
        }

        public static int CountFor(string id) => Targets.TryGetValue(id ?? string.Empty, out var list) ? list.Count : 0;
    }
}
