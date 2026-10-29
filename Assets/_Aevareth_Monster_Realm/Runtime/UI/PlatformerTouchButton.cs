using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Aevareth.UI
{
    /// <summary>Tracks simultaneous touches on an authored platformer control.</summary>
    public sealed class PlatformerTouchButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        private readonly HashSet<int> _pointers = new HashSet<int>();
        public bool IsPressed => _pointers.Count != 0;
        public event Action Pressed;

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_pointers.Add(eventData.pointerId) && _pointers.Count == 1) Pressed?.Invoke();
        }

        public void OnPointerUp(PointerEventData eventData) => _pointers.Remove(eventData.pointerId);
        public void Clear() => _pointers.Clear();
        private void OnDisable() => Clear();
    }
}
