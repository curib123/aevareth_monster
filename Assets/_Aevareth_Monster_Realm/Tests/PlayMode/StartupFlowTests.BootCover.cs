using System.Collections;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class StartupFlowTests
    {
        [UnityTest, Timeout(600000)]
        public IEnumerator BootstrapDrawsItsAuthoredLoadingCoverThenCarriesTheLoadIntoTheTitle()
        {
            GildedLoadingScreen first = null;
            UnityAction<Scene, LoadSceneMode> loaded = (scene, mode) => { if (scene.path == Bootstrap) first = Object.FindAnyObjectByType<GildedLoadingScreen>(); };
            SceneManager.sceneLoaded += loaded;
            yield return SceneManager.LoadSceneAsync(Bootstrap);
            SceneManager.sceneLoaded -= loaded;
            Assert.That(first, Is.Not.Null, "The cover belongs to the first scene, so it is drawn before Bootstrap starts anything.");
            float deadline = Time.realtimeSinceStartup + 300f;
            while (SceneManager.GetActiveScene().path != JourneyStartup.TitleScene && Time.realtimeSinceStartup < deadline)
            {
                Assert.That(first != null, Is.True, "The same cover stays up until the title is active.");
                Assert.That(Object.FindObjectsByType<GildedLoadingScreen>().Length, Is.EqualTo(1), "Launch never builds a second cover.");
                yield return null;
            }
            Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(JourneyStartup.TitleScene));
            yield return WaitFor(() => !GildedLoadingScreen.IsVisible, "The cover leaves once the title is ready.");
            Assert.That(first == null, Is.True, "The authored cover removed itself.");
        }
    }
}
