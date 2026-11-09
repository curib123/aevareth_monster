using System.Collections;
using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>
    /// Matches a camera's clear colour to the screen's main colour along the safe-area edges, so the
    /// notch, status bar and gesture bar blend into the screen and it reads as full screen. Authored
    /// layouts and artwork are never touched; only <see cref="Camera.backgroundColor"/> changes.
    /// </summary>
    [DisallowMultipleComponent, RequireComponent(typeof(Camera))]
    public sealed class AevarethSafeAreaColorSync : MonoBehaviour
    {
        [SerializeField] private Camera _camera;
        [SerializeField, Tooltip("Clear colour used when the device has no unsafe margin or sampling is unavailable. Defaults to the camera's authored colour.")]
        private Color _fallback = new Color(.02f, .04f, .09f, 1f);
        [SerializeField, Min(.05f), Tooltip("Seconds between samples of the rendered screen edge.")]
        private float _refreshSeconds = .5f;
        [SerializeField, Range(0f, 1f), Tooltip("Share of the new sample blended in each refresh. 1 snaps immediately.")]
        private float _blend = .6f;
        [SerializeField, Min(1), Tooltip("Pixels inside the safe area to read, so the colour comes from drawn artwork rather than the margin.")]
        private int _insetPixels = 4;

        private Texture2D _probe;

        /// <summary>True when the safe area leaves a margin the camera clear colour is visible in.</summary>
        public static bool HasUnsafeMargin(Rect safeArea, int screenWidth, int screenHeight) =>
            screenWidth > 0 && screenHeight > 0 && safeArea.width > 0f && safeArea.height > 0f &&
            (safeArea.xMin > .5f || safeArea.yMin > .5f ||
             safeArea.xMax < screenWidth - .5f || safeArea.yMax < screenHeight - .5f);

        /// <summary>Average of the opaque samples, or <paramref name="fallback"/> when none are usable.</summary>
        public static Color Average(Color[] samples, Color fallback)
        {
            if (samples == null) return fallback;
            Vector4 sum = Vector4.zero;
            int count = 0;
            foreach (Color sample in samples)
            {
                if (sample.a < .5f) continue;
                sum += (Vector4)sample;
                count++;
            }
            if (count == 0) return fallback;
            sum /= count;
            return new Color(sum.x, sum.y, sum.z, 1f);
        }

        private void Reset()
        {
            _camera = GetComponent<Camera>();
            if (_camera != null) _fallback = _camera.backgroundColor;
        }

        private void OnEnable()
        {
            if (_camera == null) _camera = GetComponent<Camera>();
            StartCoroutine(Run());
        }

        private void OnDisable()
        {
            StopAllCoroutines();
            if (_camera != null) _camera.backgroundColor = _fallback;
        }

        private void OnDestroy()
        {
            if (_probe != null) Destroy(_probe);
        }

        private IEnumerator Run()
        {
            var wait = new WaitForSecondsRealtime(_refreshSeconds);
            while (true)
            {
                yield return new WaitForEndOfFrame();
                Refresh();
                yield return wait;
            }
        }

        private void Refresh()
        {
            if (_camera == null) return;
            int width = Screen.width, height = Screen.height;
            Rect safe = Screen.safeArea;
            if (!HasUnsafeMargin(safe, width, height))
            {
                _camera.backgroundColor = _fallback;
                return;
            }
            if (_probe == null) _probe = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            int inset = Mathf.Max(1, _insetPixels);
            int midX = Mathf.Clamp(Mathf.RoundToInt(safe.center.x), 0, width - 1);
            int top = Mathf.Clamp(Mathf.RoundToInt(safe.yMax) - inset, 0, height - 1);
            int bottom = Mathf.Clamp(Mathf.RoundToInt(safe.yMin) + inset, 0, height - 1);
            var samples = new Color[2];
            samples[0] = Read(midX, top);
            samples[1] = Read(midX, bottom);
            Color target = Average(samples, _fallback);
            Color current = _camera.backgroundColor;
            _camera.backgroundColor = Color.Lerp(current, target, _blend);
        }

        private Color Read(int x, int y)
        {
            _probe.ReadPixels(new Rect(x, y, 1, 1), 0, 0, false);
            return _probe.GetPixel(0, 0);
        }
    }
}
