using System;
using System.Collections;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        private static void SeedLegacyRouteWorld()
        {
            Assert.That(Application.companyName,Is.EqualTo("CodexValidation"));
            Assert.That(Application.productName,Is.EqualTo("AevarethExplorationValidated"));
            // Only the validation save scope is used. Never turn an existing fresh journey
            // into a legacy one to get through a new production gate.
            if(File.Exists(WorldPath))
            {
                var existing=new WorldSession(WorldPath);
                Assert.That(existing.LastError,Is.Empty);
                Assert.That(PostgameRules.IsLegacy(existing.Progress),Is.True,
                    "Request the legacy presentation fixture before the first scene load; preserve existing fresh/save-fault fixtures.");
                return;
            }
            File.WriteAllText(WorldPath,"{\"version\":12,\"coins\":0,\"completedNodes\":[],\"storyFlags\":[],\"currentMapId\":\"\"}");
            Assert.That(PostgameRules.IsLegacy(new WorldSession(WorldPath).Progress),Is.True);
        }

        private static Button VisibleLegacyRouteRealmCloseButton()=>Resources.FindObjectsOfTypeAll<Button>().Single(button=>
            button.gameObject.scene==SceneManager.GetActiveScene()&&button.name=="Close Realm Panel"&&button.isActiveAndEnabled&&button.IsInteractable());

        private IEnumerator DeclineAuthoredTransitActivity(MapNodeDefinition stop)
        {
            var activity=Resources.FindObjectsOfTypeAll<AdventureActivityView>().SingleOrDefault(view=>
                view.gameObject.scene==SceneManager.GetActiveScene()&&view.IsOpen);
            if(activity==null)yield break;
            Assert.That(stop.Trigger,Is.EqualTo(NodeTrigger.None));
            Assert.That(activity.ActivityId,Is.EqualTo(stop.AdventureId));
            string saved=File.ReadAllText(WorldPath);
            // This is a native cancel of optional presentation during a legacy road test,
            // not injected quest credit or a bypass in the fresh campaign authority.
            yield return Click(VisibleLegacyRouteRealmCloseButton());
            yield return WaitFor(()=>!CurrentMapScreen().IsModalOpen,"Canceling a transit discovery must release native field controls.");
            Assert.That(WithoutSightings(File.ReadAllText(WorldPath)),Is.EqualTo(WithoutSightings(saved)),
                "Declining a discovery must not accept a choice, grant completion or reward the old road fixture.");
        }
    }
}
