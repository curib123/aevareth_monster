using UnityEngine;
using Aevareth.Core;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Home preferences, help and portable journey backups. Existing autosave remains independent.</summary>
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class AevarethSettingsPanel : MonoBehaviour, ICancelHandler
    {
        [SerializeField] private HomeScreen _home;
        [SerializeField] private AevarethUiTheme _theme;
        [SerializeField] private AevarethUiAudio _audio;
        [SerializeField] private AevarethModal _modal;
        [SerializeField] private RectTransform _overlay;
        [SerializeField] private RectTransform _safeRoot;
        [SerializeField] private RectTransform _frame;
        private Vector2 _lastSafeSize;
        [SerializeField] private GameObject _settingsPage;
        [SerializeField] private GameObject _helpPage;
        [SerializeField] private Button _launch;
        [SerializeField] private Button _help;
        [SerializeField] private Button _helpBack;
        [SerializeField] private Button _close;
        [SerializeField] private Button _returnTitle;
        [SerializeField] private Button _exportSave;
        [SerializeField] private Button _importSave;
        private string _pendingSaveImport;
        [SerializeField] private Toggle _mute;
        [SerializeField] private Toggle _motion;
        [SerializeField] private Toggle _flash;
        [SerializeField] private Slider _volume;
        [SerializeField] private Text _volumeLabel;
        [SerializeField] private Text _title;
        [SerializeField] private Text _eyebrow;
        [SerializeField] private Text _profileSummary;
        [SerializeField] private Font _font;
        private bool _showingHelp;
        private int _openedFrame = -1;
        private int _cancelFrame = -1;

        public bool IsOpen { get; private set; }
        public bool IsHelpOpen => IsOpen && _showingHelp;

        public void Configure(HomeScreen home, AevarethUiTheme theme, AevarethUiAudio audio)
        {
            CloseInternal(false);
            Unbind();

            _home = home;
            _theme = theme;
            _audio = audio;
            if (_home == null) return;
            if (_overlay == null)
            {
                if (Application.isPlaying) return;
#if UNITY_EDITOR
                if (!BindAuthoredUi() && !Build()) return;
#else
                return;
#endif
            }
            if (isActiveAndEnabled) Bind();
            RefreshPreferences();
            RefreshLaunch();
        }

        public void Open()
        {
            if (TryGetComponent<CommerceHost>(out var commerce)) { commerce.OpenSettings(); return; }
            if (!isActiveAndEnabled || _home == null || !_home.CanOpenPresentationSettings || _modal == null) return;
            RefreshPreferences();
            _showingHelp = false;
            SetPage();
            _overlay.SetAsLastSibling();
            IsOpen = true;
            _openedFrame = Time.frameCount;
            _cancelFrame = -1;
            _modal.Show();
            ApplyLayout();
            _home.RefreshPresentationModalState();
            RefreshLaunch();
            if (_audio != null) _audio.Play("ui_open");
        }

        public void Close() => CloseInternal(true);

        public void OnCancel(BaseEventData eventData)
        {
            if (!IsOpen) return;
            Cancel();
            eventData.Use();
        }

        private void OnEnable()
        {
            if (_home != null)
            {
                _audio = AevarethUiRuntime.Audio;
                if (_theme == null) _theme = AevarethUiRuntime.ResolveTheme();
            }
            Bind();
            RefreshLaunch();
        }

        private void OnDisable()
        {
            Unbind();
            CloseInternal(false);
            if (_launch != null) _launch.interactable = false;
        }

        private void OnDestroy()
        {
            Unbind();
            CloseInternal(false);
        }

        private void LateUpdate()
        {
            RefreshLaunch();
            if (!IsOpen) return;
            if (_overlay == null || !_overlay.gameObject.activeInHierarchy || _modal == null || !_modal.IsShown)
            {
                CloseInternal(false);
                return;
            }
            if (_safeRoot.rect.size != _lastSafeSize) ApplyLayout();
            EventSystem events = EventSystem.current;
            if (events == null) return;
            var input = events.currentInputModule as InputSystemUIInputModule;
            if (input?.cancel?.action != null && input.cancel.action.WasPerformedThisFrame())
            {
                Cancel();
                return;
            }
            GameObject focus = events.currentSelectedGameObject;
            if (focus == null || !focus.transform.IsChildOf(_overlay))
                events.SetSelectedGameObject(_showingHelp ? _helpBack.gameObject : _mute.gameObject);
        }

        private void CloseInternal(bool playCue)
        {
            if (!IsOpen) return;
            IsOpen = false;
            _showingHelp = false;
            _pendingSaveImport = null;
            UpdateSaveButtons();
            if (_home != null) _home.RefreshPresentationModalState();
            RefreshLaunch();
            // Home controls are restored first, so the modal can validate its previous focus.
            if (_modal != null) _modal.Hide();
            if (_overlay != null) _overlay.gameObject.SetActive(false);
            if (playCue && _audio != null) _audio.Play("ui_cancel");
        }

        private void Cancel()
        {
            if (!IsOpen || _openedFrame == Time.frameCount || _cancelFrame == Time.frameCount) return;
            _cancelFrame = Time.frameCount;
            if (_showingHelp)
            {
                BackToSettings();
                if (_audio != null) _audio.Play("ui_cancel");
            }
            else if (_pendingSaveImport != null) { _pendingSaveImport = null; UpdateSaveButtons(); RefreshPreferences(); }
            else Close();
        }

        private void OpenHelp()
        {
            if (!IsOpen) return;
            _showingHelp = true;
            _cancelFrame = Time.frameCount;
            SetPage();
            Select(_helpBack);
        }

        private void BackToSettings()
        {
            if (!IsOpen) return;
            _showingHelp = false;
            _cancelFrame = Time.frameCount;
            SetPage();
            Select(_help);
        }

        private void SetPage()
        {
            _settingsPage.SetActive(!_showingHelp);
            _helpPage.SetActive(_showingHelp);
            _title.text = _showingHelp ? "How to play" : "Settings";
            _eyebrow.text = _showingHelp ? "FIELD GUIDE" : "PREFERENCES";
            AevarethUiSkin.ApplyStatusLabel(_eyebrow, _showingHelp ? "nav_journal" : "nav_settings", _theme);
            if (_showingHelp) SetNavigation(_helpBack, _close);
            else if (_returnTitle != null && _exportSave != null && _importSave != null)
                SetNavigation(_mute,_volume,_motion,_flash,_exportSave,_importSave,_help,_returnTitle,_close);
            else if(_returnTitle!=null)SetNavigation(_mute,_volume,_motion,_flash,_help,_returnTitle,_close);
            else SetNavigation(_mute, _volume, _motion, _flash, _help, _close);
        }

        private void RefreshLaunch()
        {
            if (_launch == null) return;
            bool allowed = isActiveAndEnabled && _home != null && _home.CanOpenPresentationSettings;
            if (_launch.interactable != allowed) _launch.interactable = allowed;
        }

        private void RefreshPreferences()
        {
            if (_mute == null) return;
            var profile=AppRoot.Instance!=null?AppRoot.Instance.SavedProfile:null;
            if(_profileSummary!=null&&profile!=null&&profile.HasCharacter)
                _profileSummary.text=(string.IsNullOrEmpty(profile.CharacterName)?(profile.CharacterId=="wayfarer"?"Wayfarer":"Wanderer"):profile.CharacterName)+
                    (profile.CharacterAge>0?" · Age "+profile.CharacterAge:string.Empty)+" · Saved adventurer";
            _mute.SetIsOnWithoutNotify(AevarethUiPreferences.Muted);
            _motion.SetIsOnWithoutNotify(AevarethUiPreferences.ReducedMotion);
            _flash.SetIsOnWithoutNotify(AevarethUiPreferences.ReducedFlash);
            _volume.SetValueWithoutNotify(AevarethUiPreferences.UiVolume);
            RefreshPreferenceIcons();
            UpdateVolumeLabel();
        }

        private void SetMuted(bool value)
        {
            if (!IsOpen) return;
            AevarethUiPreferences.Muted = value;
            RefreshPreferenceIcons();
            if (_audio != null) _audio.Play("ui_click");
        }

        private void SetMotion(bool value)
        {
            if (!IsOpen) return;
            AevarethUiPreferences.ReducedMotion = value;
            RefreshPreferenceIcons();
            if (_audio != null) _audio.Play("ui_click");
        }

        private void SetFlash(bool value)
        {
            if (!IsOpen) return;
            AevarethUiPreferences.ReducedFlash = value;
            RefreshPreferenceIcons();
            if (_audio != null) _audio.Play("ui_click");
        }

        private void SetVolume(float value)
        {
            if (!IsOpen) return;
            AevarethUiPreferences.UiVolume = value;
            if (_audio != null) _audio.RefreshPreferences();
            UpdateVolumeLabel();
        }

        private void UpdateVolumeLabel()
        {
            if (_volumeLabel != null) _volumeLabel.text = "UI volume  ·  " +
                Mathf.RoundToInt(AevarethUiPreferences.UiVolume * 100f) + "%";
        }

        private void RefreshPreferenceIcons()
        {
            if (_mute != null) AevarethUiSkin.ApplyStatusLabel(_mute.GetComponentInChildren<Text>(true),
                AevarethUiPreferences.Muted ? "state_mute" : "state_sound", _theme);
            if (_motion != null) AevarethUiSkin.ApplyStatusLabel(_motion.GetComponentInChildren<Text>(true), "state_pause", _theme);
            if (_flash != null) AevarethUiSkin.ApplyStatusLabel(_flash.GetComponentInChildren<Text>(true), "state_alert", _theme);
        }

        private void ReturnToTitle()
        {
            if(!IsOpen||_home==null)return;
            Close();_home.ReturnToTitle();
        }
        private void ExportJourney()
        {
            if (!IsOpen || _pendingSaveImport != null) return;
            SaveFilePicker.Instance.Export(error =>
            {
                if (this == null || !IsOpen) return;
                if (_profileSummary != null) _profileSummary.text =
                    string.IsNullOrEmpty(error) ? "Save exported successfully." : "Export failed: " + error;
            });
        }

        private void ImportJourney()
        {
            if (!IsOpen) return;
            if (_pendingSaveImport != null)
            {
                _pendingSaveImport = null;
                UpdateSaveButtons();
                RefreshPreferences();
                return;
            }
            SaveFilePicker.Instance.Import((path, error) =>
            {
                if (this == null || !IsOpen) return;
                if (!string.IsNullOrEmpty(error) || string.IsNullOrEmpty(path))
                {
                    if (_profileSummary != null && !string.IsNullOrEmpty(error))
                        _profileSummary.text = "Import canceled or failed: " + error;
                    return;
                }
                if (!PortableJourneySaves.TryReadPreview(path, out string timestamp, out error))
                {
                    if (_profileSummary != null) _profileSummary.text = "Invalid save: " + error;
                    return;
                }
                _pendingSaveImport = path;
                UpdateSaveButtons();
                if (_profileSummary != null)
                    _profileSummary.text = "Restore this saved adventure (" + timestamp + ")? Current progress will be backed up.";
            });
        }

        private void ConfirmImport()
        {
            if (!IsOpen || _pendingSaveImport == null) return;
            string selected = _pendingSaveImport;
            _pendingSaveImport = null;
            UpdateSaveButtons();
            if (!PortableJourneySaves.TryImport(selected, out var error))
            {
                if (_profileSummary != null) _profileSummary.text = "Import failed: " + error;
                return;
            }
            Close();
            _home.ReturnToTitle();
        }

        private void UpdateSaveButtons()
        {
            if (_exportSave != null)
            {
                var label = _exportSave.GetComponentInChildren<Text>(true);
                if (label != null) label.text = _pendingSaveImport == null ? "EXPORT SAVE" : "CONFIRM RESTORE";
            }
            if (_importSave != null)
            {
                var label = _importSave.GetComponentInChildren<Text>(true);
                if (label != null) label.text = _pendingSaveImport == null ? "IMPORT SAVE" : "CANCEL";
            }
        }

        private void ExportOrConfirm()
        {
            if (_pendingSaveImport != null) ConfirmImport();
            else ExportJourney();
        }

        private void Bind()
        {
            Unbind();
            if (_launch != null) _launch.onClick.AddListener(Open);
            if (_close != null) _close.onClick.AddListener(Close);
            if (_returnTitle != null) _returnTitle.onClick.AddListener(ReturnToTitle);
            if (_help != null) _help.onClick.AddListener(OpenHelp);
            if (_exportSave != null) _exportSave.onClick.AddListener(ExportOrConfirm);
            if (_importSave != null) _importSave.onClick.AddListener(ImportJourney);
            if (_helpBack != null) _helpBack.onClick.AddListener(BackToSettings);
            if (_mute != null) _mute.onValueChanged.AddListener(SetMuted);
            if (_motion != null) _motion.onValueChanged.AddListener(SetMotion);
            if (_flash != null) _flash.onValueChanged.AddListener(SetFlash);
            if (_volume != null) _volume.onValueChanged.AddListener(SetVolume);
        }

        private void Unbind()
        {
            if (_launch != null) _launch.onClick.RemoveListener(Open);
            if (_close != null) _close.onClick.RemoveListener(Close);
            if (_returnTitle != null) _returnTitle.onClick.RemoveListener(ReturnToTitle);
            if (_help != null) _help.onClick.RemoveListener(OpenHelp);
            if (_exportSave != null) _exportSave.onClick.RemoveListener(ExportOrConfirm);
            if (_importSave != null) _importSave.onClick.RemoveListener(ImportJourney);
            if (_helpBack != null) _helpBack.onClick.RemoveListener(BackToSettings);
            if (_mute != null) _mute.onValueChanged.RemoveListener(SetMuted);
            if (_motion != null) _motion.onValueChanged.RemoveListener(SetMotion);
            if (_flash != null) _flash.onValueChanged.RemoveListener(SetFlash);
            if (_volume != null) _volume.onValueChanged.RemoveListener(SetVolume);
        }

        public void Author(HomeScreen home, AevarethUiTheme theme)
        {
            if (Application.isPlaying) return;
#if UNITY_EDITOR
            Configure(home, theme, null);
#endif
        }

#if UNITY_EDITOR
        private bool BindAuthoredUi()
        {
            _overlay = FindAuthored<RectTransform>("Presentation Settings Overlay");
            if (_overlay == null) return false;
            _safeRoot = FindAuthored<RectTransform>("Settings Safe Area");
            _frame = FindAuthored<RectTransform>("Settings Portrait Frame");
            _modal = _overlay.GetComponent<AevarethModal>();
            _settingsPage = FindAuthored<RectTransform>("Preferences")?.gameObject;
            _helpPage = FindAuthored<RectTransform>("Help")?.gameObject;
            _launch = FindAuthored<Button>("PresentationSettingsButton");
            _help = FindAuthored<Button>("SettingsHelpButton");
            _helpBack = FindAuthored<Button>("SettingsHelpBackButton");
            _close = FindAuthored<Button>("SettingsCloseButton");
            _returnTitle = FindAuthored<Button>("SettingsReturnToTitleButton");
            _exportSave = FindAuthored<Button>("SettingsExportSaveButton");
            _importSave = FindAuthored<Button>("SettingsImportSaveButton");
            _mute = FindAuthored<Toggle>("Mute Sound");
            _motion = FindAuthored<Toggle>("Reduce Motion");
            _flash = FindAuthored<Toggle>("Reduce Flashes");
            _volume = FindAuthored<Slider>("UI Volume");
            _volumeLabel = FindAuthored<Text>("UI Volume Label");
            _title = FindAuthored<Text>("Settings Title");
            _eyebrow = FindAuthored<Text>("Settings Eyebrow");
            _profileSummary = FindAuthored<Text>("Settings Introduction");
            return true;
        }
        private T FindAuthored<T>(string objectName) where T : Component
        {
            foreach (var item in _home.GetComponentsInChildren<T>(true)) if (item.name == objectName) return item;
            return null;
        }

        /// <summary>Editor-only migration that authors the save controls into existing Settings scenes.</summary>
        public bool AuthorSaveButtons()
        {
            if (Application.isPlaying) return false;
            if (_settingsPage == null && !BindAuthoredUi()) return false;
            if (_settingsPage == null) return false;
            if (_exportSave == null)
                _exportSave = MakeButton("SettingsExportSaveButton", _settingsPage.transform,
                    "EXPORT SAVE", 0.08f, 0.19f, 0.49f, 0.26f, false);
            if (_importSave == null)
                _importSave = MakeButton("SettingsImportSaveButton", _settingsPage.transform,
                    "IMPORT SAVE", 0.51f, 0.19f, 0.92f, 0.26f, false);
            if (_help != null)
            {
                RectTransform rect = _help.transform as RectTransform;
                rect.anchorMin = new Vector2(.08f,.105f);
                rect.anchorMax = new Vector2(_returnTitle != null ? .49f : .92f,.18f);
                rect.offsetMin = rect.offsetMax = Vector2.zero;
            }
            if (_returnTitle != null)
            {
                RectTransform rect = _returnTitle.transform as RectTransform;
                rect.anchorMin = new Vector2(.51f,.105f);
                rect.anchorMax = new Vector2(.92f,.18f);
                rect.offsetMin = rect.offsetMax = Vector2.zero;
            }
            if (_close != null)
            {
                RectTransform rect = _close.transform as RectTransform;
                rect.anchorMin = new Vector2(.08f,.02f);
                rect.anchorMax = new Vector2(.92f,.09f);
                rect.offsetMin = rect.offsetMax = Vector2.zero;
            }
            var scope = FindAuthored<Text>("Flash Scope");
            if (scope != null) scope.gameObject.SetActive(false);
            UnityEditor.EditorUtility.SetDirty(this);
            UnityEditor.EditorUtility.SetDirty(_settingsPage);
            return true;
        }

        private bool Build()
        {
            RectTransform footer = null;
            RectTransform status = null;
            RectTransform hubSlot = _home.TryGetComponent<HomeHubScreen>(out var hub) ? hub.SettingsSlot : null;
            foreach (RectTransform rect in _home.GetComponentsInChildren<RectTransform>(true))
            {
                if (rect.name == "Farm Navigation") footer = rect;
                if (rect.name == "Farm Status") status = rect;
            }
            // This extension is admitted only to the current farm layout.
            if (footer == null && hubSlot == null) return false;
            if (status != null)
            {
                Text statusText = status.GetComponent<Text>();
                if (statusText != null) _font = statusText.font;
            }
            if (_font == null)
            {
                foreach (Text label in _home.GetComponentsInChildren<Text>(true))
                    if (label.font != null) { _font = label.font; break; }
            }
            if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Button authoredLaunch = hubSlot != null ? hubSlot.GetComponentInChildren<Button>(true) : null;
            _launch = authoredLaunch != null ? authoredLaunch : MakeButton("PresentationSettingsButton", hubSlot != null ? hubSlot : footer, "SETTINGS", 0f, 0f, hubSlot != null ? 1f : 0f, hubSlot != null ? 1f : 0f, false, CaptionSize);
            // SanctuaryScreen owns the footer's three disjoint rows and reapplies this
            // placement on resize. Do not mutate the separately owned status anchors.
            if (hubSlot == null)
            {
                PortraitResponsiveLayout.Place((RectTransform)_launch.transform, footer.rect.width - 172f, 88f, 280f, 132f);
                AevarethUiSkin.ApplyStatusLabel(_launch.GetComponentInChildren<Text>(true), "nav_settings", _theme);
            }
            else if (authoredLaunch == null)
            {
                Text caption = _launch.GetComponentInChildren<Text>(true); caption.text = "Settings"; caption.fontSize = 20;
                RectTransform captionRect = caption.rectTransform; captionRect.anchorMin = new Vector2(.02f, .05f); captionRect.anchorMax = new Vector2(.98f, .32f); captionRect.offsetMin = captionRect.offsetMax = Vector2.zero;
                RectTransform iconRect = Rect("Settings Icon", _launch.transform, .25f, .40f, .75f, .85f);
                Image icon = Surface(iconRect, "nav_settings", Gold, false); icon.type = Image.Type.Simple; icon.preserveAspect = true;
            }

            _overlay = Rect("Presentation Settings Overlay", _home.transform, 0f, 0f, 1f, 1f);
            Image blocker = _overlay.gameObject.AddComponent<Image>();
            Color shade = Charcoal;
            shade.a = 0.9f;
            blocker.color = shade;
            blocker.raycastTarget = true;
            CanvasGroup group = _overlay.gameObject.AddComponent<CanvasGroup>();
            _safeRoot = Rect("Settings Safe Area", _overlay, 0f, 0f, 1f, 1f);
            _safeRoot.gameObject.AddComponent<AevarethSafeArea>();
            _frame = Rect("Settings Portrait Frame", _safeRoot, 0.5f, 0.5f, 0.5f, 0.5f);
            RectTransform panel = Rect("Settings Panel", _frame, 0.05f, 0.05f, 0.95f, 0.95f);
            Surface(panel, "modal", SurfaceColor, true);
            _eyebrow = Label("Settings Eyebrow", panel, "PREFERENCES", CaptionSize, Gold, 0.08f, 0.925f, 0.92f, 0.965f);
            _title = Label("Settings Title", panel, "Settings", HeadingSize, TextColor, 0.08f, 0.85f, 0.92f, 0.925f);
            _settingsPage = Rect("Preferences", panel, 0f, 0f, 1f, 1f).gameObject;
            _helpPage = Rect("Help", panel, 0f, 0f, 1f, 1f).gameObject;
            _profileSummary=Label("Settings Introduction", _settingsPage.transform, "Make the realm comfortable to explore.",
                BodySize, MutedColor, 0.08f, 0.77f, 0.92f, 0.835f);
            _mute = MakeToggle("Mute Sound", _settingsPage.transform, "Mute all sound", 0.66f, 0.75f);
            _volumeLabel = Label("UI Volume Label", _settingsPage.transform, "UI volume", BodySize, TextColor,
                0.10f, 0.595f, 0.90f, 0.64f);
            _volume = MakeSlider(_settingsPage.transform);
            _motion = MakeToggle("Reduce Motion", _settingsPage.transform, "Reduce motion", 0.40f, 0.49f);
            _flash = MakeToggle("Reduce Flashes", _settingsPage.transform, "Reduced UI flashes", 0.27f, 0.36f);
            _exportSave = MakeButton("SettingsExportSaveButton", _settingsPage.transform,
                "EXPORT SAVE", 0.08f, 0.19f, 0.49f, 0.26f, false);
            _importSave = MakeButton("SettingsImportSaveButton", _settingsPage.transform,
                "IMPORT SAVE", 0.51f, 0.19f, 0.92f, 0.26f, false);
            _help = MakeButton("SettingsHelpButton", _settingsPage.transform, "HOW TO PLAY", 0.08f, 0.105f, 0.92f, 0.18f, false);
            bool gilded=_home.GetComponent<GildedLayout>()!=null;
            if(gilded)
            {
                ((RectTransform)_help.transform).anchorMax=new Vector2(.49f,.18f);
                _returnTitle=MakeButton("SettingsReturnToTitleButton",_settingsPage.transform,"TITLE SCREEN",.51f,.105f,.92f,.18f,false);
            }
            Text helpText = Label("Help Instructions", _helpPage.transform,
                "EXPLORE\nTap a connected stop, or select it with arrows / controller and confirm. Your adventurer walks there.\n\n" +
                "AT HOME\nSelect collection cards to choose your active monster, or tap their artwork to open monster details. Rest restores HP and move uses for free. Camps also offer Rest and Prism resupply.\n\n" +
                "IN BATTLE\nChoose an equipped move. Open Prisms and select a Prism for a legal wild monster. Its shown chance depends on HP, element and rarity. An accepted attempt costs one Prism and one turn; cancel spends nothing.\n\n" +
                "MOVE & GO BACK\nArrows / controller move focus. Enter / confirm selects. Escape / cancel goes back. Mouse and touch work too.\n\n" +
                "Reduced UI flashes softens UI celebrations and battle hit tint.",
                BodySize, TextColor, 0.10f, 0.25f, 0.90f, 0.81f);
            helpText.alignment = TextAnchor.UpperLeft;
            if(gilded)helpText.text="EXPLORE\nTap a connected stop, or select it with arrows / controller and confirm. Your adventurer walks there.\n\nAT HOME\nTap a collection card to select it, or its artwork to open monster details. Use Rest at Home or camp for free HP and skill-use recovery. Rest also offers emergency Prism resupply.\n\nIN BATTLE\nChoose an equipped move. Open Prisms to select any elemental Prism for a legal wild monster. Check its chance before using one Prism and your turn. Cancel spends nothing.\n\nMOVE & GO BACK\nArrows / controller move focus. Enter / confirm selects. Escape / cancel goes back. Mouse and touch work too.";
            helpText.lineSpacing = 1.05f;
            _helpBack = MakeButton("SettingsHelpBackButton", _helpPage.transform, "BACK TO SETTINGS", 0.08f, 0.13f, 0.92f, 0.22f, false);
            _close = MakeButton("SettingsCloseButton", panel, "CLOSE", 0.08f, 0.02f, 0.92f, 0.09f, true);
            _modal = _overlay.gameObject.AddComponent<AevarethModal>();
            _modal.Configure(group, _mute);
            SetPage();
            _overlay.gameObject.SetActive(false);
            _home.GetComponent<SanctuaryScreen>()?.ApplyLayout();
            return true;
        }

#endif

        private void ApplyLayout()
        {
            if (_safeRoot == null || _frame == null) return;
            Vector2 size = _safeRoot.rect.size;
            if (size.x <= 0f || size.y <= 0f) return;
            // The parent already owns the device safe-area inset. Portrait hosts use
            // all remaining height; only wide desktop hosts use a centered portrait.
            PortraitResponsiveMetrics metrics = PortraitResponsiveLayout.Calculate(size, size, new Rect(Vector2.zero, size));
            PortraitResponsiveLayout.ApplyRoot(_frame, metrics);
            _lastSafeSize = size;
        }

#if UNITY_EDITOR
        private Toggle MakeToggle(string name, Transform parent, string caption, float bottom, float top)
        {
            RectTransform rect = Rect(name, parent, 0.08f, bottom, 0.92f, top);
            Image face = Surface(rect, "button_secondary", SurfaceColor, true);
            Toggle toggle = rect.gameObject.AddComponent<Toggle>();
            toggle.targetGraphic = face;
            Label("Label", rect, caption, BodySize, TextColor, 0.06f, 0.12f, 0.80f, 0.88f);
            RectTransform box = Rect("Checkbox", rect, 0.86f, 0.30f, 0.94f, 0.70f);
            Surface(box, "slot", Charcoal, false);
            RectTransform mark = Rect("Check", box, 0.18f, 0.18f, 0.82f, 0.82f);
            Image check = Surface(mark, "state_check", Gold, false);
            check.type = Image.Type.Simple;
            check.preserveAspect = true;
            toggle.graphic = check;
            toggle.toggleTransition = Toggle.ToggleTransition.None;
            SetColors(toggle);
            return toggle;
        }

        private Slider MakeSlider(Transform parent)
        {
            RectTransform rect = Rect("UI Volume", parent, 0.08f, 0.525f, 0.92f, 0.59f);
            // A clear full-height hit surface keeps the narrow visible track easy to touch.
            Image hit = rect.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            hit.raycastTarget = true;
            Slider slider = rect.gameObject.AddComponent<Slider>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.wholeNumbers = false;
            RectTransform track = Rect("Volume Track", rect, 0.04f, 0.35f, 0.96f, 0.65f);
            Surface(track, "progress_track", Charcoal, false);
            RectTransform fillArea = Rect("Volume Fill Area", rect, 0.04f, 0.35f, 0.96f, 0.65f);
            RectTransform fill = Rect("Volume Fill", fillArea, 0f, 0f, 1f, 1f);
            Surface(fill, "progress_fill", Gold, false);
            RectTransform handleArea = Rect("Volume Handle Area", rect, 0.04f, 0.1f, 0.96f, 0.9f);
            RectTransform handle = Rect("Volume Handle", handleArea, 0f, 0f, 0f, 1f);
            handle.sizeDelta = new Vector2(_theme != null ? _theme.IconSize : 56f, 0f);
            Image thumb = Surface(handle, "button_round", Gold, false);
            thumb.type = Image.Type.Simple;
            thumb.preserveAspect = true;
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = thumb;
            slider.direction = Slider.Direction.LeftToRight;
            SetColors(slider);
            return slider;
        }

        private Button MakeButton(string name, Transform parent, string caption, float left, float bottom,
            float right, float top, bool primary, int fontSize = 0)
        {
            RectTransform rect = Rect(name, parent, left, bottom, right, top);
            Image face = Surface(rect, primary ? "button_primary" : "button_secondary", primary ? Gold : SurfaceColor, true);
            Button button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            Text label = Label("Label", rect, caption, fontSize > 0 ? fontSize : BodySize,
                primary ? Charcoal : TextColor, 0.04f, 0.1f, 0.96f, 0.9f);
            label.alignment = TextAnchor.MiddleCenter;
            SetColors(button);
            var feedback = rect.gameObject.AddComponent<AevarethButtonFeedback>();
            // Open/Close also serve Cancel and API calls, and own their single sound cue.
            bool ownsCue = name == "SettingsCloseButton" || name == "PresentationSettingsButton";
            feedback.Configure(_theme, _audio, ownsCue ? null : "ui_click");
            return button;
        }

        private Image Surface(RectTransform rect, string spriteId, Color fallback, bool raycast)
        {
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = _theme != null && spriteId != null ? _theme.FindSprite(spriteId) : null;
            image.type = image.sprite != null ? Image.Type.Sliced : Image.Type.Simple;
            image.color = image.sprite != null ? Color.white : fallback;
            image.raycastTarget = raycast;
            return image;
        }

        private Text Label(string name, Transform parent, string value, int size, Color color,
            float left, float bottom, float right, float top)
        {
            Text text = Rect(name, parent, left, bottom, right, top).gameObject.AddComponent<Text>();
            text.font = _font;
            text.text = value;
            text.fontSize = size;
            text.color = color;
            text.alignment = TextAnchor.MiddleLeft;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.raycastTarget = false;
            return text;
        }

        private static RectTransform Rect(string name, Transform parent, float left, float bottom, float right, float top)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.gameObject.layer = 5;
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(left, bottom);
            rect.anchorMax = new Vector2(right, top);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

#endif

        private static void SetNavigation(params Selectable[] controls)
        {
            for (int i = 0; i < controls.Length; i++)
            {
                Navigation navigation = new Navigation { mode = Navigation.Mode.Explicit };
                navigation.selectOnUp = controls[(i + controls.Length - 1) % controls.Length];
                navigation.selectOnDown = controls[(i + 1) % controls.Length];
                // Slider consumes Left/Right to adjust volume; explicit null edges cannot reach the farm.
                controls[i].navigation = navigation;
            }
        }

        private void SetColors(Selectable control)
        {
            ColorBlock colors = control.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = colors.selectedColor = new Color(1f, 0.94f, 0.78f);
            colors.pressedColor = new Color(0.72f, 0.78f, 0.86f);
            colors.disabledColor = new Color(0.53f, 0.57f, 0.64f);
            colors.fadeDuration = _theme != null ? _theme.MotionDuration : 0.14f;
            control.colors = colors;
        }

        private static void Select(Selectable control)
        {
            if (control != null && control.IsActive() && control.IsInteractable() && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(control.gameObject);
        }

        private Color SurfaceColor => _theme != null ? _theme.Surface : new Color32(0x14, 0x24, 0x3A, 0xFF);
        private Color Charcoal => _theme != null ? _theme.Charcoal : new Color32(0x0C, 0x14, 0x22, 0xFF);
        private Color Gold => _theme != null ? _theme.Gold : new Color32(0xC9, 0xA7, 0x6A, 0xFF);
        private Color TextColor => _theme != null ? _theme.Text : new Color32(0xF3, 0xEC, 0xDD, 0xFF);
        private Color MutedColor => _theme != null ? _theme.Muted : new Color32(0xA3, 0xB2, 0xC7, 0xFF);
        private int BodySize => _theme != null ? _theme.FontBody : 28;
        private int HeadingSize => _theme != null ? _theme.FontHeading : 40;
        private int CaptionSize => _theme != null ? _theme.FontCaption : 22;
    }
}
