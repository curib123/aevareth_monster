using System;

namespace Aevareth.Adventure
{
    public enum EndlessChallengeKind { None, Assault, Bulwark, Vitality, Precision }

    /// <summary>Bounded, rotating tradeoffs keep level-capped encounters varied without escalating stat multipliers.</summary>
    public static class EndlessChallenge
    {
        public const int FirstChallengeDepth=6;
        public static EndlessChallengeKind For(int depth,int seed) => depth<FirstChallengeDepth ? EndlessChallengeKind.None :
            (EndlessChallengeKind)(1+((long)depth-FirstChallengeDepth+Math.Max(0,seed))%4);

        public static string Description(EndlessChallengeKind kind)
        {
            switch(kind)
            {
                case EndlessChallengeKind.Assault:return "Assault: enemy offence +15%, defence -10%.";
                case EndlessChallengeKind.Bulwark:return "Bulwark: enemy defence +20%, offence -10%.";
                case EndlessChallengeKind.Vitality:return "Vitality: enemy HP +15%, offence -5%.";
                case EndlessChallengeKind.Precision:return "Precision: enemy critical chance +6 points, HP -10%.";
                default:return string.Empty;
            }
        }

        public static EnemyStrategy Strategy(EndlessChallengeKind kind,EnemyStrategy fallback)
        {
            switch(kind)
            {
                case EndlessChallengeKind.Assault:return EnemyStrategy.Aggressive;
                case EndlessChallengeKind.Bulwark:return EnemyStrategy.Guardian;
                case EndlessChallengeKind.Vitality:return EnemyStrategy.Controller;
                case EndlessChallengeKind.Precision:return EnemyStrategy.Adaptive;
                default:return fallback;
            }
        }

        public static MonsterStats Apply(MonsterStats stats,EndlessChallengeKind kind)
        {
            int Scale(int value,int percent)=>(int)Math.Min(int.MaxValue,((long)value*percent+50)/100);
            return new MonsterStats(Scale(stats.MaxHp,kind==EndlessChallengeKind.Vitality?115:kind==EndlessChallengeKind.Precision?90:100),
                Scale(stats.Offence,kind==EndlessChallengeKind.Assault?115:kind==EndlessChallengeKind.Bulwark?90:kind==EndlessChallengeKind.Vitality?95:100),
                Scale(stats.Defence,kind==EndlessChallengeKind.Bulwark?120:kind==EndlessChallengeKind.Assault?90:100),
                stats.CriticalChance+(kind==EndlessChallengeKind.Precision?.06f:0));
        }
    }
}
