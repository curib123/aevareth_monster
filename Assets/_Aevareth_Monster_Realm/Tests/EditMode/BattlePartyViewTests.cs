using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class BattlePartyViewTests
    {
        private const string ScenePath="Assets/_Aevareth_Monster_Realm/Scenes/Battle/Battle.unity";
        private readonly List<MonsterDefinition> _created=new List<MonsterDefinition>();
        private Scene _scene;
        private Sprite _portrait;
        private BattlePartyView _view;
        private SerializedProperty _slots;

        [SetUp]
        public void SetUp()
        {
            _scene=EditorSceneManager.OpenPreviewScene(ScenePath);
            _view=_scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<BattlePartyView>(true)).Single();
            _slots=new SerializedObject(_view).FindProperty("_slots");
            _portrait=Sprite.Create(Texture2D.whiteTexture,new Rect(0,0,Texture2D.whiteTexture.width,Texture2D.whiteTexture.height),new Vector2(.5f,.5f));
            // The preview scene is not in Play Mode, so attach the same button listeners the owner uses at runtime.
            typeof(BattlePartyView).GetMethod("OnEnable",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(_view,null);
        }

        [TearDown]
        public void TearDown()
        {
            if(_view!=null)typeof(BattlePartyView).GetMethod("OnDisable",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(_view,null);
            if(_scene.IsValid())EditorSceneManager.ClosePreviewScene(_scene);
            foreach(var monster in _created)Object.DestroyImmediate(monster);
            if(_portrait!=null)Object.DestroyImmediate(_portrait);
            _created.Clear();
        }

        [Test]
        public void SavedSheetBindsFourCardsAndVisibleHpFills()
        {
            var fields=new SerializedObject(_view);
            Assert.That(fields.FindProperty("_sheet").objectReferenceValue,Is.Not.Null);
            Assert.That(fields.FindProperty("_close").objectReferenceValue,Is.Not.Null);
            Assert.That(fields.FindProperty("_title").objectReferenceValue,Is.Not.Null);
            Assert.That(fields.FindProperty("_elementIcons").arraySize,Is.GreaterThanOrEqualTo(10));
            Assert.That(fields.FindProperty("_typeIcons").arraySize,Is.EqualTo(4));
            Assert.That(_slots.arraySize,Is.EqualTo(4));
            for(int i=0;i<4;i++)
            {
                var slot=_slots.GetArrayElementAtIndex(i);
                foreach(string name in new[]{"Button","Portrait","Element","Type","HpFill","Name","Health","Status"})
                    Assert.That(slot.FindPropertyRelative(name).objectReferenceValue,Is.Not.Null,"slot "+i+" "+name);
                var fill=(Image)slot.FindPropertyRelative("HpFill").objectReferenceValue;
                var expectedFill=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Aevareth_Monster_Realm/Art/UI/Generated/Bars/progress_fill.png");
                var expectedTrack=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Aevareth_Monster_Realm/Art/UI/Generated/Bars/progress_track.png");
                Assert.That(expectedFill,Is.Not.Null);
                Assert.That(expectedTrack,Is.Not.Null);
                Assert.That(fill.sprite,Is.SameAs(expectedFill),"slot "+i);
                Assert.That(fill.enabled,Is.True,"The saved HP fill must be visible.");
                Assert.That(fill.type,Is.EqualTo(Image.Type.Filled));
                Assert.That(fill.fillMethod,Is.EqualTo(Image.FillMethod.Horizontal));
                Assert.That(fill.fillOrigin,Is.EqualTo((int)Image.OriginHorizontal.Left));
                var track=fill.transform.parent.GetComponent<Image>();
                Assert.That(track.sprite,Is.SameAs(expectedTrack));
                Assert.That(track.type,Is.EqualTo(Image.Type.Sliced));
                var portrait=(Image)slot.FindPropertyRelative("Portrait").objectReferenceValue;
                Assert.That(portrait.rectTransform.anchorMax.x-portrait.rectTransform.anchorMin.x,Is.GreaterThan(.9f),"The monster art must occupy the card width.");
                var element=(Image)slot.FindPropertyRelative("Element").objectReferenceValue;
                var glyph=element.GetComponentInChildren<MapElementGraphic>(true);
                Assert.That(glyph,Is.Not.Null,"Each saved card must have one glyph-only element graphic.");
                Assert.That(glyph.transform.parent,Is.SameAs(element.transform),
                    "Keep the glyph on a separate authored child to avoid two Graphic components on one object.");
                Assert.That(element.enabled,Is.False,"Hide the medallion sprite's extra circle.");
                Assert.That(glyph.enabled,Is.True);
                Assert.That(glyph.raycastTarget,Is.False);
                Assert.That(glyph.Symbol,Is.EqualTo(MapNodeSymbol.Element));
            }
        }

        [Test]
        public void StatusAurasAndShieldsAreLayeredOverBothMonsterSprites()
        {
            var screen=_scene.GetRootGameObjects()
                .SelectMany(root=>root.GetComponentsInChildren<BattleScreen>(true)).Single();
            var fields=new SerializedObject(screen);
            var player=(Image)fields.FindProperty("_playerArt").objectReferenceValue;
            var enemy=(Image)fields.FindProperty("_enemyArt").objectReferenceValue;
            var controller=screen.GetComponent<SkillStatusController>();
            var status=(RectTransform)new SerializedObject(controller)
                .FindProperty("_statusRoot").objectReferenceValue;
            Assert.That(status,Is.Not.Null);
            Assert.That(status.parent,Is.SameAs(player.transform.parent));
            Assert.That(status.parent,Is.SameAs(enemy.transform.parent));
            Assert.That(status.GetSiblingIndex(),Is.GreaterThan(player.transform.GetSiblingIndex()));
            Assert.That(status.GetSiblingIndex(),Is.GreaterThan(enemy.transform.GetSiblingIndex()));
            Assert.That(status.GetSiblingIndex(),Is.EqualTo(status.parent.childCount-1),
                "Debuff/buff auras and the Root Aegis shield must remain above the fighter art.");
        }

        [Test]
        public void PartyCardsBindTheCorrectTypeAndKeepItBesideTheElement()
        {
            var battle=Party(50,60,30,30);
            for(int i=0;i<4;i++)battle.GetPartyMember(i).Definition.Type=(MonsterType)i;
            _view.Open(battle,"Choose a companion",false,index=>true,index=>{});
            Canvas.ForceUpdateCanvases();
            var icons=new SerializedObject(_view).FindProperty("_typeIcons");
            for(int i=0;i<4;i++)
            {
                var type=(Image)Field(i,"Type");var element=(Image)Field(i,"Element");
                Assert.That(type.enabled,Is.True);Assert.That(type.sprite,Is.SameAs(icons.GetArrayElementAtIndex(i).objectReferenceValue));
                Assert.That(type.transform.parent,Is.SameAs(element.transform));Assert.That(type.raycastTarget,Is.False);
                var typeCorners=new Vector3[4];var nameCorners=new Vector3[4];
                type.rectTransform.GetWorldCorners(typeCorners);Text(i,"Name").rectTransform.GetWorldCorners(nameCorners);
                var card=(RectTransform)Button(i).transform;
                Assert.That(card.InverseTransformPoint(typeCorners[2]).x,Is.LessThanOrEqualTo(card.InverseTransformPoint(nameCorners[0]).x+1f),"Type icon must not cover the name.");
            }
        }

        [Test]
        public void ForcedReplacementCannotBeCancelledAndFaintedSlotsAreDisabled()
        {
            var battle=Party(1,60,0,30);
            battle.Attack(false);
            Assert.That(battle.NeedsPlayerReplacement,Is.True);
            int selected=-1;bool cancelled=false;
            _view.Open(battle,"Choose your next companion",true,battle.CanSwitchPlayer,i=>selected=i,()=>cancelled=true);
            Assert.That(_view.IsOpen,Is.True);
            Assert.That(((Button)new SerializedObject(_view).FindProperty("_close").objectReferenceValue).gameObject.activeSelf,Is.False);
            for(int i=0;i<4;i++)Assert.That(Button(i).gameObject.activeSelf,Is.True);
            Assert.That(Button(0).interactable,Is.False,"The defeated active companion cannot be chosen.");
            Assert.That(Button(1).interactable,Is.True);
            Assert.That(Button(2).interactable,Is.False,"A defeated reserve cannot be chosen.");
            Assert.That(Button(3).interactable,Is.True);
            Assert.That(Text(0,"Status").text,Is.EqualTo("Fainted"));
            Assert.That(Text(2,"Status").text,Is.EqualTo("Fainted"));
            Assert.That(((Image)Field(1,"Portrait")).sprite,Is.SameAs(_portrait));
            Assert.That(((Image)Field(1,"Element")).sprite,Is.Not.Null);
            Assert.That(Text(1,"Name").text,Does.Contain("reserve-1").And.Contain("Lv. 1"));
            Assert.That(Text(1,"Health").text,Is.EqualTo("60 / 60"));
            Assert.That(((Image)Field(0,"HpFill")).fillAmount,Is.Zero);
            Assert.That(((Image)Field(1,"HpFill")).fillAmount,Is.EqualTo(1f).Within(.001f));
            Assert.That(((Image)Field(3,"HpFill")).fillAmount,Is.EqualTo(.5f).Within(.001f));
            _view.Close();
            Assert.That(_view.IsOpen,Is.True,"A required replacement cannot be dismissed.");
            Assert.That(cancelled,Is.False);
            Button(1).onClick.Invoke();
            Assert.That(selected,Is.EqualTo(1));
            Assert.That(_view.IsOpen,Is.False);
        }

        [Test]
        public void ItemTargetSelectionEnablesOnlyEligiblePartyMembers()
        {
            var battle=Party(50,60,0,30);
            var potion=new ItemDefinition { Id="test-heal",DisplayName="Heal",Price=1,Effect=ItemEffect.Heal,Percent=20 };
            int selected=-1;
            _view.Open(battle,"Choose a companion",false,index=>string.IsNullOrEmpty(battle.ItemUseError(potion,index)),i=>selected=i);
            Assert.That(Button(0).interactable,Is.False,"Full HP is not an eligible healing target.");
            Assert.That(Button(1).interactable,Is.False,"Full HP is not an eligible healing target.");
            Assert.That(Button(2).interactable,Is.False,"This item cannot revive a fainted monster.");
            Assert.That(Button(3).interactable,Is.True);
            Button(3).onClick.Invoke();
            Assert.That(selected,Is.EqualTo(3));
            Assert.That(_view.IsOpen,Is.False);
        }

        private BattleState Party(int leadHp,int reserve1Hp,int reserve2Hp,int reserve3Hp)
        {
            var lead=Monster("lead",50);var one=Monster("reserve-1",60);
            var two=Monster("reserve-2",60);var three=Monster("reserve-3",60);var enemy=Monster("enemy",500);
            var battle=new BattleState(lead,enemy,false,72,1,1,leadHp);
            battle.ConfigurePlayerParty(new[]{Member(lead,leadHp),Member(one,reserve1Hp),Member(two,reserve2Hp),Member(three,reserve3Hp)});
            return battle;
        }
        private static BattlePartyMember Member(MonsterDefinition monster,int hp)=>
            new BattlePartyMember(monster,1,hp,MonsterStats.For(monster,1),SkillLearning.Generate(monster,1,MonsterStats.For(monster,1),0));
        private MonsterDefinition Monster(string id,int hp)
        {
            var monster=ScriptableObject.CreateInstance<MonsterDefinition>();monster.Id=monster.DisplayName=id;
            monster.SkillProgression=new[]{BattleSkills.ForElement(MapElement.Grass)[0].Id};
            monster.MaxHp=hp;monster.Attack=8;monster.Defence=1;monster.Front=_portrait;_created.Add(monster);return monster;
        }
        private Object Field(int index,string name)=>_slots.GetArrayElementAtIndex(index).FindPropertyRelative(name).objectReferenceValue;
        private Button Button(int index)=>(Button)Field(index,"Button");
        private Text Text(int index,string name)=>(Text)Field(index,name);
    }
}
