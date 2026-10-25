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
            yield return LoadScene(HomePath);yield return Click(ActiveCommerceButton("Realm Rest Button"));
            var host=SceneComponent<RealmAdventureHost>();Assert.That(host.IsOpen,Is.True);
            yield return UiAuditRecorder.Capture("realm-home-rest-and-prism-resupply");
            yield return Click(ActiveCommerceButton("Rest All Companions"));
            Assert.That(host.GetComponentsInChildren<UnityEngine.UI.Text>().Any(t=>t.text.Contains("restored")),Is.True);
            yield return UiAuditRecorder.Capture("realm-home-rest-restored-feedback");
            yield return Click(ActiveCommerceButton("Close Realm Panel"));Assert.That(host.IsOpen,Is.False);
        }
    }
}
