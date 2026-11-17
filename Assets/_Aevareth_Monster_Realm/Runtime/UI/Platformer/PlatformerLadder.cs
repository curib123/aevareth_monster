using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>Marker for an authored vine, rope, or ladder climb volume.</summary>
    [RequireComponent(typeof(BoxCollider2D))]
    [DisallowMultipleComponent]
    public sealed class PlatformerLadder : MonoBehaviour
    {
        [SerializeField] private Transform _lowerLanding;
        [SerializeField] private Transform _upperLanding;
        [SerializeField] private Transform _crestLanding;
        [SerializeField] private bool _automaticTraversal;
        [SerializeField] private bool _rightAscends = true;

        internal bool TryAutomaticVelocity(Vector2 position, float input, float speed, bool attached, out Vector2 velocity)
        {
            velocity = Vector2.zero;
            if (!isActiveAndEnabled || !_automaticTraversal || _lowerLanding == null || _upperLanding == null) return false;
            Vector2 start = _lowerLanding.position, end = _upperLanding.position;
            if (end.y - start.y < .2f) return false;
            float direction = input * (_rightAscends ? 1f : -1f);
            if (_crestLanding != null)
            {
                Vector2 crest = _crestLanding.position;
                float Distance(Vector2 a, Vector2 b) => Vector2.Distance(position,
                    a + (b - a) * Mathf.Clamp01(Vector2.Dot(position - a, b - a) / (b - a).sqrMagnitude));
                float first = Distance(start, crest), second = Distance(crest, end);
                bool upperSegment = second < first - .001f || Mathf.Abs(first - second) <= .001f && direction >= 0;
                if (upperSegment) start = crest; else end = crest;
            }
            Vector2 span = end - start;
            if (span.sqrMagnitude < .01f) return false;
            float length = span.magnitude;
            Vector2 axis = span / length;
            float along = Vector2.Dot(position - start, axis);
            if (!attached && (Mathf.Abs(direction) < .01f ||
                Vector2.Distance(position, start + axis * Mathf.Clamp(along, 0, length)) > .6f)) return false;
            if ((direction > 0 && along >= length - .025f) || (direction < 0 && along <= .025f)) return false;
            // Releasing horizontal input holds position. Reversing it reverses the same authored connection.
            if (Mathf.Abs(direction) < .01f) return attached;
            Vector2 target = start + axis * Mathf.Clamp(along + direction * speed * Time.fixedDeltaTime, 0, length);
            velocity = Vector2.ClampMagnitude((target - position) / Time.fixedDeltaTime, speed);
            return true;
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            var area = GetComponent<BoxCollider2D>();
            if (area != null) area.isTrigger = true;
        }
#endif
        private void OnDrawGizmosSelected()
        {
            var area = GetComponent<BoxCollider2D>();
            if (area == null) return;
            Gizmos.color = new Color(.4f, .9f, .6f, .65f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(area.offset, area.size);
        }
    }
}
