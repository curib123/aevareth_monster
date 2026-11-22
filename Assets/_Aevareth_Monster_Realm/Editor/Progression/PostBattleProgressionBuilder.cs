using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static Aevareth.Editor.StartupSceneBuilder;

namespace Aevareth.Editor
{
    internal static partial class PostBattleProgressionBuilder
    {
        internal const string StandalonePath = AdventureUiBuilder.Root + "/Prefabs/UI/Components/AevarethProgressionSequence.prefab";

        internal static GameObject AuthorStandalone()
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(StandalonePath);
            if (existing != null) return existing;
            var container = new GameObject("Progression Authoring", typeof(RectTransform));
            try
            {
                var controller = Build((RectTransform)container.transform);
                ConfigureCinematic(controller, true);
                controller.gameObject.name = "Journey Progression";
                var prefab = PrefabUtility.SaveAsPrefabAsset(controller.gameObject, StandalonePath);
                if (prefab == null) throw new InvalidOperationException("The Journey Progression prefab could not be saved.");
                return prefab;
            }
            finally { UnityEngine.Object.DestroyImmediate(container); }
        }

        internal static void AuthorExistingSceneBatch()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            const string scenePath = AdventureUiBuilder.Root + "/Scenes/Battle/Battle.unity";
            var previous = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                var controller = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<ProgressionSequenceController>(true)).Single();
                var fields = new SerializedObject(controller);
                AddSkillReveal((RectTransform)controller.transform, fields);
                ConfigureCinematic(controller, false);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("The Battle scene could not be saved.");
                AuthorStandalone();
            }
            finally
            {
                if (previous.Any(item => item.isLoaded && item.isActive && !string.IsNullOrEmpty(item.path)))
                    EditorSceneManager.RestoreSceneManagerSetup(previous);
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }

        internal static ProgressionSequenceController Build(RectTransform parent)
        {
            RectTransform root=CreateRect("Post Battle Progression",parent);Stretch(root);
            var controller=root.gameObject.AddComponent<ProgressionSequenceController>();
            Text ribbon=Label(root,"ProgressionParticipants",1440,820,56,22);
            Text name=Label(root,"ProgressionMonsterName",1368,840,60,38);name.color=new Color(1,.88f,.6f);
            Text stage=Label(root,"ProgressionStage",1312,800,42,25);
            Image flash=CreateImage("ProgressionSoftFlash",root,null);Stretch(flash.rectTransform);flash.color=Color.clear;flash.raycastTarget=false;
            RectTransform effectRoot=CreateRect("ProgressionElementalEffects",root);
            AdventureUiBuilder.Place(effectRoot,540,1088,650,650);
            var effects=effectRoot.gameObject.AddComponent<ProgressionCelebrationGraphic>();effects.raycastTarget=false;
            Image portrait=Portrait(root,"ProgressionPortrait");
            Image after=Portrait(root,"ProgressionAfterPortrait");
            Text floating=Label(root,"ProgressionFloatingExp",1190,340,58,36);floating.rectTransform.anchoredPosition=new Vector2(754,1190);
            floating.color=new Color(1,.86f,.42f);
            Text phase=Label(root,"ProgressionPhase",866,840,64,34);phase.color=new Color(1,.86f,.42f);
            Image track=CreateImage("Battle XP Track",root,null);
            AdventureUiBuilder.Place(track.rectTransform,540,795,760,24);track.color=new Color(.01f,.03f,.06f);
            FantasyUiStyle.Panel(track,3f);
            Image fill=CreateImage("Battle XP Fill",track.transform,null);Stretch(fill.rectTransform);
            fill.color=new Color(.47f,.87f,.86f);fill.raycastTarget=false;
            Text progress=Label(root,"BattleGrowthProgress",748,820,42,26);progress.color=new Color(.6f,.93f,.96f);
            Text summary=Label(root,"BattleGrowthSummary",618,840,206,26);summary.color=new Color(.98f,.92f,.76f);
            Text skills=Label(root,"ProgressionSkills",452,830,100,25);skills.color=new Color(.65f,.92f,.98f);
            Image advanceFace=CreateImage("ProgressionAdvance",root,null);
            AdventureUiBuilder.Place(advanceFace.rectTransform,540,338,800,88);FantasyUiStyle.Panel(advanceFace,8f);advanceFace.raycastTarget=true;
            Button advance=advanceFace.gameObject.AddComponent<Button>();advance.targetGraphic=advanceFace;
            Text buttonLabel=AdventureUiBuilder.Label("Label",advanceFace.transform,"SKIP ANIMATION",400,44,760,60,28);buttonLabel.raycastTarget=false;
            var audio=root.gameObject.AddComponent<AudioSource>();audio.playOnAwake=false;audio.spatialBlend=0;
            var fields=new SerializedObject(controller);
            AddSkillReveal(root,fields);
            Set(fields,"_participantRibbon",ribbon);Set(fields,"_monsterName",name);Set(fields,"_stageLabel",stage);
            Set(fields,"_phaseLabel",phase);Set(fields,"_floatingExp",floating);Set(fields,"_growthSummary",summary);
            Set(fields,"_growthProgress",progress);Set(fields,"_growthFill",fill.rectTransform);Set(fields,"_skills",skills);
            Set(fields,"_portrait",portrait);Set(fields,"_afterPortrait",after);Set(fields,"_flash",flash);
            Set(fields,"_effects",effects);Set(fields,"_advance",advance);Set(fields,"_audio",audio);
            var levelSound=AssetDatabase.LoadAssetAtPath<AudioClip>(AdventureUiBuilder.Root+"/Audio/Skills/light-release.wav");
            Set(fields,"_levelSound",levelSound);Set(fields,"_skillSound",levelSound);
            var sounds=fields.FindProperty("_evolutionSounds");sounds.arraySize=Elements.All.Count;
            string[] elements={"grass","water","fire","air","electric","ice","light","dark","poison","psychic","terra","dragonic","mythic"};
            for(int i=0;i<Elements.All.Count;i++) sounds.GetArrayElementAtIndex(i).objectReferenceValue=
                AssetDatabase.LoadAssetAtPath<AudioClip>(AdventureUiBuilder.Root+"/Audio/Skills/"+elements[i]+"-release.wav");
            fields.ApplyModifiedPropertiesWithoutUndo();
            controller.Hide();
            return controller;
        }

        private static void AddSkillReveal(RectTransform root, SerializedObject fields)
        {
            if (fields.FindProperty("_skillRevealRoot").objectReferenceValue != null) return;
            var theme = CommerceUiTheme.Load();
            Image skillReveal=CommerceUi.Surface("Progression Skill Reveal",root,theme,.22f,.44f,.78f,.66f,true);
            skillReveal.raycastTarget=false;
            var skillArt=SkillArtworkView.Create(skillReveal.transform,"Progression Skill Artwork");
            if(skillArt==null)throw new InvalidOperationException("The shared skill artwork socket could not be authored.");
            CommerceUi.Region((RectTransform)skillArt.transform,.035f,.10f,.32f,.90f);
            Text skillElementType=CommerceUi.Text("Progression Skill Element Type",skillReveal.transform,string.Empty,theme,.34f,.25f,.93f,.48f,28,true);
            skillElementType.color=new Color(.96f,.89f,.68f);
            var roleRoot=new GameObject("Progression Skill Role",typeof(RectTransform),typeof(CanvasRenderer),typeof(SkillRoleIcon));
            roleRoot.layer=skillReveal.gameObject.layer;roleRoot.transform.SetParent(skillReveal.transform,false);
            var roleIcon=roleRoot.GetComponent<SkillRoleIcon>();CommerceUi.Region(roleIcon.rectTransform,.84f,.58f,.96f,.86f);
            skillReveal.gameObject.SetActive(false);
            Set(fields,"_skillRevealRoot",skillReveal.gameObject);Set(fields,"_skillArt",skillArt);
            Set(fields,"_skillElementType",skillElementType);Set(fields,"_skillRoleIcon",roleIcon);
            var sound=AssetDatabase.LoadAssetAtPath<AudioClip>(AdventureUiBuilder.Root+"/Audio/Skills/light-release.wav");
            Set(fields,"_skillSound",sound);
            fields.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static void ConfigureCinematic(ProgressionSequenceController controller, bool standalone)
        {
            var fields = new SerializedObject(controller);
            if (fields.FindProperty("_modalRoot").objectReferenceValue != null) return;
            var root = (RectTransform)controller.transform;
            root.localScale = Vector3.one;
            CommerceUi.Region(root, 0f, 0f, 1f, 1f);
            root.SetAsLastSibling();

            var theme = CommerceUiTheme.Load();
            if (theme == null) throw new InvalidOperationException("The progression overlay requires its shared UI theme.");
            var modal = CommerceUi.Rect("Progression Cinematic Overlay", root);
            var dimmer = modal.gameObject.AddComponent<Image>();
            dimmer.color = new Color(.012f, .018f, .041f, .96f);
            var safe = CommerceUi.Rect("Progression Safe Area", modal);
            safe.gameObject.AddComponent<AevarethSafeArea>();
            var envelope = CommerceUi.Rect("Progression Card Envelope", safe, .035f, .035f, .965f, .965f);
            var panel = CommerceUi.Surface("Progression Cinematic Card", envelope, theme, primary: true);
            panel.raycastTarget = false;
            var aspect = panel.gameObject.AddComponent<AspectRatioFitter>();
            aspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            aspect.aspectRatio = .80f;
            var fade = panel.gameObject.AddComponent<CanvasGroup>();
            var card = panel.rectTransform;
            var frame = CommerceUi.Art("Progression Gilded Frame", card, theme.Border, 0f, 0f, 1f, 1f);
            frame.type = Image.Type.Sliced; frame.fillCenter = false; frame.preserveAspect = false;
            frame.pixelsPerUnitMultiplier = 3f; frame.color = new Color(.88f, .72f, .43f, .85f);
            var viewport = CommerceUi.Rect("Evolution Stage Art", card, .07f, .20f, .93f, .78f);
            Move("_flash", card, .035f, .075f, .965f, .94f).SetSiblingIndex(1);
            Move("_effects", viewport, 0f, .03f, 1f, 1f);
            Move("_portrait", viewport, .12f, .06f, .88f, .90f);
            Move("_afterPortrait", viewport, .12f, .06f, .88f, .90f);
            SetHeading(Move("_monsterName", card, .07f, .892f, .93f, .945f), 40);
            var phase = Move("_phaseLabel", card, .06f, .813f, .94f, .891f);
            SetHeading(phase, 48);
            var ornament = phase.Find("Aevareth Outcome Ornament");
            if (ornament != null) ornament.gameObject.SetActive(false);
            SetHeading(Move("_stageLabel", card, .08f, .757f, .92f, .807f), 28);
            SetHeading(Move("_skills", viewport, .04f, -.088f, .96f, .024f), 27);
            var advance = Move("_advance", card, .30f, .035f, .70f, .105f);
            CommerceUi.Region(advance.GetComponentInChildren<Text>(true).rectTransform, .06f, .06f, .94f, .94f);
            SetHeading(advance, 29);

            var loadout = CommerceUi.Rect("Progression Skill Loadout", card);
            var effectSocket = CommerceUi.Rect("Progression Skill Sparkles", loadout, .08f, .41f, .92f, .79f);
            var skillEffects = effectSocket.gameObject.AddComponent<ProgressionCelebrationGraphic>();
            skillEffects.raycastTarget = false;
            effectSocket.gameObject.SetActive(false);
            var incoming = Move("_skillRevealRoot", loadout, .10f, .51f, .90f, .744f);
            incoming.name = "Progression Skill Card";
            Place("_skillArt", .035f, .09f, .29f, .91f);
            Place("_skillElementType", .30f, .14f, .92f, .48f);
            Place("_skillRoleIcon", .85f, .55f, .96f, .85f);
            var skillName = CommerceUi.Text("Progression Unlocked Skill", incoming, string.Empty, theme, .30f, .48f, .84f, .92f, 40, true);
            skillName.color = new Color(1f, .94f, .74f);
            var slots = fields.FindProperty("_loadoutSlots");
            var labels = fields.FindProperty("_loadoutSlotLabels");
            slots.arraySize = labels.arraySize = 4;
            for (int i = 0; i < 4; i++)
            {
                float x = i % 2 == 0 ? .10f : .51f;
                float y = i < 2 ? .362f : .235f;
                var button = CommerceUi.Button("Progression Skill Slot " + (i + 1), loadout, "Empty", theme,
                    x, y, x + .39f, y + .107f, null, false, 29);
                slots.GetArrayElementAtIndex(i).objectReferenceValue = button;
                labels.GetArrayElementAtIndex(i).objectReferenceValue = button.GetComponentInChildren<Text>();
            }
            var status = CommerceUi.Text("Progression Choice Status", loadout, string.Empty, theme, .08f, .155f, .92f, .224f, 28, true);
            status.color = new Color(.96f, .89f, .68f);
            var skip = CommerceUi.Button("Progression Skip Skill", loadout, "SKIP", theme, .30f, .033f, .70f, .107f, null, true, 29);
            skip.gameObject.SetActive(false);
            var rune = SkillArtworkView.Create(loadout, "Progression Traveling Skill");
            if (rune == null) throw new InvalidOperationException("The progression overlay needs the shared skill artwork socket.");
            CommerceUi.Region((RectTransform)rune.transform, .37f, .48f, .63f, .70f);
            rune.gameObject.SetActive(false);
            var saveNotice = CommerceUi.Text("Progression Save Notice", card, string.Empty, theme, .09f, .107f, .91f, .155f, 26, true);
            saveNotice.color = new Color(1f, .72f, .58f);
            advance.SetAsLastSibling();

            Set(fields, "_modalRoot", modal.gameObject); Set(fields, "_modalGroup", fade);
            Set(fields, "_portraitViewport", viewport.gameObject); Set(fields, "_skillLoadout", loadout.gameObject);
            Set(fields, "_skillEffects", skillEffects);
            Set(fields, "_incomingSkillName", skillName); Set(fields, "_loadoutPrompt", status);
            Set(fields, "_travelingSkill", rune); Set(fields, "_skipSkill", skip); Set(fields, "_saveNotice", saveNotice);
            Set(fields, "_levelSound", UiSound("ui_levelup")); Set(fields, "_skillSound", UiSound("ui_skill"));
            Set(fields, "_evolutionChargeSound", UiSound("ui_world_unlock_charge")); Set(fields, "_slotSound", UiSound("ui_confirm"));
            fields.FindProperty("_standalone").boolValue = standalone;
            fields.FindProperty("_evolutionTransitionSeconds").floatValue = 2.7f;
            fields.FindProperty("_skillUnlockSeconds").floatValue = 1.14f;
            fields.ApplyModifiedPropertiesWithoutUndo();
            modal.gameObject.SetActive(false);
            RedesignSkillUnlock(controller, standalone);

            RectTransform Move(string field, Transform parent, float left, float bottom, float right, float top)
            {
                var rect = FieldRect(field);
                rect.SetParent(parent, false);
                rect.localScale = Vector3.one;
                CommerceUi.Region(rect, left, bottom, right, top);
                return rect;
            }

            void Place(string field, float left, float bottom, float right, float top) =>
                CommerceUi.Region(FieldRect(field), left, bottom, right, top);

            RectTransform FieldRect(string field)
            {
                var reference = fields.FindProperty(field).objectReferenceValue;
                return (RectTransform)(reference is Component component ? component.transform : ((GameObject)reference).transform);
            }

            void SetHeading(Transform root, int size)
            {
                var label = root.GetComponentInChildren<Text>(true);
                label.font = theme.Heading != null ? theme.Heading : label.font;
                label.fontSize = label.resizeTextMaxSize = size;
                label.resizeTextMinSize = Mathf.Min(20, size);
                label.resizeTextForBestFit = true;
                label.color = new Color(.98f, .89f, .63f);
            }
        }

        private static AudioClip UiSound(string id) =>
            AssetDatabase.LoadAssetAtPath<AudioClip>(AdventureUiBuilder.Root + "/Audio/UI/" + id + ".wav");
        private static Text Label(RectTransform parent,string name,float y,float width,float height,int size)=>
            AdventureUiBuilder.Label(name,parent,string.Empty,540,y,width,height,size);
        private static Image Portrait(RectTransform parent,string name)
        {
            Image image=CreateImage(name,parent,null);
            AdventureUiBuilder.Place(image.rectTransform,540,1088,340,340);image.preserveAspect=true;image.raycastTarget=false;
            return image;
        }
        private static void Set(SerializedObject target,string name,UnityEngine.Object value)=>target.FindProperty(name).objectReferenceValue=value;
    }
}
