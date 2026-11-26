using System;
using System.Collections.Generic;
using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>
    /// Fullscreen, ever-changing scene behind the title and loading screens. It cross-fades between the catalog's
    /// world scenes (each shown once before any repeats), drifts the painting slowly, and puts a random NPC and a
    /// random monster stage from that world in front of it. It binds sprites and animates only; the hierarchy, the
    /// character band and all tuning are authored in its prefab.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WorldSceneBackdrop : MonoBehaviour
    {
        [Serializable]
        public sealed class Layer
        {
            public CanvasGroup Group;
            [Tooltip("Scaled and panned for the slow drift; holds the background.")]
            public RectTransform Zoom;
            public Image Background;
            [Tooltip("Envelope-parent fitter, so the painting always covers the whole screen.")]
            public AspectRatioFitter Fit;
            [Tooltip("The strip of the screen the characters stand in.")]
            public RectTransform Band;
            public Image Npc, Monster;
            [NonSerialized] public float StartedAt, Seed;
            [NonSerialized] public int EntryIndex = -1;
            [NonSerialized] public int StageRank;
            [NonSerialized] public int StageCount = 1;
            [NonSerialized] public int StageNumber = 3;
            [NonSerialized] public Rect MonsterVisible = new Rect(0f, 0f, 1f, 1f);
        }

        [SerializeField] private WorldSceneCatalog _catalog;
        [SerializeField] private Layer[] _layers = Array.Empty<Layer>();
        [Tooltip("World id to show first; blank starts on a random scene.")]
        [SerializeField] private string _firstSceneId = string.Empty;
        [SerializeField, Min(.5f)] private float _secondsPerScene = 7f;
        [SerializeField, Min(.05f)] private float _fadeSeconds = 1.2f;
        [SerializeField, Range(0f, .25f)] private float _drift = .08f;
        [SerializeField, Range(.2f, 1f)] private float _npcHeight = .95f;
        [Tooltip("Height of a final-stage monster's visible body as a share of the character band; earlier stages are smaller.")]
        [SerializeField, Range(.2f, 1f)] private float _monsterBody = .55f;
        [Tooltip("How far above the bottom of the band the monster's feet stand, as a share of the band height. The NPC portrait is cropped at the bottom, so it keeps the very bottom edge.")]
        [SerializeField, Range(0f, .3f)] private float _monsterFloor = .06f;
        [Tooltip("How far the NPC portrait sinks below the bottom of the band, as a share of the band height. A host with a plate over the bottom edge uses this to tuck the portrait's cropped edge behind the plate.")]
        [SerializeField, Range(0f, .3f)] private float _npcSink;
        [Tooltip("Where in the band the NPC and the monster stand (0 left, 1 right).")]
        [SerializeField, Range(0f, 1f)] private float _npcX = .24f, _monsterX = .74f;

        private static Sprite s_lastMonster;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => s_lastMonster = null;

        private readonly List<int> _bag = new List<int>();
        private int _active, _last = -1, _shown;
        private float _transitionAt = float.NegativeInfinity;
        private bool _started;
        private Vector2 _bandSize;

        public string CurrentSceneId => EntryOf(_layers.Length > 0 ? _layers[_active] : null)?.WorldId ?? string.Empty;
        public int ScenesShown => _shown;
        public bool IsFading => _transitionAt > float.NegativeInfinity;
        public Sprite CurrentNpc => _layers.Length > 0 && _layers[_active].Npc != null ? _layers[_active].Npc.sprite : null;
        public Sprite CurrentMonster => _layers.Length > 0 && _layers[_active].Monster != null ? _layers[_active].Monster.sprite : null;
        public float SecondsPerScene { get => _secondsPerScene; set => _secondsPerScene = Mathf.Max(.5f, value); }
        public float FadeSeconds { get => _fadeSeconds; set => _fadeSeconds = Mathf.Max(.05f, value); }
        public WorldSceneCatalog Catalog => _catalog;

        private WorldSceneCatalog.Entry EntryOf(Layer layer) =>
            layer != null && _catalog != null && layer.EntryIndex >= 0 && layer.EntryIndex < _catalog.Entries.Length ?
                _catalog.Entries[layer.EntryIndex] : null;

        private void OnEnable()
        {
            _started = false; _transitionAt = float.NegativeInfinity; _bag.Clear(); _last = -1; _shown = 0;
            if (_catalog == null || _catalog.Entries.Length == 0 || _layers.Length < 2) return;
            int first = _catalog.IndexOf(_firstSceneId);
            if (first < 0) first = NextIndex();
            else { RefillBag(); _bag.Remove(first); _last = first; } // the chosen first scene is not repeated until all others have shown
            _active = 0;
            for (int i = 0; i < _layers.Length; i++) { if (_layers[i].Group != null) _layers[i].Group.alpha = i == 0 ? 1f : 0f; }
            Bind(_layers[0], first);
            _started = true; _shown = 1;
        }

        private void Update()
        {
            if (!_started) return;
            float now = Time.unscaledTime;
            bool reduced = AevarethUiPreferences.ReducedMotion;
            float fade = reduced ? Mathf.Min(.25f, _fadeSeconds) : _fadeSeconds;
            var front = _layers[_active]; var back = _layers[1 - _active];
            if (IsFading)
            {
                float t = Mathf.Clamp01((now - _transitionAt) / fade);
                float eased = t * t * (3f - 2f * t);
                if (back.Group != null) back.Group.alpha = eased;
                if (t >= 1f)
                {
                    if (front.Group != null) front.Group.alpha = 0f;
                    _active = 1 - _active; _transitionAt = float.NegativeInfinity; _shown++;
                    front = _layers[_active]; back = _layers[1 - _active];
                }
            }
            else if (now - front.StartedAt >= _secondsPerScene)
            {
                BeginTransition(back, now);
            }
            Animate(front, now, reduced);
            if (IsFading || back.Group != null && back.Group.alpha > 0f) Animate(back, now, reduced);
        }

        /// <summary>Starts the next scene right away (a loading screen that finishes early still ends on a fresh one).</summary>
        public void ShowNext()
        {
            if (!_started || IsFading) return;
            BeginTransition(_layers[1 - _active], Time.unscaledTime);
        }

        // The incoming layer fades in on top of the one leaving, so there is never a see-through moment.
        private void BeginTransition(Layer incoming, float now)
        {
            Bind(incoming, NextIndex());
            if (incoming.Group != null) { incoming.Group.alpha = 0f; incoming.Group.transform.SetAsLastSibling(); }
            _transitionAt = now;
        }

        // A shuffled bag shows every scene once before any repeats, and never the same scene twice in a row.
        private int NextIndex()
        {
            if (_bag.Count == 0) RefillBag();
            int next = _bag[_bag.Count - 1]; _bag.RemoveAt(_bag.Count - 1);
            _last = next;
            return next;
        }

        private void RefillBag()
        {
            _bag.Clear();
            for (int i = 0; i < _catalog.Entries.Length; i++) _bag.Add(i);
            for (int i = _bag.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                (_bag[i], _bag[j]) = (_bag[j], _bag[i]);
            }
            // The next scene taken is the last element; never let it equal the scene just shown.
            if (_bag.Count > 1 && _bag[_bag.Count - 1] == _last)
                (_bag[0], _bag[_bag.Count - 1]) = (_bag[_bag.Count - 1], _bag[0]);
        }

        private void Bind(Layer layer, int entryIndex)
        {
            var entry = _catalog.Entries[entryIndex];
            layer.EntryIndex = entryIndex; layer.StartedAt = Time.unscaledTime; layer.Seed = UnityEngine.Random.value * 10f;
            if (layer.Background != null)
            {
                layer.Background.sprite = entry.Background;
                layer.Background.enabled = entry.Background != null;
                if (layer.Fit != null && entry.Background != null)
                    layer.Fit.aspectRatio = entry.Background.rect.width / Mathf.Max(1f, entry.Background.rect.height);
            }
            bool characters = !entry.HideCharacters;
            if (layer.Npc != null)
            {
                var npc = characters && entry.Npcs.Length > 0 ? entry.Npcs[UnityEngine.Random.Range(0, entry.Npcs.Length)] : null;
                layer.Npc.sprite = npc; layer.Npc.enabled = npc != null;
            }
            layer.StageRank = 0; layer.StageCount = 1; layer.StageNumber = 3; layer.MonsterVisible = new Rect(0f, 0f, 1f, 1f);
            if (layer.Monster != null)
            {
                Sprite monster = null;
                if (characters && entry.Monsters.Length > 0)
                {
                    // A random native monster each time; the one shown last is skipped so two loadings in a row never match.
                    WorldSceneCatalog.MonsterShot shot = null;
                    for (int attempt = 0; attempt < 6; attempt++)
                    {
                        shot = entry.Monsters[UnityEngine.Random.Range(0, entry.Monsters.Length)];
                        if (entry.Monsters.Length < 2 || shot == null || shot.Stages.Length == 0 || shot.Stages[0] != s_lastMonster) break;
                    }
                    if (shot != null && shot.Stages.Length > 0)
                    {
                        layer.StageCount = shot.Stages.Length;
                        layer.StageRank = UnityEngine.Random.Range(0, shot.Stages.Length);
                        monster = shot.Stages[layer.StageRank];
                        if (layer.StageRank < shot.StageNumbers.Length) layer.StageNumber = Mathf.Clamp(shot.StageNumbers[layer.StageRank], 1, MonsterGrowth.MaxEvolutionStage);
                        if (layer.StageRank < shot.Visible.Length && shot.Visible[layer.StageRank].width > .01f && shot.Visible[layer.StageRank].height > .01f)
                            layer.MonsterVisible = shot.Visible[layer.StageRank];
                    }
                }
                if (monster != null) s_lastMonster = monster;
                layer.Monster.sprite = monster; layer.Monster.enabled = monster != null;
            }
            LayoutCharacters(layer);
        }

        // The shared presentation policy's stage multipliers (docs/monster-sizing.md), so a later form stands taller.
        private static readonly float[] StageSize = { .5f, .67f, .85f };
        // Side-to-side pan as a share of the screen width, and the extra scale that keeps it covered:
        // each side gains (PanOverscan / 2) of the width, which exceeds the largest pan.
        private const float PanShare = .016f, PanOverscan = .04f;

        private void LayoutCharacters(Layer layer)
        {
            if (layer.Band == null) return;
            float height = layer.Band.rect.height, width = layer.Band.rect.width;
            if (height <= 0f) return;
            PlaceNpc(layer.Npc, _npcX, height * _npcHeight, -height * _npcSink);
            if (layer.Monster == null || layer.Monster.sprite == null) return;
            // Size the visible body, not the padded frame, then stand it on the floor of the band.
            float body = height * _monsterBody * StageSize[layer.StageNumber - 1] / StageSize[StageSize.Length - 1];
            var visible = layer.MonsterVisible;
            var rect = layer.Monster.rectTransform;
            float aspect = layer.Monster.sprite.rect.width / Mathf.Max(1f, layer.Monster.sprite.rect.height);
            float imageHeight = body / Mathf.Max(.05f, visible.height);
            float imageWidth = imageHeight * aspect;
            float widest = width * .46f;
            if (visible.width * imageWidth > widest)
            {
                float shrink = widest / (visible.width * imageWidth);
                imageHeight *= shrink; imageWidth *= shrink;
            }
            rect.anchorMin = rect.anchorMax = new Vector2(_monsterX, 0f);
            rect.pivot = new Vector2(.5f, 0f);
            rect.sizeDelta = new Vector2(imageWidth, imageHeight);
            rect.anchoredPosition = new Vector2((.5f - (visible.x + visible.width * .5f)) * imageWidth, -visible.y * imageHeight + height * _monsterFloor);
            layer.Monster.preserveAspect = true; layer.Monster.raycastTarget = false;
        }

        private static void PlaceNpc(Image image, float x, float height, float y)
        {
            if (image == null || image.sprite == null) return;
            var rect = image.rectTransform;
            float aspect = image.sprite.rect.width / Mathf.Max(1f, image.sprite.rect.height);
            rect.anchorMin = rect.anchorMax = new Vector2(x, 0f);
            rect.pivot = new Vector2(.5f, 0f);
            rect.anchoredPosition = new Vector2(0f, y);
            rect.sizeDelta = new Vector2(height * aspect, height);
            image.preserveAspect = true; image.raycastTarget = false;
        }

        private void Animate(Layer layer, float now, bool reduced)
        {
            if (layer.Band != null && layer.Band.rect.size != _bandSize) { _bandSize = layer.Band.rect.size; LayoutCharacters(layer); }
            float age = now - layer.StartedAt;
            if (layer.Zoom != null)
            {
                // Slow push-in with a small pan, different for every scene.
                // The built-in overscan is always larger than the pan, so the painting never uncovers an edge.
                float progress = Mathf.Clamp01(age / (_secondsPerScene + _fadeSeconds));
                float zoom = reduced ? 1f : 1f + PanOverscan + _drift * progress;
                layer.Zoom.localScale = new Vector3(zoom, zoom, 1f);
                float pan = reduced ? 0f : Mathf.Sin(layer.Seed + age * .35f) * PanShare * layer.Zoom.rect.width;
                layer.Zoom.anchoredPosition = new Vector2(pan, 0f);
            }
            if (layer.Monster != null && layer.Monster.enabled)
            {
                float breath = reduced ? 0f : Mathf.Sin(layer.Seed + age * 2.2f) * .015f;
                layer.Monster.rectTransform.localScale = new Vector3(1f - breath * .4f, 1f + breath, 1f);
            }
            if (layer.Npc != null && layer.Npc.enabled)
                layer.Npc.rectTransform.localRotation = Quaternion.Euler(0f, 0f, reduced ? 0f : Mathf.Sin(layer.Seed + age * .9f) * .6f);
        }
    }
}
