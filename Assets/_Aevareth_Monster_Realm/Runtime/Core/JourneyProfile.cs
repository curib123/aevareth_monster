using System;

namespace Aevareth.Core
{
    public enum JourneyOnboardingStage { CharacterSelection=0, StarterSelection=1, Introduction=2, Tutorial=3, Complete=4 }
    /// <summary>Whether the interactive Home tutorial is owed to this journey. Legacy journeys are never forced into it.</summary>
    public enum HomeTutorialStatus { NotOffered=0, Pending=1, Completed=2, Skipped=3 }
    /// <summary>Guided lessons whose progress is saved in the journey profile. Home keeps its original fields.</summary>
    public enum TutorialLesson { Home=0, Battle=1, Capture=2, MonsterManagement=3, LevelUp=4 }
    /// <summary>An immutable snapshot of the player's journey choices.</summary>
    public sealed class JourneyProfile
    {
        public const int CurrentSchemaVersion = 6;
        public const int MaxHomeTutorialStep = 32;
        public const int MaxLessonStep = 32;
        /// <summary>Distinct item lessons tracked in <see cref="ItemTutorialsSeen"/> (one bit each).</summary>
        public const int MaxItemTutorials = 16;
        public const int TutorialPageCount = 4;

        public int SchemaVersion => CurrentSchemaVersion;
        public string CharacterId { get; }
        public string StarterId { get; }
        public string CharacterName { get; }
        public int CharacterAge { get; }
        public JourneyOnboardingStage OnboardingStage { get; }
        public int TutorialPage { get; }
        public HomeTutorialStatus HomeTutorial { get; }
        /// <summary>Number of Home tutorial steps already completed while the tutorial is pending.</summary>
        public int HomeTutorialStep { get; }
        /// <summary>True when the first Home visit after onboarding should start (or resume) the Home tutorial.</summary>
        public bool ShouldOfferHomeTutorial => HomeTutorial == HomeTutorialStatus.Pending && OnboardingStage == JourneyOnboardingStage.Complete;
        /// <summary>The first-battle lesson (skills, effectiveness, stats, winning, rewards).</summary>
        public HomeTutorialStatus BattleTutorial { get; }
        public int BattleTutorialStep { get; }
        /// <summary>The first-capture lesson; while it is owed, its wild target opens above a 50% real capture chance.</summary>
        public HomeTutorialStatus CaptureTutorial { get; }
        public int CaptureTutorialStep { get; }
        /// <summary>The first captured-team lesson; offered once the journey owns a second monster.</summary>
        public HomeTutorialStatus MonsterManagementTutorial { get; }
        public int MonsterManagementTutorialStep { get; }
        /// <summary>The first level-up lesson; offered only after a real committed level-up exists.</summary>
        public HomeTutorialStatus LevelUpTutorial { get; }
        public int LevelUpTutorialStep { get; }
        /// <summary>Whether contextual item lessons are offered to this journey (never forced on established journeys).</summary>
        public bool ItemTutorialsOffered { get; }
        /// <summary>One bit per item lesson already shown.</summary>
        public int ItemTutorialsSeen { get; }
        public HomeTutorialStatus LessonStatus(TutorialLesson lesson) =>
            lesson == TutorialLesson.Battle ? BattleTutorial :
            lesson == TutorialLesson.Capture ? CaptureTutorial :
            lesson == TutorialLesson.MonsterManagement ? MonsterManagementTutorial :
            lesson == TutorialLesson.LevelUp ? LevelUpTutorial : HomeTutorial;
        public int LessonStep(TutorialLesson lesson) =>
            lesson == TutorialLesson.Battle ? BattleTutorialStep :
            lesson == TutorialLesson.Capture ? CaptureTutorialStep :
            lesson == TutorialLesson.MonsterManagement ? MonsterManagementTutorialStep :
            lesson == TutorialLesson.LevelUp ? LevelUpTutorialStep : HomeTutorialStep;
        /// <summary>True when a lesson is still owed and onboarding has finished.</summary>
        public bool ShouldOfferLesson(TutorialLesson lesson) =>
            LessonStatus(lesson) == HomeTutorialStatus.Pending && OnboardingStage == JourneyOnboardingStage.Complete;
        public bool HasSeenItemTutorial(int lesson) => lesson >= 0 && lesson < MaxItemTutorials && (ItemTutorialsSeen & (1 << lesson)) != 0;
        public bool ShouldOfferItemTutorial(int lesson) =>
            ItemTutorialsOffered && OnboardingStage == JourneyOnboardingStage.Complete && lesson >= 0 && lesson < MaxItemTutorials && !HasSeenItemTutorial(lesson);
        public bool HasCharacter => !string.IsNullOrEmpty(CharacterId);
        public bool HasCharacterDetails => HasCharacter && !string.IsNullOrEmpty(CharacterName) &&
            CharacterAge >= 1 && CharacterAge <= 120;
        public bool IsComplete => HasCharacterDetails && !string.IsNullOrEmpty(StarterId);

