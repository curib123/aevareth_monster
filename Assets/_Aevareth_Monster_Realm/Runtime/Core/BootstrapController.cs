using Aevareth.UI;
using System;
using System.Collections;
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
            int sceneIndex = string.IsNullOrWhiteSpace(_onboardingScenePath)
                ? -1
                : SceneUtility.GetBuildIndexByScenePath(_onboardingScenePath);

            if (sceneIndex < 0)
            {
                Debug.LogError(
                    "Bootstrap cannot open Onboarding. Add its configured scene to the enabled build scenes.",
                    this);
                yield break;
            }

            if (sceneIndex == gameObject.scene.buildIndex)
            {
                Debug.LogError("Bootstrap must transition to a different scene.", this);
                yield break;
            }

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
