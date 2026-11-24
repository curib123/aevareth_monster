using System;
using System.Collections.Generic;
using Aevareth.Adventure;
using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>Shows authored course characters and encounter art for the current saved story state.</summary>
    [DefaultExecutionOrder(80)]
    public sealed class PlatformerStoryPresentation : MonoBehaviour
    {
        [Serializable]
        public struct Actor
        {
            public GameObject Visual;
            public Collider2D Trigger;
            public string WorldId;
            public string LocationId;
            public string AlternativeLocationId;
            public string Identity;
            [Tooltip("Optional scenario spawn id. Empty retains the existing actor's visibility rules.")]
            public string ScenarioSpawnId;
            [Tooltip("Optional main-story step id. Once it is finished the character stays in the world (idle, no trigger) instead of leaving.")]
            public string StaysAfterStepId;
            [Tooltip("Shown in place of the original individual after this reserve has been discovered.")]
            public GameObject PracticeSign;
        }

        [SerializeField] private WorldMapScreen _owner;
        [SerializeField] private Transform _player;
        [SerializeField] private Actor[] _actors = Array.Empty<Actor>();
        private WorldProgress _progress;
        private bool _scenarioMode;
        private int _scenarioRevision = -1;
        private int _scenarioCatalogRevision = -1;
        private bool[] _available, _needsTrigger;
        private ScenarioSpawnDefinition[] _scenarioSpawns;
        private float _lastPlayerX, _reviewAt;
        private readonly Dictionary<GameObject, (SpriteRenderer[] Sprites, Renderer[] Labels)> _renderers =
            new Dictionary<GameObject, (SpriteRenderer[], Renderer[])>();
        private readonly Dictionary<string, int> _nearest = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<Transform, ResidentVisual> _residentVisuals = new Dictionary<Transform, ResidentVisual>();
        private readonly Dictionary<string, ResidentVisual> _visibleResidents =
            new Dictionary<string, ResidentVisual>(StringComparer.OrdinalIgnoreCase);
        private Camera _residentCamera;
        private string _objective;

        private sealed class ResidentVisual
        {
            public readonly string Identity;
            public readonly List<SpriteRenderer> Parts = new List<SpriteRenderer>();
            public SpriteRenderer Body;

            public ResidentVisual(string identity) => Identity = identity;
        }

        private static readonly Dictionary<string, string> ResidentAliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Lira, Grove Keeper"] = "lira",
            ["Lira and the Ten Keepers"] = "lira",
            ["A Lantern Road Tender"] = "shelter-tender",
            ["The Practical Keeper"] = "practical-keeper",
            ["The Neighbor's Witness"] = "neighbor-witness",
            ["The Shrine Sentinel"] = "sentinel"
        };

        /// <summary>The course's player, used to pick the nearest copy of a character and to let a player through a story barrier.</summary>
        internal Transform Player => _player;

        internal static string CanonicalResidentIdentity(string identity)
        {
            if (string.IsNullOrWhiteSpace(identity)) return string.Empty;
            identity = identity.Trim();
            return ResidentAliases.TryGetValue(identity, out string canonical) ? canonical : identity;
        }

        internal void RegisterResidentVisual(string identity, Transform body, SpriteRenderer artwork)
        {
            identity = CanonicalResidentIdentity(identity);
            if (identity.Length == 0 || body == null || artwork == null) return;
            if (!_residentVisuals.TryGetValue(body, out var visual))
            {
                visual = new ResidentVisual(identity);
                _residentVisuals.Add(body, visual);
            }
            if (visual.Body == null || artwork.transform == body) visual.Body = artwork;
            if (!visual.Parts.Contains(artwork)) visual.Parts.Add(artwork);
        }

        private void RefreshResidentVisibility()
        {
            if (_residentCamera == null || _residentVisuals.Count == 0) return;
            _visibleResidents.Clear();
            foreach (var visual in _residentVisuals.Values)
            {
                if (!IsArtworkOnScreen(visual.Body)) continue;
                if (!_visibleResidents.TryGetValue(visual.Identity, out var current) || PreferResident(visual.Body, current.Body))
                    _visibleResidents[visual.Identity] = visual;
            }
            if (_visibleResidents.Count > 0)
                foreach (var actor in _nearest)
                    if (_visibleResidents.ContainsKey(actor.Key) && IsCastOnScreen(_actors[actor.Value].Visual))
                        _visibleResidents.Remove(actor.Key);

            foreach (var visual in _residentVisuals.Values)
            {
                bool show = _visibleResidents.TryGetValue(visual.Identity, out var visible) && visible == visual;
                foreach (var part in visual.Parts)
                    if (part != null && part.forceRenderingOff == show) part.forceRenderingOff = !show;
            }
        }

        private bool PreferResident(SpriteRenderer candidate, SpriteRenderer current)
        {
            // During a stage change both bodies can be active. Keep the one that is further through its fade-in.
            if (!Mathf.Approximately(candidate.color.a, current.color.a)) return candidate.color.a > current.color.a;
            return _player != null && Mathf.Abs(candidate.transform.position.x - _player.position.x) <
                Mathf.Abs(current.transform.position.x - _player.position.x);
        }

        private bool IsCastOnScreen(GameObject visual)
        {
            if (visual == null || !visual.activeInHierarchy) return false;
            var parts = Artwork(visual);
            foreach (var body in parts.Sprites)
                if (!body.forceRenderingOff && IsArtworkOnScreen(body)) return true;
            return false;
        }

        private bool IsArtworkOnScreen(SpriteRenderer artwork)
        {
            if (artwork == null || !artwork.enabled || !artwork.gameObject.activeInHierarchy ||
                artwork.sprite == null || artwork.color.a <= .01f ||
                (_residentCamera.cullingMask & (1 << artwork.gameObject.layer)) == 0) return false;
            Bounds bounds = artwork.bounds;
            Vector3 lower = _residentCamera.WorldToViewportPoint(bounds.min);
            Vector3 upper = _residentCamera.WorldToViewportPoint(bounds.max);
            return upper.z > 0f && lower.x < 1f && upper.x > 0f && lower.y < 1f && upper.y > 0f;
        }

        public void BindOwner(WorldMapScreen owner)
        {
            _owner = owner;
            _progress = null;
            _residentCamera = GetComponent<PlatformerAdventureView>()?.CourseCamera;
            GetComponentInChildren<PlatformerAmbientFlights>(true)?.Bind(owner);
            foreach (var patrol in GetComponentsInChildren<PlatformerResidentPatrol>(true)) patrol.Bind(owner);
        }

        /// <summary>World bounds of the visible character (sprites only, not labels) shown for a location. False while none is shown.</summary>
        public bool TryGetVisibleBounds(string worldId, string locationId, out Bounds bounds)
        {
            bounds = default;
            if (_actors == null || string.IsNullOrEmpty(locationId)) return false;
            foreach (var actor in _actors)
            {
                if (actor.Visual == null || !actor.Visual.activeInHierarchy ||
                    !string.Equals(actor.WorldId, worldId, StringComparison.Ordinal)) continue;
                bool match = string.Equals(actor.LocationId, locationId, StringComparison.Ordinal) ||
                    !string.IsNullOrEmpty(actor.AlternativeLocationId) &&
                    string.Equals(actor.AlternativeLocationId, locationId, StringComparison.Ordinal);
                if (!match) continue;
                bool any = false;
                var parts = Artwork(actor.Visual);
                foreach (var renderer in parts.Sprites)
                {
                    if (renderer.sprite == null || !renderer.enabled || renderer.forceRenderingOff || !renderer.gameObject.activeInHierarchy) continue;
                    if (!any) { bounds = renderer.bounds; any = true; } else bounds.Encapsulate(renderer.bounds);
                }
                if (!any) continue;
                // The title label floats above the head. The marker goes above the label, never over its words.
                float top = bounds.max.y;
                foreach (var label in parts.Labels)
                    if (label.enabled && label.gameObject.activeInHierarchy)
                        // A text mesh has no size until it has been drawn once; until then assume a two-line label.
                        top = Mathf.Max(top, label.bounds.size.y > .01f ? label.bounds.max.y : label.transform.position.y + .55f);
                bounds.max = new Vector3(bounds.max.x, top, bounds.max.z);
                return true;
            }
            return false;
        }

        private (SpriteRenderer[] Sprites, Renderer[] Labels) Artwork(GameObject visual)
        {
            if (_renderers.TryGetValue(visual,out var parts)) return parts;
            parts = (visual.GetComponentsInChildren<SpriteRenderer>(true),
                Array.FindAll(visual.GetComponentsInChildren<Renderer>(true),
                    r => !(r is SpriteRenderer) && r.name.StartsWith("Location Label",StringComparison.Ordinal)));
            _renderers.Add(visual,parts);
            return parts;
        }

        private void OnEnable()
        {
            _progress = null;
            Refresh();
        }

        private void LateUpdate()
        {
            // Resolve residents after the camera and landmark motion have moved for this frame.
            Refresh();
            RefreshResidentVisibility();
        }

        private void OnDisable()
        {
            foreach (var visual in _residentVisuals.Values)
                foreach (var part in visual.Parts)
                    if (part != null) part.forceRenderingOff = false;
        }

        private void Refresh()
        {
            WorldProgress progress = _owner != null ? _owner.PlatformerProgress : null;
            if (progress == null || _actors == null) return;
            bool scenarioMode = _owner.PlatformerScenariosEnabled;
            int catalogRevision = scenarioMode ? _owner.PlatformerScenarioCatalogRevision : -1;
            bool stateChanged = !ReferenceEquals(progress, _progress) || _available == null || _available.Length != _actors.Length ||
                _scenarioSpawns == null || _scenarioSpawns.Length != _actors.Length || _scenarioMode != scenarioMode ||
                scenarioMode && (_scenarioRevision != RealmWorldStory.Revision || _scenarioCatalogRevision != catalogRevision);
            float x = _player != null ? _player.position.x : 0f;
            if (!stateChanged && Mathf.Abs(x - _lastPlayerX) < .12f && Time.unscaledTime < _reviewAt) return;
            _lastPlayerX = x;
            _reviewAt = Time.unscaledTime + .25f;
            if (stateChanged)
            {
                _progress = progress;
                _scenarioMode = scenarioMode;
                _scenarioRevision = RealmWorldStory.Revision;
                _scenarioCatalogRevision = catalogRevision;
                if (_available == null || _available.Length != _actors.Length || _scenarioSpawns == null ||
                    _scenarioSpawns.Length != _actors.Length)
                {
                    _available = new bool[_actors.Length];
                    _needsTrigger = new bool[_actors.Length];
                    _scenarioSpawns = new ScenarioSpawnDefinition[_actors.Length];
                }
                _owner.TryGetPlatformerGuideLocation(out _, out _objective);
                for (int i = 0; i < _actors.Length; i++)
                {
                    var actor = _actors[i];
                    if (actor.Trigger != null && actor.Trigger.TryGetComponent<PlatformerStoryPoint>(out var point))
                        point.BindScenarioSpawn(actor.ScenarioSpawnId);
                    _scenarioSpawns[i] = null;
                    if (!string.IsNullOrEmpty(actor.ScenarioSpawnId))
                    {
                        var spawn = _owner.GetPlatformerSpawnDefinition(actor.ScenarioSpawnId);
                        _scenarioSpawns[i] = spawn;
                        string location = spawn != null && spawn.LocationId == actor.AlternativeLocationId
                            ? actor.AlternativeLocationId : actor.LocationId;
                        bool foundSpawn = _owner.TryGetPlatformerActorState(actor.WorldId, location, actor.ScenarioSpawnId,
                            out bool spawnVisible, out bool spawnTrigger);
                        _available[i] = actor.Visual != null && foundSpawn && spawnVisible;
                        _needsTrigger[i] = _available[i] && spawnTrigger;
                        if (actor.PracticeSign != null) actor.PracticeSign.SetActive(false);
                        continue;
                    }
                    bool found = _owner.TryGetPlatformerActorState(actor.WorldId, actor.LocationId, out bool visible, out bool needed);
                    if (!string.IsNullOrWhiteSpace(actor.AlternativeLocationId) &&
                        _owner.TryGetPlatformerActorState(actor.WorldId, actor.AlternativeLocationId, out bool otherVisible, out bool otherNeeded))
                    {
                        found = true;
                        visible |= otherVisible;
                        needed |= otherNeeded;
                    }
                    // A finished step can leave a friendly character standing quietly.
                    bool stays = !scenarioMode && found && !string.IsNullOrEmpty(actor.StaysAfterStepId) && _owner.IsStoryStepComplete(actor.StaysAfterStepId) &&
                        !_owner.IsPlatformerCreatureLocation(actor.WorldId, actor.LocationId);
                    bool reserve = !scenarioMode && actor.PracticeSign != null && found && progress.HasCompleted(actor.WorldId, actor.LocationId);
                    if (actor.PracticeSign != null) actor.PracticeSign.SetActive(reserve);
                    _available[i] = found && visible && !reserve || stays;
                    _needsTrigger[i] = found ? needed && (!stays || visible) : actor.Trigger != null && actor.Trigger.enabled;
                }
                // The session selects the main-story slot. Keep a second visual of that same spawn from duplicating it in a scene.
                int primary = -1;
                for (int i = 0; i < _actors.Length; i++)
                    if (_available[i] && ScenarioSpawnSelector.IsPreferredPrimary(_scenarioSpawns[i],
                        primary < 0 ? null : _scenarioSpawns[primary])) primary = i;
                for (int i = 0; i < _actors.Length; i++)
                    if (i != primary && IsScenarioPrimary(i)) _available[i] = _needsTrigger[i] = false;
            }

            _nearest.Clear();
            for (int i = 0; i < _actors.Length; i++)
            {
                var actor = _actors[i];
                if (!_available[i] || actor.Visual == null) continue;
                string identity = ActorIdentity(i);
                if (identity.Length == 0) continue;
                if (!_nearest.TryGetValue(identity, out int previous)) { _nearest.Add(identity, i); continue; }
                var other = _actors[previous];
                bool isTarget = !string.IsNullOrEmpty(_objective) && (actor.LocationId == _objective || actor.AlternativeLocationId == _objective);
                bool otherTarget = !string.IsNullOrEmpty(_objective) && (other.LocationId == _objective || other.AlternativeLocationId == _objective);
                bool isCloser = _player != null && Mathf.Abs(actor.Visual.transform.position.x - x) <
                    Mathf.Abs(other.Visual.transform.position.x - x);
                bool primary = IsScenarioPrimary(i), otherPrimary = IsScenarioPrimary(previous);
                if (primary != otherPrimary ? primary : isTarget != otherTarget ? isTarget : isCloser) _nearest[identity] = i;
            }
            for (int i = 0; i < _actors.Length; i++)
            {
                var actor = _actors[i];
                bool scenarioActor = !string.IsNullOrEmpty(actor.ScenarioSpawnId);
                if (actor.Visual == null)
                {
                    if (scenarioActor && actor.Trigger != null) actor.Trigger.enabled = false;
                    continue;
                }
                bool show = _available[i];
                string identity = ActorIdentity(i);
                if (show && identity.Length > 0) show = _nearest[identity] == i;
                if (show && (stateChanged || !actor.Visual.activeSelf)) RefreshWildArtwork(actor, _scenarioSpawns[i]);
                if (actor.Visual.activeSelf != show) actor.Visual.SetActive(show);
                bool enableTrigger = _needsTrigger[i] && (scenarioActor ? show : !_available[i] || show);
                if (actor.Trigger != null && actor.Trigger.enabled != enableTrigger) actor.Trigger.enabled = enableTrigger;
            }
        }

        private void RefreshWildArtwork(Actor actor, ScenarioSpawnDefinition spawn)
        {
            string location = spawn != null ? spawn.LocationId : actor.LocationId;
            if (!_owner.TryGetPlatformerMonsterPresentation(actor.WorldId, location, out var monster, out _, out int stage) &&
                (spawn != null || string.IsNullOrEmpty(actor.AlternativeLocationId) ||
                !_owner.TryGetPlatformerMonsterPresentation(actor.WorldId, actor.AlternativeLocationId, out monster, out _, out stage))) return;
            var sprite = monster.GetCanonicalForStage(stage);
            var policy = MonsterStageSizing.Load();
            if (sprite == null || policy == null) return;
            var parts = Artwork(actor.Visual);
            SpriteRenderer body = null;
            foreach (var renderer in parts.Sprites)
            {
                if (!policy.TryGetForm(renderer.sprite, out _)) continue;
                // Encounter sockets own one monster body. Leave props, residents and composite artwork intact.
                if (body != null) return;
                body = renderer;
            }
            if (body == null || body.sprite == sprite || body.drawMode != SpriteDrawMode.Simple ||
                body.GetComponentInChildren<Collider2D>(true) != null) return;

            policy.TryGetForm(body.sprite, out var previous);
            bool faceRight = (previous.Monster.GetBattlePresentationForStage(previous.Stage).DefaultFacing == MonsterFacing.Right) != body.flipX;
            Vector3 ground = body.transform.TransformPoint(WildGroundPoint(body, policy));
            body.sprite = sprite;
            body.flipX = monster.ShouldFlipForStage(stage, faceRight);
            Vector2 fullSize = policy.FitSpriteSize(sprite, new Rect(0, 0, 1, 1),
                policy.WorldReferenceSize * policy.MaximumScale, MonsterSizeContext.World);
            Vector3 worldScale = body.transform.lossyScale;
            Bounds bounds = sprite.bounds;
            if (bounds.size.x > 0f && bounds.size.y > 0f && Mathf.Abs(worldScale.x) > .000001f && Mathf.Abs(worldScale.y) > .000001f)
            {
                Vector3 local = body.transform.localScale;
                body.transform.localScale = new Vector3(local.x * fullSize.x / (bounds.size.x * Mathf.Abs(worldScale.x)),
                    local.y * fullSize.y / (bounds.size.y * Mathf.Abs(worldScale.y)), local.z);
            }
            body.transform.position += ground - body.transform.TransformPoint(WildGroundPoint(body, policy));
            // Keep the authored caption styling and shadow offset while allowing a larger rolled form.
            var label = actor.Visual.transform.Find("Location Label");
            Rect visible = policy.VisibleBounds(sprite, new Rect(0, 0, 1, 1));
            float top = float.NegativeInfinity;
            foreach (Vector2 corner in new[] { visible.min, visible.max,
                new Vector2(visible.xMin, visible.yMax), new Vector2(visible.xMax, visible.yMin) })
                top = Mathf.Max(top, body.transform.TransformPoint(WildSpritePoint(body, corner)).y);
            float rise = label != null ? top + .15f - label.position.y : 0f;
            if (rise > 0f)
                foreach (var caption in parts.Labels) caption.transform.position += Vector3.up * rise;
        }

        private static Vector3 WildGroundPoint(SpriteRenderer renderer, MonsterStageSizing policy)
        {
            Rect visible = policy.VisibleBounds(renderer.sprite, new Rect(0, 0, 1, 1));
            return WildSpritePoint(renderer, policy.GroundContact(renderer.sprite, visible));
        }

        private static Vector3 WildSpritePoint(SpriteRenderer renderer, Vector2 point)
        {
            Bounds bounds = renderer.sprite.bounds;
            return new Vector3((bounds.min.x + bounds.size.x * point.x) * (renderer.flipX ? -1f : 1f),
                (bounds.min.y + bounds.size.y * point.y) * (renderer.flipY ? -1f : 1f), 0f);
        }

        private bool IsScenarioPrimary(int index) => _scenarioSpawns[index]?.Role == ScenarioSpawnRole.PrimaryNpc;

        private string ActorIdentity(int index)
        {
            var actor = _actors[index];
            var spawn = _scenarioSpawns[index];
            return string.IsNullOrEmpty(actor.ScenarioSpawnId) ? CanonicalResidentIdentity(actor.Identity) :
                spawn != null && !string.IsNullOrWhiteSpace(spawn.Identity) ? spawn.Identity : actor.ScenarioSpawnId;
        }
    }
}
