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

        [Test]
        public void PerspectiveScaleAuthoringPreservesCustomValuesAndIsIdempotent()
        {
            RectTransform root = CreateRect("Battle", null, new Vector2(1080, 1920));
            var stage = root.gameObject.AddComponent<BattleStageLayout>();
            var data = new SerializedObject(stage);
            try
            {
                Vector2 near = data.FindProperty("_nearCompanionSize").vector2Value;
                data.FindProperty("_waterFarCompanionSize").vector2Value = new Vector2(333f, 257f);
                data.ApplyModifiedPropertiesWithoutUndo();
                Assert.That(Aevareth.Editor.BattleGroundPerspectiveAuthoring.CalibrateDefaultFarSizes(stage), Is.EqualTo(1));
                data.Update();
                Assert.That(data.FindProperty("_farCompanionSize").vector2Value, Is.EqualTo(new Vector2(380f, 340f)));
                Assert.That(data.FindProperty("_waterFarCompanionSize").vector2Value, Is.EqualTo(new Vector2(333f, 257f)));
                Assert.That(data.FindProperty("_nearCompanionSize").vector2Value, Is.EqualTo(near));
                Assert.That(Aevareth.Editor.BattleGroundPerspectiveAuthoring.CalibrateDefaultFarSizes(stage), Is.Zero);

                data.Update();
                data.FindProperty("_farCompanionSize").vector2Value = new Vector2(390f, 345f);
                data.FindProperty("_waterFarCompanionSize").vector2Value = new Vector2(320f, 255f);
                data.ApplyModifiedPropertiesWithoutUndo();
                Assert.That(Aevareth.Editor.BattleGroundPerspectiveAuthoring.CalibrateDefaultFarSizes(stage), Is.EqualTo(1));
                data.Update();
                Assert.That(data.FindProperty("_farCompanionSize").vector2Value, Is.EqualTo(new Vector2(390f, 345f)));
                Assert.That(data.FindProperty("_waterFarCompanionSize").vector2Value, Is.EqualTo(new Vector2(365f, 335f)));
                Assert.That(data.FindProperty("_nearCompanionSize").vector2Value, Is.EqualTo(near));
                Assert.That(Aevareth.Editor.BattleGroundPerspectiveAuthoring.CalibrateDefaultFarSizes(stage), Is.Zero);
            }
            finally { Object.DestroyImmediate(root.gameObject); }
        }

        [Test]
        public void NaturalBattleGroundDisablesOnlyDecorativeHaloRings()
        {
            RectTransform root = CreateRect("Battle", null, new Vector2(1080, 1920));
            var stage = root.gameObject.AddComponent<BattleStageLayout>();
            RectTransform enemyHalo = CreateRect("Enemy Ground Halo", root, Vector2.one);
            RectTransform playerHalo = CreateRect("Player Ground Halo", root, Vector2.one);
            var rings = new[]
            {
                CreateRect("Enemy Outer", enemyHalo, Vector2.one).gameObject.AddComponent<BattleRingGraphic>(),
                CreateRect("Enemy Inner", enemyHalo, Vector2.one).gameObject.AddComponent<BattleRingGraphic>(),
                CreateRect("Player Outer", playerHalo, Vector2.one).gameObject.AddComponent<BattleRingGraphic>(),
                CreateRect("Player Inner", playerHalo, Vector2.one).gameObject.AddComponent<BattleRingGraphic>()
            };
            var shadow = CreateRect("Contact Shadow", root, Vector2.one).gameObject.AddComponent<BattleShadowGraphic>();
            var otherRing = CreateRect("Capture Ring", root, Vector2.one).gameObject.AddComponent<BattleRingGraphic>();
            Assign(stage, "_enemyHalo", enemyHalo); Assign(stage, "_playerHalo", playerHalo);
            try
            {
                Assert.That(Aevareth.Editor.BattleGroundPerspectiveAuthoring.DisableGroundHaloRings(stage), Is.EqualTo(4));
                foreach (var ring in rings) Assert.That(ring.enabled, Is.False);
                Assert.That(enemyHalo.gameObject.activeSelf && playerHalo.gameObject.activeSelf, Is.True);
                Assert.That(shadow.enabled, Is.True, "Natural contact shadows remain visible.");
                Assert.That(otherRing.enabled, Is.True, "Capture and other non-ground rings remain untouched.");
                Assert.That(Aevareth.Editor.BattleGroundPerspectiveAuthoring.DisableGroundHaloRings(stage), Is.Zero);
            }
            finally { Object.DestroyImmediate(root.gameObject); }
        }

        [Test]
        public void BattleGroundContactsUsePerElementInspectorValuesAndRetainLegacyFallback()
        {
            RectTransform canvas = CreateRect("Canvas", null, new Vector2(1080, 1920));
            RectTransform content = CreateRect("Portrait Content", canvas, new Vector2(1080, 1920));
            RectTransform arena = CreateRect("Battle Arena", content, new Vector2(1080, 1920));
            Image background = CreateRect("Background", arena, new Vector2(1080, 1920)).gameObject.AddComponent<Image>();
            Image enemy = CreateRect("Enemy", arena, Vector2.one).gameObject.AddComponent<Image>();
            Image player = CreateRect("Player", arena, Vector2.one).gameObject.AddComponent<Image>();
            RectTransform enemyShadow = CreateRect("Enemy Shadow", arena, Vector2.one);
            RectTransform playerShadow = CreateRect("Player Shadow", arena, Vector2.one);
            var texture = new Texture2D(16, 16);
            var sprite = Sprite.Create(texture, new Rect(0, 0, 16, 16), Vector2.one * .5f);
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>(); monster.Front = monster.Back = sprite;
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            var layout = canvas.gameObject.AddComponent<BattleStageLayout>();
            Assign(layout, "_stageBackground", background); Assign(layout, "_enemyArt", enemy); Assign(layout, "_playerArt", player);
            Assign(layout, "_enemyShadow", enemyShadow); Assign(layout, "_playerShadow", playerShadow);
            layout.ConfigureSpriteBounds(new[] { sprite }, new[] { new Rect(.2f, .1f, .6f, .7f) });
            try
            {
                map.Element = MapElement.Fire;
                layout.Configure(map, monster, monster);
                Vector2 legacyPlayer = layout.PlayerGround, legacyEnemy = layout.EnemyGround;
                var settings = new SerializedObject(layout);
                var anchors = settings.FindProperty("_elementGroundAnchors");
                anchors.arraySize = Elements.All.Count;
                for (int i = 0; i < Elements.All.Count; i++)
                {
                    var item = anchors.GetArrayElementAtIndex(i);
                    item.FindPropertyRelative("Element").enumValueIndex = (int)Elements.All[i];
                    item.FindPropertyRelative("Player").vector2Value = new Vector2(290f + i, 820f + i);
                    item.FindPropertyRelative("Enemy").vector2Value = new Vector2(790f + i, 1210f + i);
                }
                settings.ApplyModifiedPropertiesWithoutUndo();
                for (int i = 0; i < Elements.All.Count; i++)
                {
                    map.Element = Elements.All[i];
                    layout.Configure(map, monster, monster);
                    Assert.That(layout.PlayerGround, Is.EqualTo(new Vector2(290f + i, 820f + i)), map.Element.ToString());
                    Assert.That(layout.EnemyGround, Is.EqualTo(new Vector2(790f + i, 1210f + i)), map.Element.ToString());
                    Assert.That(player.rectTransform.anchoredPosition, Is.EqualTo(layout.PlayerGround));
                    Assert.That(enemy.rectTransform.anchoredPosition, Is.EqualTo(layout.EnemyGround));
                    Assert.That(playerShadow.anchoredPosition, Is.EqualTo(layout.PlayerGround));
                    Assert.That(enemyShadow.anchoredPosition, Is.EqualTo(layout.EnemyGround));
                    Assert.That(player.rectTransform.pivot.x, Is.EqualTo(.5f).Within(.001f));
                    Assert.That(player.rectTransform.pivot.y, Is.EqualTo(.1f).Within(.001f));
                }
                settings.Update();
                var fire = anchors.GetArrayElementAtIndex(2);
                fire.FindPropertyRelative("Player").vector2Value = new Vector2(-1f, 100f);
                settings.ApplyModifiedPropertiesWithoutUndo();
                map.Element = MapElement.Fire;
                layout.Configure(map, monster, monster);
                Assert.That(layout.PlayerGround, Is.EqualTo(legacyPlayer), "Invalid entries must keep the old scene placement.");
                Assert.That(layout.EnemyGround, Is.EqualTo(legacyEnemy));
            }
            finally
            {
                Object.DestroyImmediate(canvas.gameObject); Object.DestroyImmediate(monster); Object.DestroyImmediate(map);
                Object.DestroyImmediate(sprite); Object.DestroyImmediate(texture);
            }
        }

        [TestCase(1080f, 1760f)]
        [TestCase(1320f, 1760f)]
        [TestCase(1080f, 1920f)]
        [TestCase(1080f, 2400f)]
        public void BattleControlsStayInsideTheFrameAndTheArenaKeepsItsAspect(float width, float height)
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
            string[] names = { "BattleItemsButton", "BattleRetreatButton", "BattleSwitchButton", "Battle Skill Panel" };
            foreach (string name in names) CreateRect(name, content, Vector2.one);
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/UI/Shared/MonsterHealthPanel.prefab");
            Assert.That(prefab,Is.Not.Null,"The battle layout uses the authored shared health panel.");
            var enemyPanel=Object.Instantiate(prefab,content,false);enemyPanel.name="Enemy Health Panel";
            var playerPanel=Object.Instantiate(prefab,content,false);playerPanel.name="Player Health Panel";
            Assign(layout,"_enemyHealthPanel",enemyPanel.GetComponent("MonsterHealthPanel"));
            Assign(layout,"_playerHealthPanel",playerPanel.GetComponent("MonsterHealthPanel"));
            try
            {
                layout.Configure(null, monster, monster);
                foreach (string name in names) AssertInside((RectTransform)content.Find(name), content.rect.size);
                AssertInside((RectTransform)enemyPanel.transform,content.rect.size);
                AssertInside((RectTransform)playerPanel.transform,content.rect.size);
                var items = (RectTransform)content.Find("BattleItemsButton");
                Assert.That(items.rect.height, Is.GreaterThanOrEqualTo(120f));
                Assert.That(layout.PlayerGround, Is.EqualTo(new Vector2(315f, 835f)));
                Assert.That(layout.EnemyGround, Is.EqualTo(new Vector2(805f, 1205f)));
                Assert.That(enemy.rectTransform.anchoredPosition, Is.EqualTo(layout.EnemyGround));
                Assert.That(player.rectTransform.anchoredPosition, Is.EqualTo(layout.PlayerGround));
                Assert.That(layout.ProjectToParent(layout.PlayerGround, content).y, Is.GreaterThan(650f));
                Assert.That(layout.ProjectToParent(layout.EnemyGround + Vector2.up * 285f, content).y,
                    Is.LessThanOrEqualTo(height + .01f));
                Assert.That(arena.rect.size, Is.EqualTo(new Vector2(1080f, 1920f)));
                Assert.That(arena.localScale.x, Is.EqualTo(arena.localScale.y));
                Assert.That(arena.pivot, Is.EqualTo(Vector2.one * .5f));
                for (int i = 0; i < 10; i++)
                {
                    map.Element = (MapElement)i;
                    layout.Configure(map, monster, monster);
                    AssertBattleFeedbackEnvelope(cinematic, layout, content, feedback, enemy, player);
                }
                layout.Configure(null, monster, monster);
                var enemyName = (RectTransform)enemyPanel.transform;
                float oldScale = Mathf.Min(width, height * 1080f / 1760f) / 1080f;
                float authoredOffset = (enemyName.anchoredPosition.x - width * .5f) / oldScale;
                content.sizeDelta = new Vector2(width, height + 300f);
                layout.ApplyResponsiveLayout();
                float newScale = Mathf.Min(width, (height + 300f) * 1080f / 1760f) / 1080f;
                Assert.That(enemyName.anchoredPosition.x,
                    Is.EqualTo(width * .5f + authoredOffset * newScale).Within(.01f),
                    "The authored identity offset must survive a responsive resize.");
                AssertInside(enemyName, content.rect.size);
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
                    new object[] { BattleSkills.NativeLearnset(MapElement.Grass)[0], receiver, layout, 42, true, false, null, 0 });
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
            RectTransform canvas=TestCanvas(width,height,out RenderTexture target);
            RectTransform root=CreateRect("Codex",canvas,new Vector2(width,height));PortraitResponsiveLayout.Stretch(root);
            RectTransform frame=CreateRect("Frame",root,new Vector2(1080,1920));
            RectTransform library=CreateRect("Library",frame,Vector2.one),detail=CreateRect("Detail",frame,Vector2.one);
            RectTransform search=CreateRect("CodexSearch",library,Vector2.one);
            RectTransform list=CreateRect("Codex Monster Scroll",library,Vector2.one);
            RectTransform skills=CreateRect("Codex Skill Library",detail,Vector2.one);
            var detailScroll=skills.gameObject.AddComponent<ScrollRect>();detailScroll.horizontal=false;
            RectTransform viewport=CreateRect("Viewport",skills,Vector2.one);PortraitResponsiveLayout.Stretch(viewport);
            viewport.gameObject.AddComponent<RectMask2D>();
            RectTransform content=CreateRect("Content",viewport,Vector2.one);detailScroll.viewport=viewport;detailScroll.content=content;
            RectTransform equipped=CreateRect("Codex Equipped Skills",detail,Vector2.one);
            RectTransform close=CreateRect("CodexCloseButton",library,Vector2.one);
            RectTransform modalClose=CreateRect("CodexDetailBack",detail,Vector2.one);
            var codex=root.gameObject.AddComponent<MonsterCodexView>();
            Assign(codex,"_frame",frame);Assign(codex,"_library",library.gameObject);Assign(codex,"_detail",detail.gameObject);Assign(codex,"_detailScroll",detailScroll);Assign(codex,"_equippedRoot",equipped);
            try
            {
                codex.ApplyLayout();
                Assert.That(frame.rect.size,Is.EqualTo(new Vector2(width,height)));
                foreach(var control in new[]{search,list,skills,close,modalClose})AssertInside(control,frame.rect.size);
                Assert.That(Bounds(search).Overlaps(Bounds(list)),Is.False);
                Assert.That(equipped.IsChildOf(content),Is.True,"Saved equipment shares the single complete detail flow.");
                Assert.That(Bounds(skills).Overlaps(Bounds(modalClose)),Is.False,"The fixed close control remains outside scrolling content.");
                Assert.That(detail.GetComponentsInChildren<ScrollRect>().Length,Is.EqualTo(1),"Details have one scroll owner.");
                Assert.That(Bounds(list).yMin,Is.GreaterThanOrEqualTo(180f),"The dock remains outside the library clip.");
                Assert.That(search.rect.height,Is.GreaterThanOrEqualTo(96f));
                Assert.That(close.rect.height,Is.GreaterThanOrEqualTo(132f));
                Assert.That(skills.rect.height,Is.GreaterThan(300f));
            }
            finally {Object.DestroyImmediate(canvas.gameObject);Object.DestroyImmediate(target);}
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
