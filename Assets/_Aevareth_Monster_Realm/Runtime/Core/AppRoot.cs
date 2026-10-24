using System;
using System.IO;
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

        public JourneyProfile Profile => _profile;
        public WorldSession World => _world ?? (_world = new WorldSession(
            Path.Combine(Application.persistentDataPath, "world-progress.json")));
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
            _profileStore = new JourneyProfileStore(Path.Combine(Application.persistentDataPath,
                "journey-profile.json"));
            try
            {
                _profile = _profileStore.Load();
                _savedProfile = _profile;
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"The journey profile could not be read: {exception.Message}", this);
            }
        }

        public void SelectCharacter(string characterId)
        {
            _profile = _profile.WithCharacter(characterId);
        }

        public void SetCharacterDetails(string characterName, int characterAge)
        {
            _profile = _profile.WithCharacterDetails(characterName, characterAge);
        }

        public void SelectStarter(string starterId)
        {
            _profile = _profile.WithStarter(starterId);
        }

        public bool SaveProfile()
        {
            try
            {
                _profileStore.Save(_profile);
                _savedProfile = _profile;
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogError($"The journey profile could not be saved: {exception.Message}", this);
                return false;
            }
        }

        private void Update()
        {
            if (Time.unscaledTime < _nextRecoveryTick) return;
            _nextRecoveryTick = Time.unscaledTime + 1f;
            _world?.TryUpdateRecovery();
        }

        private void OnApplicationPause(bool paused) => _world?.TryUpdateRecovery();
        private void OnApplicationFocus(bool focused) => _world?.TryUpdateRecovery();
        private void OnApplicationQuit() => _world?.TryUpdateRecovery();

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }
    }
}
