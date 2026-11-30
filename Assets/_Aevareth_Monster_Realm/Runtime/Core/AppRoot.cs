using System;
using Aevareth.Adventure;
using UnityEngine;

namespace Aevareth.Core
{
    [DisallowMultipleComponent]
    public sealed class AppRoot : MonoBehaviour
    {
        public static AppRoot Instance { get; private set; }

        private JourneyProfile _profile = new JourneyProfile();
        private JourneyProfile _savedProfile = new JourneyProfile();
        private JourneyProfileStore _profileStore;
        private WorldSession _world;
        private float _nextRecoveryTick;
        private string _saveRecoveryError = string.Empty;
        private int _journeyGeneration;
        public string ProfileLoadError {get;private set;}=string.Empty;
        public JourneyProfile SavedProfile=>_savedProfile;

        public JourneyProfile Profile => _profile;
        public WorldSession World
        {
            get
            {
                var world = _world ?? (_world = CreateWorldSession());
                // The capture lesson's target exists only while that lesson is owed and can run (after the battle lesson).
                world.TutorialCaptureOffered = _savedProfile.ShouldOfferLesson(TutorialLesson.Capture) &&
                    !_savedProfile.ShouldOfferLesson(TutorialLesson.Battle);
                return world;
            }
        }
        public bool HasCompleteProfile => _savedProfile.IsComplete &&
            _profile.CharacterId == _savedProfile.CharacterId && _profile.StarterId == _savedProfile.StarterId &&
            _profile.CharacterName == _savedProfile.CharacterName && _profile.CharacterAge == _savedProfile.CharacterAge;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetInstance()
        {
            // This also resets the singleton when Play Mode skips domain reload.
            Instance = null;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
#if AEVARETH_ADVENTURE_PROFILE
            AdventurePlaytestProfile.Start();
#endif
            _profileStore = new JourneyProfileStore(JourneySavePaths.ProfilePath);
            // A previous import/new-game that stopped part-way is rolled back before anything is read.
            if (!PrepareJourneyLoad()) return;
            try
            {
                _profile = _profileStore.Load();
                _savedProfile = _profile;
                ProfileLoadError=_profileStore.LastLoadError;
                // A lesson an earlier session left half-way is retired, not resumed.
                RetireStartedLessons((TutorialLesson[])Enum.GetValues(typeof(TutorialLesson)));
            }
            catch (Exception exception)
            {
                ProfileLoadError="Your saved journey could not be read. Restart to retry; the original file is preserved.";
                Debug.LogWarning($"The journey profile could not be read: {exception.Message}", this);
            }
        }

        public void SelectCharacter(string characterId)
        {
            if(_savedProfile.HasCharacter&&characterId!=_savedProfile.CharacterId)throw new InvalidOperationException("Your saved adventurer is permanent for this journey.");
            _profile = _profile.WithCharacter(characterId);
        }

        public void SetCharacterDetails(string characterName, int characterAge)
        {
            if(_savedProfile.HasCharacterDetails&&_savedProfile.OnboardingStage>=JourneyOnboardingStage.StarterSelection&&
                (characterName.Trim()!=_savedProfile.CharacterName||characterAge!=_savedProfile.CharacterAge))throw new InvalidOperationException("Your adventurer has already been saved.");
            _profile = _profile.WithCharacterDetails(characterName, characterAge);
        }

        public void SelectStarter(string starterId)
        {
            if(_savedProfile.OnboardingStage>=JourneyOnboardingStage.Introduction&&starterId!=_savedProfile.StarterId)throw new InvalidOperationException("Your first bond is permanent for this journey.");
            _profile = _profile.WithStarter(starterId);
        }

