using System;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class ProgressionSequenceViewTests
    {
        private const string AssetsRoot = "Assets/_Aevareth_Monster_Realm/";
        private GameObject _root;
        private MonsterDefinition _monster, _other;
        private Texture2D _texture;
        private Sprite _first, _second;
        private Component _controller;
        private Image _portrait, _afterPortrait, _flash;
        private bool _reducedMotion, _reducedFlash;
        [SetUp] public void SetUp()
        {
            Type type = typeof(BattleScreen).Assembly.GetType("Aevareth.UI.ProgressionSequenceController");
            Assert.That(type, Is.Not.Null, "Battle progression needs one reusable presentation controller.");
            _root = new GameObject("Progression view", typeof(RectTransform));
            _controller = _root.AddComponent(type);
            _portrait = new GameObject("Portrait", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            _portrait.transform.SetParent(_root.transform, false);
            _afterPortrait = new GameObject("After portrait", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            _afterPortrait.transform.SetParent(_root.transform, false);
            _flash = new GameObject("Flash", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            _flash.transform.SetParent(_root.transform, false);
            var serialized = new SerializedObject(_controller);
            serialized.FindProperty("_portrait").objectReferenceValue = _portrait;
            serialized.FindProperty("_afterPortrait").objectReferenceValue = _afterPortrait;
            serialized.FindProperty("_flash").objectReferenceValue = _flash;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            _reducedMotion=AevarethUiPreferences.ReducedMotion; _reducedFlash=AevarethUiPreferences.ReducedFlash;
            AevarethUiPreferences.ReducedMotion=false; AevarethUiPreferences.ReducedFlash=false;
            _texture = new Texture2D(8, 8);
            _first = Sprite.Create(_texture, new Rect(0, 0, 4, 8), Vector2.one * .5f);
            _second = Sprite.Create(_texture, new Rect(4, 0, 4, 8), Vector2.one * .5f);
            _monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            _monster.Id="first";_monster.DisplayName="First";_monster.EvolutionFront=new[]{_first,_second};
            _other = ScriptableObject.CreateInstance<MonsterDefinition>();
            _other.Id="second";_other.DisplayName="Second";_other.EvolutionFront=new[]{_first,_second};
        }
        [TearDown] public void TearDown()
        {
            AevarethUiPreferences.ReducedMotion=_reducedMotion; AevarethUiPreferences.ReducedFlash=_reducedFlash;
            if (_root != null) Object.DestroyImmediate(_root);
            foreach (Object asset in new Object[]{_monster,_other,_first,_second,_texture}) if(asset!=null) Object.DestroyImmediate(asset);
        }

        [Test]
        public void SavedBattleAndJourneyProgressionBindTheirCinematicAndAllFourChoices()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                AssetsRoot + "Prefabs/UI/Components/AevarethProgressionSequence.prefab")?.GetComponent<ProgressionSequenceController>();
            Assert.That(prefab, Is.Not.Null);
            Check(prefab, true);

            var scene = EditorSceneManager.OpenPreviewScene(AssetsRoot + "Scenes/Battle/Battle.unity");
            try
            {
                var controller = scene.GetRootGameObjects().SelectMany(root =>
                    root.GetComponentsInChildren<ProgressionSequenceController>(true)).Single();
                Check(controller, false);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }

            static void Check(ProgressionSequenceController controller, bool standalone)
            {
                var data = new SerializedObject(controller);
                Assert.That(data.FindProperty("_standalone").boolValue, Is.EqualTo(standalone));
                Assert.That(controller.gameObject.activeSelf, Is.False);
                var overlay = (GameObject)data.FindProperty("_modalRoot").objectReferenceValue;
                Assert.That(overlay, Is.Not.Null);
                Assert.That(overlay.activeSelf, Is.False);
                Assert.That(overlay.GetComponent<Image>().raycastTarget, Is.True);
                Assert.That(overlay.GetComponentInChildren<AevarethSafeArea>(true), Is.Not.Null);
                foreach (string field in new[] { "_portrait", "_afterPortrait", "_effects", "_skillArt", "_skillEffects",
                    "_travelingSkill", "_saveNotice", "_advance", "_skipSkill", "_evolutionChargeSound", "_skillSound", "_slotSound" })
                    Assert.That(data.FindProperty(field).objectReferenceValue, Is.Not.Null, field);
                var slots = data.FindProperty("_loadoutSlots");
                var labels = data.FindProperty("_loadoutSlotLabels");
                Assert.That(slots.arraySize, Is.EqualTo(4));
                Assert.That(labels.arraySize, Is.EqualTo(4));
                for (int i = 0; i < 4; i++)
                {
                    var button = (Button)slots.GetArrayElementAtIndex(i).objectReferenceValue;
                    Assert.That(button.gameObject.name, Is.EqualTo("Progression Skill Slot " + (i + 1)));
                    Assert.That(button.transform.IsChildOf(overlay.transform), Is.True);
                    Assert.That(labels.GetArrayElementAtIndex(i).objectReferenceValue, Is.EqualTo(button.GetComponentInChildren<Text>(true)));
                }
                var sounds = data.FindProperty("_evolutionSounds");
                Assert.That(sounds.arraySize, Is.EqualTo(10));
                for (int i = 0; i < sounds.arraySize; i++)
                    Assert.That(sounds.GetArrayElementAtIndex(i).objectReferenceValue, Is.Not.Null, ((MapElement)i).ToString());
            }
        }
        [Test] public void SkipShowsTheExactFinalExpLevelStageAndSprite()
        {
            int finalExperience = MonsterGrowth.ExperienceForLevel(10) + 17;
            var receipt=MonsterProgressionRecord.Preview(_monster,MonsterGrowth.ExperienceForLevel(9),finalExperience);
            Preview(receipt,"Experience",0f);
            Call("SkipAnimation");
            Assert.That(Value("Phase").ToString(),Is.EqualTo("Summary"));
            Assert.That(Value("DisplayedExperience"),Is.EqualTo(finalExperience));
            Assert.That(Value("DisplayedLevel"),Is.EqualTo(10));
            Assert.That(Value("DisplayedStage"),Is.EqualTo(2));
            Assert.That(_portrait.sprite,Is.SameAs(_second));
            Assert.That(receipt.AfterExperience,Is.EqualTo(finalExperience));
        }
        [Test] public void EvolutionPreviewKeepsTheProducedOldFormUntilItsTransformation()
        {
            var receipt=MonsterProgressionRecord.Preview(_monster,MonsterGrowth.ExperienceForLevel(9),MonsterGrowth.ExperienceForLevel(10));
            Preview(receipt,"Evolution",.1f);
            Assert.That(_portrait.sprite,Is.SameAs(_first));
            Assert.That(Value("Phase").ToString(),Is.EqualTo("Evolution"));
            Preview(receipt,"EvolutionComplete",1f);
            Assert.That(_portrait.sprite,Is.SameAs(_second));
        }
        [Test] public void LevelAndEvolutionMotionSettleAndSkipRestoresEveryTransient()
        {
            var receipt=MonsterProgressionRecord.Preview(_monster,MonsterGrowth.ExperienceForLevel(9),MonsterGrowth.ExperienceForLevel(10));
            Preview(receipt,"LevelUp",0f); Assert.That(_portrait.rectTransform.localScale.x,Is.EqualTo(1f).Within(.001f));
            Preview(receipt,"LevelUp",.5f); Assert.That(_portrait.rectTransform.localScale.x,Is.GreaterThan(1f));
            Preview(receipt,"LevelUp",1f); Assert.That(_portrait.rectTransform.localScale.x,Is.EqualTo(1f).Within(.001f));
            Preview(receipt,"Evolution",.1f);
            Assert.That(_portrait.color.a,Is.EqualTo(1f).Within(.001f));
            Assert.That(_afterPortrait.color.a,Is.EqualTo(0f).Within(.001f));
            Preview(receipt,"Evolution",.55f);
            Assert.That(_portrait.color.a,Is.InRange(.01f,.99f));
            Assert.That(_afterPortrait.color.a,Is.InRange(.01f,.99f));
            Assert.That(_afterPortrait.rectTransform.localScale.x,Is.InRange(.92f,1f));
            Preview(receipt,"Evolution",1f);
            Assert.That(_portrait.color.a,Is.EqualTo(0f).Within(.001f));
            Assert.That(_afterPortrait.color.a,Is.EqualTo(1f).Within(.001f));
            Assert.That(_afterPortrait.rectTransform.localScale.x,Is.EqualTo(1f).Within(.001f));
            Call("SkipAnimation");
            Assert.That(_portrait.sprite,Is.SameAs(_second));
            Assert.That(_portrait.color,Is.EqualTo(Color.white));
            Assert.That(_portrait.rectTransform.localScale,Is.EqualTo(Vector3.one));
            Assert.That(_afterPortrait.gameObject.activeSelf,Is.False);
            Assert.That(_flash.color,Is.EqualTo(Color.clear));
        }

        [Test] public void EvolutionRevealMomentCrossfadesTheTwoAuthoredFormsAndSettlesAtFullSize()
        {
            var receipt = MonsterProgressionRecord.Preview(_monster, MonsterGrowth.ExperienceForLevel(9), MonsterGrowth.ExperienceForLevel(10));
            const float reveal = .55f;
            var serialized = new SerializedObject(_controller);
            serialized.FindProperty("_evolutionRevealMoment").floatValue = reveal;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            Preview(receipt, "Evolution", reveal);
            Assert.That(_portrait.sprite, Is.SameAs(_first));
            Assert.That(_afterPortrait.sprite, Is.SameAs(_second));
            Assert.That(_portrait.color.a, Is.EqualTo(.5f).Within(.001f));
            Assert.That(_afterPortrait.color.a, Is.EqualTo(.5f).Within(.001f));
            Assert.That(_flash.color.a, Is.GreaterThan(0f));
            Preview(receipt, "Evolution", .83f);
            Assert.That(_afterPortrait.color.a, Is.EqualTo(1f));
            Assert.That(_afterPortrait.rectTransform.localScale.x, Is.GreaterThan(1f));
            Preview(receipt, "Evolution", 1f);
            Assert.That(_afterPortrait.color, Is.EqualTo(Color.white));
            Assert.That(_afterPortrait.rectTransform.localScale, Is.EqualTo(Vector3.one));
        }

        [Test] public void SkillUnlockAnimatesTheSkillNameAndSettlesWithSkipRestoringIt()
        {
            var skills=new GameObject("Skills",typeof(RectTransform),typeof(Text)).GetComponent<Text>();
            skills.transform.SetParent(_root.transform,false);
            var serialized=new SerializedObject(_controller);
            serialized.FindProperty("_skills").objectReferenceValue=skills;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            var receipt=MonsterProgressionRecord.Preview(_monster,MonsterGrowth.ExperienceForLevel(9),MonsterGrowth.ExperienceForLevel(10));
            Preview(receipt,"SkillUnlocked",0f);
            Assert.That(skills.rectTransform.localScale.x,Is.LessThan(.95f),"The skill name starts small and pops in.");
            Preview(receipt,"SkillUnlocked",.5f);
            Assert.That(_portrait.rectTransform.localScale.x,Is.GreaterThan(1f));
            Preview(receipt,"SkillUnlocked",1f);
            Assert.That(skills.rectTransform.localScale.x,Is.EqualTo(1f).Within(.001f));
            Assert.That(_portrait.rectTransform.localScale.x,Is.EqualTo(1f).Within(.001f));
            Call("SkipAnimation");
            Assert.That(skills.rectTransform.localScale,Is.EqualTo(Vector3.one));
            Assert.That(_flash.color,Is.EqualTo(Color.clear));
        }
        [Test] public void SkillUnlockHidesTheSkipControlWhileALaterPhaseShowsItAgain()
        {
            var advance = new GameObject("Advance", typeof(RectTransform), typeof(Image), typeof(Button)).GetComponent<Button>();
            advance.transform.SetParent(_root.transform, false);
            var label = new GameObject("Advance Label", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            label.transform.SetParent(advance.transform, false);
            var serialized = new SerializedObject(_controller);
            serialized.FindProperty("_advance").objectReferenceValue = advance;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            var receipt = MonsterProgressionRecord.Preview(_monster, MonsterGrowth.ExperienceForLevel(9), MonsterGrowth.ExperienceForLevel(10));
            Preview(receipt, "SkillUnlocked", .5f);
            Assert.That(advance.gameObject.activeSelf, Is.False, "The skill reveal has no skip control at all.");
            Preview(receipt, "LevelUp", .5f);
            Assert.That(advance.gameObject.activeSelf, Is.True, "Other phases keep their existing skip control.");
        }
        [Test] public void SkillUnlockShowsTheRevealedSkillsIconElementAndType()
        {
            var skillArt = SkillArtworkView.Create(_root.transform);
            Assert.That(skillArt, Is.Not.Null);
            var elementType = new GameObject("Skill Element Type", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            elementType.transform.SetParent(_root.transform, false);
            var serialized = new SerializedObject(_controller);
            serialized.FindProperty("_skillArt").objectReferenceValue = skillArt;
            serialized.FindProperty("_skillElementType").objectReferenceValue = elementType;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            var receipt = MonsterProgressionRecord.Preview(_monster, MonsterGrowth.ExperienceForLevel(9), MonsterGrowth.ExperienceForLevel(10));
            Assert.That(receipt.NewSkills.Count, Is.GreaterThan(0), "This XP range must cross a skill-learning milestone for the test to mean anything.");
            BattleSkill skill = receipt.NewSkills[0];
            Preview(receipt, "SkillUnlocked", 0f);
            Assert.That(elementType.text, Is.EqualTo(Elements.DisplayName(skill.Element) + " · " + skill.Type));
            Assert.That(skillArt.Icon.color, Is.EqualTo(Color.white), "Show(skill) was called with muted=false.");
        }
        [Test] public void ReducedMotionAndReducedFlashKeepTheEvolutionReadableAndStill()
        {
            var receipt=MonsterProgressionRecord.Preview(_monster,MonsterGrowth.ExperienceForLevel(9),MonsterGrowth.ExperienceForLevel(10));
            AevarethUiPreferences.ReducedMotion=true;
            Preview(receipt,"Evolution",.55f);
            Assert.That(_portrait.rectTransform.localScale,Is.EqualTo(Vector3.one));
            Assert.That(_afterPortrait.rectTransform.localScale,Is.EqualTo(Vector3.one));
            Assert.That(_afterPortrait.color.a,Is.InRange(.01f,.99f));
            Assert.That(_flash.color.a,Is.Zero);
            AevarethUiPreferences.ReducedMotion=false; AevarethUiPreferences.ReducedFlash=true;
            Preview(receipt,"LevelUp",.5f);
            Assert.That(_portrait.rectTransform.localScale.x,Is.GreaterThan(1f));
            Assert.That(_flash.color.a,Is.Zero);
        }
        [Test] public void BatchSummaryHandlesMultipleMonstersAndDeduplicatesRepeatedParticipants()
        {
            var first=MonsterProgressionRecord.Preview(_monster,0,100);
            var second=MonsterProgressionRecord.Preview(_other,MonsterGrowth.ExperienceForLevel(9),MonsterGrowth.ExperienceForLevel(10));
            ((ProgressionSequenceController)_controller).Present(new[] { first, second, first }, false);
            Assert.That(Value("ParticipantCount"),Is.EqualTo(2));
            Assert.That(Value("Phase").ToString(),Is.EqualTo("Summary"));
            Assert.That(_portrait.sprite,Is.SameAs(_second));
        }
        [Test] public void FloatingExpKeepsItsAuthoredOriginThroughBuilderHideFirstPresentAndReopen()
        {
            var label = new GameObject("Floating EXP", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            label.transform.SetParent(_root.transform, false);
            var origin = new Vector2(754, 1190);
            label.rectTransform.anchoredPosition = origin;
            var serialized = new SerializedObject(_controller);
            serialized.FindProperty("_floatingExp").objectReferenceValue = label;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            Call("Hide");
            Assert.That(label.rectTransform.anchoredPosition, Is.EqualTo(origin), "Builder cleanup must preserve authored placement before first enable.");
            var receipt = MonsterProgressionRecord.Preview(_monster, 880, 1097);
            ((ProgressionSequenceController)_controller).Present(new[] { receipt }, false);
            label.rectTransform.anchoredPosition += Vector2.up * 65;
            _root.SetActive(false);
            _root.SetActive(true);
            Call("SkipAnimation");
            Assert.That(label.rectTransform.anchoredPosition, Is.EqualTo(origin), "Reopening must restore the original placement rather than capture a transient animation offset.");
        }
        private void Preview(MonsterProgressionRecord record,string phase,float age)
        {
            Type type=_controller.GetType().Assembly.GetType("Aevareth.UI.ProgressionPhase");
            Call("Preview",record,Enum.Parse(type,phase),age);
        }
        private object Value(string name)=>_controller.GetType().GetProperty(name).GetValue(_controller);
        private void Call(string name,params object[] args)=>_controller.GetType().GetMethod(name).Invoke(_controller,args);
    }
}