        public JourneyProfile(string characterId = "", string starterId = "", string characterName = "",
            int characterAge = 0, JourneyOnboardingStage? onboardingStage = null, int tutorialPage = 0,
            HomeTutorialStatus? homeTutorial = null, int homeTutorialStep = 0,
            HomeTutorialStatus? battleTutorial = null, int battleTutorialStep = 0,
            HomeTutorialStatus? captureTutorial = null, int captureTutorialStep = 0,
            bool? itemTutorialsOffered = null, int itemTutorialsSeen = 0,
            HomeTutorialStatus? monsterManagementTutorial = null, int monsterManagementTutorialStep = 0,
            HomeTutorialStatus? levelUpTutorial = null, int levelUpTutorialStep = 0)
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
            // A journey still being onboarded owes the Home tutorial. A profile constructed already complete
            // (fixtures, cheat builds, legacy journeys) is never forced into it; replay stays available.
            HomeTutorial=homeTutorial??(OnboardingStage==JourneyOnboardingStage.Complete?HomeTutorialStatus.NotOffered:HomeTutorialStatus.Pending);
            if(!Enum.IsDefined(typeof(HomeTutorialStatus),HomeTutorial))throw new ArgumentOutOfRangeException(nameof(homeTutorial));
            if(homeTutorialStep<0||homeTutorialStep>MaxHomeTutorialStep)throw new ArgumentOutOfRangeException(nameof(homeTutorialStep));
            HomeTutorialStep=HomeTutorial==HomeTutorialStatus.NotOffered?0:homeTutorialStep;
            // A journey that owes the Home tutorial is new, so it also owes the battle, capture, management, level-up
            // and item lessons. Established or prebuilt-complete journeys are never forced into them.
            var owed=HomeTutorial==HomeTutorialStatus.NotOffered?HomeTutorialStatus.NotOffered:HomeTutorialStatus.Pending;
            BattleTutorial=ValidStatus(battleTutorial??owed,nameof(battleTutorial));
            CaptureTutorial=ValidStatus(captureTutorial??owed,nameof(captureTutorial));
            MonsterManagementTutorial=ValidStatus(monsterManagementTutorial??owed,nameof(monsterManagementTutorial));
            LevelUpTutorial=ValidStatus(levelUpTutorial??owed,nameof(levelUpTutorial));
            BattleTutorialStep=BattleTutorial==HomeTutorialStatus.NotOffered?0:ValidStep(battleTutorialStep,nameof(battleTutorialStep));
            CaptureTutorialStep=CaptureTutorial==HomeTutorialStatus.NotOffered?0:ValidStep(captureTutorialStep,nameof(captureTutorialStep));
            MonsterManagementTutorialStep=MonsterManagementTutorial==HomeTutorialStatus.NotOffered?0:ValidStep(monsterManagementTutorialStep,nameof(monsterManagementTutorialStep));
            LevelUpTutorialStep=LevelUpTutorial==HomeTutorialStatus.NotOffered?0:ValidStep(levelUpTutorialStep,nameof(levelUpTutorialStep));
            ItemTutorialsOffered=itemTutorialsOffered??HomeTutorial!=HomeTutorialStatus.NotOffered;
            if(itemTutorialsSeen<0||itemTutorialsSeen>=(1<<MaxItemTutorials))throw new ArgumentOutOfRangeException(nameof(itemTutorialsSeen));
            ItemTutorialsSeen=itemTutorialsSeen;
        }

        private static HomeTutorialStatus ValidStatus(HomeTutorialStatus status,string name)
        {
            if(!Enum.IsDefined(typeof(HomeTutorialStatus),status))throw new ArgumentOutOfRangeException(name);
            return status;
        }
        private static int ValidStep(int step,string name)
        {
            if(step<0||step>MaxLessonStep)throw new ArgumentOutOfRangeException(name);
            return step;
        }

