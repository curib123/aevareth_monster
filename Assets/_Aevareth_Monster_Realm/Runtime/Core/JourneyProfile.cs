using System;

namespace Aevareth.Core
{
    public enum JourneyOnboardingStage { CharacterSelection=0, StarterSelection=1, Introduction=2, Tutorial=3, Complete=4 }
    /// <summary>An immutable snapshot of the player's journey choices.</summary>
    public sealed class JourneyProfile
    {
        public const int CurrentSchemaVersion = 3;
        public const int TutorialPageCount = 4;

        public int SchemaVersion => CurrentSchemaVersion;
        public string CharacterId { get; }
        public string StarterId { get; }
        public string CharacterName { get; }
        public int CharacterAge { get; }
        public JourneyOnboardingStage OnboardingStage { get; }
        public int TutorialPage { get; }
        public bool HasCharacter => !string.IsNullOrEmpty(CharacterId);
        public bool HasCharacterDetails => HasCharacter && !string.IsNullOrEmpty(CharacterName) &&
            CharacterAge >= 1 && CharacterAge <= 120;
        public bool IsComplete => HasCharacterDetails && !string.IsNullOrEmpty(StarterId);

        public JourneyProfile(string characterId = "", string starterId = "", string characterName = "",
            int characterAge = 0, JourneyOnboardingStage? onboardingStage = null, int tutorialPage = 0)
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
            OnboardingStage=onboardingStage??(IsComplete?JourneyOnboardingStage.Introduction:HasCharacterDetails?JourneyOnboardingStage.StarterSelection:JourneyOnboardingStage.CharacterSelection);
            if(!Enum.IsDefined(typeof(JourneyOnboardingStage),OnboardingStage))throw new ArgumentOutOfRangeException(nameof(onboardingStage));
            if(OnboardingStage==JourneyOnboardingStage.StarterSelection&&!HasCharacterDetails)throw new ArgumentException("Save character details before choosing a starter.");
            if(OnboardingStage>=JourneyOnboardingStage.Introduction&&(!HasCharacter||string.IsNullOrEmpty(StarterId)))throw new ArgumentException("An introduction requires both saved choices.");
            if(tutorialPage<0||tutorialPage>TutorialPageCount||(OnboardingStage<JourneyOnboardingStage.Tutorial&&tutorialPage!=0)||(OnboardingStage==JourneyOnboardingStage.Tutorial&&tutorialPage==TutorialPageCount))throw new ArgumentOutOfRangeException(nameof(tutorialPage));
            TutorialPage=OnboardingStage==JourneyOnboardingStage.Complete?TutorialPageCount:tutorialPage;
        }

        public JourneyProfile WithCharacter(string characterId)
        {
            if (!IsValidCharacterId(characterId))
                throw new ArgumentException("Choose a known adventurer.", nameof(characterId));

            return new JourneyProfile(characterId, characterId == CharacterId ? StarterId : string.Empty,
                CharacterName, CharacterAge,characterId==CharacterId?OnboardingStage:JourneyOnboardingStage.CharacterSelection,characterId==CharacterId?TutorialPage:0);
        }

        public JourneyProfile WithCharacterDetails(string characterName, int characterAge)
        {
            if (!HasCharacter)
                throw new InvalidOperationException("Choose an adventurer before entering their details.");

            characterName = NormalizeCharacterName(characterName);
            ValidateCharacterDetails(characterName, characterAge);
            return new JourneyProfile(CharacterId, StarterId, characterName, characterAge,OnboardingStage,TutorialPage);
        }

        public JourneyProfile WithStarter(string starterId)
        {
            if (!HasCharacter)
                throw new InvalidOperationException("Choose an adventurer before a starter.");
            if (!IsValidStarterId(starterId))
                throw new ArgumentException("Choose a known starter.", nameof(starterId));

            return new JourneyProfile(CharacterId, starterId, CharacterName, CharacterAge,OnboardingStage,TutorialPage);
        }

        public JourneyProfile ConfirmCharacter()
        {
            if(OnboardingStage>=JourneyOnboardingStage.StarterSelection)return this;
            if(!HasCharacterDetails)throw new InvalidOperationException("Save an adventurer's name and age first.");
            return At(JourneyOnboardingStage.StarterSelection);
        }
        public JourneyProfile ConfirmStarter()
        {
            if(OnboardingStage>=JourneyOnboardingStage.Introduction)return this;
            if(OnboardingStage!=JourneyOnboardingStage.StarterSelection||!IsComplete)throw new InvalidOperationException("Confirm an adventurer and a starter first.");
            return At(JourneyOnboardingStage.Introduction);
        }
        public JourneyProfile CompleteIntroduction()
        {
            if(OnboardingStage>=JourneyOnboardingStage.Tutorial)return this;
            if(OnboardingStage!=JourneyOnboardingStage.Introduction)throw new InvalidOperationException("Save both choices before the introduction.");
            return At(JourneyOnboardingStage.Tutorial);
        }
        public JourneyProfile AdvanceTutorial(int expectedPage)
        {
            if(OnboardingStage==JourneyOnboardingStage.Complete)return this;
            if(OnboardingStage!=JourneyOnboardingStage.Tutorial)throw new InvalidOperationException("Complete the introduction before the tutorial.");
            if(expectedPage!=TutorialPage)return this;
            int page=TutorialPage+1;
            return At(page==TutorialPageCount?JourneyOnboardingStage.Complete:JourneyOnboardingStage.Tutorial,page);
        }
        private JourneyProfile At(JourneyOnboardingStage stage,int page=0)=>new JourneyProfile(CharacterId,StarterId,CharacterName,CharacterAge,stage,page);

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
