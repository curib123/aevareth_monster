using Aevareth.UI;
using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Aevareth.Core
{
    [DisallowMultipleComponent]
    public sealed class BootstrapController : MonoBehaviour
    {
        [SerializeField] private AppRoot _appRootPrefab;
        [SerializeField] private string _onboardingScenePath =
            "Assets/_Aevareth_Monster_Realm/Scenes/Onboarding/Onboarding.unity";

        private IEnumerator Start()
        {
            if (AppRoot.Instance == null)
            {
                if (_appRootPrefab == null)
                {
                    Debug.LogError("Bootstrap is missing its AppRoot prefab reference.", this);
                    yield break;
                }
                AppRoot root = Instantiate(_appRootPrefab);
                root.gameObject.name = _appRootPrefab.gameObject.name;
            }
            AppRoot app=AppRoot.Instance;
            bool freshJourney = string.IsNullOrEmpty(app.ProfileLoadError) && !File.Exists(JourneySavePaths.ProfilePath);
            string destination = !string.IsNullOrEmpty(app.ProfileLoadError) || freshJourney
                ? _onboardingScenePath : JourneyStartup.SceneFor(app.SavedProfile);
            if(string.IsNullOrEmpty(app.ProfileLoadError))JourneyStartup.PrepareResume(app);
            int sceneIndex = string.IsNullOrWhiteSpace(destination)
                ? -1
                : SceneUtility.GetBuildIndexByScenePath(destination);

            if (sceneIndex < 0)
            {
                Debug.LogError(
                    "Bootstrap cannot open the saved journey destination. Add its scene to the enabled build scenes.",
                    this);
                yield break;
            }

            if (sceneIndex == gameObject.scene.buildIndex)
            {
                Debug.LogError("Bootstrap must transition to a different scene.", this);
                yield break;
            }

            AsyncOperation loadOperation = null;
            try
            {
                loadOperation = GildedLoadingScreen.LoadSceneAsync(sceneIndex, LoadSceneMode.Single);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
            }

            if (loadOperation == null)
            {
                yield break;
            }

            yield return loadOperation;
        }
    }
}
