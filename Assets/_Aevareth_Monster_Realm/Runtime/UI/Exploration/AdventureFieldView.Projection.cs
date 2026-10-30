using System;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    public sealed partial class AdventureFieldView
    {
        [SerializeField] private Image[] _stopDirections = Array.Empty<Image>();

        private void PlaceGroundedStops(float scale)
        {
            // A landing stays on its painted road while the camera moves.
            for (int i = 0; i < _displayedNodes.Length; i++)
            {
                var root = _stopRoots[i];
                if (root == null || !root.gameObject.activeSelf) continue;
                if (root.parent != _content) root.SetParent(_content, false);
                root.anchoredPosition = GetNodePosition(_displayedNodes[i].Id);
                root.localScale = Vector3.one * Mathf.Max(1f, .85f / scale);
                if (i < _stopDirections.Length && _stopDirections[i] != null)
                    _stopDirections[i].gameObject.SetActive(false);
            }
        }
    }
}
