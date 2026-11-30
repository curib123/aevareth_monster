using System;
using Aevareth.Adventure;
using UnityEngine;

namespace Aevareth.Core.Advertising
{
    [Serializable] public sealed class AdExperienceGrant { public string id; public int amount; }
    [Serializable] public sealed class AdRewardOffer
    {
        public int kind, coins, count, hp;
        public string item = "", monster = "";
        public long day, week, ticks;
        public AdExperienceGrant[] xp = Array.Empty<AdExperienceGrant>();
        public int Experience { get { int sum = 0; foreach (var grant in xp ?? Array.Empty<AdExperienceGrant>()) sum += grant.amount; return sum; } }
        internal string Encode() => "ad2:" + JsonUtility.ToJson(this);
        internal static AdRewardOffer Decode(string value)
        {
            if (value == null || !value.StartsWith("ad2:", StringComparison.Ordinal)) return null;
            try { return JsonUtility.FromJson<AdRewardOffer>(value.Substring(4)); } catch (ArgumentException) { return null; }
        }
    }
    /// <summary>Orchestrates receipts only. WorldSession remains the sole economy and save authority.</summary>
    public sealed class AdRewardService
    {
        private readonly AdRewardJournal _journal;
        public bool Pending => _journal.HasPending;
        public string Status { get; private set; } = "No pending reward";
        public AdRewardService(string directory) { _journal = new AdRewardJournal(directory); }
        public bool Record(string offer, string proof)
        {
            bool saved = _journal.Record(offer, proof);
            Status = saved ? "Verified completion recorded" : "Receipt pending; retry safely";
            return saved;
        }
        public bool Recover(WorldSession world)
        {
            bool saved = _journal.Recover(world);
            Status = saved ? "Verified reward saved" : "Reward pending; retry safely";
            return saved;
        }
    }
}
