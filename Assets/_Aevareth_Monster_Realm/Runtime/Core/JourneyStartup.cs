namespace Aevareth.Core
{
    /// <summary>Routes only from persisted checkpoints; presentation never infers completion from a draft.</summary>
    public static class JourneyStartup
    {
        private const string Root="Assets/_Aevareth_Monster_Realm/Scenes/";
        public const string CharacterScene=Root+"Character Creation/Character Creation.unity";
        public const string StarterScene=Root+"Starter Selection/Starter Selection.unity";
        public const string WorldScene=Root+"World Map/World Map.unity";
        public const string HomeScene=Root+"Home/Home.unity";
        public const string TitleScene=Root+"Onboarding/Onboarding.unity";
        public static string SceneFor(JourneyProfile profile)
        {
            if(profile==null||profile.OnboardingStage==JourneyOnboardingStage.CharacterSelection)return CharacterScene;
            if(profile.OnboardingStage==JourneyOnboardingStage.StarterSelection)return StarterScene;
            return profile.OnboardingStage==JourneyOnboardingStage.Complete?HomeScene:WorldScene;
        }
    }
}
