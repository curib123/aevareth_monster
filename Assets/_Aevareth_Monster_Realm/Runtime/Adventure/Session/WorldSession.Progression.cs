using System;
using System.Collections.Generic;

namespace Aevareth.Adventure
{
    public sealed partial class WorldSession
    {
        /// <summary>The last successfully committed result. A receipt is never a command to award EXP.</summary>
        public IReadOnlyList<MonsterProgressionRecord> LastBattleProgression { get; private set; } =
            Array.Empty<MonsterProgressionRecord>();
    }
}
