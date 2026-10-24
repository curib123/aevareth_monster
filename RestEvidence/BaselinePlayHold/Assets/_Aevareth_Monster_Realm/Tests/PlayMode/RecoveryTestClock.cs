using System;
using System.Reflection;
using Aevareth.Adventure;

namespace Aevareth.Tests.PlayMode
{
    internal static class RecoveryTestClock
    {
        private static readonly FieldInfo Clock = typeof(WorldSession).GetField("_utcNow", BindingFlags.Instance | BindingFlags.NonPublic);
        public static void FreezeSystemClock(WorldSession session)
        {
            if (session == null) return;
            var current = (Func<DateTime>)Clock.GetValue(session);
            // Explicit clocks supplied by recovery scenarios must keep their own advancing timeline.
            if (current.Method.DeclaringType.Assembly != typeof(WorldSession).Assembly) return;
            DateTime now = current(); Clock.SetValue(session, (Func<DateTime>)(() => now));
            session.TryUpdateRecovery();
        }
        public static bool Advance(WorldSession session, TimeSpan duration)
        {
            DateTime now = ((Func<DateTime>)Clock.GetValue(session))().Add(duration);
            Clock.SetValue(session, (Func<DateTime>)(() => now));
            return session.TryUpdateRecovery();
        }
    }
}
