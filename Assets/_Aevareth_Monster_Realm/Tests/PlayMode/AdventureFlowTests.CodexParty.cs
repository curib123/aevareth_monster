using System.Collections;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        [UnityTest]
        public IEnumerator CodexPartyTabManagesOwnedCompanionsAndHomeShowsOnlyEquipped()
        {
            File.WriteAllText(WorldPath,"{\"version\":10,\"capturedMonsterIds\":[\"leafkit\",\"bramblekin\"]}");
            yield return LoadScene(HomePath);
            var root=AppRoot.Instance;
            var catalog=Resources.FindObjectsOfTypeAll<MonsterDefinition>().Where(m=>m!=null&&!string.IsNullOrEmpty(m.Id)).GroupBy(m=>m.Id).Select(g=>g.First()).ToArray();
            string starter=root.Profile.StarterId;
            yield return Click(FindButton("MonsterCodexButton"));
            Assert.That(CodexValue("ResultCount"),Is.EqualTo(50));
            yield return CapturePartyUiPortrait((MonsterCodexView)CodexView(),"codex-all-monsters");
            yield return Click(FindButton("Captured Equipped Monsters"));
            Assert.That(CodexValue("ResultCount"),Is.EqualTo(3));
            yield return CapturePartyUiPortrait((MonsterCodexView)CodexView(),"codex-captured-equipped");
            var card=FindButton("CodexEntry_leafkit");
            bool before=root.World.GetEquippedMonsters(starter,catalog).Any(m=>m.Id=="leafkit");
            Assert.That(card.transform.Find("Party State").GetComponent<Text>().text,Is.EqualTo(before?"EQUIPPED":"RESERVE"));
            yield return Click(card);
            yield return CapturePartyUiPortrait((MonsterCodexView)CodexView(),"codex-monster-party-control");
            yield return Click(FindButton("Codex Party Toggle"));
            Assert.That(root.World.GetEquippedMonsters(starter,catalog).Any(m=>m.Id=="leafkit"),Is.EqualTo(!before));
            yield return Click(FindButton("CodexDetailBack"));
            card=FindButton("CodexEntry_leafkit");
            Assert.That(card.transform.Find("Party State").GetComponent<Text>().text,Is.EqualTo(before?"RESERVE":"EQUIPPED"));
            yield return Click(FindButton("All Monster Codex"));
            Assert.That(CodexValue("ResultCount"),Is.EqualTo(50));
            ((MonsterCodexView)CodexView()).Close();
            yield return null;
            var equipped=root.World.GetEquippedMonsters(starter,catalog).Select(m=>m.Id).ToArray();
            var gallery=SceneComponent<MonsterRestCollection>();
            var shown=gallery.GetComponentsInChildren<MonsterRestCard>(false).Select(c=>c.Monster.Id).ToArray();
            Assert.That(shown,Is.EqualTo(equipped));
        }
    }
}