        public JourneyProfile WithCharacter(string characterId)
        {
            if (!IsValidCharacterId(characterId))
                throw new ArgumentException("Choose a known adventurer.", nameof(characterId));

            return new JourneyProfile(characterId, characterId == CharacterId ? StarterId : string.Empty,
                CharacterName, CharacterAge,characterId==CharacterId?OnboardingStage:JourneyOnboardingStage.CharacterSelection,characterId==CharacterId?TutorialPage:0,HomeTutorial,HomeTutorialStep,
                BattleTutorial,BattleTutorialStep,CaptureTutorial,CaptureTutorialStep,ItemTutorialsOffered,ItemTutorialsSeen,
                MonsterManagementTutorial,MonsterManagementTutorialStep,LevelUpTutorial,LevelUpTutorialStep);
        }

        public JourneyProfile WithCharacterDetails(string characterName, int characterAge)
        {
            if (!HasCharacter)
                throw new InvalidOperationException("Choose an adventurer before entering their details.");

            characterName = NormalizeCharacterName(characterName);
            ValidateCharacterDetails(characterName, characterAge);
            return new JourneyProfile(CharacterId, StarterId, characterName, characterAge,OnboardingStage,TutorialPage,HomeTutorial,HomeTutorialStep,
                BattleTutorial,BattleTutorialStep,CaptureTutorial,CaptureTutorialStep,ItemTutorialsOffered,ItemTutorialsSeen,
                MonsterManagementTutorial,MonsterManagementTutorialStep,LevelUpTutorial,LevelUpTutorialStep);
        }

