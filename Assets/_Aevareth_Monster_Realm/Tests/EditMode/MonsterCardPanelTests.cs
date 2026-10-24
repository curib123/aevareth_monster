using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class MonsterCardPanelTests
    {
        internal const string PrefabPath = "Assets/_Aevareth_Monster_Realm/Prefabs/UI/MonsterCardPanel.prefab";
        private MonsterCardPanel _card;
        private MonsterDefinition[] _catalog;
        [TearDown] public void Cleanup() { if(_card!=null)UnityEngine.Object.DestroyImmediate(_card.gameObject); }
        private void Create()
        {
            _card=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath)).GetComponent<MonsterCardPanel>();
            _catalog=AssetDatabase.FindAssets("t:MonsterDefinition").Select(g=>AssetDatabase.LoadAssetAtPath<MonsterDefinition>(AssetDatabase.GUIDToAssetPath(g))).ToArray();
        }
        [Test] public void SharedCardPrefabIsAvailableForAllSelectionSurfaces()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.That(prefab, Is.Not.Null, "The approved shared monster-card panel must be a reusable prefab.");
            Assert.That(prefab.GetComponent("MonsterCardPanel"), Is.Not.Null);
        }
        [TestCase(MapElement.Grass,"Land")][TestCase(MapElement.Water,"Water")][TestCase(MapElement.Fire,"Fire")]
        [TestCase(MapElement.Air,"Air")][TestCase(MapElement.Electric,"Electric")][TestCase(MapElement.Ice,"Ice")]
        [TestCase(MapElement.Light,"Light")][TestCase(MapElement.Dark,"Dark")][TestCase(MapElement.Poison,"Poison")][TestCase(MapElement.Psychic,"Psychic")]
        public void EachElementHasReadableIdentityAndAnActualEmblem(MapElement element,string label)
        {
            Create();_card.ShowStarter(_catalog.First(m=>m.Element==element),false);
            Assert.That(_card.ElementLabel.text,Is.EqualTo(label));
            var icon=(UnityEngine.UI.Image)new SerializedObject(_card).FindProperty("_emblem").objectReferenceValue;
            Assert.That(icon.enabled&&icon.sprite!=null,Is.True);
        }
        [Test] public void UndiscoveredCodexEntryClearsSelectedHpLevelAndRecoveryState()
        {
            Create();var monster=_catalog.First(m=>m.Id=="flampio");_card.ShowStarter(monster,true);
            var entry=new MonsterCodexIndex(new[]{monster},Array.Empty<MapDefinition>(),new WorldProgress(),"").Entries.Single();
            _card.ShowCodex(entry);
            Assert.That(_card.NameLabel.text,Is.EqualTo("???"));Assert.That(_card.Portrait.color,Is.EqualTo(Color.black));
            Assert.That(_card.ShowsHealth||_card.LevelLabel.gameObject.activeSelf||_card.IsSelected||_card.IsSleeping,Is.False);
            Assert.That(_card.EtaLabel.gameObject.activeSelf,Is.False);
        }
        [Test] public void RebindingStarterAfterUnknownRestoresArtworkAndSelection()
        {
            Create();var monster=_catalog.First(m=>m.Id=="aquafin");
            _card.ShowCodex(new MonsterCodexIndex(new[]{monster},Array.Empty<MapDefinition>(),new WorldProgress(),"").Entries.Single());
            _card.ShowStarter(monster,true);
            Assert.That(_card.Portrait.color,Is.EqualTo(Color.white));Assert.That(_card.NameLabel.text,Is.EqualTo(monster.DisplayName));
            Assert.That(_card.IsSelected&&_card.ShowsHealth&&_card.LevelLabel.gameObject.activeSelf,Is.True);
            Assert.That(_card.IsSleeping,Is.False);
        }
        [Test] public void OwnedCardReadsSavedHpWithoutHealingOrSavingFromPresentation()
        {
            Create();var monster=_catalog.First(m=>m.Id=="leafkit");
            string path=Path.Combine(Path.GetTempPath(),"aevareth-card-"+Guid.NewGuid()+".json");
            string json="{\"version\":11,\"monsterHealth\":[{\"monsterId\":\"leafkit\",\"hp\":15}]}";
            try
            {
                File.WriteAllText(path,json);var session=new WorldSession(path);
                _card.ShowOwned(session,monster,true);
                Assert.That(_card.HpLabel.text,Does.StartWith("HP 15 /"));Assert.That(_card.IsSleeping,Is.True);
                Assert.That(_card.StatusLabel.text,Is.EqualTo("Sleeping"));Assert.That(_card.EtaLabel.gameObject.activeSelf,Is.True);
                Assert.That(File.ReadAllText(path),Is.EqualTo(json));Assert.That(session.Progress.GetMonsterHp(monster),Is.EqualTo(15));
            }
            finally {if(File.Exists(path))File.Delete(path);}
        }
        [Test] public void BindingFaintedCardImmediatelyShowsEmptyHpBar()
        {
            Create();var monster=_catalog.First(m=>m.Id=="leafkit");
            string path=Path.Combine(Path.GetTempPath(),"aevareth-card-"+Guid.NewGuid()+".json");
            try
            {
                File.WriteAllText(path,"{\"version\":11,\"monsterHealth\":[{\"monsterId\":\"leafkit\",\"hp\":0}]}");
                _card.ShowOwned(new WorldSession(path),monster,false);
                var fill=(UnityEngine.UI.Image)new SerializedObject(_card).FindProperty("_hpFill").objectReferenceValue;
                Assert.That(fill.fillAmount,Is.Zero,"Initial binding must never flash full HP for a fainted monster.");
            }
            finally {if(File.Exists(path))File.Delete(path);}
        }
    }
}
