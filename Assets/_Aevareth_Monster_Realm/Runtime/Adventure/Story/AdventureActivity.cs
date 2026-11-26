using System;

namespace Aevareth.Adventure
{
    public enum AdventureKind { Discovery, Puzzle, Choice, Supply, Camp, Quest, Challenge, Epilogue }

    [Serializable] public sealed class ItemGrant
    {
        public string ItemId;
        public int Count;
    }

    [Serializable] public sealed class AdventureChoice
    {
        public string Id, Caption, Response;
        public string[] RequiredFlags = Array.Empty<string>();
        public string[] GrantedFlags = Array.Empty<string>();
        public bool Correct = true;
    }

    [Serializable] public sealed class AdventureActivity
    {
        public string Id, MapId, NodeId, Title, Speaker, Prompt, QuestId;
        /// <summary>Short instruction (4 to 10 words) shown as the one primary objective. Empty keeps the older wording.</summary>
        public string Objective;
        public AdventureKind Kind;
        public string[] RequiredFlags = Array.Empty<string>();
        public AdventureChoice[] Choices = Array.Empty<AdventureChoice>();
        public int RewardCoins, RewardCrystals;
        // Retained for older authored stories. Activity resolution never grants direct experience.
        [UnityEngine.HideInInspector] public int RewardExperience;
        public ItemGrant[] Rewards = Array.Empty<ItemGrant>();
        public bool Postgame;
    }

    [Serializable] public sealed class RealmQuest
    {
        public string Id, MapId, Title, Summary;
        public string[] ActivityIds = Array.Empty<string>();
        public bool Optional;
        public string OfferActivityId;
        public string[] EncounterNodeIds = Array.Empty<string>();
        public bool IsLocalJob => !string.IsNullOrEmpty(OfferActivityId);
        /// <summary>Taken out of play. Ids, flags and saved progress stay valid; the quest never opens, is never guided to and is not listed.</summary>
        public bool Retired;
    }

    [Serializable] public sealed class RealmChapter
    {
        public string MapId, Title;
        public int Index;
        public float MinHours, MaxHours;
        public string[] MainActivityIds = Array.Empty<string>();
    }

    [Serializable] public sealed class RealmChallenge
    {
        public string Id, MapId, NodeId, Title, Description;
        public string[] RequiredFlags = Array.Empty<string>();
        public int TowerFloor;
        [UnityEngine.Serialization.FormerlySerializedAs("Legendary")] public bool RequiresCapture;
        public bool Superboss, Champion;
    }

    public static class AdventureFlags
    {
        public static string Done(string id) => "adventure-complete-" + id;
        public static string Choice(string id, string choice) => "adventure-choice-" + id + "-" + choice;
        public const string Initialized = "adventure-expanded-journey";
        public const string EpilogueDone = "adventure-concord-epilogue";
    }
}
