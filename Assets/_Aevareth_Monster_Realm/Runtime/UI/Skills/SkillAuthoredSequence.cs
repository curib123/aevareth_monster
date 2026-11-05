using System;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Editable visual tracks sampled by the existing battle clock. No gameplay authority.</summary>
    [DisallowMultipleComponent]
    public sealed class SkillAuthoredSequence : MonoBehaviour
    {
        public enum Anchor { Caster, Target, Projectile }

        [Serializable]
        public sealed class SpriteTrack
        {
            public Image Image;
            public Sprite[] Frames = Array.Empty<Sprite>();
            public Anchor Anchor;
            public Vector2 Offset;
            public Vector2 Travel;
            public Vector2 Size = new Vector2(240, 240);
            [Range(0, 1)] public float Start, End = 1;
            public float FramesPerSecond = 12;
            public bool Loop, Aim;
            public AnimationCurve Scale = AnimationCurve.Linear(0, 1, 1, 1);
            public AnimationCurve Opacity = AnimationCurve.Linear(0, 1, 1, 0);
        }

        [Serializable]
        public sealed class ParticleTrack
        {
            public ParticleSystem System;
            public Anchor Anchor;
            public Vector2 Offset;
            [Range(0, 1)] public float Start, End = 1;
        }

        public AnimationCurve CasterLift = AnimationCurve.Linear(0, 0, 1, 0);
        [Tooltip("Fraction of the layout's safe direct-strike displacement; 0 is home, 1 is contact.")]
        public AnimationCurve CasterAdvance = AnimationCurve.Linear(0, 0, 1, 0);
        public AnimationCurve CasterLean = AnimationCurve.Linear(0, 0, 1, 0);
        public AnimationCurve CasterScaleX = AnimationCurve.Linear(0, 1, 1, 1);
        public AnimationCurve CasterScaleY = AnimationCurve.Linear(0, 1, 1, 1);
        public AnimationCurve CameraZoom = AnimationCurve.Linear(0, 1, 1, 1);
        public AnimationCurve CameraPanX = AnimationCurve.Linear(0, 0, 1, 0);
        public AnimationCurve CameraPanY = AnimationCurve.Linear(0, 0, 1, 0);
        public AnimationCurve CameraTilt = AnimationCurve.Linear(0, 0, 1, 0);
        public Vector2 EmissionOffset;
        public SpriteTrack[] Sprites = Array.Empty<SpriteTrack>();
        public ParticleTrack[] Particles = Array.Empty<ParticleTrack>();
        private RectTransform _rect;
        private float _previousTime = -1;

        public Vector2 ProjectilePoint(Vector2 from, Vector2 to, float time, float release, float contact) =>
            Vector2.Lerp(from, to, Mathf.InverseLerp(release, contact, time));

        public void Sample(Vector2 from, Vector2 to, float time, float duration, float release, float contact, bool reduced, bool softFlash)
        {
            if (_rect == null) _rect = (RectTransform)transform;
            float direction = to.x < from.x ? -1 : 1;
            if (!reduced) from.y += CasterLift.Evaluate(time);
            from += new Vector2(EmissionOffset.x * direction, EmissionOffset.y);
            Vector2 projectile = ProjectilePoint(from, to, time, release, contact);
            foreach (var track in Sprites)
            {
                if (track.Image == null) continue;
                bool visible = time >= track.Start && time < track.End && track.Frames.Length > 0;
                track.Image.enabled = visible;
                if (!visible) continue;
                float age = Mathf.InverseLerp(track.Start, track.End, time);
                int frame = Mathf.FloorToInt((time - track.Start) * duration * track.FramesPerSecond);
                frame = track.Loop ? frame % track.Frames.Length : Mathf.Min(frame, track.Frames.Length - 1);
                track.Image.sprite = track.Frames[frame];
                Vector2 offset = track.Offset + track.Travel * age;
                Vector2 point = Point(track.Anchor, from, to, projectile) + new Vector2(offset.x * direction, offset.y);
                var rect = track.Image.rectTransform;
                rect.anchoredPosition = Local(point);
                rect.sizeDelta = Vector2.Scale(track.Size, _rect.rect.size / new Vector2(1080, 1920));
                rect.localScale = Vector3.one * Mathf.Max(0, track.Scale.Evaluate(age));
                if (!track.Aim) rect.localScale = Vector3.Scale(rect.localScale, new Vector3(direction, 1, 1));
                float angle = track.Aim ? Mathf.Atan2(to.y - from.y, to.x - from.x) * Mathf.Rad2Deg : 0;
                rect.localRotation = Quaternion.Euler(0, 0, angle);
                var tint = track.Image.color;
                tint.a = Mathf.Clamp01(track.Opacity.Evaluate(age)) * (softFlash ? .45f : 1);
                track.Image.color = tint;
            }
            foreach (var track in Particles)
            {
                if (track.System == null) continue;
                bool visible = !reduced && time >= track.Start && time < track.End;
                if (!visible) { track.System.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); continue; }
                Vector2 point = Point(track.Anchor, from, to, projectile) + new Vector2(track.Offset.x * direction, track.Offset.y);
                track.System.transform.localPosition = new Vector3(Local(point).x, Local(point).y, -.1f);
                bool restart = _previousTime < track.Start || time < _previousTime;
                float seconds = (time - (restart ? track.Start : _previousTime)) * duration;
                track.System.Simulate(Mathf.Max(0, seconds), true, restart, false);
            }
            _previousTime = time;
        }

        private static Vector2 Point(Anchor anchor, Vector2 from, Vector2 to, Vector2 projectile) =>
            anchor == Anchor.Caster ? from : anchor == Anchor.Target ? to : projectile;
        private Vector2 Local(Vector2 point) => _rect.rect.min + Vector2.Scale(point / new Vector2(1080, 1920), _rect.rect.size);

        public void ResetEffect()
        {
            _previousTime = -1;
            foreach (var track in Sprites) if (track.Image != null) track.Image.enabled = false;
            foreach (var track in Particles) if (track.System != null) track.System.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
        private void OnDisable() => ResetEffect();
    }
}
