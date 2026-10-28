using System.Collections;
using System.Linq;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine.TestTools;
namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        [UnityTest] public IEnumerator RealmHomeRestAndResupplyNativeCapture()
        {
            yield return LoadScene(HomePath);
            var host=SceneComponent<RealmAdventureHost>();host.OpenRest();Assert.That(host.IsOpen,Is.False);
            Assert.That(host.GetComponentsInChildren<UnityEngine.UI.Button>().Any(button=>button.name=="Realm Rest Button"),Is.False);
            yield return UiAuditRecorder.Capture("realm-home-with-automatic-recovery");
        }
    }
}
