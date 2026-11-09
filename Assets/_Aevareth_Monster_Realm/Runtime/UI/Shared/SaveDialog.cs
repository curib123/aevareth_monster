using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>
    /// One authored Wayfarer confirmation dialog (title, message, up to two actions and Cancel) shared by
    /// the title screen and Settings. The hierarchy and artwork live in the saved scene/prefab.
    /// </summary>
    public sealed class SaveDialog : MonoBehaviour
    {
        [SerializeField] private GameObject _root;
        [SerializeField] private Text _title;
        [SerializeField] private Text _body;
        [SerializeField] private Button _primary;
        [SerializeField] private Text _primaryLabel;
        [SerializeField] private Button _secondary;
        [SerializeField] private Text _secondaryLabel;
        [SerializeField] private Button _cancel;
        [SerializeField] private Text _cancelLabel;

        private Action _onPrimary, _onSecondary, _onCancel;
        private bool _bound;

        public bool IsOpen => _root != null && _root.activeSelf;
        public bool IsAuthored => _root != null && _title != null && _body != null && _primary != null &&
            _primaryLabel != null && _secondary != null && _secondaryLabel != null && _cancel != null && _cancelLabel != null;
        public string TitleText => _title != null ? _title.text : string.Empty;
        public string BodyText => _body != null ? _body.text : string.Empty;
        public Button PrimaryButton => _primary;
        public Button SecondaryButton => _secondary;
        public Button CancelButton => _cancel;

        private void Awake() => Bind();
        private void OnEnable() => Bind();

        private void Bind()
        {
            if (_bound || !IsAuthored) return;
            _primary.onClick.AddListener(() => Invoke(_onPrimary));
            _secondary.onClick.AddListener(() => Invoke(_onSecondary));
            _cancel.onClick.AddListener(() => Cancel());
            _bound = true;
        }

        public void Show(string title, string body, string primaryText, Action primary,
            string secondaryText = null, Action secondary = null, string cancelText = "Cancel",
            Action cancel = null, bool primaryEnabled = true)
        {
            if (!IsAuthored) { Debug.LogError("The save dialog must be authored in the scene or prefab.", this); return; }
            Bind();
            _title.text = title;
            _body.text = body;
            _primaryLabel.text = primaryText;
            _primary.gameObject.SetActive(!string.IsNullOrEmpty(primaryText));
            _primary.interactable = primaryEnabled;
            _secondaryLabel.text = secondaryText ?? string.Empty;
            _secondary.gameObject.SetActive(!string.IsNullOrEmpty(secondaryText));
            _cancelLabel.text = cancelText;
            _cancel.gameObject.SetActive(!string.IsNullOrEmpty(cancelText));
            _onPrimary = primary; _onSecondary = secondary; _onCancel = cancel;
            _root.SetActive(true);
            _root.transform.SetAsLastSibling();
            // Keep keyboard/controller focus inside the dialog; the dim layer blocks pointers behind it.
            var visible = new System.Collections.Generic.List<Button>();
            foreach (var b in new[] { _primary, _secondary, _cancel })
                if (b.gameObject.activeSelf && b.interactable) visible.Add(b);
            for (int i = 0; i < visible.Count; i++)
                visible[i].navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = visible[(i + visible.Count - 1) % visible.Count],
                    selectOnDown = visible[(i + 1) % visible.Count]
                };
            Button focus = primaryEnabled && _primary.gameObject.activeSelf ? _primary :
                _secondary.gameObject.activeSelf ? _secondary : _cancel;
            if (EventSystem.current != null && focus != null) EventSystem.current.SetSelectedGameObject(focus.gameObject);
        }

        /// <summary>Closes without invoking Cancel (used when the owner navigates away).</summary>
        public void Hide()
        {
            _onPrimary = _onSecondary = _onCancel = null;
            if (_root != null) _root.SetActive(false);
        }

        /// <summary>Escape / Android Back. Returns true when a dialog was dismissed.</summary>
        public bool Cancel()
        {
            if (!IsOpen) return false;
            var callback = _onCancel;
            Hide();
            callback?.Invoke();
            return true;
        }

        private void Invoke(Action action)
        {
            if (!IsOpen) return;
            Hide();
            action?.Invoke();
        }

        private void OnDisable() { if (_root != null && _root.activeSelf) Hide(); }

