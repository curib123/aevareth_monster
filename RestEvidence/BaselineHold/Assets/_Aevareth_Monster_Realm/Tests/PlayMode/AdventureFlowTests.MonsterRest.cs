using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        [UnityTest] public IEnumerator HomeCardsWakeAutomaticallyAndSaveTheirRecoveredHp()
        {
            File.WriteAllText(WorldPath, "{\"version\":10,\"capturedMonsterIds\":[\"leafkit\",\"aquafin\"],\"monsterHealth\":[{\"monsterId\":\"flampio\",\"hp\":0},{\"monsterId\":\"leafkit\",\"hp\":5}]}");
            DateTime now = new DateTime(2026, 10, 23, 0, 0, 0, DateTimeKind.Utc);
            var session = new WorldSession(WorldPath, () => now);
            var root = new GameObject("Rest test AppRoot").AddComponent<AppRoot>();
            typeof(AppRoot).GetField("_world", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(root, session);
            yield return LoadScene(HomePath);
            var cards = Object.FindObjectsByType<MonsterRestCard>(FindObjectsSortMode.None);
            Assert.That(cards.Length, Is.EqualTo(3));
            var fainted = cards.Single(card => card.Monster.Id == "flampio");
            Assert.That(fainted.IsSleeping, Is.True);
            Assert.That(fainted.transform.Find("Rest Status").GetComponent<Text>().text, Is.EqualTo("Sleeping"));
            Assert.That(fainted.transform.Find("Rest ETA").GetComponent<Text>().text, Does.Contain("Fainted"));
            Assert.That(Object.FindAnyObjectByType<SanctuaryScreen>(), Is.Null);
            now = now.AddMinutes(20); Assert.That(session.TryUpdateRecovery(), Is.True);
            yield return new WaitForSecondsRealtime(.35f);
            Assert.That(fainted.IsSleeping, Is.False);
            Assert.That(fainted.transform.Find("Rest Status").GetComponent<Text>().text, Is.EqualTo("Ready"));
            Assert.That(fainted.transform.Find("Sleep Zzz").GetComponent<Text>().enabled, Is.False);
            var reloaded = new WorldSession(WorldPath, () => now);
            Assert.That(reloaded.Progress.GetMonsterHp(fainted.Monster), Is.EqualTo(reloaded.Progress.GetMonsterStats(fainted.Monster).MaxHp));
            yield return CaptureFarmIfRequested("automatic-monster-rest-ready");
        }

        [UnityTest] public IEnumerator RestCardsBlockInputDuringCollectionAndRestoreItImmediately()
        {
            yield return LoadScene(HomePath);
            var card = Object.FindAnyObjectByType<MonsterRestCard>(); Assert.That(card, Is.Not.Null);
            var home = Object.FindAnyObjectByType<HomeScreen>();
            home.OpenCompanions();
            Assert.That(card.GetComponent<Button>().interactable, Is.False);
            home.CloseCompanions();
            Assert.That(card.GetComponent<Button>().interactable, Is.True);
            Assert.That(FindObject("Monster Collection").GetComponent<ScrollRect>().enabled, Is.True);
        }
    }
}
