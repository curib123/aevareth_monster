using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Authored presentation only. Completion stays with the caller's existing save transaction.</summary>
    public sealed class StoryDialogueView : Selectable, IPointerClickHandler, ISubmitHandler, ICancelHandler
    {
        [SerializeField] private StoryDialogueCatalog _catalog;
        [SerializeField] private Canvas _canvas;
        [SerializeField] private RectTransform _safeArea, _panel;
        [SerializeField] private CanvasGroup _fade, _backdropFade, _captureFade;
        [SerializeField] private Image _portrait;
        [Tooltip("Shared framing for character portraits. Measured once by the explicit Editor tool.")]
        [SerializeField] private DialoguePortraitLayout _portraitLayout;
        [SerializeField] private RawImage _backdrop;
        [SerializeField] private Text _speaker, _indicator, _error;
        [SerializeField] private TextMeshProUGUI _body;
        [Header("Optional skip action (tutorials)")]
        [SerializeField] private Button _skipButton;
        [SerializeField] private Text _skipLabel;
        private Action _skipAction;
        [Header("Investigation actions")]
        [SerializeField] private Button[] _investigationActions = Array.Empty<Button>();
        [SerializeField] private Text[] _investigationLabels = Array.Empty<Text>();
        private Action<int> _investigate;
        [Header("Treasure rewards")]
        [SerializeField] private GameObject _rewardRoot;
        [SerializeField] private Image[] _rewardIcons = Array.Empty<Image>();
        [SerializeField] private Text[] _rewardLabels = Array.Empty<Text>();
        [SerializeField] private Vector2 _rewardPanelSize = new Vector2(780, 310);
        private bool _showingRewards;
        [SerializeField, Min(1)] private float _charactersPerSecond = 42;
        [SerializeField, Min(0)] private float _transitionSeconds = .16f;
        [SerializeField, Min(0)] private float _inputInterval = .12f;
        [SerializeField, Range(2, 12)] private int _backdropDownsample = 6;
        private DialogueLine[] _lines;
        private Func<bool> _completed;
        private Action _cancelled;
        private string _player, _starter;
        private int _line, _page, _pageEnd, _lastFrame = -1, _closedFrame = -1, _version, _pointer = int.MinValue;
        private float _revealed, _fadeTime, _lastInput = float.NegativeInfinity;
        private bool _finishing, _paused, _focused = true;
        private GameObject _returnFocus;
        private Vector2 _lastSize, _lastDisplay;
        private Rect _lastSafe;
        private Vector2 _panelPosition;
        private Coroutine _backdropCapture;
        private RenderTexture _backdropTexture;
        private bool _captureFadeSuspended;
        private float _captureFadeAlpha;
        public bool IsOpen => _lines != null && isActiveAndEnabled;
        public bool CoversInput => IsOpen || Application.isPlaying && _closedFrame == Time.frameCount;
        public bool IsTyping => IsOpen && !_showingRewards && _body.maxVisibleCharacters < _pageEnd;
        public int LineIndex => _line;
        public int PageIndex => _page;
        public int PageCount => _body.textInfo.pageCount;
        public string CurrentText => _body.text;

        public DialogueLine[] Resolve(string key, string speaker, Sprite portrait, string text) =>
            _catalog.Resolve(key, speaker, portrait, text);

        public void Open(DialogueLine[] lines, Func<bool> completed, string player = "Traveler", string starter = "your first monster", Action cancelled = null)
        {
            if (lines == null || lines.Length == 0) throw new ArgumentException("A conversation requires at least one line.", nameof(lines));
            SetRewardMode(false);
            HideSkipAction();
            HideInvestigationActions();
            if (_lines == null && EventSystem.current != null) _returnFocus = EventSystem.current.currentSelectedGameObject;
            CancelBackdropCapture();
            _version++; _closedFrame = -1; _lines = lines; _completed = completed; _cancelled = cancelled; _player = player; _starter = starter;
            _line = 0; _finishing = false; _pointer = int.MinValue;
            _lastFrame = Time.frameCount; _lastInput = Time.unscaledTime;
            _error.text = string.Empty; enabled = true; gameObject.SetActive(true); transform.SetAsLastSibling();
            if (_canvas.isRootCanvas) _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            ApplyLayout(); ShowLine();
            StartBackdropCapture(_version);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(gameObject);
        }

        /// <summary>Uses the existing modal and authored slots; rewards have already been saved by the caller.</summary>
        public void OpenRewards(string title, string summary, Sprite[] icons, string[] labels)
        {
            // The receipt describes an already committed transaction. Preserve its complete text if
            // a story bonus exceeds the compact layout or an older/customized prefab lacks sockets.
            Open(new[] { new DialogueLine { Speaker = title, Text = summary } }, null);
            if (!CanShowRewardIcons(icons, labels)) return;
            for (int i = 0; i < _rewardIcons.Length; i++)
            {
                bool used = i < icons.Length;
                _rewardIcons[i].transform.parent.gameObject.SetActive(used);
                _rewardIcons[i].sprite = used ? icons[i] : null;
                _rewardIcons[i].enabled = used && icons[i] != null;
                if (i < _rewardLabels.Length) _rewardLabels[i].text = used ? labels[i] : string.Empty;
            }
            SetRewardMode(true); _portrait.enabled = false;
            // Keep the authored chest opening visible behind this compact receipt.
            CancelBackdropCapture();
            _body.maxVisibleCharacters = int.MaxValue; _indicator.enabled = true;
            ApplyLayout();
        }

        private bool CanShowRewardIcons(Sprite[] icons, string[] labels)
        {
            if (icons == null || labels == null || icons.Length == 0 || icons.Length != labels.Length ||
                _rewardRoot == null || _rewardIcons == null || _rewardLabels == null ||
                _rewardIcons.Length != _rewardLabels.Length || icons.Length > _rewardIcons.Length) return false;
            for (int i = 0; i < _rewardIcons.Length; i++)
            {
                var icon = _rewardIcons[i]; var label = _rewardLabels[i];
                if (icon == null || label == null || icon.transform.parent == null ||
                    icon.transform.parent == _rewardRoot.transform || icon.transform.parent != label.transform.parent ||
                    !icon.transform.IsChildOf(_rewardRoot.transform) || !label.transform.IsChildOf(_rewardRoot.transform)) return false;
                if (i < icons.Length && (icons[i] == null || string.IsNullOrWhiteSpace(labels[i]))) return false;
            }
            return true;
        }

        private void SetRewardMode(bool show)
        {
            _showingRewards = show;
            if (_rewardRoot != null) _rewardRoot.SetActive(show);
            if (_body != null) _body.gameObject.SetActive(!show);
        }

        private void ShowLine()
        {
            var line = _lines[_line];
            _speaker.text = string.IsNullOrWhiteSpace(line.Speaker) ? "Aevareth" : line.Speaker.Replace("{player}", _player ?? "Traveler");
            _portrait.sprite = _catalog.PortraitFor(line); _portrait.enabled = _portrait.sprite != null;
            LayoutPortrait();
            _body.text = (line.Text ?? string.Empty).Replace("{player}", _player ?? "Traveler").Replace("{starter}", _starter ?? "your first monster");
            _body.pageToDisplay = 1; _body.maxVisibleCharacters = int.MaxValue;
            _body.ForceMeshUpdate(true); _page = 0; BeginPage();
            _fadeTime = 0; _fade.alpha = AevarethUiPreferences.ReducedMotion || !Application.isPlaying ? 1 : 0;
        }

        private void BeginPage()
        {
            _body.pageToDisplay = _page + 1;
            var info = _body.textInfo;
            int first = info.pageCount > 0 ? info.pageInfo[_page].firstCharacterIndex : 0;
            _pageEnd = info.characterCount > 0 ? info.pageInfo[_page].lastCharacterIndex + 1 : 0;
            _revealed = first;
            _body.maxVisibleCharacters = AevarethUiPreferences.ReducedMotion || !Application.isPlaying ? _pageEnd : first;
            _indicator.text = "Tap to continue";
        }

        /// <summary>One accepted gesture either reveals, pages, changes speaker, or commits completion.</summary>
        public void Advance()
        {
            if (!IsOpen || _paused || !_focused || _finishing || _investigate != null || _lastFrame == Time.frameCount ||
                Time.unscaledTime - _lastInput < _inputInterval) return;
            _lastFrame = Time.frameCount; _lastInput = Time.unscaledTime;
            if (IsTyping) { _body.maxVisibleCharacters = _pageEnd; _revealed = _pageEnd; return; }
            AevarethUiRuntime.PlayCue("sfx_world_dialogue_advance");
            if (!_showingRewards && _page + 1 < _body.textInfo.pageCount) { _page++; BeginPage(); return; }
            if (_line + 1 < _lines.Length) { _line++; ShowLine(); return; }
            int version = _version; _finishing = true;
            try
            {
                bool accepted = _completed == null || _completed();
                if (version == _version && accepted) Close();
            }
            finally { _finishing = false; }
        }

        /// <summary>Adds one subtle action to the open conversation. It is cleared when the conversation changes or closes.</summary>
        public void ShowSkipAction(string label, Action skip)
        {
            if (_skipButton == null || skip == null) return;
            _skipAction = skip;
            _skipButton.onClick.RemoveListener(InvokeSkip);
            _skipButton.onClick.AddListener(InvokeSkip);
            if (_skipLabel != null) _skipLabel.text = label;
            _skipButton.gameObject.SetActive(true);
            ApplyLayout();
        }

        public void HideSkipAction()
        {
            _skipAction = null;
            if (_skipButton != null)
            {
                _skipButton.onClick.RemoveListener(InvokeSkip);
                _skipButton.gameObject.SetActive(false);
            }
        }

        public bool HasSkipAction => _skipAction != null && _skipButton != null && _skipButton.gameObject.activeSelf;

        public void ShowInvestigationActions(string first, string second, Action<int> choose)
        {
            if (_investigationActions.Length != 2 || _investigationLabels.Length != 2)
                throw new InvalidOperationException("Bind both investigation actions on the shared dialogue prefab.");
            _investigate = choose;
            _investigationLabels[0].text = first;
            _investigationLabels[1].text = second;
            _investigationActions[0].onClick.RemoveListener(ChooseFirst);
            _investigationActions[1].onClick.RemoveListener(ChooseSecond);
            _investigationActions[0].onClick.AddListener(ChooseFirst);
            _investigationActions[1].onClick.AddListener(ChooseSecond);
            foreach (var button in _investigationActions) button.gameObject.SetActive(true);
            _indicator.text = "Choose an action";
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(_investigationActions[0].gameObject);
        }

        private void ChooseFirst() { if (IsOpen && !_paused && _focused) _investigate?.Invoke(0); }
        private void ChooseSecond() { if (IsOpen && !_paused && _focused) _investigate?.Invoke(1); }

        private void HideInvestigationActions()
        {
            if (_investigate == null) return;
            _investigate = null;
            _investigationActions[0].onClick.RemoveListener(ChooseFirst);
            _investigationActions[1].onClick.RemoveListener(ChooseSecond);
            foreach (var button in _investigationActions) button.gameObject.SetActive(false);
        }

        private void InvokeSkip()
        {
            if (!IsOpen || _paused || !_focused) return;
            _skipAction?.Invoke();
        }

        public void ShowError(string message)
        {
            _error.text = message; _indicator.text = _investigate == null ? "Tap to retry" : "Try another action";
        }

        public void Close()
        {
            if (_lines != null) _closedFrame = Time.frameCount;
            _version++; CancelBackdropCapture(); _lines = null; _completed = null; _cancelled = null; _pointer = int.MinValue;
            HideSkipAction();
            HideInvestigationActions();
            SetRewardMode(false); gameObject.SetActive(false);
            if (EventSystem.current != null && _returnFocus != null && _returnFocus.activeInHierarchy)
                EventSystem.current.SetSelectedGameObject(_returnFocus);
            else if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject)
                EventSystem.current.SetSelectedGameObject(null);
            _returnFocus = null;
        }

        public override void OnPointerDown(PointerEventData data)
        {
            if (data.button != PointerEventData.InputButton.Left || _pointer != int.MinValue) return;
            _pointer = data.pointerId; base.OnPointerDown(data);
        }
        public void OnPointerClick(PointerEventData data)
        {
            if (data.button != PointerEventData.InputButton.Left || data.pointerId != _pointer) return;
            _pointer = int.MinValue; data.Use(); Advance();
        }
        public override void OnPointerUp(PointerEventData data)
        {
            base.OnPointerUp(data);
            if (data.pointerId == _pointer && data.dragging) _pointer = int.MinValue;
        }
        public void OnSubmit(BaseEventData data) { data.Use(); Advance(); }
        public void OnCancel(BaseEventData data)
        {
            data.Use();
            if (!IsOpen || _cancelled == null) return;
            var cancelled = _cancelled; Close(); cancelled();
        }

        private void Update()
        {
            if (!IsOpen || _paused || !_focused) return;
            if (AevarethUiPreferences.ReducedMotion) { _body.maxVisibleCharacters = _pageEnd; _fade.alpha = 1; }
            else
            {
                if (IsTyping)
                {
                    _revealed = Mathf.Min(_pageEnd, _revealed + Time.unscaledDeltaTime * _charactersPerSecond);
                    _body.maxVisibleCharacters = Mathf.FloorToInt(_revealed);
                }
                _fadeTime += Time.unscaledDeltaTime;
                float t = _transitionSeconds <= 0 ? 1 : Mathf.Clamp01(_fadeTime / _transitionSeconds);
                _fade.alpha = Mathf.SmoothStep(0, 1, t);
                _panel.anchoredPosition = _panelPosition + new Vector2(0, (1 - t) * -12);
            }
            if (_backdropFade != null && _backdropFade.gameObject.activeSelf) _backdropFade.alpha = _fade.alpha;
            _indicator.enabled = !IsTyping;
            _indicator.color = new Color(.26f, .34f, .30f, AevarethUiPreferences.ReducedMotion ? 1 : .72f + .18f * Mathf.Sin(Time.unscaledTime * 2.3f));
        }

        private void LateUpdate()
        {
            if (!IsOpen) return;
            PortraitResponsiveLayout.GetDisplayBounds(_canvas.rootCanvas, out var display, out var safe);
            if (((RectTransform)_canvas.transform).rect.size != _lastSize || display != _lastDisplay || safe != _lastSafe) ApplyLayout();
            if (EventSystem.current != null)
            {
                var selected = EventSystem.current.currentSelectedGameObject;
                if (_investigate == null && selected != gameObject) EventSystem.current.SetSelectedGameObject(gameObject);
                else if (_investigate != null && selected != _investigationActions[0].gameObject && selected != _investigationActions[1].gameObject)
                    EventSystem.current.SetSelectedGameObject(_investigationActions[0].gameObject);
            }
        }

        public void ApplyLayout()
        {
            if (_canvas == null || _panel == null) return;
            var size = ((RectTransform)_canvas.transform).rect.size;
            PortraitResponsiveLayout.GetDisplayBounds(_canvas.rootCanvas, out var display, out var safe);
            if (display.x <= 0 || display.y <= 0 || size.x <= 0 || size.y <= 0) return;
            _safeArea.anchorMin = new Vector2(safe.xMin / display.x, safe.yMin / display.y);
            _safeArea.anchorMax = new Vector2(safe.xMax / display.x, safe.yMax / display.y);
            _safeArea.offsetMin = _safeArea.offsetMax = Vector2.zero;
            float width = size.x * safe.width / display.x, height = size.y * safe.height / display.y;
            float scale = Mathf.Sqrt(display.x / 1080f * display.y / 1920f) / Mathf.Max(.001f, _canvas.rootCanvas.scaleFactor);
            bool wide = width > height;
            _panel.anchorMin = _panel.anchorMax = new Vector2(.5f, 0);
            _panel.pivot = new Vector2(.5f, 0);
            _panel.sizeDelta = _showingRewards
                ? new Vector2(Mathf.Min(_rewardPanelSize.x * scale, width - 48 * scale), Mathf.Min(_rewardPanelSize.y * scale, height - 48 * scale))
                : new Vector2(Mathf.Min(1500 * scale, width - 48 * scale), Mathf.Clamp(height * (wide ? .31f : .23f), 260 * scale, 410 * scale));
            _panelPosition = new Vector2(0, 24 * scale); _panel.anchoredPosition = _panelPosition;
            LayoutPortrait();
            _body.fontSize = (wide ? 30 : 32) * scale;
            _speaker.fontSize = Mathf.RoundToInt(34 * scale); _indicator.fontSize = _error.fontSize = Mathf.RoundToInt(22 * scale);
            if (_skipButton != null)
            {
                var skip = (RectTransform)_skipButton.transform;
                skip.anchorMin = skip.anchorMax = skip.pivot = Vector2.one;
                // Inset from the frame's corner ornament so the label is never covered by it.
                skip.sizeDelta = new Vector2(260 * scale, 58 * scale);
                skip.anchoredPosition = new Vector2(-132 * scale, -22 * scale);
                if (_skipLabel != null) _skipLabel.fontSize = Mathf.RoundToInt(23 * scale);
            }
            _lastSize = size; _lastDisplay = display; _lastSafe = safe;
            if (_lines != null)
            {
                // Resizing preserves the current line; replay its first page so no text can be lost.
                _body.maxVisibleCharacters = int.MaxValue; _body.pageToDisplay = 1; _body.ForceMeshUpdate(true);
                _page = 0; BeginPage();
            }
        }

        private void LayoutPortrait()
        {
            if (_portrait == null || _canvas == null || _panel == null) return;
            var size = ((RectTransform)_canvas.transform).rect.size;
            PortraitResponsiveLayout.GetDisplayBounds(_canvas.rootCanvas, out var display, out var safe);
            if (display.x <= 0 || display.y <= 0) return;
            float width = size.x * safe.width / display.x, height = size.y * safe.height / display.y;
            float scale = Mathf.Sqrt(display.x / 1080f * display.y / 1920f) / Mathf.Max(.001f, _canvas.rootCanvas.scaleFactor);
            var rect = _portrait.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, 0);
            rect.pivot = new Vector2(.5f, 0);
            rect.anchoredPosition = new Vector2(0, _panelPosition.y + _panel.sizeDelta.y - 4);
            rect.sizeDelta = new Vector2(Mathf.Min(520 * scale, width * .55f), Mathf.Min(700 * scale, height - _panel.sizeDelta.y - 80 * scale));
            var sizing = MonsterStageSizing.Load();
            bool monster = sizing != null && sizing.TryGetForm(_portrait.sprite, out _, out _);
            if (!monster && _portraitLayout != null && _portrait.sprite != null)
            {
                // Characters: fit the art that can actually be seen, uniformly, inside the safe area.
                float panelTop = _panelPosition.y + _panel.sizeDelta.y;
                _portraitLayout.Fit(_portrait.sprite, scale, width, height - panelTop, panelTop, out var fitted, out var position);
                _portrait.preserveAspect = true;
                rect.sizeDelta = fitted;
                rect.anchoredPosition = position;
                return;
            }
            if (!monster) return;
            var slot = new Rect((Vector2)rect.localPosition + rect.rect.min, rect.rect.size);
            MonsterSilhouetteLayout.FitInRect(_portrait, _portrait.sprite, new Rect(0, 0, 1, 1), slot, MonsterSizeContext.Dialogue);
        }

        private void StartBackdropCapture(int version)
        {
            CancelBackdropCapture();
            if (!Application.isPlaying || Application.isEditor && Application.isBatchMode || _canvas == null || _backdropFade == null || _backdrop == null || _captureFade == null ||
                Screen.width < 1 || Screen.height < 1) return;
            // shortcut: The surrounding world is intentionally frozen until close; use a renderer-feature blur only if it must remain live.
            _captureFadeAlpha = _captureFade.alpha;
            _captureFadeSuspended = true;
            _captureFade.alpha = 0;
            _backdropCapture = StartCoroutine(CaptureBackdrop(version));
        }

        private IEnumerator CaptureBackdrop(int version)
        {
            RenderTexture source = null, blurred = null;
            yield return new WaitForEndOfFrame();
            if (!IsOpen || version != _version)
            {
                RestoreCaptureFade();
                if (version == _version) _backdropCapture = null;
                yield break;
            }
            try
            {
                int width = Screen.width, height = Screen.height;
                if (width > 0 && height > 0)
                {
                    source = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                    ScreenCapture.CaptureScreenshotIntoRenderTexture(source);
                    blurred = new RenderTexture(Mathf.Max(1, width / _backdropDownsample), Mathf.Max(1, height / _backdropDownsample), 0,
                        RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
                    { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "Dialogue Backdrop Blur" };
                    if (blurred.Create())
                    {
                        if (SystemInfo.graphicsUVStartsAtTop)
                            Graphics.Blit(source, blurred, new Vector2(1, -1), new Vector2(0, 1));
                        else
                            Graphics.Blit(source, blurred);
                        if (IsOpen && version == _version)
                        {
                            _backdropTexture = blurred; blurred = null;
                            _backdrop.texture = _backdropTexture;
                            _backdropFade.alpha = _fade != null ? _fade.alpha : 1f;
                            _backdropFade.gameObject.SetActive(true);
                        }
                    }
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Dialogue backdrop blur was unavailable: " + exception.Message, this);
            }
            finally
            {
                if (source != null) RenderTexture.ReleaseTemporary(source);
                ReleaseBackdropTexture(blurred);
                RestoreCaptureFade();
                if (version == _version) _backdropCapture = null;
            }
        }

        private void CancelBackdropCapture()
        {
            if (_backdropCapture != null) StopCoroutine(_backdropCapture);
            _backdropCapture = null;
            RestoreCaptureFade();
            ClearBackdrop();
        }

        private void RestoreCaptureFade()
        {
            if (!_captureFadeSuspended) return;
            if (_captureFade != null) _captureFade.alpha = _captureFadeAlpha;
            _captureFadeSuspended = false;
        }

        private void ClearBackdrop()
        {
            if (_backdropFade != null)
            {
                _backdropFade.alpha = 1f;
                _backdropFade.gameObject.SetActive(false);
            }
            if (_backdrop != null) _backdrop.texture = null;
            ReleaseBackdropTexture(_backdropTexture);
            _backdropTexture = null;
        }

        private static void ReleaseBackdropTexture(RenderTexture texture)
        {
            if (texture == null) return;
            texture.Release();
            UnityEngine.Object.Destroy(texture);
        }

        private void OnApplicationPause(bool paused)
        {
            _paused = paused; _pointer = int.MinValue;
            if (paused) CancelBackdropCapture(); else ResumeBackdropCapture();
        }

        private void OnApplicationFocus(bool focused)
        {
            _focused = focused; _pointer = int.MinValue;
            if (!focused) CancelBackdropCapture(); else ResumeBackdropCapture();
        }

        private void ResumeBackdropCapture()
        {
            if (IsOpen && !_showingRewards && !_paused && _focused && (_backdropFade == null || !_backdropFade.gameObject.activeSelf))
                StartBackdropCapture(_version);
        }
        protected override void OnDisable()
        {
            base.OnDisable(); _pointer = int.MinValue;
            HideSkipAction();
            SetRewardMode(false);
            CancelBackdropCapture();
            if (_lines == null) return;
            // Interruption releases presentation without acknowledging story or save callbacks.
            _version++; _lines = null; _completed = null; _cancelled = null;
            gameObject.SetActive(false);
            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject)
                EventSystem.current.SetSelectedGameObject(_returnFocus != null && _returnFocus.activeInHierarchy ? _returnFocus : null);
            _returnFocus = null;
        }

        protected override void OnDestroy()
        {
            CancelBackdropCapture();
            base.OnDestroy();
        }
    }
}
