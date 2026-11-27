using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class BattleMonsterVisualTests
    {
        private GameObject _socket;
        private Texture2D _texture;
        private Sprite _sprite;
        private Image _image;
        private BattleMonsterVisual _visual;
        private SpriteRenderer _renderer;

        [SetUp] public void SetUp()
        {
            _texture = new Texture2D(40, 60);
            _sprite = Sprite.Create(_texture, new Rect(0, 0, 40, 60), new Vector2(.3f, .1f), 100, 0, SpriteMeshType.FullRect);
            _socket = new GameObject("Authored fighter socket", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            _image = _socket.GetComponent<Image>();
            _image.sprite = _sprite;
            _image.rectTransform.sizeDelta = new Vector2(200, 300);
            _image.rectTransform.pivot = new Vector2(.4f, .15f);
            var child = new GameObject("Authored sprite visual", typeof(SpriteRenderer));
            child.transform.SetParent(_socket.transform, false);
            _renderer = child.GetComponent<SpriteRenderer>();
            _visual = _socket.AddComponent<BattleMonsterVisual>();
            _visual.ConfigureRenderer(_renderer);
        }

        [TearDown] public void TearDown()
        {
            Object.DestroyImmediate(_socket);
            Object.DestroyImmediate(_sprite);
            Object.DestroyImmediate(_texture);
        }

        [TestCase(false)] [TestCase(true)]
        public void SpriteRendererMirrorsTheWholeSpriteAroundTheAuthoredContact(bool flipped)
        {
            _image.rectTransform.localScale = new Vector3(.75f, 1.1f, 1f);
            _image.rectTransform.localRotation = Quaternion.Euler(0, 0, 7);
            _image.rectTransform.pivot = flipped ? new Vector2(.6f, .15f) : new Vector2(.4f, .15f);
            _visual.SetFacing(flipped);
            Assert.That(_renderer.flipX, Is.EqualTo(flipped));
            Assert.That(_image.rectTransform.localScale.x, Is.GreaterThan(0));
            foreach (Vector2 point in new[] { Vector2.zero, Vector2.one, new Vector2(.4f, .15f), new Vector2(.2f, .7f) })
            {
                Vector2 native = (Vector2.Scale(point, _sprite.rect.size) - _sprite.pivot) / _sprite.pixelsPerUnit;
                if (flipped) native.x = -native.x;
                Vector3 actual = _renderer.transform.TransformPoint(native);
                Vector2 faced = flipped ? new Vector2(1 - point.x, point.y) : point;
                Vector3 expected = _socket.transform.TransformPoint(Vector2.Scale(faced - _image.rectTransform.pivot, _image.rectTransform.rect.size));
                Assert.That(Vector2.Distance(actual, expected), Is.LessThan(.001f));
            }
        }

        [Test] public void RenderingUsesOneSpriteWhileTheExistingImageRemainsAvailableToAnimationOwners()
        {
            _image.color = new Color(.3f, .6f, .8f, .4f);
            _visual.Synchronize();
            Assert.That(_image.enabled, Is.True);
            Assert.That(_renderer.enabled, Is.True);
            Assert.That(_renderer.sprite, Is.SameAs(_image.sprite));
            Assert.That(_renderer.color, Is.EqualTo(_image.color));
            using (var vertices = new VertexHelper())
            {
                vertices.AddVert(Vector3.zero, Color.white, Vector2.zero);
                _visual.ModifyMesh(vertices);
                Assert.That(vertices.currentVertCount, Is.Zero, "The compatibility Image must not draw a duplicate sprite.");
            }
            _image.enabled = false;
            _visual.Synchronize();
            Assert.That(_renderer.enabled, Is.False);
            _image.enabled = true;
            _visual.Synchronize();
            Assert.That(_renderer.enabled, Is.True);
        }

        [Test] public void CanonicalCastAndHitPointsFollowFacingWithoutChangingAnimationScale()
        {
            var root = new GameObject("Battle layout", typeof(BattleStageLayout));
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            var enemy = new GameObject("Enemy socket", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            try
            {
                monster.Front = _sprite;
                var presentation = MonsterBattlePresentation.Grounded;
                presentation.CastPoint = new Vector2(.15f, .7f);
                presentation.HitPoint = new Vector2(.4f, .45f);
                monster.BattlePresentation = new[] { presentation };
                var stage = root.GetComponent<BattleStageLayout>();
                var data = new SerializedObject(stage);
                data.FindProperty("_playerArt").objectReferenceValue = _image;
                data.FindProperty("_playerVisual").objectReferenceValue = _visual;
                data.FindProperty("_enemyArt").objectReferenceValue = enemy.GetComponent<Image>();
                data.ApplyModifiedPropertiesWithoutUndo();
                stage.Configure(null, monster, monster);
                _image.rectTransform.pivot = new Vector2(.5f, 0);
                _image.rectTransform.anchoredPosition = new Vector2(250, 500);
                Assert.That(_renderer.flipX, Is.True);
                Assert.That(stage.CastPoint(_image), Is.EqualTo(new Vector2(320, 710)));
                Assert.That(stage.HitPoint(_image).x, Is.EqualTo(270).Within(.001f));
                _image.rectTransform.localScale = new Vector3(1.02f, .98f, 1);
                _visual.Synchronize();
                Assert.That(_renderer.flipX, Is.True);
                Assert.That(_image.rectTransform.localScale.x, Is.EqualTo(1.02f));
                Assert.That(stage.CastPoint(_image).x, Is.EqualTo(321.4f).Within(.001f));
            }
            finally { Object.DestroyImmediate(root); Object.DestroyImmediate(monster); Object.DestroyImmediate(enemy); }
        }

        [TestCase(false)] [TestCase(true)]
        public void StockSkillSocketsFollowTheVisibleBodyOnPaddedForms(bool flip)
        {
            var root = new GameObject("Padded form sockets", typeof(BattleStageLayout));
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            try
            {
                monster.Front = _sprite;
                monster.BattlePresentation = new[] { MonsterBattlePresentation.Grounded };
                var stage = root.GetComponent<BattleStageLayout>();
                var data = new SerializedObject(stage);
                data.FindProperty("_playerArt").objectReferenceValue = _image;
                data.FindProperty("_playerVisual").objectReferenceValue = _visual;
                var sprites = data.FindProperty("_sprites");
                var bounds = data.FindProperty("_visibleRects");
                sprites.arraySize = bounds.arraySize = 1;
                sprites.GetArrayElementAtIndex(0).objectReferenceValue = _sprite;
                var silhouette = new Rect(.23f, .09f, .44f, .31f);
                bounds.GetArrayElementAtIndex(0).rectValue = silhouette;
                data.ApplyModifiedPropertiesWithoutUndo();
                stage.Configure(null, monster, monster);
                _visual.SetFacing(flip);
                Vector2 face = _visual.FacingPoint(Rect.NormalizedToPoint(silhouette, MonsterBattlePresentation.Grounded.CastPoint));
                var rect = _image.rectTransform;
                Vector2 expected = rect.anchoredPosition + Vector2.Scale(face - rect.pivot, rect.rect.size);
                Assert.That(Vector2.Distance(stage.CastPoint(_image), expected), Is.LessThan(.01f));
                Assert.That(Vector2.Distance(stage.HitPoint(_image), stage.VisualCenter(_image)), Is.LessThan(.01f));
                var custom = MonsterBattlePresentation.Grounded;
                custom.CastPoint.x += .000001f;
                monster.BattlePresentation[0] = custom;
                stage.Configure(null, monster, monster);
                _visual.SetFacing(flip);
                Vector2 customFace = _visual.FacingPoint(custom.CastPoint);
                Vector2 customExpected = rect.anchoredPosition + Vector2.Scale(customFace - rect.pivot, rect.rect.size);
                Assert.That(Vector2.Distance(stage.CastPoint(_image), customExpected), Is.LessThan(.01f));
            }
            finally { Object.DestroyImmediate(root); Object.DestroyImmediate(monster); }
        }

        [TestCase(RenderMode.WorldSpace)] [TestCase(RenderMode.ScreenSpaceCamera)]
        public void NativeCameraRendersMirroredSpriteAboveBackgroundAndBelowOverlay(RenderMode mode)
        {
            var scene = EditorSceneManager.NewPreviewScene();
            var target = new RenderTexture(128, 128, 24);
            var readback = new Texture2D(128, 128, TextureFormat.RGBA32, false);
            RenderTexture previous = RenderTexture.active;
            try
            {
                var cameraObject = new GameObject("Sprite evidence camera", typeof(Camera));
                SceneManager.MoveGameObjectToScene(cameraObject, scene);
                Camera camera = cameraObject.GetComponent<Camera>();
                camera.scene = scene;
                camera.enabled = false; camera.orthographic = true; camera.orthographicSize = 1;
                camera.transform.position = new Vector3(0, 0, -10);
                camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = Color.black;
                camera.cullingMask = 1 << 31; camera.targetTexture = target;
                var canvasObject = new GameObject("Camera canvas", typeof(RectTransform), typeof(Canvas));
                SceneManager.MoveGameObjectToScene(canvasObject, scene);
                canvasObject.layer = 31;
                Canvas canvas = canvasObject.GetComponent<Canvas>();
                canvas.renderMode = mode; canvas.worldCamera = camera; canvas.planeDistance = 1;
                var canvasRect = (RectTransform)canvas.transform;
                if (mode == RenderMode.WorldSpace)
                {
                    canvasRect.sizeDelta = new Vector2(2, 2);
                    canvasRect.localPosition = Vector3.zero;
                    canvasRect.localScale = Vector3.one;
                }
                Canvas.ForceUpdateCanvases();
                var background = new GameObject("Painted ground stand-in", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                background.layer = 31; background.transform.SetParent(canvas.transform, false);
                Image backgroundImage = background.GetComponent<Image>(); backgroundImage.color = Color.green;
                backgroundImage.rectTransform.anchorMin = Vector2.zero; backgroundImage.rectTransform.anchorMax = Vector2.one;
                backgroundImage.rectTransform.offsetMin = backgroundImage.rectTransform.offsetMax = Vector2.zero;
                SceneManager.MoveGameObjectToScene(_socket, scene);
                _socket.layer = _renderer.gameObject.layer = 31;
                _socket.transform.SetParent(canvas.transform, false);
                _image.rectTransform.anchorMin = _image.rectTransform.anchorMax = Vector2.one * .5f;
                _image.rectTransform.pivot = Vector2.one * .5f;
                _image.rectTransform.anchoredPosition = Vector2.zero;
                _image.rectTransform.sizeDelta = canvasRect.rect.size * .6f;
                _renderer.sortingOrder = 10;
                for (int y = 0; y < _texture.height; y++)
                    for (int x = 0; x < _texture.width; x++) _texture.SetPixel(x, y, x < _texture.width / 2 ? Color.red : Color.blue);
                _texture.Apply();
                foreach (bool flipped in new[] { false, true })
                {
                    _visual.SetFacing(flipped);
                    Canvas.ForceUpdateCanvases(); _visual.Synchronize();
                    camera.Render(); RenderTexture.active = target;
                    readback.ReadPixels(new Rect(0, 0, 128, 128), 0, 0); readback.Apply();
                    Color left = readback.GetPixel(44, 64), right = readback.GetPixel(84, 64);
                    Assert.That(flipped ? left.b : left.r, Is.GreaterThan(.8f), mode + " left half");
                    Assert.That(flipped ? right.r : right.b, Is.GreaterThan(.8f), mode + " right half");
                    Assert.That(readback.GetPixel(5, 5).g, Is.GreaterThan(.8f), "The ground remains behind the fighter.");
                }
                var overlay = new GameObject("Authored foreground effect", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Canvas));
                overlay.layer = 31; overlay.transform.SetParent(canvas.transform, false);
                var overlayImage = overlay.GetComponent<Image>(); overlayImage.color = Color.white;
                overlayImage.rectTransform.sizeDelta = canvasRect.rect.size * .2f;
                var overlayCanvas = overlay.GetComponent<Canvas>(); overlayCanvas.overrideSorting = true; overlayCanvas.sortingOrder = 20;
                Canvas.ForceUpdateCanvases(); camera.Render(); RenderTexture.active = target;
                readback.ReadPixels(new Rect(0, 0, 128, 128), 0, 0); readback.Apply();
                Color center = readback.GetPixel(64, 64);
                Assert.That(Mathf.Min(center.r, center.g, center.b), Is.GreaterThan(.8f), "Authored effects must render over either facing.");
            }
            finally
            {
                RenderTexture.active = previous;
                Object.DestroyImmediate(readback); target.Release(); Object.DestroyImmediate(target);
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [TestCase(false)] [TestCase(true)]
        public void PreviewAuthoringUsesTheSharedPrefabAndKeepsEffectsAndModalsAboveBothFighters(bool recreateDormantCanvases)
        {
            var scene = EditorSceneManager.OpenPreviewScene("Assets/_Aevareth_Monster_Realm/Scenes/Battle/Battle.unity");
            try
            {
                var screen = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<BattleScreen>(true)).Single();
                var cinematic = new SerializedObject(screen.GetComponent<BattleCinematicPlayer>());
                var screenData = new SerializedObject(screen);
                Object[] dormantOverlays =
                {
                    cinematic.FindProperty("_feedback").objectReferenceValue,
                    screenData.FindProperty("_captureOrb").objectReferenceValue,
                    screenData.FindProperty("_feedback").objectReferenceValue,
                    screenData.FindProperty("_itemPulse").objectReferenceValue,
                    screenData.FindProperty("_retreatConfirmation").objectReferenceValue,
                    new SerializedObject(screen.GetComponent<BattlePartyView>()).FindProperty("_sheet").objectReferenceValue,
                    new SerializedObject(screen.GetComponent<BattleItemView>()).FindProperty("_drawer").objectReferenceValue
                };
                var dormantTargets = dormantOverlays.Select(reference => reference as GameObject ?? ((Component)reference).gameObject).ToArray();
                if (recreateDormantCanvases)
                    foreach (GameObject target in dormantTargets)
                    {
                        Object.DestroyImmediate(target.GetComponent<GraphicRaycaster>());
                        Object.DestroyImmediate(target.GetComponent<Canvas>());
                    }
                CanonicalBattleMonsterAuthoring.AuthorPreview(screen);
                var stage = new SerializedObject(screen.GetComponent<BattleStageLayout>());
                var visuals = new[] { "_enemyVisual", "_playerVisual" }.Select(field =>
                    stage.FindProperty(field).objectReferenceValue as BattleMonsterVisual).ToArray();
                Assert.That(visuals.All(visual => visual != null && visual.Renderer != null), Is.True);
                foreach (var visual in visuals)
                    Assert.That(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(visual.Renderer.gameObject),
                        Is.EqualTo(CanonicalBattleMonsterAuthoring.PrefabPath));
                int highest = visuals.Max(visual => visual.Renderer.sortingOrder);
                var effects = (RectTransform)cinematic.FindProperty("_effectRoot").objectReferenceValue;
                Assert.That(effects.GetComponent<Canvas>().sortingOrder, Is.GreaterThan(highest));
                var statuses = new SerializedObject(screen.GetComponent<SkillStatusController>());
                var statusRoot = (RectTransform)statuses.FindProperty("_statusRoot").objectReferenceValue;
                Assert.That(statusRoot.GetComponent<Canvas>().sortingOrder, Is.GreaterThan(highest));
                var result = (GameObject)screenData.FindProperty("_resultPanel").objectReferenceValue;
                Assert.That(result.GetComponent<Canvas>().sortingOrder, Is.GreaterThan(highest));
                Assert.That(result.GetComponent<GraphicRaycaster>(), Is.Not.Null);
                var parentCanvas = screen.GetComponent<Canvas>();
                foreach (GameObject target in dormantTargets)
                {
                    var overlay = target.GetComponent<Canvas>();
                    Assert.That(overlay, Is.Not.Null, target.name);
                    Assert.That(target.activeSelf, Is.False, target.name + " stays dormant after authoring.");
                    Assert.That(new SerializedObject(overlay).FindProperty("m_OverrideSorting").boolValue,
                        Is.True, target.name + " retains sorting while inactive.");
                    try
                    {
                        target.SetActive(true);
                        Assert.That(target.activeInHierarchy, Is.True, target.name);
                        Assert.That(overlay.overrideSorting, Is.True, target.name);
                        Assert.That(overlay.sortingLayerID, Is.EqualTo(parentCanvas.sortingLayerID), target.name);
                        Assert.That(overlay.sortingOrder, Is.GreaterThan(highest), target.name);
                        if (target == dormantTargets[4] || target == dormantTargets[5] || target == dormantTargets[6])
                            Assert.That(target.GetComponent<GraphicRaycaster>(), Is.Not.Null, target.name + " remains interactive.");
                    }
                    finally { target.SetActive(false); }
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [TestCase(false)] [TestCase(true)]
        public void PreviewAuthoringRejectsMalformedOverlaySorting(bool active)
        {
            var scene = EditorSceneManager.OpenPreviewScene("Assets/_Aevareth_Monster_Realm/Scenes/Battle/Battle.unity");
            try
            {
                var screen = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<BattleScreen>(true)).Single();
                var cinematic = new SerializedObject(screen.GetComponent<BattleCinematicPlayer>());
                var effects = (RectTransform)cinematic.FindProperty("_effectRoot").objectReferenceValue;
                effects.gameObject.SetActive(active);
                var canvas = effects.GetComponent<Canvas>();
                canvas.overrideSorting = false;
                canvas.sortingOrder = screen.GetComponent<Canvas>().sortingOrder;
                var error = Assert.Throws<System.InvalidOperationException>(() => CanonicalBattleMonsterAuthoring.AuthorPreview(screen));
                Assert.That(error.Message, Does.Contain(effects.name));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test] public void ExistingImageBattleRetainsBackArtworkUntilItsCanonicalRendererIsAuthored()
        {
            var scene = EditorSceneManager.OpenPreviewScene("Assets/_Aevareth_Monster_Realm/Scenes/Battle/Battle.unity");
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            var back = Sprite.Create(_texture, new Rect(0, 0, 40, 60), Vector2.one * .5f);
            try
            {
                monster.Front = _sprite; monster.Back = back;
                var screen = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<BattleScreen>(true)).Single();
                var layout = screen.GetComponent<BattleStageLayout>();
                var canvas = screen.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                ((RectTransform)canvas.transform).sizeDelta = new Vector2(1080, 1920);
                screen.GetComponent<PortraitFrame>().ApplyLayout();
                var data = new SerializedObject(layout);
                var player = data.FindProperty("_playerArt").objectReferenceValue as Image;
                var existing = data.FindProperty("_playerVisual").objectReferenceValue as BattleMonsterVisual;
                if (existing != null && existing.Renderer != null)
                {
                    var renderer = existing.Renderer;
                    existing.ConfigureRenderer(null);
                    Object.DestroyImmediate(renderer.gameObject);
                }
                Assert.That(existing == null || existing.Renderer == null, Is.True,
                    "Create the legacy renderer state in this disposable preview even after the production scene is migrated.");
                layout.Configure(null, monster, monster);
                Assert.That(player.sprite, Is.SameAs(back));
                CanonicalBattleMonsterAuthoring.AuthorPreview(screen);
                layout.Configure(null, monster, monster);
                Assert.That(player.sprite, Is.SameAs(_sprite));
                Assert.That(player.GetComponent<BattleMonsterVisual>().Renderer.flipX, Is.True);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
                Object.DestroyImmediate(monster); Object.DestroyImmediate(back);
            }
        }

        [Test] public void GroundDepthControlsSortingAndWorldLightPreservesTheAnimatedImageTint()
        {
            const string root = "Assets/_Aevareth_Monster_Realm/";
            var scene = EditorSceneManager.OpenPreviewScene(root + "Scenes/Battle/Battle.unity");
            try
            {
                var screen = scene.GetRootGameObjects().SelectMany(gameObject => gameObject.GetComponentsInChildren<BattleScreen>(true)).Single();
                var stage = screen.GetComponent<BattleStageLayout>();
                var canvas = screen.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                ((RectTransform)canvas.transform).sizeDelta = new Vector2(1080, 1920);
                screen.GetComponent<PortraitFrame>().ApplyLayout();
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(root + "Data/Adventure/Maps/verdant-reach.asset");
                var species = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(root + "Data/Adventure/Monsters/leafkit.asset");
                stage.Configure(map, species, species);
                var fields = new SerializedObject(stage);
                var player = (Image)fields.FindProperty("_playerArt").objectReferenceValue;
                var shadow = (RectTransform)fields.FindProperty("_playerShadow").objectReferenceValue;
                var motion = (BattleEnvironmentMotion)fields.FindProperty("_environmentMotion").objectReferenceValue;
                var playerVisual = (BattleMonsterVisual)fields.FindProperty("_playerVisual").objectReferenceValue;
                var enemyVisual = (BattleMonsterVisual)fields.FindProperty("_enemyVisual").objectReferenceValue;
                Assert.That(playerVisual.Renderer.sortingOrder, Is.GreaterThan(enemyVisual.Renderer.sortingOrder));
                var restingShadow = shadow.anchoredPosition;
                float jump = stage.EnemyGround.y - stage.PlayerGround.y + 30f;
                player.rectTransform.anchoredPosition += Vector2.up * jump;
                stage.SyncAirborneGrounding(player, jump);
                Assert.That(Vector2.Distance(shadow.anchoredPosition, restingShadow), Is.LessThan(.01f));
                Assert.That(playerVisual.Renderer.sortingOrder, Is.GreaterThan(enemyVisual.Renderer.sortingOrder));
                stage.SyncGrounding();
                Assert.That(enemyVisual.Renderer.sortingOrder, Is.GreaterThan(playerVisual.Renderer.sortingOrder));

                var animated = new Color(.7f, .8f, .9f, .6f);
                player.color = animated;
                playerVisual.Synchronize();
                Color lit = playerVisual.Renderer.color;
                Assert.That(player.color, Is.EqualTo(animated));
                Assert.That(lit.r, Is.EqualTo(animated.r * motion.FighterTint.r).Within(.001f));
                Assert.That(lit.g, Is.EqualTo(animated.g * motion.FighterTint.g).Within(.001f));
                Assert.That(lit.b, Is.EqualTo(animated.b * motion.FighterTint.b).Within(.001f));
                Assert.That(lit.a, Is.EqualTo(animated.a * player.canvasRenderer.GetInheritedAlpha()).Within(.001f));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
