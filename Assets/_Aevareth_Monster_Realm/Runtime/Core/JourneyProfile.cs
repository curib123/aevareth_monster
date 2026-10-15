using System;

namespace Aevareth.Core
{
    /// <summary>An immutable snapshot of the player's journey choices.</summary>
    public sealed class JourneyProfile
    {
        public const int CurrentSchemaVersion = 2;

        public int SchemaVersion => CurrentSchemaVersion;
        public string CharacterId { get; }
        public string StarterId { get; }
        public string CharacterName { get; }
        public int CharacterAge { get; }
        public bool HasCharacter => !string.IsNullOrEmpty(CharacterId);
        public bool HasCharacterDetails => HasCharacter && !string.IsNullOrEmpty(CharacterName) &&
            CharacterAge >= 1 && CharacterAge <= 120;
        public bool IsComplete => HasCharacterDetails && !string.IsNullOrEmpty(StarterId);

        public JourneyProfile(string characterId = "", string starterId = "", string characterName = "",
            int characterAge = 0)
        {
            characterId = characterId ?? string.Empty;
            starterId = starterId ?? string.Empty;
            characterName = NormalizeCharacterName(characterName);

            if (characterId.Length > 0 && !IsValidCharacterId(characterId))
                throw new ArgumentException("Choose a known adventurer.", nameof(characterId));
            if (starterId.Length > 0 && !IsValidStarterId(starterId))
                throw new ArgumentException("Choose a known starter.", nameof(starterId));
            if (starterId.Length > 0 && characterId.Length == 0)
                throw new ArgumentException("Choose an adventurer before a starter.", nameof(starterId));
            if (characterName.Length > 0 || characterAge != 0)
            {
                if (characterId.Length == 0)
                    throw new ArgumentException("Choose an adventurer before entering their details.", nameof(characterName));
                ValidateCharacterDetails(characterName, characterAge);
            }

            CharacterId = characterId;
            StarterId = starterId;
            CharacterName = characterName;
            CharacterAge = characterAge;
        }

        public JourneyProfile WithCharacter(string characterId)
        {
            if (!IsValidCharacterId(characterId))
                throw new ArgumentException("Choose a known adventurer.", nameof(characterId));

            return new JourneyProfile(characterId, characterId == CharacterId ? StarterId : string.Empty,
                CharacterName, CharacterAge);
        }

        public JourneyProfile WithCharacterDetails(string characterName, int characterAge)
        {
            if (!HasCharacter)
                throw new InvalidOperationException("Choose an adventurer before entering their details.");

            characterName = NormalizeCharacterName(characterName);
            ValidateCharacterDetails(characterName, characterAge);
            return new JourneyProfile(CharacterId, StarterId, characterName, characterAge);
        }

        public JourneyProfile WithStarter(string starterId)
        {
            if (!HasCharacter)
                throw new InvalidOperationException("Choose an adventurer before a starter.");
            if (!IsValidStarterId(starterId))
                throw new ArgumentException("Choose a known starter.", nameof(starterId));

            return new JourneyProfile(CharacterId, starterId, CharacterName, CharacterAge);
        }

        private static string NormalizeCharacterName(string characterName)
        {
            characterName = characterName ?? string.Empty;
            foreach (char character in characterName)
                if (char.IsControl(character))
                    throw new ArgumentException("A name cannot contain control characters.", nameof(characterName));

            return characterName.Trim();
        }

        private static void ValidateCharacterDetails(string characterName, int characterAge)
        {
            if (characterName.Length < 1 || characterName.Length > 24)
                throw new ArgumentException("Enter a name from 1 to 24 characters.", nameof(characterName));
            if (characterAge < 1 || characterAge > 120)
                throw new ArgumentOutOfRangeException(nameof(characterAge), "Enter an age from 1 to 120.");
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
