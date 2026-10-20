using System;
using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    [Serializable]
    public sealed class ExplorationAvatarFrame
    {
        public Rect Pixels;
        public Vector2 Pivot;
        public Vector2[] Outline = Array.Empty<Vector2>();
    }

    /// <summary>Grounded four-direction character animation using distinct illustrated whole-body poses.</summary>
    public sealed class ExplorationAvatarView : MonoBehaviour
    {
        [SerializeField] private Image _portrait;
        [SerializeField] private Texture2D _wandererAtlas;
        [SerializeField] private Texture2D _wayfarerAtlas;
        [SerializeField] private ExplorationAvatarFrame[] _wandererFrames = Array.Empty<ExplorationAvatarFrame>();
        [SerializeField] private ExplorationAvatarFrame[] _wayfarerFrames = Array.Empty<ExplorationAvatarFrame>();
        [SerializeField] private Sprite _wandererFallback;
        [SerializeField] private Sprite _wayfarerFallback;
        [SerializeField, Min(32f)] private float _visibleHeight = 180f;
        [SerializeField] private float _wandererSourceHeight = 250f;
        [SerializeField] private float _wayfarerSourceHeight = 250f;
        private readonly Sprite[][] _sprites = new Sprite[2][];
        private string _characterId = "wanderer";
        private NodeFacing _facing = NodeFacing.Backward;
        private bool _walking;
        private float _time, _walkTime, _interactionTime, _turnTime;
        private int _shownFrame = -1, _shownCharacter = -1;
        private static readonly int[] WalkFrames = { 2, 3, 4, 3 };

        public NodeFacing Facing => _facing;
        public bool IsWalking => _walking;
        public bool IsInteracting => _interactionTime > 0f;
        public bool HasDirectionalFrames => Frames.Length == 24 && Atlas != null;
        public Vector3 GroundPoint => transform.position;
        public Image Portrait => _portrait;
        private int CharacterIndex => _characterId == "wayfarer" ? 1 : 0;
        private Texture2D Atlas => CharacterIndex == 1 ? _wayfarerAtlas : _wandererAtlas;
        private ExplorationAvatarFrame[] Frames => CharacterIndex == 1 ? _wayfarerFrames : _wandererFrames;
        private float SourceHeight => CharacterIndex == 1 ? _wayfarerSourceHeight : _wandererSourceHeight;

        public void Configure(string characterId)
        {
            _characterId = characterId == "wayfarer" ? "wayfarer" : "wanderer";
            EnsureSprites();
            ApplyFrame(CurrentColumn());
        }

        public void SetFacing(NodeFacing facing)
        {
            if (!Enum.IsDefined(typeof(NodeFacing), facing) || facing == _facing) return;
            _facing = facing;
            _turnTime = 0.09f;
            ApplyFrame(CurrentColumn());
        }

        public void SetWalking(bool walking)
        {
            if (_walking == walking) return;
            _walking = walking;
            _walkTime = 0f;
            if (walking) _interactionTime = 0f;
            ApplyFrame(CurrentColumn());
        }

        public void SetInteraction(bool active)
        {
            if (active) PlayInteraction();
            else { _interactionTime = 0f; ApplyFrame(CurrentColumn()); }
        }

        public void PlayInteraction()
        {
            if (_walking) return;
            _interactionTime = 0.72f;
            ApplyFrame(5);
        }

        /// <summary>Editor authoring supplies immutable frame bounds; runtime never reads texture pixels.</summary>
        public void ConfigureAssets(Image portrait, Texture2D wanderer, ExplorationAvatarFrame[] wandererFrames,
            float wandererHeight, Texture2D wayfarer, ExplorationAvatarFrame[] wayfarerFrames, float wayfarerHeight,
            Sprite wandererFallback, Sprite wayfarerFallback, float height)
        {
            _portrait = portrait;
            _wandererAtlas = wanderer;
            _wandererFrames = wandererFrames ?? Array.Empty<ExplorationAvatarFrame>();
            _wandererSourceHeight = Mathf.Max(1f, wandererHeight);
            _wayfarerAtlas = wayfarer;
            _wayfarerFrames = wayfarerFrames ?? Array.Empty<ExplorationAvatarFrame>();
            _wayfarerSourceHeight = Mathf.Max(1f, wayfarerHeight);
            _wandererFallback = wandererFallback;
            _wayfarerFallback = wayfarerFallback;
            _visibleHeight = Mathf.Max(32f, height);
        }

        private void OnEnable() => Configure(_characterId);
        private void OnDisable()
        {
            _walking = false;
            _interactionTime = _walkTime = _turnTime = 0f;
            ApplyFrame(0);
            if (_portrait != null) _portrait.color = Color.white;
        }

        private void Update()
        {
            float delta = Time.unscaledDeltaTime;
            _time += delta;
            if (_walking) _walkTime += delta;
            _interactionTime = Mathf.Max(0f, _interactionTime - delta);
            _turnTime = Mathf.Max(0f, _turnTime - delta);
            ApplyFrame(CurrentColumn());
            if (_portrait != null) _portrait.color = new Color(1f, 1f, 1f, 1f - _turnTime * 0.9f);
        }

        private int CurrentColumn()
        {
            if (_interactionTime > 0.12f) return 5;
            if (_walking) return WalkFrames[Mathf.FloorToInt(_walkTime * 8f) % WalkFrames.Length];
            return _time % 3.6f > 3.46f ? 1 : 0;
        }

        private void EnsureSprites()
        {
            int character = CharacterIndex;
            if (_sprites[character] != null || !HasDirectionalFrames) return;
            var sprites = new Sprite[Frames.Length];
            for (int i = 0; i < sprites.Length; i++)
            {
                ExplorationAvatarFrame frame = Frames[i];
                Sprite sprite = Sprite.Create(Atlas, frame.Pixels, frame.Pivot, 100f, 0, SpriteMeshType.FullRect);
                sprite.name = _characterId + "_" + i;
                sprite.hideFlags = HideFlags.HideAndDontSave;
                // Unity permits runtime mesh overrides; editor previews use the tightly cropped pose rectangle.
                if (Application.isPlaying && frame.Outline != null && frame.Outline.Length >= 3)
                {
                    var vertices = new Vector2[frame.Outline.Length];
                    var triangles = new ushort[(vertices.Length - 2) * 3];
                    for (int point = 0; point < vertices.Length; point++)
                    {
                        // OverrideGeometry takes sprite-local pixels and applies the pivot/PPU conversion itself.
                        Vector2 pixel = new Vector2(Mathf.Clamp(frame.Outline[point].x, 0.01f, sprite.rect.width - 0.01f),
                            Mathf.Clamp(frame.Outline[point].y, 0.01f, sprite.rect.height - 0.01f));
                        vertices[point] = pixel;
                    }
                    for (int triangle = 0; triangle < vertices.Length - 2; triangle++)
                    {
                        triangles[triangle * 3] = 0;
                        triangles[triangle * 3 + 1] = (ushort)(triangle + 1);
                        triangles[triangle * 3 + 2] = (ushort)(triangle + 2);
                    }
                    sprite.OverrideGeometry(vertices, triangles);
                }
                sprites[i] = sprite;
            }
            _sprites[character] = sprites;
        }

        private void ApplyFrame(int column)
        {
            if (_portrait == null) return;
            EnsureSprites();
            // World-forward faces up the terrain, so the player sees the actual back drawing.
            int row = _facing == NodeFacing.Forward ? 1 : _facing == NodeFacing.Backward ? 0 :
                _facing == NodeFacing.Left ? (CharacterIndex == 1 ? 3 : 2) : (CharacterIndex == 1 ? 2 : 3);
            int index = row * 6 + Mathf.Clamp(column, 0, 5);
            Sprite[] sprites = _sprites[CharacterIndex];
            if (sprites == null || index >= sprites.Length)
            {
                Sprite fallback = CharacterIndex == 1 ? _wayfarerFallback : _wandererFallback;
                _portrait.sprite = fallback;
                _portrait.enabled = fallback != null;
                _portrait.preserveAspect = true;
                _portrait.useSpriteMesh = false;
                _portrait.rectTransform.pivot = new Vector2(0.5f, 0f);
                _portrait.rectTransform.sizeDelta = Vector2.one * _visibleHeight;
                _portrait.rectTransform.anchoredPosition = Vector2.zero;
                return;
            }
            if (_shownFrame == index && _shownCharacter == CharacterIndex) return;
            _shownFrame = index;
            _shownCharacter = CharacterIndex;
            Sprite sprite = sprites[index];
            _portrait.sprite = sprite;
            _portrait.enabled = true;
            _portrait.preserveAspect = false;
            _portrait.useSpriteMesh = true;
            _portrait.rectTransform.anchorMin = _portrait.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            _portrait.rectTransform.pivot = Frames[index].Pivot;
            _portrait.rectTransform.anchoredPosition = Vector2.zero;
            _portrait.rectTransform.sizeDelta = sprite.rect.size * (_visibleHeight / Mathf.Max(1f, SourceHeight));
            _portrait.rectTransform.localScale = Vector3.one;
            _portrait.rectTransform.localRotation = Quaternion.identity;
        }

        private void OnDestroy()
        {
            foreach (Sprite[] sprites in _sprites)
                if (sprites != null)
                    foreach (Sprite sprite in sprites)
                        if (sprite != null)
                        { if (Application.isPlaying) Destroy(sprite); else DestroyImmediate(sprite); }
        }
    }
}
