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
        [Tooltip("The loading cover authored into this scene: it is the first thing drawn, then carries the load into the title.")]
        [SerializeField] private GildedLoadingScreen _cover;
        [SerializeField] private string _onboardingScenePath =
            "Assets/_Aevareth_Monster_Realm/Scenes/Onboarding/Onboarding.unity";

        private IEnumerator Start()
        {
            GildedLoadingScreen.Adopt(_cover);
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
            // The title always opens first so New Game / Load Game (and its confirmations) are reachable;
            // Load Game > Continue Autosave routes to the saved checkpoint through JourneyStartup.
            string destination = _onboardingScenePath;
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
