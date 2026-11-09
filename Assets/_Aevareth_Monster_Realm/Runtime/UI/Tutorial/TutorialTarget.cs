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
}
