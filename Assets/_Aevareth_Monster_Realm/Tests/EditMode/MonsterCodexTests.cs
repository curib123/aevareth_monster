using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Linq;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class MonsterCodexTests
    {
        private MonsterDefinition _land,_water,_fire;
        private MapDefinition _map;
        private string _path;
        private object _index;
        [SetUp] public void SetUp()
        {
            _land=Monster("leafkit","Leafkit",MapElement.Grass,3);
            _water=Monster("aquafin","Aquafin",MapElement.Water,3);
            _fire=Monster("flampio","Flampio",MapElement.Fire,3);
            _map=ScriptableObject.CreateInstance<MapDefinition>();_map.Id="verdant";_map.DisplayName="Verdant Reach";_map.EncounterPool=new[]{_land,_water};
            _path=Path.Combine(Path.GetTempPath(),"aevareth-codex-"+Guid.NewGuid().ToString("N")+".json");
            File.WriteAllText(_path,"{\"version\":10,\"seenMonsterIds\":[\"aquafin\"]}");
            Type type=typeof(WorldSession).Assembly.GetType("Aevareth.Adventure.MonsterCodexIndex");
            Assert.That(type,Is.Not.Null,"The encyclopedia needs a read-only index of the real catalog and saved discovery.");
            _index=Activator.CreateInstance(type,new object[]{new[]{_fire,_land,_water,_land},new[]{_map},new WorldSession(_path).Progress,"leafkit"});
        }
        [TearDown] public void TearDown()
        { foreach(Object asset in new Object[]{_land,_water,_fire,_map})if(asset!=null)Object.DestroyImmediate(asset);if(File.Exists(_path))File.Delete(_path); }
        [Test] public void CatalogDeduplicatesAndIncludesEveryFamilyWithStableNumbers()
        { var entries=Entries();Assert.That(entries.Count,Is.EqualTo(3));Assert.That(Value(entries[0],"Number"),Is.EqualTo(1));Assert.That(Value(entries[0],"Id"),Is.EqualTo("aquafin")); }
        [Test] public void StarterIsOwnedAndDiscoveredWhileSeenSpeciesRemainUnowned()
        { Assert.That(Value(_index,"DiscoveredCount"),Is.EqualTo(2));Assert.That(Value(_index,"OwnedCount"),Is.EqualTo(1));Assert.That(Query("",-1,"Owned").Count,Is.EqualTo(1)); }
        [Test] public void UnknownSpeciesCannotBeFoundByTheirHiddenNameOrId()
        { Assert.That(Query("Flampio").Count,Is.Zero);var unknown=Query("",-1,"Undiscovered");Assert.That(unknown.Count,Is.EqualTo(1));Assert.That(Value(unknown[0],"DisplayName"),Is.EqualTo("Unknown creature"));Assert.That((IList)Value(unknown[0],"Forms"),Is.Empty); }
        [Test] public void SearchCombinesCaseInsensitiveNameElementAndDiscoveryFilters()
        { Assert.That(Query("  AQUA ",1,"Discovered").Count,Is.EqualTo(1));Assert.That(Query("aqua",0).Count,Is.Zero);Assert.That(Query("missing").Count,Is.Zero); }
        [Test] public void ProducedFormsAndHabitatsUseExistingDefinitions()
        { var known=Query("Leafkit")[0];var forms=(IList)Value(known,"Forms");Assert.That(forms.Count,Is.EqualTo(3));Assert.That(Value(forms[2],"Level"),Is.EqualTo(20));Assert.That(Value(forms[2],"Stage"),Is.EqualTo(3));Assert.That(Value(known,"HabitatSummary"),Is.EqualTo("Verdant Reach")); }
        [Test] public void UnreachedEvolutionStagesStayLockedForOwnedAndSeenSpecies()
        {
            foreach(string name in new[]{"Leafkit","Aquafin"})
            {
                var forms=(IList)Value(Query(name)[0],"Forms");
                Assert.That(forms[0].GetType().GetProperty("Unlocked"),Is.Not.Null,"Forms need saved-progression visibility.");
                Assert.That(Value(forms[0],"Unlocked"),Is.True);
                for(int i=1;i<forms.Count;i++)Assert.That(Value(forms[i],"Unlocked"),Is.False);
            }
        }
        [Test] public void LegacySavedLevelRevealsOnlyItsEarnedEvolutionStages()
        {
            File.WriteAllText(_path,"{\"version\":10,\"monsterExperience\":[{\"monsterId\":\"leafkit\",\"experience\":1080}]}");
            var index=new MonsterCodexIndex(new[]{_land},new[]{_map},new WorldSession(_path).Progress,"leafkit");
            Assert.That(index.Entries[0].Forms.Select(form=>form.Unlocked),Is.EqualTo(new[]{true,true,false}));
        }
        [Test] public void BrowsingNeverWritesProgressOrMarksUnknownCreaturesSeen()
        { string before=File.ReadAllText(_path);Query("",-1,"Undiscovered");Query("Leafkit");Assert.That(File.ReadAllText(_path),Is.EqualTo(before));Assert.That(new WorldSession(_path).Progress.HasSeenMonster("flampio"),Is.False);Assert.Throws<NotSupportedException>(()=>Entries().Clear()); }
        [TestCase(1,1)] [TestCase(20,3)]
        public void AwardedGuardianShowsItsCompanionFormAndEarnedMilestonesWithoutWritingProgress(int level,int stage)
        {
            _land.Type=MonsterType.AncientGuardian;_land.LockedEvolutionStage=3;
            File.WriteAllText(_path,"{\"version\":"+WorldSession.CurrentSaveVersion+",\"capturedMonsterIds\":[\"leafkit\"],"+
                "\"experienceCurve\":"+JsonUtility.ToJson(GameBalance.Current.ExperienceCurve)+","+
                "\"monsterExperience\":[{\"monsterId\":\"leafkit\",\"experience\":"+MonsterGrowth.ExperienceForLevel(level)+"}],"+
                "\"monsterForms\":[{\"monsterId\":\"leafkit\",\"stage\":1,\"level\":1}]}");
            string saved=File.ReadAllText(_path);
            var session=new WorldSession(_path);
            var entry=new MonsterCodexIndex(new[]{_land},new[]{_map},session.Progress,string.Empty).Entries[0];
            Assert.That(entry.Owned,Is.True);
            Assert.That(entry.CompanionLevel,Is.EqualTo(level));
            Assert.That(entry.CompanionStage,Is.EqualTo(stage));
            Assert.That(entry.Forms.Select(form=>form.Stage),Is.EqualTo(new[]{1,2,3}));
            Assert.That(entry.Forms.Select(form=>form.Unlocked),Is.EqualTo(new[]{true,stage>=2,stage>=3}));
            Assert.That(_land.GetEvolutionStage(1),Is.EqualTo(3),"Companion browsing must preserve the boss's form.");
            Assert.That(File.ReadAllText(_path),Is.EqualTo(saved));
        }
        [Test] public void SeenGuardianLibraryStartsAtItsFirstProducedCompanionForm()
        {
            _water.Type=MonsterType.AncientGuardian;_water.LockedEvolutionStage=3;_water.EvolutionFront=new Sprite[3];
            var entry=new MonsterCodexIndex(new[]{_water},new[]{_map},new WorldSession(_path).Progress,string.Empty).Entries[0];
            Assert.That(entry.Discovered,Is.True);Assert.That(entry.Owned,Is.False);
            Assert.That(entry.CompanionStage,Is.EqualTo(1));
            Assert.That(entry.Forms.Select(form=>form.Stage),Is.EqualTo(new[]{1,2,3}));
            Assert.That(entry.Forms.Select(form=>form.Unlocked),Is.EqualTo(new[]{true,false,false}));
        }
        [Test] public void CanonicalEncyclopediaIncludesEveryFamilyAndAvailableForm()
        {
            var catalog=AssetDatabase.FindAssets("t:MonsterDefinition",new[]{"Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters"}).Select(guid=>AssetDatabase.LoadAssetAtPath<MonsterDefinition>(AssetDatabase.GUIDToAssetPath(guid))).ToArray();
            string seen = string.Join(",", catalog.Select(monster => "\"" + monster.Id + "\""));
            string owned = string.Join(",", catalog.Where(monster => monster.IsRetired).Select(monster => "\"" + monster.Id + "\""));
            File.WriteAllText(_path, "{\"version\":10,\"seenMonsterIds\":[" + seen + "],\"capturedMonsterIds\":[" + owned + "]}");
            var index=new MonsterCodexIndex(catalog,new MapDefinition[0],new WorldSession(_path).Progress,string.Empty);
            Assert.That(index.Entries.Count,Is.EqualTo(catalog.Length));Assert.That(index.Entries.Sum(entry=>entry.Forms.Count),Is.EqualTo(catalog.Sum(monster=>monster.EvolutionFront.Length)));
            foreach(var entry in index.Entries)
            {
                Assert.That(entry.Forms,Has.Count.EqualTo(3),entry.Id);
                int stage=entry.Monster.GetEvolutionStage(MonsterGrowth.MaxLevel);
                Assert.That(AssetDatabase.GetAssetPath(entry.Monster.GetFrontForLevel(MonsterGrowth.MaxLevel)),
                    Does.EndWith("/"+entry.Id+"/stage_"+stage+"/front.png"));
                Assert.That(entry.Monster.GetBackForLevel(MonsterGrowth.MaxLevel),
                    Is.SameAs(entry.Monster.GetFrontForLevel(MonsterGrowth.MaxLevel)));
            }
            foreach(var entry in index.Entries)foreach(var form in entry.Forms)
            {Assert.That(form.Front,Is.Not.Null);Assert.That(form.Back,Is.Not.Null);Assert.That(form.Front,Is.SameAs(entry.Monster.GetFrontForStage(form.Stage)));}
        }
        private IList Entries()=>(IList)Value(_index,"Entries");
        private IList Query(string search,int element=-1,string filter="All")
        { Type type=_index.GetType().Assembly.GetType("Aevareth.Adventure.CodexDiscovery");return (IList)_index.GetType().GetMethod("Query").Invoke(_index,new object[]{search,element,Enum.Parse(type,filter)}); }
        private static object Value(object target,string name)=>target.GetType().GetProperty(name).GetValue(target);
        private static MonsterDefinition Monster(string id,string name,MapElement element,int forms)
        {var monster=ScriptableObject.CreateInstance<MonsterDefinition>();monster.Id=id;monster.DisplayName=name;monster.Element=element;monster.EvolutionFront=new Sprite[forms];return monster;}
    }
}
