using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>
    /// Presentation-only sleep and recovery states for one monster view: eased falling-asleep and waking blends, the moment the
    /// portrait swaps between its front and back artwork, the smoothed bottom-to-top recovery reveal, and the soft announcements
    /// (fall asleep, recovery beat, fully recovered, wake). It reads the owner's state and never changes HP, the sleeping flag or
    /// recovery timing; WorldSession stays the authority. A view that first sees a monster, or a different monster, snaps to its
    /// state without a transition, an event or a sound.
    /// </summary>
    public sealed class SleepPresentation
    {
        public const float TransitionSeconds = .55f, PulseGapSeconds = 6f, FlashSeconds = .9f;
        /// <summary>How quickly the drawn reveal follows real HP (exponential rate per second).</summary>
        public const float RevealRate = 3.2f;
        public const string StartCue = "sfx_sleep_start", WakeCue = "sfx_wake", PulseCue = "sfx_sleep_pulse", RecoveredCue = "sfx_sleep_recovered";

        private string _owner;
        private bool _sleeping, _visualSleeping;
        private int _hp = -1, _eventBaseHp = -1, _eventGain;
        private float _blend, _nextPulse, _flashUntil, _flashSeconds = FlashSeconds;
        private float _reveal = 1f, _revealTarget = 1f;
        private bool _hasEvent, _eventRecovered;

        /// <summary>0 awake .. 1 asleep; eased over <see cref="TransitionSeconds"/>.</summary>
        public float Blend => _blend;
        /// <summary>The artwork to show: flips when the transition passes its midpoint, so the swap hides inside the fade.</summary>
        public bool VisualSleeping => _visualSleeping;
        /// <summary>Sprite opacity: dips at the midpoint of a transition so the front/back swap is a soft cross-fade, never a cut.</summary>
        public float SpriteAlpha => _blend <= .001f || _blend >= .999f ? 1f : 1f - .6f * (1f - Mathf.Abs(2f * _blend - 1f));
        /// <summary>The drawn recovery reveal (0 = all silhouette, 1 = full colour). It eases toward <see cref="RevealTarget"/>.</summary>
        public float Reveal => _reveal;
        /// <summary>The real recovered share of HP (current / maximum); the reveal never claims more.</summary>
        public float RevealTarget => _revealTarget;

        public float Flash(float now) => Mathf.Clamp01((_flashUntil - now) / Mathf.Max(.01f, _flashSeconds));

        public void Forget() { _owner = null; _hp = -1; _eventBaseHp = -1; _hasEvent = false; }

        /// <summary>
        /// The latest recovery event, once: the actual HP gained since the previous event (several recovery ticks inside the
        /// pulse gap are reported together) and whether it completed the recovery. Refreshes without an HP change never add one.
        /// </summary>
        public bool TryTakeRecoveryEvent(out int gained, out bool recovered)
        {
            gained = _eventGain; recovered = _eventRecovered;
            if (!_hasEvent) return false;
            _hasEvent = false; _eventGain = 0; _eventRecovered = false;
            return true;
        }

        /// <summary>Observe the owner's current state. Call whenever it is refreshed; it is cheap and idempotent.</summary>
        public void Observe(string owner, bool sleeping, int hp, int maxHp, float now, bool reduced, bool announce, bool fullyRecovered = true)
        {
            _revealTarget = maxHp > 0 ? Mathf.Clamp01((float)hp / maxHp) : 0f;
            if (owner != _owner)
            {
                _owner = owner; _sleeping = _visualSleeping = sleeping; _blend = sleeping ? 1f : 0f; _hp = hp; _nextPulse = now + PulseGapSeconds;
                _reveal = _revealTarget; _eventBaseHp = hp; _hasEvent = false; _eventGain = 0; _eventRecovered = false;
                return;
            }
            bool recovered = _sleeping && fullyRecovered && maxHp > 0 && hp >= maxHp && _hp >= 0 && (_hp < maxHp || !sleeping);
            if (recovered)
            {
                if (announce) { AevarethUiRuntime.PlayCue(RecoveredCue); Raise(hp, true); }
                _flashSeconds = FlashSeconds * 1.6f;
                _flashUntil = now + _flashSeconds;
                _nextPulse = now + PulseGapSeconds;
            }
            if (sleeping != _sleeping)
            {
                _sleeping = sleeping;
                if (announce && !recovered) AevarethUiRuntime.PlayCue(sleeping ? StartCue : WakeCue);
                if (reduced) { _visualSleeping = sleeping; _blend = sleeping ? 1f : 0f; }
                _nextPulse = now + PulseGapSeconds;
                _eventBaseHp = hp;   // a new rest starts its own recovery count
            }
            else if (!recovered && sleeping && hp > _hp && _hp >= 0 && now >= _nextPulse)
            {
                if (announce) { AevarethUiRuntime.PlayCue(PulseCue); Raise(hp, false); }
                _flashSeconds = FlashSeconds; _flashUntil = now + _flashSeconds; _nextPulse = now + PulseGapSeconds;
            }
            // Lost HP restarts the count rather than going negative; an inactive view only reports what it can show.
            if (_eventBaseHp < 0 || hp < _eventBaseHp || !announce) _eventBaseHp = hp;
            _hp = hp;
        }

        private void Raise(int hp, bool recovered)
        {
            int gained = hp - Mathf.Max(0, _eventBaseHp);
            if (gained <= 0 && !recovered) return;
            _hasEvent = true; _eventGain += Mathf.Max(0, gained); _eventRecovered |= recovered;
            _eventBaseHp = hp;
        }

        /// <summary>Advance the blend and the reveal. Returns true on the frame the visual state flips, when the view should re-apply its artwork.</summary>
        public bool Tick(float deltaTime, bool reduced)
        {
            float target = _sleeping ? 1f : 0f;
            _blend = reduced ? target : Mathf.MoveTowards(_blend, target, Mathf.Max(0f, deltaTime) / TransitionSeconds);
            _reveal = reduced || Mathf.Abs(_revealTarget - _reveal) < .001f ? _revealTarget :
                Mathf.Lerp(_reveal, _revealTarget, 1f - Mathf.Exp(-Mathf.Max(0f, deltaTime) * RevealRate));
            // The artwork swaps at the midpoint of the transition, while the fade is at its lowest.
            bool pastMidpoint = _sleeping ? _blend >= .5f : _blend <= .5f;
            if (pastMidpoint && _visualSleeping != _sleeping) { _visualSleeping = _sleeping; return true; }
            return false;
        }
    }
}
