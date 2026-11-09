namespace Aevareth.Adventure
{
    public sealed partial class WorldProgress
    {
        /// <summary>Daily/weekly reward claims and the protected clock. Copied with every progress transaction.</summary>
        internal PeriodicRewardState Periodic { get; set; } = new PeriodicRewardState();
    }
}
