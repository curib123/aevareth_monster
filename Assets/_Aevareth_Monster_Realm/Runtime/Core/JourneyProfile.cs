using System;

namespace Aevareth.Core
{
    /// <summary>An immutable snapshot of the player's journey choices.</summary>
    public sealed class JourneyProfile
    {
        public const int CurrentSchemaVersion = 1;

        public int SchemaVersion => CurrentSchemaVersion;
        public string CharacterId { get; }
        public string StarterId { get; }
        public bool HasCharacter => !string.IsNullOrEmpty(CharacterId);
        public bool IsComplete => HasCharacter && !string.IsNullOrEmpty(StarterId);

        public JourneyProfile(string characterId = "", string starterId = "")
        {
            characterId = characterId ?? string.Empty;
            starterId = starterId ?? string.Empty;

            if (characterId.Length > 0 && !IsValidCharacterId(characterId))
                throw new ArgumentException("Choose a known adventurer.", nameof(characterId));
            if (starterId.Length > 0 && !IsValidStarterId(starterId))
                throw new ArgumentException("Choose a known starter.", nameof(starterId));
            if (starterId.Length > 0 && characterId.Length == 0)
                throw new ArgumentException("Choose an adventurer before a starter.", nameof(starterId));

            CharacterId = characterId;
            StarterId = starterId;
        }

        public JourneyProfile WithCharacter(string characterId)
        {
            if (!IsValidCharacterId(characterId))
                throw new ArgumentException("Choose a known adventurer.", nameof(characterId));

            return new JourneyProfile(characterId, characterId == CharacterId ? StarterId : string.Empty);
        }

        public JourneyProfile WithStarter(string starterId)
        {
            if (!HasCharacter)
                throw new InvalidOperationException("Choose an adventurer before a starter.");
            if (!IsValidStarterId(starterId))
                throw new ArgumentException("Choose a known starter.", nameof(starterId));

            return new JourneyProfile(CharacterId, starterId);
        }

        public static bool IsValidCharacterId(string id)
        {
            return id == "wanderer" || id == "wayfarer";
        }

        public static bool IsValidStarterId(string id)
        {
            return id == "leafkit" || id == "aquafin" || id == "flampio";
        }
    }
}
