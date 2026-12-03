using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        private static int HighestDamageSampleSkill(BattleState state)
        {
            int[] usable = Enumerable.Range(0, state.Skills.Count).Where(state.CanUseSkill).ToArray();
            Assert.That(usable, Is.Not.Empty, "The bounded sample policy needs an actual available equipped move.");
            return usable.OrderByDescending(state.PreviewSkillDamage).First();
        }

        private static void SeedLegacyRouteWorld(string battleWorldId = null)
        {
            ValidationSession.RequireSafeStorage();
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
            string access = battleWorldId == null ? string.Empty : "\"campaign-legacy-access:" + battleWorldId + "\"";
            File.WriteAllText(WorldPath,"{\"version\":12,\"coins\":0,\"completedNodes\":[],\"storyFlags\":[" + access + "],\"currentMapId\":\"\"}");
            Assert.That(PostgameRules.IsLegacy(new WorldSession(WorldPath).Progress),Is.True);
        }

        private static Button VisibleLegacyRouteRealmCloseButton()=>Resources.FindObjectsOfTypeAll<Button>().Single(button=>
            button.gameObject.scene==SceneManager.GetActiveScene()&&button.name=="Close Realm Panel"&&button.isActiveAndEnabled&&button.IsInteractable());

    }
}
