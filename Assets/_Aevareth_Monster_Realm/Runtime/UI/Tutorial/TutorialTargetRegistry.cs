using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>An authored control the tutorial may highlight. The id is a stable key used by the tutorial definition.</summary>
    [DisallowMultipleComponent]
    public sealed class TutorialTarget : MonoBehaviour
    {
        [SerializeField] private string _id;
        [Tooltip("Optional. Highlights this rect instead of the control's own rect.")]
        [SerializeField] private RectTransform _anchor;
        private Button _button;

        public string Id => _id;
        public Button Button => _button != null ? _button : (_button = GetComponent<Button>());
        public RectTransform Rect => _anchor != null ? _anchor : transform as RectTransform;
        /// <summary>Visible, sized and (for buttons) accepting input right now.</summary>
        public bool IsAvailable
        {
            get
            {
                if (!isActiveAndEnabled || !gameObject.activeInHierarchy) return false;
                var rect = Rect;
                if (rect == null || rect.rect.width < 1f || rect.rect.height < 1f) return false;
                var button = Button;
                return button == null || button.IsInteractable();
            }
        }

        private void OnEnable() => TutorialTargetRegistry.Register(this);
        private void OnDisable() => TutorialTargetRegistry.Unregister(this);
    }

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
                        if (list[t] != null && list[t].IsAvailable) { rect = list[t].Rect; button = list[t].Button; return true; }
                if (Resolvers.TryGetValue(id, out var resolve))
                {
                    var dynamic = resolve();
                    if (dynamic != null && dynamic.isActiveAndEnabled && dynamic.IsInteractable() &&
                        dynamic.transform is RectTransform dynamicRect && dynamicRect.rect.width >= 1f)
                    { rect = dynamicRect; button = dynamic; return true; }
                }
            }
            return false;
        }

        public static int CountFor(string id) => Targets.TryGetValue(id ?? string.Empty, out var list) ? list.Count : 0;
    }
}
