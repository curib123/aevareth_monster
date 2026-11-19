using System;
using System.Collections.Generic;
using Aevareth.Adventure;
using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>
    /// Shows a saved story change in the playable course: a path blocked by dark vines, a machine that is dark, a polluted spring.
    /// The stages, their art, colliders and tints are authored in the course prefab. This presenter only reads which main-story
    /// steps are saved as finished and shows the matching stage; it never grants, saves or decides anything.
    /// A step finished in this session plays its change once as a short animation (after any dialogue closes). After a restart,
    /// a battle or a load the course simply appears in its saved state.
    /// </summary>
    public sealed class PlatformerStoryProp : MonoBehaviour
    {
        [Serializable]
        public struct Tint
        {
            public SpriteRenderer Renderer;
            public Color Color;
        }

        /// <summary>One look of the prop. Stage 0 is the story before any step is finished.</summary>
        [Serializable]
        public sealed class Stage
        {
            [Tooltip("Objects shown in this stage. They fade in and out when the stage changes.")]
            public GameObject[] Show = Array.Empty<GameObject>();
            [Tooltip("Colliders that are solid only in this stage (an obstacle that really blocks the path).")]
            public Collider2D[] Solid = Array.Empty<Collider2D>();
            [Tooltip("Renderer colors this stage settles on (for example a dim, lifeless landmark and its lit self).")]
            public Tint[] Tints = Array.Empty<Tint>();
        }

        [SerializeField] private string _worldId;
        [SerializeField] private string _localJob;
        [SerializeField] private Transform _arrivingObject;
        [SerializeField] private Vector2 _arrivalOffset;
        [Tooltip("Main-story step ids, in story order. Stage N is shown when exactly the first N of them are finished.")]
        [SerializeField] private string[] _steps = Array.Empty<string>();
        [SerializeField] private Stage[] _stages = Array.Empty<Stage>();
        [Tooltip("Where the quest marker goes when this prop is the objective (a map location id). Empty when an NPC carries it.")]
        [SerializeField] private string _markerLocationId;
        [SerializeField] private ParticleSystem _burst;
        [SerializeField] private string _cue = "sfx_world_puzzle_success";
        [SerializeField, Min(.1f)] private float _transitionSeconds = 1.25f;
        [Tooltip("A solid stage blocks a player coming from the left. A player already standing beyond it (an earlier save) is let back through, and it closes again once they are this far to its left.")]
        [SerializeField, Min(0f)] private float _gateReopenDistance = 2.5f;

        private WorldMapScreen _owner;
        private int _shown = -1;
        private int _from, _to;
        private float _time = -1f;
        private Color[] _fromTints = Array.Empty<Color>();
        private bool _bound;
        private PlatformerStoryPresentation _presentation;
        private Camera _workerCamera;
        private readonly HashSet<Collider2D> _passed = new HashSet<Collider2D>();
        private readonly Dictionary<GameObject, SpriteRenderer[]> _renderers = new Dictionary<GameObject, SpriteRenderer[]>();
        private WorldProgress _lastProgress;
        private int _savedStage;
        private string _workerIdentity;
        private SpriteRenderer[] _workerArtwork = Array.Empty<SpriteRenderer>();

        public string WorldId => _worldId;
        public string MarkerLocationId => _markerLocationId;
        public int StageCount => _stages != null ? _stages.Length : 0;
        public int ShownStage => _shown;
        public bool IsTransitioning => _time >= 0f;
        public bool IsPresentationPaused => _owner == null || _owner.IsModalOpen;
        public float RestorationProgress => IsTransitioning && _to == StageCount - 1
            ? Mathf.Clamp01(_time / _transitionSeconds) : _shown == StageCount - 1 ? 1f : 0f;
        public string[] Steps => _steps;

        public void BindOwner(WorldMapScreen owner)
        {
            _owner = owner;
            _lastProgress = null;
            if (!string.IsNullOrEmpty(_localJob) && _stages.Length > 1)
            {
                _presentation = GetComponentInParent<PlatformerStoryPresentation>();
                _workerCamera = GetComponentInParent<PlatformerAdventureView>()?.CourseCamera;
                _workerIdentity = RealmAdventureCatalog.Load()?.FindActivity(_localJob)?.Speaker;
                // The working stage adds the resident to the same damaged landmark shown before acceptance.
                foreach (var obj in _stages[1].Show)
                    if (obj != null && !Contains(_stages[0].Show, obj)) _workerArtwork = Renderers(obj);
            }
            _shown = -1;
            _time = -1f;
            _bound = true;
            Refresh(true);
        }

        private void OnEnable()
        {
            _shown = -1;
            _time = -1f;
            if (_bound) Refresh(true);
        }

        /// <summary>How many of this prop's steps are finished in the saved story, counted in order.</summary>
        public int SavedStage()
        {
            var progress = _owner != null ? _owner.PlatformerProgress : null;
            if (progress == null || _steps == null) return 0;
            if (ReferenceEquals(_lastProgress, progress)) return _savedStage;
            _lastProgress = progress;
            if (!string.IsNullOrEmpty(_localJob))
            {
                _savedStage = _owner.IsStoryStepComplete(_localJob) ? 2 :
                    progress.HasStoryFlag(WorldSession.LocalJobActiveFlag(_localJob)) ? 1 : 0;
                return _savedStage;
            }
            int stage = 0;
            for (int i = 0; i < _steps.Length; i++)
            {
                if (!_owner.IsStoryStepComplete(_steps[i])) break;
                stage = i + 1;
            }
            _savedStage = Mathf.Min(stage, Mathf.Max(0, StageCount - 1));
            return _savedStage;
        }

        /// <summary>True when the stage change should still be shown as an animation: its step finished in this session.</summary>
        private bool ChangePending(int stage) =>
            stage > 0 && stage - 1 < _steps.Length && _owner != null && _owner.HasPendingStoryChange(_steps[stage - 1]);

        private void LateUpdate()
        {
            if (!_bound || _owner == null || StageCount == 0) return;
            if (_workerArtwork.Length > 0 && _workerArtwork[0].gameObject.activeInHierarchy && _presentation != null)
            {
                // A resident with an active story role elsewhere still has only one body in this world.
                bool show = !_presentation.IsResidentOnScreen(_workerIdentity, _workerCamera);
                foreach (var part in _workerArtwork)
                    if (part.enabled != show) part.enabled = show;
            }
            if (_time >= 0f)
            {
                if (AevarethUiPreferences.ReducedMotion) { FinishTransition(); UpdateGates(); return; }
                if (_owner.IsModalOpen) return;
                _time += Time.deltaTime;
                float t = Mathf.Clamp01(_time / _transitionSeconds);
                ApplyTransition(Mathf.SmoothStep(0f, 1f, t));
                if (t >= 1f) FinishTransition();
                return;
            }
            Refresh(false);
            UpdateGates();
        }

        /// <summary>
        /// A barrier that really blocks the road must never trap a player who is already on its far side (a save made before the story
        /// changed): while they stand beyond it the barrier lets them walk back, and it closes behind them once they are clear on the near side.
        /// </summary>
        private void UpdateGates()
        {
            if (_shown < 0 || _stages == null || _shown >= _stages.Length) return;
            var solids = _stages[_shown].Solid;
            if (solids == null || solids.Length == 0) return;
            if (_presentation == null) _presentation = GetComponentInParent<PlatformerStoryPresentation>();
            Transform body = _presentation != null ? _presentation.Player : null;
            if (body == null) return;
            Vector2 player = body.position;
            foreach (var solid in solids)
            {
                if (!(solid is BoxCollider2D box)) continue;
                float center = box.transform.TransformPoint(box.offset).x;
                float half = box.size.x * Mathf.Abs(box.transform.lossyScale.x) * .5f;
                if (_passed.Contains(solid))
                {
                    if (player.x < center - half - _gateReopenDistance) { _passed.Remove(solid); solid.enabled = true; }
                }
                else if (solid.enabled && player.x > center + half + .15f)
                {
                    _passed.Add(solid);
                    solid.enabled = false;
                }
            }
        }

        /// <summary>True while a solid stage lets the player through because they are on its far side. For tests and diagnostics.</summary>
        public bool IsLettingPlayerThrough => _passed.Count > 0;

        /// <summary>Shown stage equals the saved stage and nothing is animating. The course view clears session changes once all props settle.</summary>
        public bool IsSettled => _bound && _time < 0f && (StageCount == 0 || _shown == SavedStage());

        private void Refresh(bool initial)
        {
            if (_owner == null || StageCount == 0) return;
            int saved = SavedStage();
            // A step finished in this session shows its "before" first, then changes in front of the player.
            if (initial && _shown < 0) Snap(ChangePending(saved) ? saved - 1 : saved);
            if (saved == _shown) return;
            if (saved < _shown) { Snap(saved); return; }
            int next = _shown + 1;
            // A change from an earlier session is simply shown as saved.
            if (!ChangePending(next)) { Snap(saved); return; }
            // Wait for dialogue and menus to close so the change is actually seen.
            if (_owner.IsModalOpen) return;
            if (AevarethUiPreferences.ReducedMotion)
            {
                Snap(saved);
                if (!string.IsNullOrEmpty(_cue)) AevarethUiRuntime.PlayCue(_cue);
                return;
            }
            Begin(next);
        }

        private void Snap(int stage)
        {
            _shown = stage;
            _time = -1f;
            _passed.Clear();
            for (int i = 0; i < _stages.Length; i++)
            {
                bool on = i == stage;
                var s = _stages[i];
                foreach (var go in s.Show) if (go != null) { go.SetActive(Contains(_stages[stage].Show, go)); SetAlpha(go, 1f); }
                foreach (var c in s.Solid) if (c != null) c.enabled = on;
            }
            foreach (var tint in _stages[stage].Tints) if (tint.Renderer != null) tint.Renderer.color = tint.Color;
            if (_arrivingObject != null) _arrivingObject.localPosition = Vector3.zero;
        }

        private void Begin(int stage)
        {
#if AEVARETH_ADVENTURE_PROFILE
            _profileTransitionStart = Core.AdventurePlaytestProfile.Now;
#endif
            _passed.Clear();
            _from = _shown;
            _to = stage;
            _time = 0f;
            var from = _stages[_from];
            var to = _stages[_to];
            if (_arrivingObject != null) _arrivingObject.localPosition = _arrivalOffset;
            foreach (var go in to.Show) if (go != null && !Contains(from.Show, go)) { go.SetActive(true); SetAlpha(go, 0f); }
            // The new stage's solid colliders switch on at once; the old stage's stay solid until the change is over.
            foreach (var c in to.Solid) if (c != null) c.enabled = true;
            if (_fromTints.Length < to.Tints.Length) Array.Resize(ref _fromTints, to.Tints.Length);
            for (int i = 0; i < to.Tints.Length; i++)
                _fromTints[i] = to.Tints[i].Renderer != null ? to.Tints[i].Renderer.color : Color.white;
            if (_burst != null && !AevarethUiPreferences.ReducedFlash) _burst.Play();
            if (!string.IsNullOrEmpty(_cue)) AevarethUiRuntime.PlayCue(_cue);
        }

        private void ApplyTransition(float t)
        {
            var from = _stages[_from];
            var to = _stages[_to];
            if (_arrivingObject != null) _arrivingObject.localPosition = _arrivalOffset * (1f - t);
            foreach (var go in from.Show) if (go != null && !Contains(to.Show, go)) SetAlpha(go, 1f - t);
            foreach (var go in to.Show) if (go != null && !Contains(from.Show, go)) SetAlpha(go, t);
            for (int i = 0; i < to.Tints.Length; i++)
                if (to.Tints[i].Renderer != null) to.Tints[i].Renderer.color = Color.Lerp(_fromTints[i], to.Tints[i].Color, t);
        }

        private void FinishTransition()
        {
#if AEVARETH_ADVENTURE_PROFILE
            if (_profileTransitionStart > 0 && _to > 0 && _to <= _steps.Length)
                Core.AdventurePlaytestProfile.Record("restoration", _steps[_to - 1], _profileTransitionStart);
#endif
            _shown = _to;
            _time = -1f;
            Snap(_to);
        }

#if AEVARETH_ADVENTURE_PROFILE
        private double _profileTransitionStart;
#endif

        private static bool Contains(GameObject[] list, GameObject item)
        {
            if (list == null) return false;
            foreach (var go in list) if (go == item) return true;
            return false;
        }

        private SpriteRenderer[] Renderers(GameObject root)
        {
            if (!_renderers.TryGetValue(root, out var sprites))
            {
                sprites = root.GetComponentsInChildren<SpriteRenderer>(true);
                _renderers.Add(root, sprites);
            }
            return sprites;
        }

        private void SetAlpha(GameObject go, float alpha)
        {
            foreach (var renderer in Renderers(go))
            {
                var c = renderer.color;
                c.a = alpha;
                renderer.color = c;
            }
        }

        /// <summary>Shows one stage at once, with no story and no animation. For editor previews and tests only.</summary>
        public void PreviewStage(int stage)
        {
            if (_stages == null || stage < 0 || stage >= _stages.Length) return;
            Snap(stage);
        }

        /// <summary>World-space bounds of what is currently shown, for the quest marker. False while nothing is visible.</summary>
        public bool TryGetShownBounds(out Bounds bounds)
        {
            bounds = default;
            if (_shown < 0 || _stages == null || _shown >= _stages.Length) return false;
            bool any = false;
            foreach (var go in _stages[_shown].Show)
            {
                if (go == null || !go.activeInHierarchy) continue;
                foreach (var renderer in Renderers(go))
                {
                    if (renderer.sprite == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
                    if (!any) { bounds = renderer.bounds; any = true; } else bounds.Encapsulate(renderer.bounds);
                }
            }
            return any;
        }

        private void OnValidate()
        {
            _lastProgress = null;
            if (_stages != null && _steps != null && _stages.Length != _steps.Length + 1 && _stages.Length != 0)
                Debug.LogWarning("PlatformerStoryProp needs one more stage than steps.", this);
        }
    }
}
