using System.Collections;
using System.Linq;
using System.Reflection;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Aevareth.Tests.PlayMode
{
    public sealed class PlatformerBoundaryFramingTests
    {
        private GameObject _root;
        private Transform _player;
        private Camera _camera;
        private PlatformerCamera _follow;
        private SpriteRenderer _start, _end;
        private Texture2D _texture;
        private Sprite _sprite;

        [SetUp]
        public void CreateIsolatedCameraAndBoundaryArtwork()
        {
            _root = new GameObject("Boundary framing test");
            _player = new GameObject("Player").transform; _player.SetParent(_root.transform);
            var cameraObject = new GameObject("Camera"); cameraObject.transform.SetParent(_root.transform);
            cameraObject.SetActive(false);
            _camera = cameraObject.AddComponent<Camera>();
            _camera.orthographic = true; _camera.orthographicSize = 5.5f; _camera.aspect = 9f / 20f;
            _camera.transform.position = new Vector3(0f, 2f, -10f);
            _follow = cameraObject.AddComponent<PlatformerCamera>();
            Set("_target", _player); Set("_offset", new Vector2(.5f, 2f));
            Set("_bounds", new Rect(-30f, -12f, 60f, 24f)); Set("_minimumHorizontalHalfSpan", 3.1f);
            Set("_boundaryFramingPadding", .2f); Set("_boundaryFramingDistance", 1.5f); Set("_boundaryFramingBlend", 3f);
            _texture = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            _texture.SetPixels(Enumerable.Repeat(Color.white, 16).ToArray()); _texture.Apply();
            _sprite = Sprite.Create(_texture, new Rect(0f, 0f, 4f, 4f), Vector2.one * .5f, 4f, 0, SpriteMeshType.FullRect);
            _start = Artwork("Start", -10f); _end = Artwork("End", 10f);
            cameraObject.SetActive(true);
        }

        [UnityTearDown]
        public IEnumerator DestroyIsolatedObjects()
        {
            Object.Destroy(_root); Object.Destroy(_sprite); Object.Destroy(_texture);
            yield return null;
        }

        [UnityTest]
        public IEnumerator OptionalBindingsAndDisabledArtworkKeepTheExistingFollowPosition()
        {
            _player.position = new Vector3(-7.1f, 0f);
            _follow.SnapToTarget();
            Vector3 ordinary = _camera.transform.position;
            float lens = _camera.orthographicSize;
            Assert.That(ordinary.x, Is.EqualTo(-6.6f).Within(.001f));
            Set("_startBoundaryArtwork", _start); Set("_endBoundaryArtwork", _end);
            _start.enabled = false; _end.enabled = false;
            _follow.SnapToTarget(); yield return null;
            Assert.That(_camera.transform.position, Is.EqualTo(ordinary));
            Assert.That(_camera.orthographicSize, Is.EqualTo(lens));
            _start.enabled = true; _start.gameObject.SetActive(false);
            _follow.SnapToTarget();
            Assert.That(_camera.transform.position, Is.EqualTo(ordinary));
        }

        [UnityTest]
        public IEnumerator AuthoredCameraBoundsShowHalfOfEachBlockerAndReleaseToOrdinaryFollow()
        {
            Set("_startBoundaryArtwork", _start); Set("_endBoundaryArtwork", _end);
            _start.transform.localScale = _end.transform.localScale = new Vector3(6f, 4f, 1f);
            Set("_bounds", new Rect(_start.bounds.center.x, -12f, _end.bounds.center.x - _start.bounds.center.x, 24f));
            foreach (float aspect in new[] { 9f / 16f, 9f / 20f, 9f / 24f, 3f / 4f })
            {
                _camera.aspect = aspect;
                _player.position = new Vector3(-5.6f, 0f);
                _follow.SnapToTarget();
                AssertHalfFramed(_start, true);
                Assert.That(_camera.transform.position.x, Is.LessThan(_player.position.x + .5f));
                _player.position = new Vector3(5.6f, 0f);
                _follow.SnapToTarget();
                AssertHalfFramed(_end, false);
                _player.position = Vector3.zero;
                _follow.SnapToTarget(); yield return null;
                Assert.That(_camera.transform.position.x, Is.EqualTo(.5f).Within(.001f), "Following resumes away from either end.");
                AssertLensAndHeight();
            }
        }

        [UnityTest]
        public IEnumerator OversizedArtworkCannotPushThePlayerOutsideTheViewport()
        {
            foreach (bool start in new[] { true, false })
            {
                _start.transform.localScale = new Vector3(20f, 2f, 1f);
                _end.transform.localScale = new Vector3(20f, 2f, 1f);
                Set("_startBoundaryArtwork", start ? _start : null);
                Set("_endBoundaryArtwork", start ? null : _end);
                _player.position = new Vector3(start ? .5f : -.5f, 0f);
                _follow.SnapToTarget(); yield return null;
                Vector3 viewport = _camera.WorldToViewportPoint(_player.position);
                Assert.That(viewport.x, Is.InRange(.02f, .98f));
                AssertLensAndHeight();
            }
        }

        private SpriteRenderer Artwork(string name, float x)
        {
            var item = new GameObject(name); item.transform.SetParent(_root.transform);
            item.transform.position = new Vector3(x, 1f, 0f); item.transform.localScale = new Vector3(3f, 2f, 1f);
            var renderer = item.AddComponent<SpriteRenderer>(); renderer.sprite = _sprite;
            return renderer;
        }

        private void Set(string name, object value)
        {
            var field = typeof(PlatformerCamera).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, name); field.SetValue(_follow, value);
        }

        private void AssertHalfFramed(SpriteRenderer artwork, bool start)
        {
            Bounds bounds = artwork.bounds;
            float min = _camera.WorldToViewportPoint(bounds.min).x;
            float max = _camera.WorldToViewportPoint(bounds.max).x;
            Assert.That((min + max) * .5f, Is.EqualTo(start ? 0f : 1f).Within(.001f));
            Assert.That(start ? max : min, Is.InRange(.02f, .98f));
            Vector3 player = _camera.WorldToViewportPoint(_player.position);
            Assert.That(player.x, Is.InRange(0f, 1f));
            AssertLensAndHeight();
        }

        private void AssertLensAndHeight()
        {
            Assert.That(_camera.orthographicSize, Is.EqualTo(Mathf.Max(5.5f, 3.1f / _camera.aspect)).Within(.0001f));
            Assert.That(_camera.transform.position.y, Is.EqualTo(2f).Within(.001f));
            Assert.That(_camera.transform.position.z, Is.EqualTo(-10f));
        }
    }
}