        public JourneyProfile WithStarter(string starterId)
        {
            if (!HasCharacter)
                throw new InvalidOperationException("Choose an adventurer before a starter.");
            if (!IsValidStarterId(starterId))
                throw new ArgumentException("Choose a known starter.", nameof(starterId));

            return new JourneyProfile(CharacterId, starterId, CharacterName, CharacterAge,OnboardingStage,TutorialPage,HomeTutorial,HomeTutorialStep,
                BattleTutorial,BattleTutorialStep,CaptureTutorial,CaptureTutorialStep,ItemTutorialsOffered,ItemTutorialsSeen,
                MonsterManagementTutorial,MonsterManagementTutorialStep,LevelUpTutorial,LevelUpTutorialStep);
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
        /// <summary>Releases onboarding to the optional gameplay lessons once the opening checkpoint is ready.</summary>
        public JourneyProfile SkipFirstJourney()
        {
            if(OnboardingStage==JourneyOnboardingStage.Complete)return this;
            if(OnboardingStage<JourneyOnboardingStage.Introduction)throw new InvalidOperationException("Save both choices before the journey begins.");
            return At(JourneyOnboardingStage.Complete,TutorialPageCount);
        }
        private JourneyProfile At(JourneyOnboardingStage stage,int page=0)=>new JourneyProfile(CharacterId,StarterId,CharacterName,CharacterAge,stage,page,HomeTutorial,HomeTutorialStep,
                BattleTutorial,BattleTutorialStep,CaptureTutorial,CaptureTutorialStep,ItemTutorialsOffered,ItemTutorialsSeen,
                MonsterManagementTutorial,MonsterManagementTutorialStep,LevelUpTutorial,LevelUpTutorialStep);

        /// <summary>Records one more completed Home tutorial step; ignores stale, duplicate or non-pending requests.</summary>
        public JourneyProfile AdvanceHomeTutorial(int expectedStep)
        {
            if(HomeTutorial!=HomeTutorialStatus.Pending||expectedStep!=HomeTutorialStep||HomeTutorialStep>=MaxHomeTutorialStep)return this;
            return WithHomeTutorial(HomeTutorialStatus.Pending,HomeTutorialStep+1);
        }
        public JourneyProfile CompleteHomeTutorial(int finalStep)=>HomeTutorial!=HomeTutorialStatus.Pending?this:
            WithHomeTutorial(HomeTutorialStatus.Completed,Math.Max(HomeTutorialStep,Math.Min(finalStep,MaxHomeTutorialStep)));
        public JourneyProfile SkipHomeTutorial()=>HomeTutorial!=HomeTutorialStatus.Pending?this:WithHomeTutorial(HomeTutorialStatus.Skipped,HomeTutorialStep);
        private JourneyProfile WithHomeTutorial(HomeTutorialStatus status,int step)=>
            new JourneyProfile(CharacterId,StarterId,CharacterName,CharacterAge,OnboardingStage,TutorialPage,status,step,
                BattleTutorial,BattleTutorialStep,CaptureTutorial,CaptureTutorialStep,ItemTutorialsOffered,ItemTutorialsSeen,
                MonsterManagementTutorial,MonsterManagementTutorialStep,LevelUpTutorial,LevelUpTutorialStep);

        /// <summary>Records one more completed step of a pending lesson; ignores stale, duplicate or non-pending requests.</summary>
        public JourneyProfile AdvanceLesson(TutorialLesson lesson,int expectedStep)
        {
            if(lesson==TutorialLesson.Home)return AdvanceHomeTutorial(expectedStep);
            if(LessonStatus(lesson)!=HomeTutorialStatus.Pending||expectedStep!=LessonStep(lesson)||LessonStep(lesson)>=MaxLessonStep)return this;
            return WithLesson(lesson,HomeTutorialStatus.Pending,LessonStep(lesson)+1);
        }
        public JourneyProfile CompleteLesson(TutorialLesson lesson,int finalStep)
        {
            if(lesson==TutorialLesson.Home)return CompleteHomeTutorial(finalStep);
            return LessonStatus(lesson)!=HomeTutorialStatus.Pending?this:
                WithLesson(lesson,HomeTutorialStatus.Completed,Math.Max(LessonStep(lesson),Math.Min(finalStep,MaxLessonStep)));
        }
        public JourneyProfile SkipLesson(TutorialLesson lesson)
        {
            if(lesson==TutorialLesson.Home)return SkipHomeTutorial();
            return LessonStatus(lesson)!=HomeTutorialStatus.Pending?this:WithLesson(lesson,HomeTutorialStatus.Skipped,LessonStep(lesson));
        }
        /// <summary>Each guide is shown once: a lesson that started (a step is saved) but never finished is skipped instead of resuming.</summary>
        public JourneyProfile RetireStartedLessons(params TutorialLesson[] lessons)
        {
            var profile=this;
            foreach(var lesson in lessons)
                if(profile.LessonStatus(lesson)==HomeTutorialStatus.Pending&&profile.LessonStep(lesson)>0)profile=profile.SkipLesson(lesson);
            return profile;
        }
        /// <summary>Marks one item lesson as shown; repeated or out-of-range requests return this profile unchanged.</summary>
        public JourneyProfile MarkItemTutorialSeen(int lesson)
        {
            if(lesson<0||lesson>=MaxItemTutorials||HasSeenItemTutorial(lesson))return this;
            return new JourneyProfile(CharacterId,StarterId,CharacterName,CharacterAge,OnboardingStage,TutorialPage,HomeTutorial,HomeTutorialStep,
                BattleTutorial,BattleTutorialStep,CaptureTutorial,CaptureTutorialStep,ItemTutorialsOffered,ItemTutorialsSeen|(1<<lesson),
                MonsterManagementTutorial,MonsterManagementTutorialStep,LevelUpTutorial,LevelUpTutorialStep);
        }
        private JourneyProfile WithLesson(TutorialLesson lesson,HomeTutorialStatus status,int step)=>
            lesson==TutorialLesson.Battle?
                new JourneyProfile(CharacterId,StarterId,CharacterName,CharacterAge,OnboardingStage,TutorialPage,HomeTutorial,HomeTutorialStep,
                    status,step,CaptureTutorial,CaptureTutorialStep,ItemTutorialsOffered,ItemTutorialsSeen,
                    MonsterManagementTutorial,MonsterManagementTutorialStep,LevelUpTutorial,LevelUpTutorialStep):
                lesson==TutorialLesson.Capture?
                new JourneyProfile(CharacterId,StarterId,CharacterName,CharacterAge,OnboardingStage,TutorialPage,HomeTutorial,HomeTutorialStep,
                    BattleTutorial,BattleTutorialStep,status,step,ItemTutorialsOffered,ItemTutorialsSeen,
                    MonsterManagementTutorial,MonsterManagementTutorialStep,LevelUpTutorial,LevelUpTutorialStep):
                lesson==TutorialLesson.MonsterManagement?
                new JourneyProfile(CharacterId,StarterId,CharacterName,CharacterAge,OnboardingStage,TutorialPage,HomeTutorial,HomeTutorialStep,
                    BattleTutorial,BattleTutorialStep,CaptureTutorial,CaptureTutorialStep,ItemTutorialsOffered,ItemTutorialsSeen,
                    status,step,LevelUpTutorial,LevelUpTutorialStep):
                new JourneyProfile(CharacterId,StarterId,CharacterName,CharacterAge,OnboardingStage,TutorialPage,HomeTutorial,HomeTutorialStep,
                    BattleTutorial,BattleTutorialStep,CaptureTutorial,CaptureTutorialStep,ItemTutorialsOffered,ItemTutorialsSeen,
                    MonsterManagementTutorial,MonsterManagementTutorialStep,status,step);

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
