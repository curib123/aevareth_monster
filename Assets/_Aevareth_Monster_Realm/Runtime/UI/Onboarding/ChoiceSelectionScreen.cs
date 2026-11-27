using System;
using System.Collections;
using System.Globalization;
using Aevareth.Core;
using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Presents either the adventurer or starter choice in the journey setup.</summary>
    public sealed class ChoiceSelectionScreen : MonoBehaviour
    {
        [SerializeField] private bool _isCharacterSelection;
        [SerializeField] private string[] _choiceIds = Array.Empty<string>();
        [SerializeField] private Button[] _choiceButtons = Array.Empty<Button>();
        [SerializeField] private Image[] _choiceBorders = Array.Empty<Image>();
        [SerializeField] private Text[] _choiceStateLabels = Array.Empty<Text>();
        [SerializeField] private Image[] _choicePortraits = Array.Empty<Image>();
        [SerializeField] private Image[] _choicePanels = Array.Empty<Image>();
        [SerializeField] private Image[] _choiceOrnaments = Array.Empty<Image>();
        [SerializeField] private Image[] _choiceAccents = Array.Empty<Image>();
        [SerializeField] private Color[] _choiceAccentColors = Array.Empty<Color>();
        [SerializeField] private MonsterCardPanel[] _choiceCards = Array.Empty<MonsterCardPanel>();
        [SerializeField] private MonsterDefinition[] _choiceMonsters = Array.Empty<MonsterDefinition>();
        [SerializeField] private Button _confirmButton;
        [SerializeField] private Text _confirmLabel;
        [SerializeField] private Button _backButton;
        [SerializeField] private Text _detailTitle;
        [SerializeField] private Text _detailDescription;
        [SerializeField] private Text _errorLabel;
        [SerializeField] private InputField _nameInput;
        [SerializeField] private InputField _ageInput;
        [SerializeField] private CompanionCarousel _companionCarousel;
        [SerializeField] private Text _carouselHint;
        [SerializeField] private string _nextScenePath;
        [SerializeField] private string _backScenePath;
        [SerializeField] private Color _selectedColor = new Color(0.91f, 0.79f, 0.53f);
        [SerializeField] private Color _idleColor = new Color(0.56f, 0.61f, 0.69f, 0.44f);
        [SerializeField] private Color _selectedPanelColor = new Color(0.07f, 0.12f, 0.22f, 0.96f);
        [SerializeField] private Color _idlePanelColor = new Color(0.035f, 0.065f, 0.13f, 0.90f);
        [Header("Starter insight (authored by StarterInsightAuthoring)")]
        [Tooltip("Shown first and badged as recommended when no starter is saved yet.")]
        [SerializeField] private string _recommendedId;
        [SerializeField] private GameObject[] _recommendedBadges = Array.Empty<GameObject>();
        [SerializeField] private MapDefinition _firstWorld;
        [SerializeField] private Text _insightAdvice;
        [Tooltip("HP, Offence, Defence and Critical, in that order.")]
        [SerializeField] private Text[] _statValues = Array.Empty<Text>();
        [SerializeField] private Image[] _skillIcons = Array.Empty<Image>();
        [SerializeField] private Text[] _skillNames = Array.Empty<Text>();
        [SerializeField] private Text[] _skillLevels = Array.Empty<Text>();
        [SerializeField] private Text _elementSkill;
        [Header("Starter details")]
        [SerializeField] private GameObject _starterDetailsPanel;
        [SerializeField] private Button _starterDetailsButton, _starterDetailsCloseButton;
        [SerializeField] private Text _starterDetailsTitle, _starterDetailsLevel;
        [SerializeField] private Image _starterDetailsPortrait;
        [SerializeField] private GameObject[] _starterBrowseOnly = Array.Empty<GameObject>();
        private Button _listeningStarterDetailsButton, _listeningStarterDetailsCloseButton;
        private GameObject[] _starterBrowseObjects = Array.Empty<GameObject>();
        private bool[] _starterBrowseActive = Array.Empty<bool>();
        private bool _starterDetailsOpen;
        private SkillRuneLibrary _runes;
        private MonsterArtworkSlot _starterDetailsArtSlot;

        private Button[] _listeningChoiceButtons = Array.Empty<Button>();
        private UnityAction[] _choiceListeners = Array.Empty<UnityAction>();
        private Button _listeningConfirmButton;
        private Button _listeningBackButton;
        private string _selectedId;
        [SerializeField] private bool _gilded;
        [SerializeField] private GameObject[] _gildedChecks = Array.Empty<GameObject>();
        private bool _isLoading;
        private Coroutine _portraitAnimation;
        private InputField _listeningNameInput, _listeningAgeInput;
        private Keyboard _identityKeyboard;
        private Selectable _pendingIdentityFocus;
        private GameObject _identityFocusOrigin;
        private int _identityFocusFrame, _identityCancelFrame = -1, _compositionFrame = -1;
        private bool _hasIdentityDraft, _isComposing;
        private string _nameDraft, _ageDraft;

        public string SelectedId => _selectedId;
        public string RecommendedId => _recommendedId;
        public static int StartingLevel => GameBalance.Current != null ? GameBalance.Current.StarterLevel : 1;
        public int SelectedIndex => Array.IndexOf(_choiceIds, _selectedId);
        public bool IsLoading => _isLoading;
        public bool StarterDetailsOpen => _starterDetailsOpen;

        /// <summary>Read-only scene preview; never creates a profile or changes a saved choice.</summary>
        public void PreviewChoice(int index)
        {
            if (Application.isPlaying) throw new InvalidOperationException("Use the native selection action in Play Mode.");
            if (_isCharacterSelection || index < 0 || index >= _choiceIds.Length) return;
            _selectedId = _choiceIds[index];
            RefreshPresentation(true);
        }

        /// <summary>Read-only authored details preview; never creates or saves a player profile.</summary>
        public void PreviewStarterDetails(bool open)
        {
            if (Application.isPlaying) throw new InvalidOperationException("Use the native details action in Play Mode.");
            SetStarterDetails(open, false);
        }

        public void OpenStarterDetails()
        {
            if (!isActiveAndEnabled || _starterDetailsButton == null || !_starterDetailsButton.IsInteractable()) return;
            SetStarterDetails(true, true);
        }

        public void CloseStarterDetails() => SetStarterDetails(false, true);

        private void SetStarterDetails(bool open, bool focus)
        {
            if (_isCharacterSelection) return;
            if (open)
            {
                int index = SelectedIndex;
                if (_isLoading || _starterDetailsOpen || _starterDetailsPanel == null || _starterDetailsButton == null ||
                    _starterDetailsCloseButton == null || _starterBrowseOnly == null || _starterBrowseOnly.Length == 0 ||
                    index < 0 || index >= _choiceMonsters.Length || _choiceMonsters[index] == null) return;
                RefreshInsight(index);
                _starterBrowseObjects = (GameObject[])_starterBrowseOnly.Clone();
                _starterBrowseActive = new bool[_starterBrowseObjects.Length];
                for (int i = 0; i < _starterBrowseObjects.Length; i++)
                    _starterBrowseActive[i] = _starterBrowseObjects[i] != null && _starterBrowseObjects[i].activeSelf;
                _starterDetailsOpen = true;
                foreach (var item in _starterBrowseObjects) if (item != null) item.SetActive(false);
                if (_confirmButton != null) _confirmButton.interactable = false;
                _starterDetailsPanel.SetActive(true);
                if (focus && EventSystem.current != null) _starterDetailsCloseButton.Select();
                return;
            }

            bool wasOpen = _starterDetailsOpen;
            _starterDetailsOpen = false;
            var events = EventSystem.current;
            if (_starterDetailsPanel != null)
            {
                var selected = events != null ? events.currentSelectedGameObject : null;
                if (selected != null && selected.transform.IsChildOf(_starterDetailsPanel.transform)) events.SetSelectedGameObject(null);
                _starterDetailsPanel.SetActive(false);
            }
            for (int i = 0; i < _starterBrowseObjects.Length; i++)
                if (_starterBrowseObjects[i] != null) _starterBrowseObjects[i].SetActive(_starterBrowseActive[i]);
            _starterBrowseObjects = Array.Empty<GameObject>();
            _starterBrowseActive = Array.Empty<bool>();
            if (!wasOpen) return;
            if (_confirmButton != null) _confirmButton.interactable = !_isLoading && IsKnownChoice(_selectedId);
            if (_companionCarousel != null) _companionCarousel.FocusChoice(SelectedIndex, true);
            if (focus && isActiveAndEnabled && !_isLoading && events != null && _starterDetailsButton != null &&
                _starterDetailsButton.IsActive() && _starterDetailsButton.IsInteractable()) _starterDetailsButton.Select();
        }

        private void OnEnable()
        {
            SetStarterDetails(false, false);
            BindButtons();
            RestoreSelection();
            BindIdentityKeyboard();
            if (!_isCharacterSelection && _starterDetailsPanel != null) FocusSelectedChoice();
        }

        private void Start()
        {
            if(RedirectCompletedStage())return;
            // Start also supports components whose references were assigned after AddComponent.
            BindButtons();
            if (!ValidateChoices())
            {
                ShowError("The choices are unavailable. Please return and try again.");
                SetControlsInteractable(false);
                return;
            }

            RestoreSelection();
            FocusSelectedChoice();
        }

        private void OnDisable()
        {
            SetStarterDetails(false, false);
            if (_portraitAnimation != null) StopCoroutine(_portraitAnimation);
            _portraitAnimation = null;
            UnbindButtons();
            UnbindIdentityKeyboard();
            ClearIdentityNavigation();
        }

        private void Update()
        {
            if (!_isCharacterSelection && _starterDetailsOpen && !_isLoading)
            {
                var input = EventSystem.current != null ? EventSystem.current.currentInputModule as InputSystemUIInputModule : null;
                if ((Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ||
                    (input?.cancel?.action != null && input.cancel.action.WasPerformedThisFrame())) CloseStarterDetails();
            }
            if (!_isCharacterSelection || _isLoading) return;
            BindIdentityKeyboard();
            var events = EventSystem.current;
            if (_identityKeyboard == null || events == null) return;
            var selected = events.currentSelectedGameObject;
            if (selected != null && !selected.transform.IsChildOf(transform)) return;
            if (IdentityPointerActive) { ClearPendingIdentityFocus(); return; }
            if (CompositionOwnsInput) return;

            if (_identityKeyboard.escapeKey.wasPressedThisFrame)
            {
                ClearPendingIdentityFocus();
                var input = FocusedIdentityInput();
                if (input != null || _identityCancelFrame == Time.frameCount)
                {
                    if (input != null) input.DeactivateInputField();
                    if (_confirmButton != null) _confirmButton.Select();
                }
                else GoBack();
                return;
            }
            if (_identityKeyboard.tabKey.wasPressedThisFrame)
            {
                var controls = new Selectable[_choiceButtons.Length + 4];
                controls[0] = _backButton;
                Array.Copy(_choiceButtons, 0, controls, 1, _choiceButtons.Length);
                controls[controls.Length - 3] = _nameInput;
                controls[controls.Length - 2] = _ageInput;
                controls[controls.Length - 1] = _confirmButton;
                int index = Array.FindIndex(controls, control => control != null && control.gameObject == selected);
                int step = _identityKeyboard.shiftKey.isPressed ? -1 : 1;
                if (index < 0) index = step > 0 ? -1 : 0;
                for (int i = 0; i < controls.Length; i++)
                {
                    index = (index + step + controls.Length) % controls.Length;
                    if (controls[index] == null || !controls[index].IsActive() || !controls[index].IsInteractable()) continue;
                    QueueIdentityFocus(controls[index]);
                    break;
                }
            }
            else if (_identityKeyboard.enterKey.wasPressedThisFrame || _identityKeyboard.numpadEnterKey.wasPressedThisFrame)
                SubmitIdentityInput(FocusedIdentityInput());
        }

        private void LateUpdate()
        {
            if (_pendingIdentityFocus == null || Time.frameCount <= _identityFocusFrame) return;
            // Wait for release and the EventSystem pass: the Enter that finishes a field must never press Continue.
            if (_identityKeyboard != null && (_identityKeyboard.enterKey.isPressed ||
                _identityKeyboard.numpadEnterKey.isPressed || _identityKeyboard.tabKey.isPressed)) return;
            var target = _pendingIdentityFocus;
            var origin = _identityFocusOrigin;
            ClearPendingIdentityFocus();
            var events = EventSystem.current;
            if (_isLoading || CompositionOwnsInput || IdentityPointerActive || events == null ||
                events.currentSelectedGameObject != origin || !target.IsActive() || !target.IsInteractable()) return;
            target.Select();
            if (target is InputField input) input.ActivateInputField();
        }

        private void OnApplicationFocus(bool focused) { if (!focused) ClearIdentityNavigation(); }
        private void OnApplicationPause(bool paused) { if (paused) ClearIdentityNavigation(); }

        private bool CompositionOwnsInput => _isComposing || _compositionFrame == Time.frameCount;
        private static bool IdentityPointerActive => Pointer.current != null &&
            (Pointer.current.press.isPressed || Pointer.current.press.wasPressedThisFrame || Pointer.current.press.wasReleasedThisFrame);
        private InputField FocusedIdentityInput() => _nameInput != null && _nameInput.isFocused ? _nameInput :
            _ageInput != null && _ageInput.isFocused ? _ageInput : null;

        private void SubmitName(string value) => SubmitIdentityInput(_nameInput);
        private void SubmitAge(string value) => SubmitIdentityInput(_ageInput);
        private void SubmitIdentityInput(InputField input)
        {
            if (!_isCharacterSelection || _isLoading || !isActiveAndEnabled || input == null || !input.isFocused ||
                input.wasCanceled || CompositionOwnsInput || EventSystem.current == null ||
                EventSystem.current.currentSelectedGameObject != input.gameObject) return;
            QueueIdentityFocus(input == _nameInput ? (Selectable)_ageInput : _confirmButton);
        }

        private void QueueIdentityFocus(Selectable target)
        {
            if (target == null || _pendingIdentityFocus != null || IdentityPointerActive) return;
            _pendingIdentityFocus = target;
            _identityFocusOrigin = EventSystem.current.currentSelectedGameObject;
            _identityFocusFrame = Time.frameCount;
        }

        private void RememberName(string value) { if (_nameInput != null && !_nameInput.wasCanceled) _nameDraft = value; }
        private void RememberAge(string value) { if (_ageInput != null && !_ageInput.wasCanceled) _ageDraft = value; }
        private void EndNameEdit(string value) => EndIdentityEdit(_nameInput, value, ref _nameDraft);
        private void EndAgeEdit(string value) => EndIdentityEdit(_ageInput, value, ref _ageDraft);
        private void EndIdentityEdit(InputField input, string value, ref string draft)
        {
            if (input.wasCanceled)
            {
                // uGUI restores its activation-time text on Cancel. Keep the last committed edit, excluding IME composition.
                input.SetTextWithoutNotify(draft ?? string.Empty);
                _identityCancelFrame = Time.frameCount;
                ClearPendingIdentityFocus();
            }
            else draft = value;
            if (_isComposing) { _isComposing = false; _compositionFrame = Time.frameCount; }
        }

        private void BindIdentityKeyboard()
        {
            if (!_isCharacterSelection || _identityKeyboard == Keyboard.current) return;
            UnbindIdentityKeyboard();
            ClearIdentityNavigation();
            _identityKeyboard = Keyboard.current;
            if (_identityKeyboard == null) return;
            _identityKeyboard.onIMECompositionChange += IdentityCompositionChanged;
            _identityKeyboard.onTextInput += IdentityTextCommitted;
        }
        private void UnbindIdentityKeyboard()
        {
            if (_identityKeyboard == null) return;
            _identityKeyboard.onIMECompositionChange -= IdentityCompositionChanged;
            _identityKeyboard.onTextInput -= IdentityTextCommitted;
            _identityKeyboard = null;
        }
        private void IdentityCompositionChanged(IMECompositionString composition)
        {
            if (FocusedIdentityInput() == null && !_isComposing) return;
            _isComposing = composition.Count > 0;
            _compositionFrame = Time.frameCount;
        }
        private void IdentityTextCommitted(char character)
        {
            // Some IMEs commit text without sending a final empty composition event.
            if (_isComposing) { _isComposing = false; _compositionFrame = Time.frameCount; }
        }
        private void ClearPendingIdentityFocus() { _pendingIdentityFocus = null; _identityFocusOrigin = null; }
        private void ClearIdentityNavigation()
        { ClearPendingIdentityFocus(); _isComposing = false; _compositionFrame = -1; }

        public void SelectChoice(int index)
        {
            if (_isLoading || _starterDetailsOpen || _choiceIds == null || index < 0 || index >= _choiceIds.Length)
                return;
            if (!IsKnownChoice(_choiceIds[index]))
            {
                ShowError("This choice is unavailable.");
                return;
            }

            string previousId = _selectedId;
            _selectedId = _choiceIds[index];
            if(_isCharacterSelection&&AppRoot.Instance!=null&&AppRoot.Instance.SavedProfile.HasCharacter&&_selectedId!=AppRoot.Instance.SavedProfile.CharacterId)
            {_selectedId=AppRoot.Instance.SavedProfile.CharacterId;ShowError("Your saved adventurer is permanent for this journey.");RefreshPresentation();return;}
            if (!_isCharacterSelection)
            {
                AppRoot root = GetOrCreateAppRoot();
                // Retain the unsaved starter draft when returning to the adventurer screen.
                if (root.Profile.HasCharacter)
                    root.SelectStarter(_selectedId);
            }
            ShowError(string.Empty);
            RefreshPresentation();
            if (previousId != _selectedId)
                AevarethUiRuntime.PlayCue(_isCharacterSelection ? "sfx_ui_tab_switch" : "sfx_monster_card_select");
        }

        public void ConfirmSelection()
        {
            if (_isLoading || _starterDetailsOpen)
                return;
            if(RedirectCompletedStage())return;
            if (!ValidateChoices() || !IsKnownChoice(_selectedId))
            {
                ShowError("Choose an option before continuing.");
                return;
            }
            string characterName = string.Empty;
            int characterAge = 0;
            if (_isCharacterSelection && !TryGetCharacterDetails(out characterName, out characterAge))
                return;
            if (!CanLoadScene(_nextScenePath))
                return;

            _isLoading = true;
            ShowError(string.Empty);
            SetControlsInteractable(false);
            try
            {
                AppRoot root = GetOrCreateAppRoot();
                if (_isCharacterSelection)
                {
                    root.SelectCharacter(_selectedId);
                    root.SetCharacterDetails(characterName, characterAge);
                    if (!root.SaveCharacterSelection())
                    {
                        FailAction("Your adventurer could not be saved. Please try again.");
                        return;
                    }
                }
                else
                {
                    if (!root.Profile.HasCharacterDetails)
                    {
                        FailAction("Save your adventurer's name and age before choosing a companion.");
                        return;
                    }

                    root.SelectStarter(_selectedId);
                    if (!root.SaveStarterSelection())
                    {
                        FailAction("Your journey could not be saved. Please try again.");
                        return;
                    }
                }

                AevarethUiRuntime.PlayCue("sfx_ui_long_confirm");
                LoadScene(_nextScenePath);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
                FailAction("Your journey could not continue. Please try again.");
            }
        }

        public void GoBack()
        {
            if (!_isCharacterSelection) return; // The first bond has no back/reselection route.
            string destination=_isCharacterSelection?_backScenePath:JourneyStartup.TitleScene;
            if (_isLoading || !CanLoadScene(destination))
                return;

            _isLoading = true;
            ShowError(string.Empty);
            SetControlsInteractable(false);
            try
            {
                LoadScene(destination);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
                FailAction("The previous screen could not open. Please try again.");
            }
        }

        private void RestoreSelection()
        {
            if (_choiceIds == null || _choiceIds.Length == 0)
                return;

            AppRoot root = GetOrCreateAppRoot();
            JourneyProfile profile = root.Profile;
            string storedId = _isCharacterSelection ? profile.CharacterId : profile.StarterId;
            int storedIndex = Array.IndexOf(_choiceIds, storedId);
            if (storedIndex >= 0 && !(_isCharacterSelection && _hasIdentityDraft && !root.SavedProfile.HasCharacter))
                _selectedId = storedId;
            else if (Array.IndexOf(_choiceIds, _selectedId) < 0)
                // A new journey opens on the recommended companion; any saved or drafted choice still wins.
                _selectedId = !_isCharacterSelection && Array.IndexOf(_choiceIds, _recommendedId) >= 0 ? _recommendedId : _choiceIds[0];

            if (_isCharacterSelection)
            {
                if (!_hasIdentityDraft)
                {
                    _nameDraft = profile.CharacterName;
                    _ageDraft = profile.CharacterAge > 0 ? profile.CharacterAge.ToString(CultureInfo.InvariantCulture) : string.Empty;
                    _hasIdentityDraft = true;
                }
                if (_nameInput != null) _nameInput.SetTextWithoutNotify(_nameDraft);
                if (_ageInput != null) _ageInput.SetTextWithoutNotify(_ageDraft);
            }
            RefreshPresentation(true);
        }

        private bool ValidateChoices()
        {
            if (_choiceIds == null || _choiceIds.Length == 0 || _choiceButtons == null ||
                _choiceButtons.Length != _choiceIds.Length || _confirmButton == null)
                return false;

            for (int i = 0; i < _choiceIds.Length; i++)
            {
                if (!IsKnownChoice(_choiceIds[i]) || _choiceButtons[i] == null)
                    return false;
                for (int j = 0; j < i; j++)
                    if (_choiceIds[j] == _choiceIds[i])
                        return false;
            }
            return true;
        }

        private bool IsKnownChoice(string id)
        {
            return _isCharacterSelection
                ? JourneyProfile.IsValidCharacterId(id)
                : JourneyProfile.IsValidStarterId(id);
        }

        private void RefreshPresentation(bool immediate = false)
        {
            for (int i = 0; i < _choiceIds.Length; i++)
            {
                bool selected = _choiceIds[i] == _selectedId;
                if (!_isCharacterSelection && i < _choiceCards.Length && _choiceCards[i] != null)
                {
                    _choiceCards[i].Show(i < _choiceMonsters.Length ? _choiceMonsters[i] : null, 1, true, selected);
                    _choiceCards[i].HideHealth();
                    continue;
                }
                if (_choiceBorders != null && i < _choiceBorders.Length && _choiceBorders[i] != null)
                    _choiceBorders[i].color = selected ? _selectedColor : _idleColor;
                SetImageColor(_choicePanels, i, selected ? _selectedPanelColor : _idlePanelColor);
                ApplyThemeToChoice(i, selected);
                SetImageColor(_choicePortraits, i, _gilded || selected
                    ? Color.white : new Color(0.89f, 0.92f, 0.98f, 0.86f));
                SetImageColor(_choiceOrnaments, i, new Color(1f, 1f, 1f, selected ? 0.96f : 0.48f));
                Color accent = _choiceAccentColors != null && i < _choiceAccentColors.Length
                    ? _choiceAccentColors[i] : _selectedColor;
                accent.a = selected ? 1f : 0.46f;
                SetImageColor(_choiceAccents, i, accent);
                if (_choiceStateLabels != null && i < _choiceStateLabels.Length &&
                    _choiceStateLabels[i] != null)
                {
                    _choiceStateLabels[i].text = selected ? "SELECTED" : "SELECT";
                    if (i < _gildedChecks.Length && _gildedChecks[i] != null) _gildedChecks[i].SetActive(selected);
                    _choiceStateLabels[i].color = selected
                        ? _selectedColor : new Color(0.68f, 0.74f, 0.83f);
                }
            }

            string title;
            string description;
            GetChoiceDetails(_selectedId, out title, out description);
            if (!_isCharacterSelection) RefreshInsight(Array.IndexOf(_choiceIds, _selectedId));
            if (_detailTitle != null)
                _detailTitle.text = title;
            if (_detailDescription != null)
                _detailDescription.text = description;
            if (_confirmLabel != null)
                _confirmLabel.text = _gilded ? (_isCharacterSelection ? "Save & continue" : "Begin together") : _isCharacterSelection ? "SAVE & CONTINUE" : "BEGIN TOGETHER";
            if (_confirmButton != null)
                _confirmButton.interactable = !_isLoading && !_starterDetailsOpen && IsKnownChoice(_selectedId);
            int selectedIndex = Array.IndexOf(_choiceIds, _selectedId);
            if (_companionCarousel != null) _companionCarousel.FocusChoice(selectedIndex, immediate);
            if (_companionCarousel != null) _companionCarousel.ApplyNavigationHints();
            if(_carouselHint!=null)_carouselHint.text=(selectedIndex+1)+" / "+_choiceIds.Length;
            if (!_isCharacterSelection && selectedIndex >= 0)
            {
                var choice = _choiceButtons[selectedIndex];
                if (_confirmButton != null)
                {
                    var navigation = _confirmButton.navigation;
                    navigation.selectOnUp = choice;
                    if (_starterDetailsButton != null) navigation.selectOnLeft = navigation.selectOnRight = _starterDetailsButton;
                    _confirmButton.navigation = navigation;
                }
                if (_starterDetailsButton != null)
                {
                    var navigation = _starterDetailsButton.navigation;
                    navigation.selectOnUp = choice;
                    navigation.selectOnDown = _confirmButton;
                    _starterDetailsButton.navigation = navigation;
                    if (choice != null)
                    {
                        navigation = choice.navigation;
                        navigation.selectOnUp = _starterDetailsButton;
                        choice.navigation = navigation;
                    }
                }
            }
            if (_isCharacterSelection) AnimateCharacterPortraits(selectedIndex, immediate);
        }

        private void OnRectTransformDimensionsChange()
        {
            if (_starterDetailsOpen) FitStarterDetailsPortrait();
        }

        private void FitStarterDetailsPortrait()
        {
            if (_starterDetailsPortrait == null || _starterDetailsPortrait.sprite == null) return;
            MonsterSilhouetteLayout.FitInRect(_starterDetailsPortrait, _starterDetailsPortrait.sprite, new Rect(0, 0, 1, 1),
                _starterDetailsArtSlot.Resolve(_starterDetailsPortrait.rectTransform), MonsterSizeContext.Detail);
        }

        /// <summary>Stats at the starting level, the four opening moves with their learn levels, and the first-world matchup.</summary>
        private void RefreshInsight(int index)
        {
            for (int i = 0; i < _recommendedBadges.Length && i < _choiceIds.Length; i++)
                if (_recommendedBadges[i] != null) _recommendedBadges[i].SetActive(_choiceIds[i] == _recommendedId);
            MonsterDefinition monster = index >= 0 && index < _choiceMonsters.Length ? _choiceMonsters[index] : null;
            if (monster == null) return;
            // The first bond begins at GameBalance.StarterLevel (WorldSession.EnsureStarterLevel), so show those stats.
            int level = StartingLevel;
            if (_starterDetailsTitle != null) _starterDetailsTitle.text = monster.DisplayName + " · " + Elements.DisplayName(monster.Element);
            if (_starterDetailsLevel != null) _starterDetailsLevel.text = "Lv " + level;
            if (_starterDetailsPortrait != null)
            {
                var portrait = index < _choiceCards.Length && _choiceCards[index] != null ? _choiceCards[index].Portrait : null;
                _starterDetailsPortrait.sprite = portrait != null && portrait.sprite != null ? portrait.sprite : monster.GetFrontForLevel(level);
                _starterDetailsPortrait.enabled = _starterDetailsPortrait.sprite != null;
                FitStarterDetailsPortrait();
            }
            MonsterStats stats = MonsterStats.For(monster, level);
            string[] values = { stats.MaxHp.ToString(CultureInfo.InvariantCulture), stats.Offence.ToString(CultureInfo.InvariantCulture),
                stats.Defence.ToString(CultureInfo.InvariantCulture), (stats.CriticalChance * 100f).ToString("0.#", CultureInfo.InvariantCulture) + "%" };
            for (int i = 0; i < _statValues.Length && i < values.Length; i++)
                if (_statValues[i] != null) _statValues[i].text = values[i];
            if (_runes == null) _runes = Resources.Load<SkillRuneLibrary>("Aevareth/SkillRunes");
            var moves = SkillLearning.Progression(monster);
            for (int i = 0; i < _skillNames.Length; i++)
            {
                BattleSkill skill = i < moves.Count ? moves[i] : null;
                if (_skillNames[i] != null) _skillNames[i].text = skill != null ? skill.DisplayName : string.Empty;
                if (i < _skillLevels.Length && _skillLevels[i] != null)
                    _skillLevels[i].text = skill != null ? "Lv " + SkillLearning.UnlockLevel(monster, skill) : string.Empty;
                if (i < _skillIcons.Length && _skillIcons[i] != null)
                {
                    Sprite rune = skill != null && _runes != null ? _runes.Find(skill.Id) : null;
                    _skillIcons[i].sprite = rune;
                    _skillIcons[i].enabled = rune != null;
                }
            }
            if (_elementSkill != null)
            {
                BattleSkill own = null;
                foreach (BattleSkill skill in moves) if (skill.Element == monster.Element) { own = skill; break; }
                string summary = own != null ? "First " + Elements.DisplayName(monster.Element) + " skill · " +
                    own.DisplayName + " · Lv " + SkillLearning.UnlockLevel(monster, own) : "No " + Elements.DisplayName(monster.Element) + " skill yet";
                _elementSkill.text = _starterDetailsLevel != null ? summary : "Starts at Lv " + level + " · " + summary;
            }
            if (_insightAdvice != null)
            {
                string advice = string.Empty;
                if (_firstWorld != null)
                {
                    string world = _firstWorld.DisplayName, native = Elements.DisplayName(_firstWorld.Element), mine = Elements.DisplayName(monster.Element);
                    int taken = Elements.EffectivenessPercent(_firstWorld.Element, monster.Element);
                    advice = taken > 100 ? world + "'s " + native + " creatures deal extra damage to " + mine + "."
                        : taken < 100 ? "Resists " + world + "'s " + native + " creatures."
                        : "Takes normal damage from " + world + "'s " + native + " creatures.";
                }
                _insightAdvice.text = advice;
            }
        }

        private void ApplyThemeToChoice(int index, bool selected)
        {
            if (_gilded) return;
            AevarethUiTheme theme = AevarethUiRuntime.Theme;
            if (theme == null || _choicePanels == null || index >= _choicePanels.Length || _choicePanels[index] == null) return;
            Sprite sprite = theme.FindSprite("card");
            if (sprite == null) return;
            Image panel = _choicePanels[index];
            panel.sprite = sprite; panel.type = Image.Type.Sliced; panel.pixelsPerUnitMultiplier = 1f;
            panel.color = selected ? Color.white : new Color(.78f, .82f, .9f, 1f);
            if (_choiceOrnaments != null && index < _choiceOrnaments.Length && _choiceOrnaments[index] != null)
                _choiceOrnaments[index].enabled = false;
        }

        private bool TryGetCharacterDetails(out string characterName, out int characterAge)
        {
            characterName = _nameInput != null ? _nameInput.text : string.Empty;
            characterAge = 0;
            if (_nameInput == null || _ageInput == null)
            {
                ShowError("Your adventurer details are unavailable. Please return and try again.");
                return false;
            }
            if (string.IsNullOrWhiteSpace(characterName))
            {
                ShowError("Give your adventurer a name (1–24 characters).");
                FocusInput(_nameInput);
                return false;
            }
            if (!int.TryParse(_ageInput.text, NumberStyles.None, CultureInfo.InvariantCulture, out characterAge) ||
                characterAge < 1 || characterAge > 120)
            {
                ShowError("Enter an age from 1 to 120.");
                FocusInput(_ageInput);
                return false;
            }
            try
            {
                characterName = new JourneyProfile(_selectedId)
                    .WithCharacterDetails(characterName, characterAge).CharacterName;
                return true;
            }
            catch (ArgumentException)
            {
                ShowError("Use a name from 1 to 24 characters without line breaks.");
                FocusInput(_nameInput);
                return false;
            }
        }

        private static void FocusInput(InputField field)
        {
            field.Select();
            field.ActivateInputField();
        }

        private void AnimateCharacterPortraits(int selectedIndex, bool immediate)
        {
            if (_choicePortraits == null) return;
            if (_portraitAnimation != null) StopCoroutine(_portraitAnimation);
            _portraitAnimation = null;
            if (immediate || !isActiveAndEnabled || AevarethUiPreferences.ReducedMotion)
            {
                for (int i = 0; i < _choicePortraits.Length; i++)
                    if (_choicePortraits[i] != null)
                        _choicePortraits[i].rectTransform.localScale = Vector3.one * (i == selectedIndex ? 1.025f : 0.97f);
                return;
            }
            _portraitAnimation = StartCoroutine(EasePortraits(selectedIndex));
        }

        private IEnumerator EasePortraits(int selectedIndex)
        {
            var starts = new Vector3[_choicePortraits.Length];
            for (int i = 0; i < starts.Length; i++)
                if (_choicePortraits[i] != null) starts[i] = _choicePortraits[i].rectTransform.localScale;
            float elapsed = 0f;
            while (elapsed < 0.2f)
            {
                elapsed += Time.unscaledDeltaTime;
                float blend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / 0.2f));
                for (int i = 0; i < starts.Length; i++)
                    if (_choicePortraits[i] != null)
                        _choicePortraits[i].rectTransform.localScale = Vector3.LerpUnclamped(starts[i],
                            Vector3.one * (i == selectedIndex ? 1.025f : 0.97f), blend);
                yield return null;
            }
            _portraitAnimation = null;
        }

        private static void SetImageColor(Image[] images, int index, Color color)
        {
            if (images != null && index < images.Length && images[index] != null)
                images[index].color = color;
        }

        private void GetChoiceDetails(string id, out string title, out string description)
        {
            int index = Array.IndexOf(_choiceIds, id);
            MonsterDefinition monster = index >= 0 && index < _choiceMonsters.Length ? _choiceMonsters[index] : null;
            title = monster != null ? monster.GetFormName(1) + " · " + Elements.DisplayName(monster.Element) : "Choose your companion";
            switch (id)
            {
                case "wanderer":
                    title = "Wanderer";
                    description = "A fearless heart, drawn to the light beyond the horizon.";
                    break;
                case "wayfarer":
                    title = "Wayfarer";
                    description = "A curious soul, guided by starlight and untold stories.";
                    break;
                case "leafkit":
                    description = "A playful forest spirit. Small paws, boundless courage.";
                    break;
                case "aquafin":
                    description = "A gentle tideborn friend, with a heart as deep as the sea.";
                    break;
                case "flampio":
                    description = "A bright little spark, always ready to leap into adventure.";
                    break;
                default:
                    description = string.Empty;
                    break;
            }
        }

        private void FocusSelectedChoice()
        {
            int index = Array.IndexOf(_choiceIds, _selectedId);
            if (EventSystem.current != null && index >= 0 && index < _choiceButtons.Length &&
                _choiceButtons[index] != null)
                EventSystem.current.SetSelectedGameObject(_choiceButtons[index].gameObject);
        }

        private bool CanLoadScene(string path)
        {
            if (!string.IsNullOrWhiteSpace(path) && Application.CanStreamedLevelBeLoaded(path))
                return true;

            ShowError("This screen is unavailable. Please try again.");
            Debug.LogError($"Journey scene is not enabled in Build Settings: {path}", this);
            return false;
        }

        private static void LoadScene(string path)
        {
            if (GildedLoadingScreen.LoadSceneAsync(path, LoadSceneMode.Single) == null)
                throw new InvalidOperationException("Unity did not start loading the journey scene.");
        }

        private void FailAction(string message)
        {
            _isLoading = false;
            SetControlsInteractable(true);
            ShowError(message);
            FocusSelectedChoice();
        }

        private void ShowError(string message)
        {
            if (_errorLabel != null)
                _errorLabel.text = message;
        }

        private void SetControlsInteractable(bool interactable)
        {
            if (_choiceButtons != null)
                for(int i=0;i<_choiceButtons.Length;i++)
                    if (_choiceButtons[i] != null)
                        _choiceButtons[i].interactable = interactable&&(!_isCharacterSelection||AppRoot.Instance==null||!AppRoot.Instance.SavedProfile.HasCharacter||_choiceIds[i]==AppRoot.Instance.SavedProfile.CharacterId);
            if (_confirmButton != null)
                _confirmButton.interactable = interactable && !_starterDetailsOpen && IsKnownChoice(_selectedId);
            if (_starterDetailsButton != null) _starterDetailsButton.interactable = interactable && IsKnownChoice(_selectedId);
            if (_starterDetailsCloseButton != null) _starterDetailsCloseButton.interactable = interactable;
            if (_backButton != null)
                _backButton.interactable = interactable;
            if (_nameInput != null) _nameInput.interactable = interactable;
            if (_ageInput != null) _ageInput.interactable = interactable;
        }

        private void BindButtons()
        {
            UnbindButtons();
            if (_choiceButtons != null)
            {
                _listeningChoiceButtons = (Button[])_choiceButtons.Clone();
                _choiceListeners = new UnityAction[_listeningChoiceButtons.Length];
                for (int i = 0; i < _listeningChoiceButtons.Length; i++)
                {
                    int index = i;
                    _choiceListeners[i] = () => SelectChoice(index);
                    if (_listeningChoiceButtons[i] != null)
                        _listeningChoiceButtons[i].onClick.AddListener(_choiceListeners[i]);
                }
            }

            _listeningConfirmButton = _confirmButton;
            if (_listeningConfirmButton != null)
                _listeningConfirmButton.onClick.AddListener(ConfirmSelection);
            _listeningBackButton = _backButton;
            if (_listeningBackButton != null)
                _listeningBackButton.onClick.AddListener(GoBack);
            if (!_isCharacterSelection)
            {
                _listeningStarterDetailsButton = _starterDetailsButton;
                _listeningStarterDetailsCloseButton = _starterDetailsCloseButton;
                if (_listeningStarterDetailsButton != null) _listeningStarterDetailsButton.onClick.AddListener(OpenStarterDetails);
                if (_listeningStarterDetailsCloseButton != null) _listeningStarterDetailsCloseButton.onClick.AddListener(CloseStarterDetails);
            }
            if (!_isCharacterSelection) return;
            _listeningNameInput = _nameInput;
            _listeningAgeInput = _ageInput;
            if (_listeningNameInput != null)
            {
                _listeningNameInput.onSubmit.AddListener(SubmitName);
                _listeningNameInput.onValueChanged.AddListener(RememberName);
                _listeningNameInput.onEndEdit.AddListener(EndNameEdit);
            }
            if (_listeningAgeInput != null)
            {
                _listeningAgeInput.onSubmit.AddListener(SubmitAge);
                _listeningAgeInput.onValueChanged.AddListener(RememberAge);
                _listeningAgeInput.onEndEdit.AddListener(EndAgeEdit);
            }
        }

        private void UnbindButtons()
        {
            for (int i = 0; i < _listeningChoiceButtons.Length; i++)
                if (_listeningChoiceButtons[i] != null)
                    _listeningChoiceButtons[i].onClick.RemoveListener(_choiceListeners[i]);
            _listeningChoiceButtons = Array.Empty<Button>();
            _choiceListeners = Array.Empty<UnityAction>();
            if (_listeningConfirmButton != null)
                _listeningConfirmButton.onClick.RemoveListener(ConfirmSelection);
            if (_listeningBackButton != null)
                _listeningBackButton.onClick.RemoveListener(GoBack);
            _listeningConfirmButton = null;
            _listeningBackButton = null;
            if (_listeningStarterDetailsButton != null) _listeningStarterDetailsButton.onClick.RemoveListener(OpenStarterDetails);
            if (_listeningStarterDetailsCloseButton != null) _listeningStarterDetailsCloseButton.onClick.RemoveListener(CloseStarterDetails);
            _listeningStarterDetailsButton = _listeningStarterDetailsCloseButton = null;
            if (_listeningNameInput != null)
            {
                _listeningNameInput.onSubmit.RemoveListener(SubmitName);
                _listeningNameInput.onValueChanged.RemoveListener(RememberName);
                _listeningNameInput.onEndEdit.RemoveListener(EndNameEdit);
            }
            if (_listeningAgeInput != null)
            {
                _listeningAgeInput.onSubmit.RemoveListener(SubmitAge);
                _listeningAgeInput.onValueChanged.RemoveListener(RememberAge);
                _listeningAgeInput.onEndEdit.RemoveListener(EndAgeEdit);
            }
            _listeningNameInput = _listeningAgeInput = null;
        }

        private static AppRoot GetOrCreateAppRoot()
        {
            return AppRoot.Instance != null ? AppRoot.Instance : new GameObject("AppRoot").AddComponent<AppRoot>();
        }
        private bool RedirectCompletedStage()
        {
            AppRoot root=GetOrCreateAppRoot();
            if(!string.IsNullOrEmpty(root.ProfileLoadError)){ShowError(root.ProfileLoadError);SetControlsInteractable(false);return true;}
            var expected=_isCharacterSelection?JourneyOnboardingStage.CharacterSelection:JourneyOnboardingStage.StarterSelection;
            if(root.SavedProfile.OnboardingStage==expected){SetControlsInteractable(true);return false;}
            string destination=JourneyStartup.SceneFor(root.SavedProfile);
            if(!CanLoadScene(destination)){SetControlsInteractable(false);return true;}
            _isLoading=true;SetControlsInteractable(false);LoadScene(destination);return true;
        }
    }
}
