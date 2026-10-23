using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class PortraitResponsiveLayoutTests
    {
        [TestCase(320f, 568f)]
        [TestCase(360f, 640f)]
        [TestCase(390f, 844f)]
        [TestCase(412f, 915f)]
        [TestCase(768f, 1024f)]
        [TestCase(1024f, 1366f)]
        [TestCase(1080f, 2400f)]
        [TestCase(1080.25f, 2337.75f)]
        public void PortraitUsesEverySafePixelWithUniformScale(float width, float height)
        {
            Vector2 display = new Vector2(width, height);
            Rect safe = new Rect(0f, 0f, width, height);
            PortraitResponsiveMetrics metrics = PortraitResponsiveLayout.Calculate(display, display, safe);
            Assert.That(metrics.ContentRect, Is.EqualTo(safe));
            Assert.That(metrics.LogicalSize.x, Is.GreaterThanOrEqualTo(1079.99f));
            Assert.That(metrics.LogicalSize.y, Is.GreaterThanOrEqualTo(1759.99f));
            Assert.That(metrics.LogicalSize.x * metrics.Scale, Is.EqualTo(width).Within(.01f));
            Assert.That(metrics.LogicalSize.y * metrics.Scale, Is.EqualTo(height).Within(.01f));
        }

        [Test]
        public void TallPhonesGrowTheMiddleAndTabletsGrowTheWidth()
        {
            var tall = PortraitResponsiveLayout.Calculate(new Vector2(1080, 2400), new Vector2(1080, 2400), new Rect(0, 0, 1080, 2400));
            var tablet = PortraitResponsiveLayout.Calculate(new Vector2(768, 1024), new Vector2(768, 1024), new Rect(0, 0, 768, 1024));
            Assert.That(tall.LogicalSize, Is.EqualTo(new Vector2(1080, 2400)));
            Assert.That(tablet.LogicalSize.x, Is.EqualTo(1320f).Within(.01f));
            Assert.That(tablet.LogicalSize.y, Is.EqualTo(1760f).Within(.01f));
        }

        [Test]
        public void AsymmetricCutoutsAreAppliedOnceAndInvalidSafeBoundsFallBackToTheDisplay()
        {
            Vector2 display = new Vector2(1170, 2532), canvas = new Vector2(1080, 2337.231f);
            Rect safe = new Rect(24, 102, 1110, 2289);
            var metrics = PortraitResponsiveLayout.Calculate(canvas, display, safe);
            Assert.That(metrics.ContentRect.xMin, Is.EqualTo(canvas.x * 24f / display.x).Within(.01f));
            Assert.That(metrics.ContentRect.yMin, Is.EqualTo(canvas.y * 102f / display.y).Within(.01f));
            Assert.That(metrics.ContentRect.xMax, Is.EqualTo(canvas.x * 1134f / display.x).Within(.01f));
            Assert.That(metrics.ContentRect.yMax, Is.EqualTo(canvas.y * 2391f / display.y).Within(.01f));
            var fallback = PortraitResponsiveLayout.Calculate(canvas, display, Rect.zero);
            Assert.That(fallback.ContentRect, Is.EqualTo(new Rect(Vector2.zero, canvas)));
        }

        [Test]
        public void WideHostsRetainAPortraitFallbackInsideSafeBounds()
        {
            var metrics = PortraitResponsiveLayout.Calculate(new Vector2(1920, 1080), new Vector2(1920, 1080), new Rect(24, 12, 1872, 1056));
            Assert.That(metrics.LogicalSize, Is.EqualTo(new Vector2(1080, 1920)));
            Assert.That(metrics.ContentRect.center, Is.EqualTo(metrics.SafeRect.center));
            Assert.That(metrics.ContentRect.xMin, Is.GreaterThanOrEqualTo(metrics.SafeRect.xMin));
            Assert.That(metrics.ContentRect.xMax, Is.LessThanOrEqualTo(metrics.SafeRect.xMax));
            Assert.That(metrics.ContentRect.height, Is.EqualTo(metrics.SafeRect.height).Within(.01f));
        }

        [Test]
        public void RootCornersMatchSafeBoundsForAnyParentPivot()
        {
            RectTransform parent = CreateRect("Parent", null, new Vector2(1080, 2400));
            RectTransform root = CreateRect("Content", parent, Vector2.one);
            try
            {
                parent.pivot = new Vector2(.2f, .8f);
                var metrics = PortraitResponsiveLayout.Calculate(parent.rect.size, new Vector2(1080, 2400), new Rect(12, 96, 1044, 2180));
                PortraitResponsiveLayout.ApplyRoot(root, metrics);
                var corners = new Vector3[4]; root.GetLocalCorners(corners);
                Vector2 bottomLeft = parent.InverseTransformPoint(root.TransformPoint(corners[0]));
                Vector2 topRight = parent.InverseTransformPoint(root.TransformPoint(corners[2]));
                Assert.That(Vector2.Distance(bottomLeft, parent.rect.min + metrics.ContentRect.min), Is.LessThan(.01f));
                Assert.That(Vector2.Distance(topRight, parent.rect.min + metrics.ContentRect.max), Is.LessThan(.01f));
                Assert.That(root.localScale.x, Is.EqualTo(root.localScale.y));
            }
            finally { Object.DestroyImmediate(parent.gameObject); }
        }

        [Test]
        public void ModalFitsAsymmetricSafeBoundsWithoutShrinkingItsChildCoordinateSpace()
        {
            RectTransform parent = CreateRect("Canvas", null, new Vector2(1080, 2400));
            RectTransform panel = CreateRect("Panel", parent, Vector2.one);
            try
            {
                Rect safe = new Rect(20, 150, 1040, 2100);
                PortraitResponsiveLayout.FitPanel(panel, safe, 1f, new Vector2(960, 1600));
                Assert.That(panel.sizeDelta, Is.EqualTo(new Vector2(960, 1600)));
                Assert.That(panel.anchoredPosition, Is.EqualTo(safe.center));
                Assert.That(panel.localScale.x, Is.EqualTo(panel.localScale.y));
                Assert.That(panel.rect.width * panel.localScale.x, Is.LessThan(safe.width));
                Assert.That(panel.rect.height * panel.localScale.y, Is.LessThan(safe.height));
            }
            finally { Object.DestroyImmediate(parent.gameObject); }
        }

        [TestCase(1080f, 1760f)]
        [TestCase(1320f, 1760f)]
        [TestCase(1080f, 1920f)]
        [TestCase(1080f, 2400f)]
        public void BattleControlsStayInsideTheFrameAndLeaveAClearCombatBand(float width, float height)
        {
            RectTransform canvas = CreateRect("Canvas", null, new Vector2(width, height));
            RectTransform content = CreateRect("Portrait Content", canvas, new Vector2(width, height));
            RectTransform arena = CreateRect("Battle Arena", content, new Vector2(width, height));
            Image stage = CreateRect("Background", arena, new Vector2(width, height)).gameObject.AddComponent<Image>();
            Image enemy = CreateRect("Enemy", arena, Vector2.one).gameObject.AddComponent<Image>();
            Image player = CreateRect("Player", arena, Vector2.one).gameObject.AddComponent<Image>();
            RectTransform enemyShadow = CreateRect("Enemy Shadow", arena, Vector2.one);
            RectTransform playerShadow = CreateRect("Player Shadow", arena, Vector2.one);
            var texture = new Texture2D(128, 128);
            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, 128, 128), Vector2.one * .5f);
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>(); monster.Front = monster.Back = sprite;
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            var layout = canvas.gameObject.AddComponent<BattleStageLayout>();
            Assign(layout, "_stageBackground", stage); Assign(layout, "_enemyArt", enemy); Assign(layout, "_playerArt", player);
            Assign(layout, "_enemyShadow", enemyShadow); Assign(layout, "_playerShadow", playerShadow);
            Text feedback = CreateRect("SkillImpactFeedback", arena, new Vector2(350f, 110f)).gameObject.AddComponent<Text>();
            feedback.fontSize = 46;
            var cinematic = canvas.gameObject.AddComponent<BattleCinematicPlayer>();
            cinematic.Configure(null, arena, arena, false);
            Assign(cinematic, "_feedback", feedback);
            string[] names = { "Enemy Status Panel", "Player Status Panel", "BattleCaptureButton", "BattleRetreatButton", "BattleSoundButton", "BattleMotionButton", "Battle Message Panel", "Battle Skill Panel" };
            foreach (string name in names) CreateRect(name, content, Vector2.one);
            try
            {
                layout.Configure(null, monster, monster);
                foreach (string name in names) AssertInside((RectTransform)content.Find(name), content.rect.size);
                var capture = (RectTransform)content.Find("BattleCaptureButton");
                Assert.That(capture.rect.height, Is.GreaterThanOrEqualTo(132f));
                Assert.That(layout.PlayerGround, Is.EqualTo(new Vector2(315f, 835f)));
                Assert.That(layout.EnemyGround, Is.EqualTo(new Vector2(805f, 1205f)));
                Assert.That(enemy.rectTransform.anchoredPosition, Is.EqualTo(layout.EnemyGround));
                Assert.That(player.rectTransform.anchoredPosition, Is.EqualTo(layout.PlayerGround));
                Assert.That(layout.ProjectToParent(layout.PlayerGround, content).y, Is.GreaterThanOrEqualTo(899.99f));
                Assert.That(layout.ProjectToParent(layout.EnemyGround + Vector2.up * 285f, content).y,
                    Is.LessThanOrEqualTo(height - 355f + .01f));
                Assert.That(arena.rect.size, Is.EqualTo(new Vector2(1080f, 1920f)));
                Assert.That(arena.localScale.x, Is.EqualTo(arena.localScale.y));
                Assert.That(arena.pivot, Is.EqualTo(Vector2.one * .5f));
                for (int i = 0; i < 10; i++)
                {
                    map.Element = (MapElement)i;
                    layout.Configure(map, monster, monster);
                    AssertBattleMotionEnvelope(layout, arena, content, enemy, player);
                    AssertBattleFeedbackEnvelope(cinematic, layout, content, feedback, enemy, player);
                }
                layout.Configure(null, monster, monster);
                content.sizeDelta = new Vector2(width, height + 300f);
                layout.ApplyResponsiveLayout();
                Assert.That(((RectTransform)content.Find("Enemy Status Panel")).anchoredPosition.y,
                    Is.EqualTo(height + 300f - 196f).Within(.01f));
                Assert.That(layout.PlayerGround, Is.EqualTo(new Vector2(315f, 835f)));
                Assert.That(layout.EnemyGround, Is.EqualTo(new Vector2(805f, 1205f)));
                Assert.That(enemy.rectTransform.anchoredPosition, Is.EqualTo(enemyShadow.anchoredPosition));
                Assert.That(player.rectTransform.anchoredPosition, Is.EqualTo(playerShadow.anchoredPosition));
                Assert.That(Vector2.Distance(stage.rectTransform.InverseTransformPoint(enemy.rectTransform.position),
                    stage.rectTransform.rect.min + layout.EnemyGround), Is.LessThan(.01f));
            }
            finally
            {
                Object.DestroyImmediate(canvas.gameObject); Object.DestroyImmediate(monster); Object.DestroyImmediate(map);
                Object.DestroyImmediate(sprite); Object.DestroyImmediate(texture);
            }
        }

        private static void AssertBattleMotionEnvelope(BattleStageLayout layout, RectTransform arena,
            RectTransform content, Image enemy, Image player)
        {
            Vector3 scale = arena.localScale;
            Vector2 position = arena.anchoredPosition;
            Vector2 center = layout.ProjectToParent(new Vector2(540f, 960f), content);
            Vector2 separation = layout.VisualCenter(enemy) - layout.VisualCenter(player);
            float distance = separation.magnitude;
            Vector2 strike = separation.normalized * Mathf.Min(distance * .78f, Mathf.Max(0f, distance - 150f));
            foreach (float zoom in new[] { 1f, 1.06f })
            foreach (float tilt in new[] { -.85f, 0f, .85f })
            foreach (float shift in new[] { -24f, 24f })
            {
                arena.localScale = scale * zoom;
                arena.localRotation = Quaternion.Euler(0f, 0f, tilt);
                arena.anchoredPosition = position + Vector2.one * shift;
                Assert.That(Vector2.Distance(layout.ProjectToParent(new Vector2(540f, 960f), content),
                    center + Vector2.one * shift), Is.LessThan(.02f), "Zoom and tilt must keep the painting center fixed.");
                foreach (float x in new[] { 0f, 1080f })
                foreach (float y in new[] { 830f, 1600f })
                    AssertInCombatBand(layout.ProjectToParent(new Vector2(x, y), content), content.rect.size);
                Image[] actors = { enemy, player };
                for (int actorIndex = 0; actorIndex < actors.Length; actorIndex++)
                {
                    RectTransform actor = actors[actorIndex].rectTransform;
                    Vector2 origin = actor.anchoredPosition;
                    Vector2 delta = actorIndex == 0 ? -strike : strike;
                    foreach (float travel in new[] { 0f, 1f })
                    foreach (float recoil in new[] { -1f, 1f })
                    {
                        actor.anchoredPosition = origin + delta * travel + new Vector2(28f * recoil, 10f);
                        actor.localScale = new Vector3(1.035f, 1f, 1f);
                        actor.localRotation = Quaternion.Euler(0f, 0f, 5.2f * recoil);
                        AssertRectInCombatBand(actor, content);
                    }
                    actor.anchoredPosition = origin;
                    actor.localScale = Vector3.one;
                    actor.localRotation = Quaternion.identity;
                }
            }
            arena.anchoredPosition = position;
            arena.localScale = scale;
            arena.localRotation = Quaternion.identity;
        }

        private static void AssertBattleFeedbackEnvelope(BattleCinematicPlayer cinematic, BattleStageLayout layout,
            RectTransform content, Text feedback, Image enemy, Image player)
        {
            const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            typeof(BattleCinematicPlayer).GetMethod("PrepareFeedbackRoot", flags).Invoke(cinematic, new object[] { layout });
            Assert.That(feedback.rectTransform.parent, Is.EqualTo(content));
            Assert.That(feedback.rectTransform.localScale, Is.EqualTo(Vector3.one));
            Assert.That(feedback.fontSize, Is.EqualTo(46), "Fitted artwork must not shrink impact text.");
            foreach (Image receiver in new[] { enemy, player })
            {
                typeof(BattleCinematicPlayer).GetMethod("ShowFeedback", flags).Invoke(cinematic,
                    new object[] { BattleSkills.NativeLearnset(MapElement.Grass)[0], receiver, layout, 42, true, false });
                Vector2 origin = feedback.rectTransform.anchoredPosition;
                foreach (float pop in new[] { 1f, 1.2f })
                foreach (float rise in new[] { 0f, 46f })
                {
                    feedback.rectTransform.localScale = Vector3.one * pop;
                    feedback.rectTransform.anchoredPosition = origin + Vector2.up * rise;
                    AssertRectInCombatBand(feedback.rectTransform, content);
                }
                feedback.rectTransform.localScale = Vector3.one;
            }
        }

        private static void AssertRectInCombatBand(RectTransform rect, RectTransform content)
        {
            var corners = new Vector3[4]; rect.GetWorldCorners(corners);
            foreach (Vector3 corner in corners)
                AssertInCombatBand((Vector2)content.InverseTransformPoint(corner) - content.rect.min, content.rect.size);
        }

        private static void AssertInCombatBand(Vector2 point, Vector2 size)
        {
            Assert.That(point.x, Is.InRange(-.02f, size.x + .02f));
            Assert.That(point.y, Is.InRange(899.98f, size.y - 354.98f));
        }

        [Test]
        public void AtlasViewportGrowsAndTerrainStillCoversItWithoutChangingAspect()
        {
            RectTransform parent = CreateRect("Portrait Content", null, new Vector2(1080, 1920));
            RectTransform root = CreateRect("World Selection", parent, new Vector2(1080, 1920));
            var view = root.gameObject.AddComponent<WorldSelectionView>();
            RectTransform viewport = CreateRect("Viewport", root, new Vector2(1080, 1100));
            ScrollRect scroll = viewport.gameObject.AddComponent<ScrollRect>();
            RectTransform terrain = CreateRect("Terrain", viewport, new Vector2(3600, 1800));
            terrain.anchorMin = terrain.anchorMax = terrain.pivot = Vector2.zero;
            terrain.localScale = Vector3.one * .75f;
            scroll.content = terrain; scroll.viewport = viewport;
            Assign(view, "_worldScroll", scroll);
            try
            {
                view.ApplyLayout();
                float firstHeight = viewport.rect.height;
                terrain.anchoredPosition = new Vector2(-600f, -100f);
                float centerX = (viewport.rect.width * .5f - terrain.anchoredPosition.x) / terrain.localScale.x;
                parent.sizeDelta = new Vector2(1080, 2400);
                view.ApplyLayout();
                Assert.That(viewport.rect.height, Is.GreaterThan(firstHeight));
                Assert.That(terrain.localScale.x, Is.EqualTo(terrain.localScale.y));
                Assert.That(terrain.rect.height * terrain.localScale.y, Is.GreaterThanOrEqualTo(viewport.rect.height - .01f));
                float resizedCenter = (viewport.rect.width * .5f - terrain.anchoredPosition.x) / terrain.localScale.x;
                Assert.That(resizedCenter, Is.EqualTo(centerX).Within(.01f));
                Assert.That(root.rect.size, Is.EqualTo(parent.rect.size));
            }
            finally { Object.DestroyImmediate(parent.gameObject); }
        }

        [TestCase(1080, 1920)]
        [TestCase(1320, 1760)]
        [TestCase(1080, 2400)]
        public void FarmFooterReservesASeparateSettingsRow(int width, int height)
        {
            RectTransform canvas = TestCanvas(width, height, out RenderTexture target);
            RectTransform safe = CreateRect("Farm", canvas, new Vector2(width, height));
            RectTransform header = CreateRect("Header", safe, Vector2.one);
            RectTransform footer = CreateRect("Footer", safe, Vector2.one);
            RectTransform exploration = CreateRect("Exploration", safe, Vector2.one);
            ScrollRect scroll = exploration.gameObject.AddComponent<ScrollRect>();
            RectTransform viewport = CreateRect("Viewport", exploration, Vector2.one);
            PortraitResponsiveLayout.Stretch(viewport);
            RectTransform terrain = CreateRect("Terrain", viewport, new Vector2(1240, 1860));
            scroll.viewport = viewport; scroll.content = terrain;
            Button rest = CreateRect("Rest", footer, Vector2.one).gameObject.AddComponent<Button>();
            Button recenter = CreateRect("Recenter", footer, Vector2.one).gameObject.AddComponent<Button>();
            RectTransform settings = CreateRect("PresentationSettingsButton", footer, Vector2.one);
            Text status = CreateRect("Status", footer, Vector2.one).gameObject.AddComponent<Text>();
            var farm = canvas.gameObject.AddComponent<SanctuaryScreen>();
            Assign(farm, "_safeRoot", safe); Assign(farm, "_header", header); Assign(farm, "_footer", footer);
            Assign(farm, "_scroll", scroll); Assign(farm, "_terrain", terrain);
            Assign(farm, "_rest", rest); Assign(farm, "_recenter", recenter); Assign(farm, "_status", status);
            try
            {
                farm.ApplyLayout();
                Assert.That(safe.rect.size, Is.EqualTo(new Vector2(width, height)));
                AssertInside(settings, footer.rect.size);
                AssertInside((RectTransform)recenter.transform, footer.rect.size);
                Rect settingsBounds = Bounds(settings), recenterBounds = Bounds((RectTransform)recenter.transform);
                Assert.That(settingsBounds.Overlaps(recenterBounds), Is.False);
                Assert.That(recenterBounds.yMin - settingsBounds.yMax, Is.GreaterThanOrEqualTo(16f));
                Assert.That(Bounds(status.rectTransform).Overlaps(settingsBounds), Is.False);
                Assert.That(viewport.rect.width, Is.EqualTo(safe.rect.width).Within(.01f));
                Assert.That(viewport.rect.height, Is.EqualTo(height - 832f).Within(.01f));
            }
            finally { Object.DestroyImmediate(canvas.gameObject); Object.DestroyImmediate(target); }
        }

        [TestCase(1080, 1920)]
        [TestCase(1320, 1760)]
        [TestCase(1080, 2400)]
        public void CodexUsesFullSafePortraitAndKeepsReadingControlsInsideIt(int width, int height)
        {
            RectTransform canvas = TestCanvas(width, height, out RenderTexture target);
            RectTransform root = CreateRect("Codex", canvas, new Vector2(width, height));
            PortraitResponsiveLayout.Stretch(root);
            RectTransform frame = CreateRect("Frame", root, new Vector2(1080, 1920));
            RectTransform library = CreateRect("Library", frame, Vector2.one);
            RectTransform detail = CreateRect("Detail", frame, Vector2.one);
            RectTransform search = CreateRect("CodexSearch", library, Vector2.one);
            RectTransform next = CreateRect("CodexNextPage", library, Vector2.one);
            RectTransform reading = CreateRect("Codex Reading Area", detail, Vector2.one);
            RectTransform more = CreateRect("CodexReadMore", detail, Vector2.one);
            RectTransform close = CreateRect("CodexCloseButton", frame, Vector2.one);
            RectTransform card = CreateRect("Card", library, new Vector2(300f, 294f));
            var cardView = card.gameObject.AddComponent<MonsterCodexCard>();
            RectTransform number = CreateRect("Codex Number", card, Vector2.one);
            RectTransform name = CreateRect("Codex Name", card, Vector2.one);
            RectTransform state = CreateRect("Codex State", card, Vector2.one);
            Image art = CreateRect("Codex Portrait", card, Vector2.one).gameObject.AddComponent<Image>();
            var texture = new Texture2D(64, 128);
            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, 64, 128), Vector2.one * .5f);
            art.sprite = sprite; Assign(cardView, "_art", art);
            var codex = root.gameObject.AddComponent<MonsterCodexView>();
            Assign(codex, "_frame", frame); Assign(codex, "_library", library.gameObject); Assign(codex, "_detail", detail.gameObject);
            AssignArray(codex, "_cards", new Object[] { cardView });
            try
            {
                codex.ApplyLayout();
                Assert.That(frame.rect.size, Is.EqualTo(new Vector2(width, height)));
                AssertInside(search, frame.rect.size); AssertInside(next, frame.rect.size);
                AssertInside(reading, frame.rect.size); AssertInside(more, frame.rect.size); AssertInside(close, frame.rect.size);
                Assert.That(Bounds(reading).Overlaps(Bounds(more)), Is.False);
                Assert.That(search.rect.height, Is.GreaterThanOrEqualTo(132f));
                Assert.That(close.rect.height, Is.GreaterThanOrEqualTo(132f));
                Assert.That(Bounds(art.rectTransform).Overlaps(Bounds(name)), Is.False);
                Assert.That(Bounds(art.rectTransform).Overlaps(Bounds(number)), Is.False);
                Assert.That(Bounds(name).Overlaps(Bounds(state)), Is.False);
                AssertInside(art.rectTransform, card.rect.size);
            }
            finally
            {
                Object.DestroyImmediate(canvas.gameObject); Object.DestroyImmediate(target);
                Object.DestroyImmediate(sprite); Object.DestroyImmediate(texture);
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void SelectionTextAndPortraitBandsRemainSeparateAtMinimumPortraitHeight(bool character)
        {
            RectTransform canvas = TestCanvas(1320, 1760, out RenderTexture target);
            RectTransform background = CreateRect("Background", canvas, Vector2.one);
            RectTransform safe = CreateRect("Safe", canvas, Vector2.one);
            RectTransform card = CreateRect("Card", safe, Vector2.one);
            RectTransform portrait = CreateRect("Portrait", card, Vector2.one);
            RectTransform name = CreateRect("Name", card, Vector2.one);
            RectTransform type = CreateRect("Type", card, Vector2.one);
            RectTransform state = CreateRect("State", card, Vector2.one);
            var layout = canvas.gameObject.AddComponent<ChoiceSelectionLayout>();
            Assign(layout, "_background", background); Assign(layout, "_safeArea", safe);
            AssignArray(layout, "_cards", new Object[] { card });
            AssignArray(layout, "_portraits", new Object[] { portrait });
            AssignArray(layout, "_names", new Object[] { name });
            AssignArray(layout, "_types", new Object[] { type });
            AssignArray(layout, "_states", new Object[] { state });
            var fields = new SerializedObject(layout);
            fields.FindProperty("_isCharacterSelection").boolValue = character;
            fields.ApplyModifiedPropertiesWithoutUndo();
            try
            {
                layout.ApplyLayout();
                Assert.That(Bounds(name).Overlaps(Bounds(type)), Is.False);
                Assert.That(Bounds(type).Overlaps(Bounds(state)), Is.False);
                Assert.That(Bounds(portrait).Overlaps(Bounds(name)), Is.False);
                AssertInside(portrait, card.rect.size); AssertInside(name, card.rect.size);
                AssertInside(type, card.rect.size); AssertInside(state, card.rect.size);
            }
            finally { Object.DestroyImmediate(canvas.gameObject); Object.DestroyImmediate(target); }
        }

        private static RectTransform TestCanvas(int width, int height, out RenderTexture target)
        {
            RectTransform rect = CreateRect("Test Canvas", null, new Vector2(width, height));
            Canvas canvas = rect.gameObject.AddComponent<Canvas>(); canvas.renderMode = RenderMode.WorldSpace;
            rect.sizeDelta = new Vector2(width, height);
            Camera camera = new GameObject("Test Camera", typeof(Camera)).GetComponent<Camera>();
            camera.transform.SetParent(rect, false); camera.enabled = false;
            target = new RenderTexture(width, height, 0); camera.targetTexture = target; canvas.worldCamera = camera;
            return rect;
        }

        private static Rect Bounds(RectTransform rect) =>
            new Rect(rect.anchoredPosition - Vector2.Scale(rect.rect.size, rect.pivot), rect.rect.size);

        private static RectTransform CreateRect(string name, Transform parent, Vector2 size)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            if (parent != null) rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = Vector2.one * .5f;
            rect.sizeDelta = size;
            return rect;
        }

        private static void Assign(Object target, string field, Object value)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty(field).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AssignArray(Object target, string field, Object[] values)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty array = serialized.FindProperty(field); array.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AssertInside(RectTransform child, Vector2 parentSize)
        {
            Vector2 min = child.anchoredPosition - Vector2.Scale(child.rect.size, child.pivot);
            Vector2 max = min + child.rect.size;
            Assert.That(min.x, Is.GreaterThanOrEqualTo(-.01f), child.name);
            Assert.That(min.y, Is.GreaterThanOrEqualTo(-.01f), child.name);
            Assert.That(max.x, Is.LessThanOrEqualTo(parentSize.x + .01f), child.name);
            Assert.That(max.y, Is.LessThanOrEqualTo(parentSize.y + .01f), child.name);
        }
    }
}
