using System;
using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Places visible monster silhouettes on the painted arena's ground plane.</summary>
    public sealed class BattleStageLayout : MonoBehaviour
    {
        [SerializeField] private Image _stageBackground;
        [SerializeField] private BattleEnvironmentMotion _environmentMotion;
        [SerializeField] private Image _enemyArt;
        [SerializeField] private Image _playerArt;
        [SerializeField] private RectTransform _enemyShadow;
        [SerializeField] private RectTransform _playerShadow;
        [SerializeField] private RectTransform _enemyHalo;
        [SerializeField] private RectTransform _playerHalo;
        [SerializeField] private Sprite[] _sprites = Array.Empty<Sprite>();
        [SerializeField] private Rect[] _visibleRects = Array.Empty<Rect>();

        // Ground points are in the same 1080 x 1920 portrait space as the arena art.
        [SerializeField] private Vector2 _grassEnemyGround = new Vector2(805f, 1205f);
        [SerializeField] private Vector2 _waterEnemyGround = new Vector2(835f, 1350f);
        [SerializeField] private Vector2 _fireEnemyGround = new Vector2(805f, 1245f);
        [SerializeField] private Vector2 _playerGround = new Vector2(315f, 835f);
        [SerializeField] private Vector2 _elementalEnemyGround = new Vector2(832f, 1210f);
        [SerializeField] private Vector2 _elementalPlayerGround = new Vector2(313f, 768f);
        [SerializeField] private Vector2 _nearCompanionSize = new Vector2(480f, 455f);
        [SerializeField] private Vector2 _farCompanionSize = new Vector2(350f, 285f);
        [SerializeField] private Vector2 _waterFarCompanionSize = new Vector2(320f, 255f);

        /// <summary>Baked at authoring time; textures do not need runtime read access.</summary>
        public void ConfigureSpriteBounds(Sprite[] sprites, Rect[] visibleRects)
        {
            if (sprites == null || visibleRects == null || sprites.Length != visibleRects.Length)
                throw new ArgumentException("Every battle sprite needs its visible bounds.");
            _sprites = (Sprite[])sprites.Clone();
            _visibleRects = (Rect[])visibleRects.Clone();
        }

        public void Configure(MapDefinition map, MonsterDefinition enemy, MonsterDefinition player, int enemyLevel = 1, int playerLevel = 1)
        {
            MapElement element = map != null ? map.Element : MapElement.Grass;
            if (_stageBackground != null)
            {
                _stageBackground.sprite = map != null ? map.BattleArt : null;
                _stageBackground.enabled = _stageBackground.sprite != null;
                _stageBackground.preserveAspect = false;
                _stageBackground.raycastTarget = false;
            }
            bool originalArena = element == MapElement.Grass || element == MapElement.Water;
            Vector2 enemyGround = element == MapElement.Water ? _waterEnemyGround
                : originalArena ? _grassEnemyGround : _elementalEnemyGround;
            Vector2 playerGround = originalArena ? _playerGround : PaintedGround(element,false,map != null ? map.BattleArt : null);
            if(!originalArena) enemyGround=PaintedGround(element,true,map != null ? map.BattleArt : null);
            // The elevated Water arena is closer to the header, so its distant fighter is shorter.
            Vector2 enemySize = element == MapElement.Water ? _waterFarCompanionSize : _farCompanionSize;
            enemySize.y=Mathf.Min(enemySize.y, Mathf.Max(180f,1710f-enemyGround.y));
            Fit(_enemyArt, enemy != null ? enemy.GetFrontForLevel(enemyLevel) : null, enemyGround, enemySize,
                _enemyShadow, _enemyHalo);
            Fit(_playerArt, player != null ? player.GetBackForLevel(playerLevel) : null,
                playerGround, _nearCompanionSize, _playerShadow, _playerHalo);
            if (_environmentMotion != null) _environmentMotion.Configure(map, enemyGround,
                playerGround);
        }

        // Coordinates measured on the delivered paintings, in source pixels from their top-left.
        private static Vector2 PaintedGround(MapElement element,bool enemy,Sprite painting)
        {
            Vector2 source;
            switch(element)
            {
                case MapElement.Fire: source=enemy ? new Vector2(764,456) : new Vector2(304,828); break;
                case MapElement.Air: source=enemy ? new Vector2(806,464) : new Vector2(223,873); break;
                case MapElement.Electric: source=enemy ? new Vector2(610,479) : new Vector2(440,822); break;
                case MapElement.Ice: source=enemy ? new Vector2(731,466) : new Vector2(287,769); break;
                case MapElement.Light: source=enemy ? new Vector2(608,395) : new Vector2(352,872); break;
                case MapElement.Dark: source=enemy ? new Vector2(637,420) : new Vector2(274,870); break;
                case MapElement.Poison: source=enemy ? new Vector2(650,384) : new Vector2(323,865); break;
                default: source=enemy ? new Vector2(666,387) : new Vector2(303,748); break;
            }
            Vector2 size=painting != null ? painting.rect.size : new Vector2(941,1672);
            float scale=Mathf.Max(1080/size.x,1920/size.y);
            return (new Vector2(1080,1920)-size*scale)*.5f+new Vector2(source.x,size.y-source.y)*scale;
        }

        private void Fit(Image art, Sprite sprite, Vector2 ground, Vector2 maximum,
            RectTransform shadow, RectTransform halo)
        {
            if (art == null) return;
            art.sprite = sprite;
            art.enabled = sprite != null;
            art.raycastTarget = false;
            if (shadow != null) shadow.gameObject.SetActive(sprite != null);
            if (halo != null) halo.gameObject.SetActive(sprite != null);
            if (sprite == null) return;

            Rect visible = VisibleRect(sprite);
            Vector2 pixels = sprite.rect.size;
            Vector2 silhouette = Vector2.Scale(pixels, visible.size);
            float scale = Mathf.Min(maximum.x / silhouette.x, maximum.y / silhouette.y);
            RectTransform rect = art.rectTransform;
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            // Scaling and breathing now pivot at the visible feet, not the padded image center.
            rect.pivot = new Vector2(visible.center.x, visible.yMin);
            rect.sizeDelta = pixels * scale;
            rect.anchoredPosition = ground;
            rect.localScale = Vector3.one;
            art.preserveAspect = true;
            art.type = Image.Type.Simple;
            art.color = Color.white;

            float width = silhouette.x * scale;
            PlaceGround(shadow, ground, new Vector2(width * 0.76f, width * 0.16f));
            PlaceGround(halo, ground, new Vector2(width * 0.92f, width * 0.21f));
        }

        public Vector2 VisualCenter(Image art) => VisualPoint(art, 0.5f);
        public Vector2 VisualTop(Image art) => VisualPoint(art, 1f);

        private Vector2 VisualPoint(Image art, float height)
        {
            if (art == null || art.sprite == null) return Vector2.zero;
            RectTransform rect = art.rectTransform;
            return rect.anchoredPosition + Vector2.up *
                (rect.sizeDelta.y * VisibleRect(art.sprite).height * rect.localScale.y * height);
        }

        /// <summary>Called after each pose change, including interrupted strikes and captures.</summary>
        public void SyncGrounding()
        {
            SyncShadow(_enemyArt, _enemyShadow, _enemyHalo);
            SyncShadow(_playerArt, _playerShadow, _playerHalo);
        }

        private static void SyncShadow(Image art, RectTransform shadow, RectTransform halo)
        {
            if (art == null) return;
            Vector2 point = art.rectTransform.anchoredPosition;
            Vector3 scale = art.rectTransform.localScale;
            if (shadow != null)
            {
                shadow.anchoredPosition = point;
                shadow.localScale = new Vector3(scale.x, scale.x, 1f);
            }
            if (halo != null) halo.anchoredPosition = point;
        }

        private Rect VisibleRect(Sprite sprite)
        {
            int count = Mathf.Min(_sprites.Length, _visibleRects.Length);
            for (int i = 0; i < count; i++)
            {
                if (_sprites[i] != sprite) continue;
                Rect rect = _visibleRects[i];
                if (rect.width > 0f && rect.height > 0f) return rect;
            }
            return new Rect(0f, 0f, 1f, 1f);
        }

        private static void PlaceGround(RectTransform rect, Vector2 point, Vector2 size)
        {
            if (rect == null) return;
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = point;
            rect.sizeDelta = size;
            rect.localScale = Vector3.one;
        }
    }
}
