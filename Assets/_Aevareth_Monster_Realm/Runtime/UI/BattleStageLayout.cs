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
        private MapDefinition _map;
        private Sprite _enemySprite, _playerSprite;
        private Vector2 _lastLayoutSize;
        private bool _configured;
        public Vector2 EnemyGround { get; private set; }
        public Vector2 PlayerGround { get; private set; }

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
            _map = map;
            _enemySprite = enemy != null ? enemy.GetFrontForLevel(enemyLevel) : null;
            _playerSprite = player != null ? player.GetBackForLevel(playerLevel) : null;
            _configured = true;
            _lastLayoutSize = Vector2.zero;
            ApplyResponsiveLayout();
        }

        /// <summary>Called only between battle animations, so a resize never resets an active strike.</summary>
        public void ApplyResponsiveLayout()
        {
            RectTransform arena = _stageBackground != null ? _stageBackground.transform.parent as RectTransform : null;
            RectTransform content = arena != null ? arena.parent as RectTransform : null;
            if (content == null || content.rect.width <= 0f || content.rect.height <= 0f) return;
            Vector2 size = content.rect.size;
            if (size == _lastLayoutSize) return;
            LayoutControls(content, size);
            if (!_configured) return;
            MapDefinition map = _map;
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
            enemySize.y = Mathf.Min(enemySize.y, Mathf.Max(180f, 1710f - enemyGround.y));
            Fit(_enemyArt, _enemySprite, enemyGround, enemySize,
                _enemyShadow, _enemyHalo);
            Fit(_playerArt, _playerSprite, playerGround, _nearCompanionSize, _playerShadow, _playerHalo);
            EnemyGround = enemyGround;
            PlayerGround = playerGround;
            // The arena, paintings, fighters, shadows and skill effects keep one uniform
            // transform. Their original painted ground pixels remain invariant on every host.
            Vector2 enemyVisible = _enemySprite != null && _enemyArt != null
                ? Vector2.Scale(_enemyArt.rectTransform.sizeDelta, VisibleRect(_enemySprite).size) : enemySize;
            Vector2 playerVisible = _playerSprite != null && _playerArt != null
                ? Vector2.Scale(_playerArt.rectTransform.sizeDelta, VisibleRect(_playerSprite).size) : _nearCompanionSize;
            Vector2 separation = enemyGround + Vector2.up * enemyVisible.y * .5f -
                (playerGround + Vector2.up * playerVisible.y * .5f);
            float distance = separation.magnitude;
            Vector2 strike = separation.normalized * Mathf.Min(distance * .78f, Mathf.Max(0f, distance - 150f));
            Rect enemyBounds = FighterPresentationBounds(enemyGround, enemyVisible, -strike);
            Rect playerBounds = FighterPresentationBounds(playerGround, playerVisible, strike);
            Rect fighterBounds = Rect.MinMaxRect(Mathf.Min(enemyBounds.xMin, playerBounds.xMin),
                Mathf.Min(enemyBounds.yMin, playerBounds.yMin), Mathf.Max(enemyBounds.xMax, playerBounds.xMax),
                Mathf.Max(enemyBounds.yMax, playerBounds.yMax));
            FitPresentation(arena, size, fighterBounds);
            PortraitResponsiveLayout.Stretch(_stageBackground.rectTransform);
            if (_environmentMotion != null) _environmentMotion.Configure(map, enemyGround, playerGround);
            _lastLayoutSize = size;
        }

        private static Rect FighterPresentationBounds(Vector2 ground, Vector2 visible, Vector2 strike)
        {
            // Either actor can be the direct attacker. Include the exact furthest lunge
            // plus the cinematic's maximum 1.035 width, 5.2-degree recoil and 28/10 offsets.
            float halfWidth = visible.x * .5f * 1.035f;
            float sin = Mathf.Sin(5.2f * Mathf.Deg2Rad);
            float horizontal = halfWidth + visible.y * sin + 28f;
            float vertical = halfWidth * sin;
            Vector2 end = ground + strike;
            return Rect.MinMaxRect(Mathf.Min(ground.x, end.x) - horizontal,
                Mathf.Min(ground.y, end.y) - vertical, Mathf.Max(ground.x, end.x) + horizontal,
                Mathf.Max(ground.y, end.y) + visible.y + vertical + 10f);
        }

        private static void FitPresentation(RectTransform arena, Vector2 size, Rect fighters)
        {
            // SkillVfxLayer keeps complete particle billboards in y=830..1600. Fit the
            // full effect band and moving silhouettes. Floating feedback is separately
            // laid out by BattleCinematicPlayer in content space to keep its text legible.
            float left = Mathf.Min(fighters.xMin, 0f);
            float right = Mathf.Max(fighters.xMax, 1080f);
            float bottom = Mathf.Min(fighters.yMin, 830f);
            float top = Mathf.Max(fighters.yMax, 1600f);

            // BattleCinematicPlayer can zoom by 6%, tilt by .85 degrees and combine its
            // camera offset with impact shake. Bounds include either rotation direction
            // and 24 parent units of translation, without changing any arena-local point.
            const float maximumZoom = 1.06f, cameraPadding = 24f;
            float angle = .85f * Mathf.Deg2Rad;
            float sin = Mathf.Sin(angle), cos = Mathf.Cos(angle);
            float halfSpan = Mathf.Max(540f - left, right - 540f);
            float lower = bottom - 960f, upper = top - 960f;
            float radius = (halfSpan * cos + Mathf.Max(-lower, upper) * sin) * maximumZoom;
            float minimumY = (lower * cos - halfSpan * sin) * maximumZoom;
            float maximumY = (upper * cos + halfSpan * sin) * maximumZoom;
            const float combatBottom = 900f;
            float combatHeight = Mathf.Max(1f, size.y - 355f - combatBottom);
            float fit = Mathf.Min(Mathf.Max(1f, size.x - cameraPadding * 2f) / (radius * 2f),
                Mathf.Max(1f, combatHeight - cameraPadding * 2f) / (maximumY - minimumY));
            arena.anchorMin = arena.anchorMax = Vector2.zero;
            arena.pivot = Vector2.one * .5f;
            arena.sizeDelta = new Vector2(1080f, 1920f);
            arena.localScale = Vector3.one * fit;
            // Compensate for the centered pivot; camera zoom/tilt now rotate about the
            // painting center while the entire worst-case envelope stays in the band.
            arena.anchoredPosition = new Vector2(size.x * .5f,
                combatBottom + combatHeight * .5f - (minimumY + maximumY) * .5f * fit);
        }

        /// <summary>Projects arena-local presentation points to another UI container without moving the painted contacts.</summary>
        public Vector2 ProjectToParent(Vector2 arenaPoint, RectTransform destinationParent)
        {
            RectTransform arena = _stageBackground != null ? _stageBackground.transform.parent as RectTransform : null;
            if (arena == null || destinationParent == null) return arenaPoint;
            Vector2 local = destinationParent.InverseTransformPoint(arena.TransformPoint(arena.rect.min + arenaPoint));
            return local - destinationParent.rect.min;
        }

        private static void LayoutControls(RectTransform root, Vector2 size)
        {
            float width = size.x, height = size.y, center = width * .5f;
            Place(root, "Battle Control Shade", center, 440f, width, 880f);
            Place(root, "BattleLocation", center, height - 20f, width - 140f, 30f);
            Place(root, "Enemy Status Panel", center, height - 196f, width - 70f, 280f);
            Place(root, "EncounterType", center, height - 78f, width - 650f, 44f);
            Place(root, "EnemyName", center, height - 180f, width - 160f, 42f);
            Place(root, "Enemy HP Track", center - 60f, height - 220f, width - 350f, 18f);
            Place(root, "EnemyHp", width - 130f, height - 220f, 140f, 32f);
            Place(root, "EnemyBattleStatus", center, height - 250f, width - 180f, 28f);
            PlaceButton(root, "BattleSoundButton", 160f, height - 90f, 220f, 132f);
            PlaceButton(root, "BattleMotionButton", width - 185f, height - 90f, 270f, 132f);
            RectTransform enemyPanel = root.Find("Enemy Status Panel") as RectTransform;
            if (enemyPanel != null)
            {
                Place(enemyPanel, "Battle Intent Strip", (width - 70f) * .5f, 29f, width - 126f, 48f);
                RectTransform intent = enemyPanel.Find("Battle Intent Strip/Navy Glass") as RectTransform;
                if (intent != null) Place(intent, "EnemyIntent", (width - 130f) * .5f, 23f, width - 190f, 42f);
            }
            float playerCenter = width * .36f;
            Place(root, "Player Status Panel", playerCenter, 800f, width * .64f, 120f);
            Place(root, "PlayerName", playerCenter, 829f, width * .64f - 80f, 36f);
            Place(root, "Player HP Track", playerCenter - 56f, 794f, width * .64f - 235f, 18f);
            Place(root, "PlayerHp", playerCenter + width * .32f - 98f, 794f, 140f, 30f);
            Place(root, "PlayerBattleStatus", playerCenter, 761f, width * .64f - 60f, 24f);
            Place(root, "Battle Message Panel", center, 699f, width - 70f, 72f);
            Place(root, "BattleMessage", center, 699f, width - 144f, 60f);
            PlaceButton(root, "BattleCaptureButton", width * .265f, 82f, width * .45f, 132f);
            PlaceButton(root, "BattleRetreatButton", width * .735f, 82f, width * .45f, 132f);
            RectTransform skills = root.Find("Battle Skill Panel") as RectTransform;
            if (skills != null)
            {
                float panelWidth = width - 70f;
                PortraitResponsiveLayout.Place(skills, center, 405f, panelWidth, 500f);
                Place(skills, "BattleSkillHint", panelWidth * .5f, 14f, panelWidth - 50f, 28f);
                float cardWidth = (panelWidth - 50f) * .5f;
                for (int i = 0; i < 4; i++)
                {
                    string name = "BattleMoveButton" + i;
                    Place(skills, name, 15f + cardWidth * .5f + (i % 2) * (cardWidth + 20f), i < 2 ? 375f : 140f, cardWidth, 218f);
                    RectTransform card = skills.Find(name) as RectTransform;
                    if (card == null) continue;
                    Place(card, "BattleMoveLabel" + i, 134f + (cardWidth - 254f) * .5f, 164f, cardWidth - 254f, 36f);
                    Place(card, "SkillCost", cardWidth - 74f, 164f, 90f, 30f);
                    Place(card, "SkillMetadata", 127f + (cardWidth - 150f) * .5f, 135f, cardWidth - 150f, 20f);
                    Place(card, "SkillEffect", 127f + (cardWidth - 150f) * .5f, 107f, cardWidth - 150f, 45f);
                    Place(card, "SkillAffinity", 127f + (cardWidth - 150f) * .5f, 76f, cardWidth - 150f, 20f);
                    Place(card, "SkillAvailability", 127f + (cardWidth - 150f) * .5f, 56f, cardWidth - 150f, 20f);
                }
            }
            RectTransform result = root.Find("Battle Result Overlay") as RectTransform;
            if (result != null)
            {
                PortraitResponsiveLayout.Stretch(result);
                float fit = Mathf.Min((width - 64f) / 1080f, (height - 64f) / 1920f);
                PlaceResult(result, "Battle Result Card", size, fit, 540f, 1008f, 950f, 1630f);
                PlaceResult(result, "ResultEyebrow", size, fit, 540f, 1740f, 850f, 50f);
                PlaceResult(result, "ResultTitle", size, fit, 540f, 1660f, 830f, 96f);
                PlaceResult(result, "ResultDescription", size, fit, 540f, 1545f, 810f, 116f);
                PlaceResult(result, "BattleReturnButton", size, fit, 540f, 222f, 800f, 132f);
                PlaceResult(result, "Post Battle Progression", size, fit, 540f, 960f, 1080f, 1920f);
            }
        }

        private static void Place(RectTransform parent, string name, float x, float y, float width, float height) =>
            PortraitResponsiveLayout.Place(parent.Find(name) as RectTransform, x, y, width, height);

        private static void PlaceButton(RectTransform parent, string name, float x, float y, float width, float height)
        {
            RectTransform button = parent.Find(name) as RectTransform;
            PortraitResponsiveLayout.Place(button, x, y, width, height);
            if (button == null) return;
            Text label = button.GetComponentInChildren<Text>(true);
            if (label != null) PortraitResponsiveLayout.Place(label.rectTransform, width * .5f, height * .5f, width - 28f, height - 20f);
        }

        private static void PlaceResult(RectTransform parent, string name, Vector2 size, float fit,
            float x, float y, float width, float height)
        {
            RectTransform rect = parent.Find(name) as RectTransform;
            if (rect == null) return;
            Vector2 center = size * .5f + (new Vector2(x, y) - new Vector2(540f, 960f)) * fit;
            PortraitResponsiveLayout.Place(rect, center.x, center.y, width, height);
            rect.localScale = Vector3.one * fit;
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