        public bool SaveProfile()=>TrySaveProfile(_profile);
        public bool SaveCharacterSelection()=>TrySaveProfile(_profile.ConfirmCharacter());
        public bool SaveStarterSelection()
        {
            if(_savedProfile.OnboardingStage<JourneyOnboardingStage.StarterSelection||!_savedProfile.HasCharacterDetails)return false;
            return TrySaveProfile(_profile.ConfirmStarter());
        }
        public bool CompleteIntroduction()=>TrySaveProfile(_profile.CompleteIntroduction());
        public bool SkipFirstJourney()=>TrySaveProfile(_profile.SkipFirstJourney());
        /// <summary>Home tutorial progress commits through the same journey profile transaction as onboarding.</summary>
        public bool AdvanceHomeTutorial(int expectedStep)=>TrySaveProfile(_profile.AdvanceHomeTutorial(expectedStep));
        public bool CompleteHomeTutorial(int finalStep)=>TrySaveProfile(_profile.CompleteHomeTutorial(finalStep));
        public bool SkipHomeTutorial()=>TrySaveProfile(_profile.SkipHomeTutorial());
        /// <summary>Battle, capture and item lessons commit through the same journey profile transaction.</summary>
        public bool AdvanceLesson(TutorialLesson lesson,int expectedStep)=>TrySaveProfile(_profile.AdvanceLesson(lesson,expectedStep));
        public bool CompleteLesson(TutorialLesson lesson,int finalStep)=>TrySaveProfile(_profile.CompleteLesson(lesson,finalStep));
        public bool SkipLesson(TutorialLesson lesson)=>TrySaveProfile(_profile.SkipLesson(lesson));
        /// <summary>Each guide is shown once: lessons left half-way are retired instead of resuming.</summary>
        public bool RetireStartedLessons(params TutorialLesson[] lessons)=>TrySaveProfile(_profile.RetireStartedLessons(lessons));
        public bool MarkItemTutorialSeen(int lesson)=>TrySaveProfile(_profile.MarkItemTutorialSeen(lesson));
        private bool TrySaveProfile(JourneyProfile profile)
        {
            if(!string.IsNullOrEmpty(ProfileLoadError))return false;
            if (!string.IsNullOrEmpty(PortableJourneySaves.RecoveryError(SaveLocation.Default))) return false;
            if(ReferenceEquals(profile,_savedProfile))return true;
#if AEVARETH_ADVENTURE_PROFILE
            double writeStarted = AdventurePlaytestProfile.Now;
#endif
            try
            {
                _profileStore.Save(profile);
                _profile = _savedProfile = profile;
#if AEVARETH_ADVENTURE_PROFILE
                AdventurePlaytestProfile.Record("profile-save", "", writeStarted);
#endif
                return true;
            }
            catch (Exception exception)
            {
#if AEVARETH_ADVENTURE_PROFILE
                AdventurePlaytestProfile.Record("profile-save-error", "", writeStarted);
#endif
                Debug.LogError($"The journey profile could not be saved: {exception.Message}", this);
                return false;
            }
        }

        /// <summary>Reloads imported/new journey documents after the previous save was safely backed up.</summary>
        public void ReloadJourneyFromDisk() => ReloadJourneyFromDisk(false);

        internal void ReloadJourneyFromDisk(bool fromSaveTransaction)
        {
            // Apply owns the prepared journal while validating its new pair or reloading its rollback.
            if (!fromSaveTransaction && !PrepareJourneyLoad()) return;
            _journeyGeneration++;
            _saveRecoveryError = string.Empty;
            _profileStore = new JourneyProfileStore(JourneySavePaths.ProfilePath);
            _profile = _profileStore.Load();
            _savedProfile = _profile;
            ProfileLoadError = _profileStore.LastLoadError;
            _world = CreateWorldSession();
            _nextRecoveryTick = Time.unscaledTime + 1f;
        }

        private WorldSession CreateWorldSession()
        {
            int generation = _journeyGeneration;
            return new WorldSession(JourneySavePaths.WorldPath, () => DateTime.UtcNow, _saveRecoveryError, () =>
                generation != _journeyGeneration ? "Your journey changed. Reopen this screen to continue." :
                PortableJourneySaves.RecoveryError(SaveLocation.Default)) { ExplorationContent = false };
        }

        private bool PrepareJourneyLoad()
        {
            var where = SaveLocation.Default;
            if (PortableJourneySaves.RecoverInterruptedTransaction(where))
                Debug.LogWarning("An interrupted save operation was rolled back to your previous progress.", this);
            string error = PortableJourneySaves.RecoveryError(where);
            if (error.Length == 0) { _saveRecoveryError = string.Empty; return true; }
            BlockJourneyForRecovery(error);
            return false;
        }

        internal void BlockJourneyForRecovery(string error)
        {
            _journeyGeneration++;
            _saveRecoveryError = ProfileLoadError = error;
            _profile = _savedProfile = new JourneyProfile();
            _world = CreateWorldSession();
        }

        private void Update()
        {
#if AEVARETH_ADVENTURE_PROFILE
            AdventurePlaytestProfile.FrameTick();
#endif
            if (Time.unscaledTime < _nextRecoveryTick) return;
            _nextRecoveryTick = Time.unscaledTime + 1f;
            _world?.TryUpdateRecovery();
        }

        private void OnApplicationPause(bool paused)
        {
            _world?.TryUpdateRecovery();
#if AEVARETH_ADVENTURE_PROFILE
            if (paused) AdventurePlaytestProfile.Finish();
#endif
        }
        private void OnApplicationFocus(bool focused) => _world?.TryUpdateRecovery();
        private void OnApplicationQuit()
        {
            _world?.TryUpdateRecovery();
#if AEVARETH_ADVENTURE_PROFILE
            AdventurePlaytestProfile.Finish();
#endif
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }
    }
}
