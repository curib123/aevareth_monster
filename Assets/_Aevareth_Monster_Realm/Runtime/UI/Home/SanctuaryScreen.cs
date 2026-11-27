using System;
using System.Collections.Generic;
using Aevareth.Adventure;
using Aevareth.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Native farm interactions; WorldSession owns every persistent mutation.</summary>
    public sealed class SanctuaryScreen : MonoBehaviour
    {
        [SerializeField] private RectTransform _safeRoot, _header, _footer, _collectionPanel, _assignmentPanel;
        [SerializeField] private ScrollRect _scroll;
        [SerializeField] private ScrollRect _assignmentScroll;
        [SerializeField] private RectTransform _terrain;
        [SerializeField] private HomeScreen _home;
        [SerializeField] private MonsterDefinition[] _catalog = Array.Empty<MonsterDefinition>();
        [SerializeField] private Button[] _paddocks = Array.Empty<Button>();
        [SerializeField] private Text[] _paddockLabels = Array.Empty<Text>();
        [SerializeField] private Image[] _residents = Array.Empty<Image>();
        [SerializeField] private Button _rest, _close, _withdraw, _modalRest, _spring, _recenter;
        [SerializeField] private Sprite[] _sprites = Array.Empty<Sprite>();
        [SerializeField] private Rect[] _visibleRects = Array.Empty<Rect>();
        [SerializeField] private Image _residentPreview;
        [SerializeField] private Text _residentInfo;
        [SerializeField] private GameObject _assignmentModal;
        [SerializeField] private RectTransform _rows;
        [SerializeField] private Button _rowTemplate;
        [SerializeField] private Text _objective, _status, _assignmentTitle, _assignmentStatus;
        private readonly List<Button> _createdRows = new List<Button>();
        private readonly List<UnityEngine.Events.UnityAction> _paddockActions = new List<UnityEngine.Events.UnityAction>();
        private int _selectedSlot;
        private Vector2 _lastSize;
        private Rect _lastSafe;
        private Vector2 _lastDisplay;
        private Canvas _layoutCanvas;
        private GameObject _lastFocus;
        private bool _backgroundPaused;
        private readonly Dictionary<Selectable,bool> _pausedControls = new Dictionary<Selectable,bool>();
        public bool IsAssignmentOpen => _assignmentModal != null && _assignmentModal.activeSelf;
        public ScrollRect Scroll => _scroll;
        private AppRoot Root => AppRoot.Instance;

        private void OnEnable()
        {
            for (int i = 0; i < _paddocks.Length; i++)
            {
                int slot = i; UnityEngine.Events.UnityAction action = () => OpenPaddock(slot);
                _paddockActions.Add(action); _paddocks[i].onClick.AddListener(action);
            }
            if (_rest != null) _rest.onClick.AddListener(Rest);
            if (_spring != null) _spring.onClick.AddListener(Rest);
            if (_modalRest != null) _modalRest.onClick.AddListener(Rest);
            if (_close != null) _close.onClick.AddListener(ClosePaddock);
            if (_withdraw != null) _withdraw.onClick.AddListener(Withdraw);
            if (_recenter != null) _recenter.onClick.AddListener(Recenter);
            ApplyLayout(); RefreshFarm();
        }
        private void Start() { ApplyLayout(); RefreshFarm(); if (_scroll != null) _scroll.normalizedPosition = new Vector2(0.5f, 0.75f); }
        private void OnDisable()
        {
            SetBackgroundBrowsing(true);
            for (int i = 0; i < _paddockActions.Count && i < _paddocks.Length; i++)
                _paddocks[i].onClick.RemoveListener(_paddockActions[i]);
            _paddockActions.Clear();
            if (_rest != null) _rest.onClick.RemoveListener(Rest);
            if (_spring != null) _spring.onClick.RemoveListener(Rest);
            if (_modalRest != null) _modalRest.onClick.RemoveListener(Rest);
            if (_close != null) _close.onClick.RemoveListener(ClosePaddock);
            if (_withdraw != null) _withdraw.onClick.RemoveListener(Withdraw);
            if (_recenter != null) _recenter.onClick.RemoveListener(Recenter);
            if (_assignmentModal != null) _assignmentModal.SetActive(false);
            ClearRows();
        }
        private void LateUpdate()
        {
            if (_layoutCanvas == null) _layoutCanvas = GetComponent<Canvas>();
            PortraitResponsiveLayout.GetDisplayBounds(_layoutCanvas, out Vector2 display, out Rect safe);
            if (((RectTransform)transform).rect.size != _lastSize || safe != _lastSafe || display != _lastDisplay) ApplyLayout();
            bool browse = _home == null || !_home.IsCollectionOpen;
            RefreshInputState();
            for (int i = 0; i < _residents.Length; i++)
                if (_residents[i] != null && _residents[i].enabled)
                {
                    float breath = MonsterIdleMotion.SampleScale(Time.unscaledTime,1.8f/(2f*Mathf.PI),.012f,i,AevarethUiPreferences.ReducedMotion).y - 1f;
                    _residents[i].rectTransform.localScale = new Vector3(1f - breath * .25f, 1f + breath, 1f);
                }
            GameObject currentFocus = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (currentFocus != null && currentFocus != _lastFocus && IsAssignmentOpen && currentFocus.transform.IsChildOf(_rows))
            {
                var row = currentFocus.transform as RectTransform;
                float top = -row.anchoredPosition.y - row.rect.height * (1f - row.pivot.y);
                float bottom = top + row.rect.height;
                float offset = _rows.anchoredPosition.y;
                if (top < offset) offset = top;
                else if (bottom > offset + _assignmentScroll.viewport.rect.height) offset = bottom - _assignmentScroll.viewport.rect.height;
                _assignmentScroll.StopMovement();
                _rows.anchoredPosition = new Vector2(_rows.anchoredPosition.x,
                    Mathf.Clamp(offset,0,Mathf.Max(0,_rows.rect.height - _assignmentScroll.viewport.rect.height)));
            }
            if (browse && currentFocus != null && currentFocus != _lastFocus && currentFocus.transform.IsChildOf(_terrain))
            {
                _scroll.StopMovement();
                var point = (Vector2)_scroll.viewport.InverseTransformPoint(currentFocus.transform.position);
                if (!_scroll.viewport.rect.Contains(point)) _terrain.anchoredPosition -= point - _scroll.viewport.rect.center;
            }
            _lastFocus = currentFocus;
            if (!IsAssignmentOpen || EventSystem.current == null) return;
            var input = EventSystem.current.currentInputModule as InputSystemUIInputModule;
            if (input != null && input.cancel?.action != null && input.cancel.action.WasPerformedThisFrame())
            { ClosePaddock(); return; }
            var focused = EventSystem.current.currentSelectedGameObject;
            if (focused == null || !focused.transform.IsChildOf(_assignmentModal.transform))
                EventSystem.current.SetSelectedGameObject(_close.gameObject);
        }
        private void SetBackgroundBrowsing(bool browse)
        {
            if (_backgroundPaused == !browse) return;
            _backgroundPaused = !browse;
            if (!browse)
            {
                foreach (Button button in _paddocks) PauseControl(button);
                PauseControl(_rest); PauseControl(_spring); PauseControl(_recenter);
            }
            else
            {
                foreach (var saved in _pausedControls) if (saved.Key != null) saved.Key.interactable = saved.Value;
                _pausedControls.Clear();
            }
        }
        public void RefreshInputState()
        {
            bool browse=_home==null||!_home.IsCollectionOpen;
            SetBackgroundBrowsing(browse);
            if(_scroll!=null&&_scroll.enabled!=browse){_scroll.StopMovement();_scroll.enabled=browse;}
        }
        private void PauseControl(Selectable control)
        {
            if (control == null || _pausedControls.ContainsKey(control)) return;
            _pausedControls.Add(control,control.interactable); control.interactable=false;
        }
        public void ApplyLayout()
        {
            if (_safeRoot == null || _scroll == null || _terrain == null) return;
            if (TryGetComponent<HomeLayout>(out var homeLayout)) homeLayout.ApplyBackgroundLayout();
            if (_layoutCanvas == null) _layoutCanvas = GetComponent<Canvas>();
            Canvas canvas = _layoutCanvas;
            Vector2 size = ((RectTransform)transform).rect.size;
            PortraitResponsiveLayout.GetDisplayBounds(canvas, out Vector2 display, out Rect safe);
            PortraitResponsiveMetrics metrics = PortraitResponsiveLayout.Calculate(size, display, safe);
            if (metrics.LogicalSize.x <= 0f || metrics.LogicalSize.y <= 0f) return;
            PortraitResponsiveLayout.ApplyRoot(_safeRoot, metrics);
            bool hubLayout = TryGetComponent<HomeHubScreen>(out _);
            Edge(_header, true, hubLayout ? 220f : 360f); Edge(_footer, false, hubLayout ? 274f : 472f);
            if (hubLayout)
            {
                if (_header != null) _header.anchoredPosition = new Vector2(0, -190f);
                if (_footer != null) _footer.anchoredPosition = new Vector2(0, 184f);
            }
            LayoutFarmControls(metrics.LogicalSize.x);
            var viewport = (RectTransform)_scroll.transform;
            viewport.anchorMin = Vector2.zero; viewport.anchorMax = Vector2.one;
            viewport.offsetMin = new Vector2(0, hubLayout ? 470f : 472f); viewport.offsetMax = new Vector2(0, hubLayout ? -420f : -360f);
            float terrainScale = Mathf.Max(1f, Mathf.Max(metrics.LogicalSize.x / 1240f,
                (metrics.LogicalSize.y - 832f) / 1860f));
            _terrain.sizeDelta = new Vector2(1240f, 1860f) * terrainScale;
            PortraitResponsiveLayout.FitPanel(_collectionPanel, metrics.ContentRect, metrics.Scale, metrics.LogicalSize - Vector2.one * 64f);
            PortraitResponsiveLayout.LayoutCollectionPanel(_collectionPanel);
            PortraitResponsiveLayout.FitPanel(_assignmentPanel, metrics.ContentRect, metrics.Scale, new Vector2(960f, 1360f));
            Canvas.ForceUpdateCanvases();
            Vector2 limit = Vector2.Max(Vector2.zero, (_terrain.rect.size - _scroll.viewport.rect.size) * .5f);
            Vector2 position = _terrain.anchoredPosition;
            _terrain.anchoredPosition = new Vector2(Mathf.Clamp(position.x, -limit.x, limit.x), Mathf.Clamp(position.y, -limit.y, limit.y));
            _lastSize = size; _lastSafe = safe; _lastDisplay = display;
        }

        private void LayoutFarmControls(float width)
        {
            if (TryGetComponent<HomeHubScreen>(out _))
            {
                PortraitResponsiveLayout.Place(_rest != null ? (RectTransform)_rest.transform : null, width * .35f, 182f, width * .65f - 32f, 112f);
                PortraitResponsiveLayout.Place(_recenter != null ? (RectTransform)_recenter.transform : null, width * .84f, 182f, width * .28f - 32f, 112f);
                if (_status != null) PortraitResponsiveLayout.Place(_status.rectTransform, width * .5f, 62f, width - 64f, 92f);
                if (_objective != null) PortraitResponsiveLayout.Place(_objective.rectTransform, width * .5f, 60f, width - 100f, 90f);
                if (_spring != null) ((RectTransform)_spring.transform).sizeDelta = new Vector2(350f, 132f);
                return;
            }
            if (_header != null)
            {
                PortraitResponsiveLayout.Place(_header.Find("EditPartyButton") as RectTransform, width * .865f, 112f, width * .19f, 132f);
                PortraitResponsiveLayout.Place(_header.Find("ReturnToTitleButton") as RectTransform, width * .865f, 260f, width * .19f, 132f);
                if (_objective != null) PortraitResponsiveLayout.Place(_objective.rectTransform, width * .39f, 64f, width * .66f, 104f);
            }
            if (_footer != null)
            {
                float gap = 18f, inset = 32f, available = width - inset * 2f;
                float third = (available - gap * 2f) / 3f;
                string[] names = { "CompanionsButton", "MonsterCodexButton", "ExploreButton" };
                for (int i = 0; i < names.Length; i++)
                    PortraitResponsiveLayout.Place(_footer.Find(names[i]) as RectTransform,
                        inset + third * .5f + i * (third + gap), 384f, third, 132f);
                PortraitResponsiveLayout.Place(_rest != null ? (RectTransform)_rest.transform : null,
                    inset + available * .35f, 236f, available * .7f - gap * .5f, 132f);
                PortraitResponsiveLayout.Place(_recenter != null ? (RectTransform)_recenter.transform : null,
                    width - inset - available * .15f, 236f, available * .3f - gap * .5f, 132f);
                if (_status != null) PortraitResponsiveLayout.Place(_status.rectTransform, inset + available * .33f, 88f, available * .66f, 108f);
                PortraitResponsiveLayout.Place(_footer.Find("PresentationSettingsButton") as RectTransform,
                    width - 172f, 88f, 280f, 132f);
            }
            if (_spring != null) ((RectTransform)_spring.transform).sizeDelta = new Vector2(350f, 132f);
        }
        public void Recenter()
        {
            if (_scroll == null || (_home != null && _home.IsCollectionOpen)) return;
            _scroll.StopMovement(); _scroll.normalizedPosition = new Vector2(.5f,.75f);
        }
        private static void Edge(RectTransform rect, bool top, float height)
        {
            if (rect == null) return;
            rect.anchorMin = new Vector2(0, top ? 1 : 0); rect.anchorMax = new Vector2(1, top ? 1 : 0);
            rect.pivot = new Vector2(0.5f, top ? 1 : 0); rect.anchoredPosition = Vector2.zero; rect.sizeDelta = new Vector2(0, height);
        }
        public void ConfigureSpriteBounds(Sprite[] sprites, Rect[] visibleRects)
        {
            if(sprites == null || visibleRects == null || sprites.Length != visibleRects.Length) throw new ArgumentException("Every resident sprite needs bounds.");
            _sprites=(Sprite[])sprites.Clone(); _visibleRects=(Rect[])visibleRects.Clone();
        }
        public void PlaceResident(int slot, Sprite sprite)
        {
            if(slot<0 || slot>=_residents.Length || _residents[slot]==null) return;
            Rect bounds = new Rect(0,0,1,1);
            for(int i=0;i<Mathf.Min(_sprites.Length,_visibleRects.Length);i++) if(_sprites[i]==sprite) { bounds=_visibleRects[i]; break; }
            MonsterSilhouetteLayout.Fit(_residents[slot],sprite,bounds,new Vector2(180,130),new Vector2(190,205),MonsterSizeContext.Sanctuary);
        }
        public void RefreshFarm()
        {
            if (Root == null) return;
            WorldProgress progress = Root.World.Progress;
            if (_objective != null) _objective.text = Root.World.GetQuestObjective();
            var recovery = FarmRecoverySummary.Capture(progress, Root.World.GetOwnedMonsters(Root.Profile.StarterId, _catalog));
            SetStatus(recovery.Hint);
            string recoverLabel = "RECOVER" + (recovery.NeedingRecovery > 0 ? " " + recovery.NeedingRecovery : string.Empty) + " · FREE";
            if (_rest != null) _rest.GetComponentInChildren<Text>().text = recoverLabel;
            if (_spring != null) _spring.GetComponentInChildren<Text>().text = recoverLabel;
            if (_modalRest != null) _modalRest.GetComponentInChildren<Text>().text = recoverLabel;
            string[] names = { "WILDFLOWER MEADOW", "PEARLWATER POND", "SUNWARM STABLE" };
            for (int i = 0; i < _paddockLabels.Length; i++)
            {
                string id = Root.World.GetAvailableFarmResidentId(i, _catalog); MonsterDefinition monster = Find(id);
                int stage = monster != null ? progress.GetMonsterStage(monster) : 1;
                PlaceResident(i,monster != null ? (Root.World.IsMonsterSleeping(monster) ? monster.GetBackForStage(stage) : monster.GetFrontForStage(stage)) : null);
                _paddockLabels[i].text = names[i] + "\n" + (monster == null ? string.IsNullOrEmpty(id) ? "Place a companion" : id + " · resident" :
                    monster.GetFormName(stage) + "  " + progress.GetMonsterHp(monster) + "/" + progress.GetMonsterStats(monster).MaxHp + " HP · " +
                    FarmRecoverySummary.UsesLabel(progress, monster));
            }
        }
        public void OpenPaddock(int slot)
        {
            if (TryGetComponent<HomeHubScreen>(out var hub) && !hub.IsSanctuary) return;
            if (Root == null || IsAssignmentOpen || (_home != null && _home.IsCollectionOpen)) return;
            _selectedSlot = slot; ClearRows(); _assignmentModal.SetActive(true);
            _home?.RefreshPresentationModalState();
            bool occupied = !string.IsNullOrEmpty(Root.World.GetAvailableFarmResidentId(slot, _catalog));
            _withdraw.gameObject.SetActive(occupied);
            _modalRest.gameObject.SetActive(occupied);
            _assignmentScroll.gameObject.SetActive(!occupied);
            _residentPreview.gameObject.SetActive(occupied); _residentInfo.gameObject.SetActive(occupied);
            RefreshResident();
            _assignmentTitle.text = occupied ? "A companion at home" : "Choose a companion";
            _assignmentStatus.text = occupied ? "Rest at Home or camp restores HP and move uses for free. Withdraw this companion to travel." : "Choose any owned companion. Rest at Home or camp restores every owned companion for free.";
            if (!occupied)
            {
                foreach (var monster in Root.World.GetOwnedMonsters(Root.Profile.StarterId, _catalog))
                {
                    Button row = Instantiate(_rowTemplate, _rows, false); _createdRows.Add(row);
                    row.name = "FarmAssign_" + monster.Id;
                    string id = monster.Id;
                    row.GetComponentInChildren<Text>(true).text = monster.GetFormName(Root.World.Progress.GetMonsterStage(monster)) + "  ·  HP " + Root.World.Progress.GetMonsterHp(monster) +
                        "/" + Root.World.Progress.GetMonsterStats(monster).MaxHp + " · " + FarmRecoverySummary.UsesLabel(Root.World.Progress, monster);
                    row.interactable = !Root.World.Progress.IsResting(id);
                    row.onClick.AddListener(() => Assign(id)); row.gameObject.SetActive(true);
                }
            }
            Canvas.ForceUpdateCanvases();
            var navigation = new List<Button> { _close };
            if (occupied) navigation.Add(_withdraw);
            if (occupied) navigation.Add(_modalRest);
            foreach (var row in _createdRows) if (row.interactable) navigation.Add(row);
            for (int i = 0; i < navigation.Count; i++)
                navigation[i].navigation = new Navigation { mode = Navigation.Mode.Explicit,
                    selectOnUp = navigation[(i + navigation.Count - 1) % navigation.Count],
                    selectOnDown = navigation[(i + 1) % navigation.Count],
                    selectOnLeft = navigation[(i + navigation.Count - 1) % navigation.Count],
                    selectOnRight = navigation[(i + 1) % navigation.Count] };
            if (_assignmentScroll != null) _assignmentScroll.verticalNormalizedPosition = 1;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(_close.gameObject);
        }
        public void Assign(string id)
        {
            if (Root == null || !IsAssignmentOpen) return;
            if (!Root.World.TryAssignFarm(_selectedSlot, id, Root.Profile.StarterId, _catalog))
            { _assignmentStatus.text = Root.World.LastError; return; }
            ClosePaddock(); RefreshFarm();
            SetStatus("Your companion is settled in. " + FarmRecoverySummary.Capture(Root.World.Progress,
                Root.World.GetOwnedMonsters(Root.Profile.StarterId, _catalog)).Hint);
        }
        public void Withdraw()
        {
            if (Root == null || !IsAssignmentOpen) return;
            if (!Root.World.TryWithdrawFarm(_selectedSlot)) { _assignmentStatus.text = Root.World.LastError; return; }
            ClosePaddock(); RefreshFarm(); SetStatus("Your companion is ready to travel. Select it in the Home collection.");
        }
        public void Rest()
        {
            if (TryGetComponent<HomeHubScreen>(out var hub) && !hub.IsSanctuary) return;
            if (Root == null || (_home != null && _home.IsCollectionOpen && !IsAssignmentOpen)) return;
            var before = FarmRecoverySummary.Capture(Root.World.Progress, Root.World.GetOwnedMonsters(Root.Profile.StarterId, _catalog));
            bool success = Root.World.TryRecoverCompanions(Root.Profile.StarterId, _catalog);
            string message = success ? before.RecoveryMessage : Root.World.LastError;
            if (success && Root.World.Progress.HasStoryFlag("concord-homecoming")) message = "Story complete. " + message;
            RefreshFarm(); RefreshResident();
            SetStatus(message);
            if (IsAssignmentOpen) _assignmentStatus.text = message;
        }
        private void RefreshResident()
        {
            if (Root == null || _residentPreview == null) return;
            var progress = Root.World.Progress;
            string id = Root.World.GetAvailableFarmResidentId(_selectedSlot, _catalog); var resident = Find(id);
            int stage = resident != null ? progress.GetMonsterStage(resident) : 1;
            Sprite sprite = resident != null ? (Root.World.IsMonsterSleeping(resident) ? resident.GetBackForStage(stage) : resident.GetFrontForStage(stage)) : null;
            Rect bounds=new Rect(0,0,1,1);
            for(int i=0;i<Mathf.Min(_sprites.Length,_visibleRects.Length);i++)if(_sprites[i]==sprite){bounds=_visibleRects[i];break;}
            MonsterSilhouetteLayout.Fit(_residentPreview,sprite,bounds,new Vector2(_assignmentPanel.rect.width*.5f,_assignmentPanel.rect.height*.46f),new Vector2(430,300),MonsterSizeContext.Sanctuary);
            if (_residentInfo != null) _residentInfo.text = resident != null ? resident.GetFormName(stage) + "  ·  Lv. " +
                progress.GetMonsterLevel(id) + "  ·  HP " + progress.GetMonsterHp(resident) + "/" +
                progress.GetMonsterStats(resident).MaxHp + " · " + FarmRecoverySummary.UsesLabel(progress, resident) : id;
        }
        public void ClosePaddock()
        {
            if (_assignmentModal != null) _assignmentModal.SetActive(false); ClearRows();
            _home?.RefreshPresentationModalState();
            RefreshInputState();
            if (isActiveAndEnabled && EventSystem.current != null && _selectedSlot < _paddocks.Length)
                EventSystem.current.SetSelectedGameObject(_paddocks[_selectedSlot].gameObject);
        }
        private MonsterDefinition Find(string id) { foreach (var m in _catalog) if (m != null && m.Id == id) return m; return null; }
        private void SetStatus(string value) { if (_status != null) _status.text = value; }
        private void ClearRows()
        {
            foreach (var row in _createdRows) if (row != null)
            { row.onClick.RemoveAllListeners(); row.gameObject.SetActive(false); if (Application.isPlaying) Destroy(row.gameObject); else DestroyImmediate(row.gameObject); }
            _createdRows.Clear();
        }
    }
}