#if UNITY_EDITOR
        /// <summary>Visual inputs for the one-time Editor authoring of the dialog hierarchy.</summary>
        public sealed class AuthorStyle
        {
            public Sprite Panel, PrimaryButton, SecondaryButton;
            public Color Dim = new Color(0.02f, 0.03f, 0.05f, 0.78f);
            public Color PanelColor = new Color(0.97f, 0.95f, 0.89f), Ink = new Color(0.13f, 0.17f, 0.23f);
            public Color PrimaryFace = new Color(0.91f, 0.79f, 0.53f), SecondaryFace = new Color(0.94f, 0.90f, 0.80f);
            public Color PrimaryInk = new Color(0.13f, 0.17f, 0.23f), Border = new Color(0.73f, 0.58f, 0.33f);
            public Font Heading, Body;
            public Vector2 PanelMin = new Vector2(0.06f, 0.24f), PanelMax = new Vector2(0.94f, 0.76f);
        }

        /// <summary>Builds the dialog under parent (inactive) and returns the bound component. Idempotent callers check first.</summary>
        public static SaveDialog Author(Transform parent, AuthorStyle style)
        {
            RectTransform Make(string name, Transform p, float l, float b, float r, float t)
            {
                var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
                rect.gameObject.layer = 5; rect.SetParent(p, false);
                rect.anchorMin = new Vector2(l, b); rect.anchorMax = new Vector2(r, t);
                rect.offsetMin = rect.offsetMax = Vector2.zero; return rect;
            }
            Text Label(string name, Transform p, string value, Font font, int size, FontStyle fs, Color color, float l, float b, float r, float t)
            {
                var text = Make(name, p, l, b, r, t).gameObject.AddComponent<Text>();
                text.text = value; text.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                text.fontSize = size; text.fontStyle = fs; text.color = color; text.alignment = TextAnchor.MiddleCenter;
                text.raycastTarget = false; text.resizeTextForBestFit = true; text.resizeTextMinSize = Mathf.Min(20, size); text.resizeTextMaxSize = size;
                text.horizontalOverflow = HorizontalWrapMode.Wrap; text.verticalOverflow = VerticalWrapMode.Truncate; return text;
            }
            Button MakeButton(string name, Transform p, bool primary, float b, float t, out Text label)
            {
                var outer = Make(name, p, 0.08f, b, 0.92f, t);
                var border = outer.gameObject.AddComponent<Image>();
                border.color = style.Border; border.raycastTarget = true;
                Sprite sprite = primary ? style.PrimaryButton : style.SecondaryButton;
                Image face;
                if (sprite != null) { border.enabled = false; face = border; face.sprite = sprite; face.type = Image.Type.Sliced; face.color = Color.white; face.enabled = true; }
                else
                {
                    var inner = Make("Face", outer, 0f, 0f, 1f, 1f);
                    inner.offsetMin = new Vector2(3, 3); inner.offsetMax = new Vector2(-3, -3);
                    face = inner.gameObject.AddComponent<Image>(); face.color = primary ? style.PrimaryFace : style.SecondaryFace; face.raycastTarget = false;
                }
                var button = outer.gameObject.AddComponent<Button>(); button.targetGraphic = face;
                var colors = button.colors; colors.highlightedColor = colors.selectedColor = new Color(1f, 0.96f, 0.84f);
                colors.pressedColor = new Color(0.8f, 0.76f, 0.66f); colors.disabledColor = new Color(0.6f, 0.62f, 0.66f, 0.7f); button.colors = colors;
                label = Label("Label", outer, name, style.Heading, 38, FontStyle.Bold, style.PrimaryInk, 0.06f, 0.1f, 0.94f, 0.9f);
                return button;
            }

            var root = Make("Save Dialog", parent, 0f, 0f, 1f, 1f);
            var dim = root.gameObject.AddComponent<Image>(); dim.color = style.Dim; dim.raycastTarget = true;
            var frame = Make("Dialog Frame", root, style.PanelMin.x, style.PanelMin.y, style.PanelMax.x, style.PanelMax.y);
            var edge = frame.gameObject.AddComponent<Image>(); edge.color = style.Border; edge.raycastTarget = true;
            var panel = Make("Dialog Panel", frame, 0f, 0f, 1f, 1f);
            panel.offsetMin = new Vector2(4, 4); panel.offsetMax = new Vector2(-4, -4);
            var face2 = panel.gameObject.AddComponent<Image>();
            if (style.Panel != null) { face2.sprite = style.Panel; face2.type = Image.Type.Sliced; face2.color = Color.white; edge.enabled = false; }
            else face2.color = style.PanelColor;
            var title = Label("Dialog Title", panel, "Title", style.Heading, 46, FontStyle.Bold, style.Ink, 0.08f, 0.86f, 0.92f, 0.97f);
            var body = Label("Dialog Message", panel, "Message", style.Body, 32, FontStyle.Normal, style.Ink, 0.08f, 0.47f, 0.92f, 0.85f);
            var primary = MakeButton("Primary Action", panel, true, 0.31f, 0.44f, out var primaryLabel);
            var secondary = MakeButton("Secondary Action", panel, false, 0.17f, 0.30f, out var secondaryLabel);
            var cancel = MakeButton("Cancel Action", panel, false, 0.03f, 0.16f, out var cancelLabel);
            var dialog = root.gameObject.AddComponent<SaveDialog>();
            dialog._root = root.gameObject; dialog._title = title; dialog._body = body;
            dialog._primary = primary; dialog._primaryLabel = primaryLabel;
            dialog._secondary = secondary; dialog._secondaryLabel = secondaryLabel;
            dialog._cancel = cancel; dialog._cancelLabel = cancelLabel;
            root.gameObject.SetActive(false);
            return dialog;
        }
#endif
    }
}
