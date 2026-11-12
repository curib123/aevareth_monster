using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>
    /// Presentation-only sleep and recovery states for one monster view: eased falling-asleep and waking blends, the moment the
    /// portrait swaps between its front and back artwork, and the soft announcements (fall asleep, recovery beat, fully recovered,
    /// wake). It reads the owner's state and never changes HP, the sleeping flag or recovery timing; WorldSession stays the authority.
    /// A view that first sees a monster, or a different monster, snaps to its state without a transition or a sound.
    /// </summary>
    public sealed class SleepPresentation
    {
        public const float TransitionSeconds = .55f, PulseGapSeconds = 6f, FlashSeconds = .9f;
        public const string StartCue = "sfx_sleep_start", WakeCue = "sfx_wake", PulseCue = "sfx_sleep_pulse", RecoveredCue = "sfx_sleep_recovered";

        private string _owner;
        private bool _sleeping, _visualSleeping;
        private int _hp = -1;
        private float _blend, _nextPulse, _flashUntil, _flashSeconds = FlashSeconds;

        /// <summary>0 awake .. 1 asleep; eased over <see cref="TransitionSeconds"/>.</summary>
        public float Blend => _blend;
        /// <summary>The artwork to show: flips when the transition passes its midpoint, so the swap hides inside the fade.</summary>
        public bool VisualSleeping => _visualSleeping;
        /// <summary>Sprite opacity: dips at the midpoint of a transition so the front/back swap is a soft cross-fade, never a cut.</summary>
        public float SpriteAlpha => _blend <= .001f || _blend >= .999f ? 1f : 1f - .6f * (1f - Mathf.Abs(2f * _blend - 1f));

        public float Flash(float now) => Mathf.Clamp01((_flashUntil - now) / Mathf.Max(.01f, _flashSeconds));

        public void Forget() { _owner = null; _hp = -1; }

        /// <summary>Observe the owner's current state. Call whenever it is refreshed; it is cheap and idempotent.</summary>
        public void Observe(string owner, bool sleeping, int hp, int maxHp, float now, bool reduced, bool announce)
        {
            if (owner != _owner)
            {
                _owner = owner; _sleeping = _visualSleeping = sleeping; _blend = sleeping ? 1f : 0f; _hp = hp; _nextPulse = now + PulseGapSeconds;
                return;
            }
            if (sleeping != _sleeping)
            {
                _sleeping = sleeping;
                if (announce) AevarethUiRuntime.PlayCue(sleeping ? StartCue : WakeCue);
                if (reduced) { _visualSleeping = sleeping; _blend = sleeping ? 1f : 0f; }
                _nextPulse = now + PulseGapSeconds;
            }
            else if (sleeping && hp > _hp && _hp >= 0)
            {
                bool recovered = maxHp > 0 && hp >= maxHp && _hp < maxHp;
                if (recovered)
                {
                    if (announce) AevarethUiRuntime.PlayCue(RecoveredCue);
                    _flashSeconds = FlashSeconds * 1.6f; _flashUntil = now + _flashSeconds; _nextPulse = now + PulseGapSeconds;
                }
                else if (now >= _nextPulse)
                {
                    if (announce) AevarethUiRuntime.PlayCue(PulseCue);
                    _flashSeconds = FlashSeconds; _flashUntil = now + _flashSeconds; _nextPulse = now + PulseGapSeconds;
                }
            }
            _hp = hp;
        }

        /// <summary>Advance the blend. Returns true on the frame the visual state flips, when the view should re-apply its artwork.</summary>
        public bool Tick(float deltaTime, bool reduced)
        {
            float target = _sleeping ? 1f : 0f;
            _blend = reduced ? target : Mathf.MoveTowards(_blend, target, Mathf.Max(0f, deltaTime) / TransitionSeconds);
            // The artwork swaps at the midpoint of the transition, while the fade is at its lowest.
            bool pastMidpoint = _sleeping ? _blend >= .5f : _blend <= .5f;
            if (pastMidpoint && _visualSleeping != _sleeping) { _visualSleeping = _sleeping; return true; }
            return false;
        }
    }
}
