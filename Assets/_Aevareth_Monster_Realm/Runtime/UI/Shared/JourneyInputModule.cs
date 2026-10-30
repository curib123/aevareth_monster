using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;

namespace Aevareth.UI
{
    /// <summary>Keeps each scene's UI action state independent during asynchronous scene changes.</summary>
    public sealed class JourneyInputModule : InputSystemUIInputModule
    {
        private InputActionAsset _ownedActions;
        private InputActionReference[] _ownedReferences;

        protected override void OnEnable()
        {
            // Register the original references once before the asset setter balances and remaps them.
            base.OnEnable();
            if (Application.isPlaying && _ownedActions == null && actionsAsset != null)
            {
                // Overlapping old/new modules must not share enabled actions: the new module
                // needs an initial Point event even when the cursor has not moved.
                _ownedActions = Instantiate(actionsAsset);
                _ownedActions.name = actionsAsset.name + " (Scene UI)";
                _ownedActions.hideFlags = HideFlags.DontSave;
                actionsAsset = _ownedActions;
                _ownedReferences = new[] { point, move, leftClick, rightClick, middleClick,
                    scrollWheel, submit, cancel, trackedDeviceOrientation, trackedDevicePosition };
            }
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            if (_ownedActions == null) return;
            _ownedActions.Disable();
            if (_ownedReferences != null)
                foreach (InputActionReference reference in _ownedReferences)
                    if (reference != null) Destroy(reference);
            Destroy(_ownedActions);
        }
    }
}
