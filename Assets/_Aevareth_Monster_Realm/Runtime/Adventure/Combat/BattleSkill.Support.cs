using System;

namespace Aevareth.Adventure
{
    public static partial class BattleSkills
    {
        // Compatibility hook retained while the seven former deferred supports are pipeline definitions.
        private static BattleSkill[] MissingSupportSkills() => Array.Empty<BattleSkill>();
    }
}
