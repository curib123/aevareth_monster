using System;
using UnityEngine;

namespace Aevareth.Adventure
{
    /// <summary>The two clocks the protected game clock listens to. Tests substitute their own.</summary>
    public interface IRewardTimeSource
    {
        /// <summary>The phone's date and time. The player can change it, so it is never trusted on its own.</summary>
        DateTime UtcNow { get; }
        /// <summary>Time since the device started. It keeps counting while the screen is off and ignores date/time changes.</summary>
        long MonotonicMilliseconds { get; }
        /// <summary>Identifies the current device start (Android boot count). Empty when the platform cannot say.</summary>
        string BootId { get; }
    }

    public sealed class DeviceTimeSource : IRewardTimeSource
    {
        public DateTime UtcNow => DateTime.UtcNow;

        public string BootId
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                try
                {
                    using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                    using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                    using (var resolver = activity.Call<AndroidJavaObject>("getContentResolver"))
                    using (var settings = new AndroidJavaClass("android.provider.Settings$Global"))
                    {
                        int boots = settings.CallStatic<int>("getInt", resolver, "boot_count", -1);
                        return boots >= 0 ? boots.ToString() : string.Empty;
                    }
                }
                catch (Exception) { return string.Empty; }
#else
                return string.Empty;
#endif
            }
        }

        public long MonotonicMilliseconds
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                // elapsedRealtime also counts deep sleep, unlike the process monotonic clock.
                using (var clock = new AndroidJavaClass("android.os.SystemClock")) return clock.CallStatic<long>("elapsedRealtime");
#else
                // Not the phone: a monotonic counter that date changes cannot move (Editor and desktop builds).
                return (long)(System.Diagnostics.Stopwatch.GetTimestamp() * 1000.0 / System.Diagnostics.Stopwatch.Frequency);
#endif
            }
        }
    }

    /// <summary>What the protected clock remembers between launches (saved with the world progress).</summary>
    [Serializable]
    public sealed class TrustedClockState
    {
        public bool HasAnchor;
        /// <summary>The trusted time at the last check, and the device uptime at that moment.</summary>
        public long AnchorTrustedTicks, AnchorMonotonicMilliseconds;
        /// <summary>The device start the anchor belongs to (empty when unknown).</summary>
        public string BootId = string.Empty;
        /// <summary>The latest trusted time ever seen. Trusted time never goes back before it.</summary>
        public long HighWaterTicks;

        public TrustedClockState Clone() => (TrustedClockState)MemberwiseClone();
    }

    /// <summary>
    /// A date and time that moving the phone's clock cannot bend. While the device stays on, trusted time advances with the
    /// device uptime and ignores the phone's date entirely. After a restart (uptime resets) the phone's date is used again, but
    /// never earlier than the latest time the game has already seen, so setting the date back never repeats a reward.
    /// An offline game cannot fully stop someone who restarts the device with the date moved forward; it only makes that slow.
    /// </summary>
    public static class TrustedClock
    {
        /// <summary>The phone's date may drift this far from the protected clock before the game reports a change.</summary>
        public static readonly TimeSpan SkewTolerance = TimeSpan.FromMinutes(2);

        public static DateTime Evaluate(TrustedClockState state, IRewardTimeSource source, out bool deviceClockChanged)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (source == null) throw new ArgumentNullException(nameof(source));
            long wall = source.UtcNow.Ticks, uptime = source.MonotonicMilliseconds;
            string boot = source.BootId ?? string.Empty;
            deviceClockChanged = false;
            long trusted;
            // Same device start when the platform names it; otherwise uptime that has not gone backwards is the best evidence.
            bool bootKnown = boot.Length > 0 && !string.IsNullOrEmpty(state.BootId);
            bool sameStart = state.HasAnchor && uptime >= state.AnchorMonotonicMilliseconds && (!bootKnown || boot == state.BootId);
            if (sameStart)
            {
                // Same session of the device: only elapsed uptime counts.
                trusted = state.AnchorTrustedTicks + (uptime - state.AnchorMonotonicMilliseconds) * TimeSpan.TicksPerMillisecond;
                deviceClockChanged = Math.Abs(wall - trusted) > SkewTolerance.Ticks;
            }
            else
            {
                // First launch, or the device restarted since the last check.
                trusted = Math.Max(wall, state.HighWaterTicks);
                deviceClockChanged = state.HasAnchor && wall < state.HighWaterTicks - SkewTolerance.Ticks;
            }
            trusted = Math.Max(trusted, state.HighWaterTicks);   // never earlier than anything already seen
            trusted = Math.Min(trusted, DateTime.MaxValue.Ticks - TimeSpan.TicksPerDay);
            state.HasAnchor = true;
            state.AnchorTrustedTicks = trusted;
            state.AnchorMonotonicMilliseconds = uptime;
            state.BootId = boot;
            state.HighWaterTicks = trusted;
            return new DateTime(trusted, DateTimeKind.Utc);
        }
    }
}
