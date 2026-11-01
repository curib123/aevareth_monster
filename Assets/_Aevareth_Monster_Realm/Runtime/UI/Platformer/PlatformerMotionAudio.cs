using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>Plays quiet world cues on the same beats as the authored foot dust.</summary>
    [DisallowMultipleComponent]
    public sealed class PlatformerMotionAudio : MonoBehaviour
    {
        [SerializeField] private PlatformerFootstepEffects _effects;
        [SerializeField] private string _walkCue = "sfx_platformer_walk";
        [SerializeField] private string _runCue = "sfx_platformer_run";
        [SerializeField] private string _slideCue = "sfx_platformer_slide";
        [SerializeField] private string _landCue = "sfx_platformer_land";

        private void OnEnable()
        {
            if (_effects != null) _effects.Cue += Play;
        }

        private void OnDisable()
        {
            if (_effects != null) _effects.Cue -= Play;
        }

        private void Play(PlatformerMotionCue cue)
        {
            switch (cue)
            {
                case PlatformerMotionCue.Walk: AevarethUiRuntime.PlayCue(_walkCue); break;
                case PlatformerMotionCue.Run: AevarethUiRuntime.PlayCue(_runCue); break;
                case PlatformerMotionCue.Slide: AevarethUiRuntime.PlayCue(_slideCue); break;
                case PlatformerMotionCue.Land: AevarethUiRuntime.PlayCue(_landCue); break;
            }
        }
    }
}
