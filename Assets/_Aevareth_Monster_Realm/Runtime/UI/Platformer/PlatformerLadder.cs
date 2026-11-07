using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>Marker for an authored vine, rope, or ladder climb volume.</summary>
    [RequireComponent(typeof(BoxCollider2D))]
    [DisallowMultipleComponent]
    public sealed class PlatformerLadder : MonoBehaviour
    {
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
