using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static Aevareth.Editor.StartupSceneBuilder;

namespace Aevareth.Editor
{
    /// <summary>Explicit authoring for the shared battle scene; never executes on import.</summary>
    public static class BattleSceneBuilder
    {
        private const string ScenePath = "Assets/_Aevareth_Monster_Realm/Scenes/Battle/Battle.unity";
        private static readonly Color Cyan = new Color(0.42f, 0.75f, 0.81f);
        private static readonly Color Gold = new Color(0.91f, 0.79f, 0.53f);
        private static readonly Color Ivory = new Color(0.97f, 0.95f, 0.89f);
        private static readonly Color Ink = new Color(0.035f, 0.065f, 0.095f, 0.98f);

        [MenuItem("Tools/Aevareth/Author Single Battle Backdrop (Validation Only)")]
        public static void AuthorSingleBackdrop()
        {
            CommerceShellBuilder.Guard();var setup=EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var scene=EditorSceneManager.OpenScene(ScenePath);
                var screen=scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<BattleScreen>(true)).Single();
                var data=new SerializedObject(screen);
                if(data.FindProperty("_background").objectReferenceValue==null)
                {
                    var existing=screen.transform.Find("Battle Environment");
                    var image=existing!=null?existing.GetComponent<Image>():null;
                    if(image==null){var root=new GameObject("Battle Environment",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image));root.layer=screen.gameObject.layer;root.transform.SetParent(screen.transform,false);image=root.GetComponent<Image>();}
                    data.FindProperty("_background").objectReferenceValue=image;data.ApplyModifiedPropertiesWithoutUndo();
                }
                var map=AssetDatabase.LoadAssetAtPath<MapDefinition>(AdventureUiBuilder.Root+"/Data/Adventure/Maps/verdant-reach.asset");
                screen.PreparePresentation(map);
                var background=(Image)data.FindProperty("_background").objectReferenceValue;
                var motion=screen.GetComponent<BattleEnvironmentMotion>();
                var stage=(Image)new SerializedObject(screen.GetComponent<BattleStageLayout>()).FindProperty("_stageBackground").objectReferenceValue;
                var old=stage.GetComponent<BattleBackdropMesh>();
                var backdrop=background.GetComponent<BattleBackdropMesh>()??background.gameObject.AddComponent<BattleBackdropMesh>();
                if(old!=null){EditorUtility.CopySerialized(old,backdrop);UnityEngine.Object.DestroyImmediate(old);}
                var fields=new SerializedObject(motion);Set(fields,"_backdrop",backdrop);fields.ApplyModifiedPropertiesWithoutUndo();
                stage.enabled=false;
                EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
            }
            finally{if(setup.Any(item=>item.isLoaded&&item.isActive))EditorSceneManager.RestoreSceneManagerSetup(setup);else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);}
        }

        public static void Build(MonsterDefinition[] monsters)
        {
            if (monsters == null || monsters.Length == 0)
                throw new ArgumentException("The shared battle scene needs its companion and encounter definitions.", nameof(monsters));
            string[] monsterPaths = monsters.Select(AssetDatabase.GetAssetPath).ToArray();
            var previous = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var scene = AdventureUiBuilder.CreateScene("Battle", out Canvas canvas,
                    out RectTransform content, out Image background);
                // Opening a single scene can unload assets held only on the managed stack.
                monsters = monsterPaths.Select(AssetDatabase.LoadAssetAtPath<MonsterDefinition>).ToArray();
                if (monsters.Any(monster => monster == null))
                    throw new InvalidOperationException("Battle definitions must be saved project assets.");
                MapDefinition map = AssetDatabase.LoadAssetAtPath<MapDefinition>(
                    AdventureUiBuilder.Root + "/Data/Adventure/Maps/verdant-reach.asset");
                if (map == null || map.BattleArt == null || map.EncounterPool == null ||
                    map.EncounterPool.Length == 0 || map.EncounterPool[0] == null)
                    throw new InvalidOperationException("The shared battle scene needs the existing Verdant Reach battle definition.");
                var screen = canvas.gameObject.AddComponent<BattleScreen>();
                var stageLayout = canvas.gameObject.AddComponent<BattleStageLayout>();
                var environmentMotion = canvas.gameObject.AddComponent<BattleEnvironmentMotion>();
                var cinematicPlayer = canvas.gameObject.AddComponent<BattleCinematicPlayer>();
                BattleSkillPresentationCatalog skillCatalog = AssetDatabase.LoadAssetAtPath<BattleSkillPresentationCatalog>(
                    ElementalSkillAssetBuilder.CatalogPath);
                if (skillCatalog == null || skillCatalog.Count != BattleSkills.All.Count)
                    throw new InvalidOperationException("Build the elemental skill assets before authoring the battle scene.");
                MonsterDefinition player = Find(monsters, "flampio") ?? monsters[0];
                MonsterDefinition enemy = map.EncounterPool[0];

                // One full-screen painting; the arena owns dynamic fighters and effects.
                background.sprite = map.BattleArt;
                background.color = Color.white;
                RectTransform arena = CreateRect("Battle Arena", content);
                Stretch(arena);
                Image stageBackground = CreateImage("Battle Stage Environment", arena, map.BattleArt);
                Stretch(stageBackground.rectTransform);
                stageBackground.rectTransform.SetAsFirstSibling();
                stageBackground.enabled=false;
                var backdrop = background.gameObject.AddComponent<BattleBackdropMesh>();

                Image atmosphere = CreateImage("Battle Atmosphere", arena, null);
                Stretch(atmosphere.rectTransform);
                atmosphere.color = new Color(0.015f, 0.05f, 0.09f, 0.1f);
                BattleAtmosphereGraphic distantEffects = AtmosphereLayer("Battle Distant Effects", arena);
                Image controlShade = CreateImage("Battle Control Shade", content, null);
                AdventureUiBuilder.Place(controlShade.rectTransform, 540, 325, 1080, 650);
                controlShade.color = new Color(0.012f, 0.036f, 0.075f, 0.83f);

                RectTransform enemyShadow = ContactShadow("Enemy Contact Shadow", arena);
                RectTransform enemyHalo = GroundHalo("Enemy Ground Halo", arena,
                    new Color(0.2f, 0.85f, 1f, 0.075f), new Color(0.8f, 1f, 1f, 0.10f));
                Image enemyArt = CreateImage("Enemy Front Art", arena, enemy.Front);
                enemyArt.preserveAspect = true;

                RectTransform playerShadow = ContactShadow("Player Contact Shadow", arena);
                RectTransform playerHalo = GroundHalo("Player Ground Halo", arena,
                    new Color(1f, 0.84f, 0.43f, 0.065f), new Color(0.95f, 0.86f, 0.6f, 0.09f));
                Image playerArt = CreateImage("Player Back Art", arena, player.Back != null ? player.Back : player.Front);
                playerArt.preserveAspect = true;
                // Foreground atmosphere passes in front of the fighters, while every
                // status panel, message and control stays above its decorative mesh.
                BattleAtmosphereGraphic foregroundEffects = AtmosphereLayer("Battle Foreground Effects", arena);
                RectTransform skillEffectRect = CreateRect("Battle Elemental Skill Effect", arena);
                Stretch(skillEffectRect);
                var skillEffect = skillEffectRect.gameObject.AddComponent<BattleSkillGraphic>();
                skillEffect.raycastTarget = false;
                Text skillFeedback = BattleLabel("SkillImpactFeedback", arena,
                    string.Empty, 725, 1450, 350, 110, 46, true);
                skillFeedback.raycastTarget = false;
                skillFeedback.gameObject.SetActive(false);

                var motion = new SerializedObject(environmentMotion);
                Set(motion, "_owner", screen);
                Set(motion, "_backdrop", backdrop);
                Set(motion, "_distantEffects", distantEffects);
                Set(motion, "_foregroundEffects", foregroundEffects);
                motion.ApplyModifiedPropertiesWithoutUndo();

                var stage = new SerializedObject(stageLayout);
                Set(stage, "_stageBackground", stageBackground);
                Set(stage, "_environmentMotion", environmentMotion);
                Set(stage, "_enemyArt", enemyArt);
                Set(stage, "_playerArt", playerArt);
                Set(stage, "_enemyShadow", enemyShadow);
                Set(stage, "_playerShadow", playerShadow);
                Set(stage, "_enemyHalo", enemyHalo);
                Set(stage, "_playerHalo", playerHalo);
                stage.ApplyModifiedPropertiesWithoutUndo();
                ConfigureSpriteBounds(stageLayout, monsters);

                Text location = BattleLabel("BattleLocation", content,
                    "VERDANT REACH", 540, 1903, 960, 26, 19);
                location.color = Gold;
                Image enemyPanel = Surface("Enemy Status Panel", content, 540, 1803, 1010, 194);
                Text encounterType = BattleLabel("EncounterType", content,
                    "WILD ENCOUNTER", 540, 1856, 750, 38, 30);
                encounterType.color = new Color(1f, .98f, .91f);
                encounterType.fontStyle = FontStyle.Bold;
                var encounterShadow = encounterType.GetComponent<Shadow>();
                encounterShadow.effectColor = new Color(.01f, .025f, .06f);
                encounterShadow.effectDistance = new Vector2(2f, -2.5f);
                Text enemyName = BattleLabel("EnemyName", content,
                    enemy.DisplayName + "  Lv. 5", 540, 1833, 880, 42, 32, true);
                RectTransform enemyFill = HpTrack("Enemy", content, 480, 1796, 730, 16);
                Text enemyHp = BattleLabel("EnemyHp", content,
                    enemy.MaxHp + " / " + enemy.MaxHp, 921, 1796, 136, 30, 23);
                Text enemyStatus = BattleLabel("EnemyBattleStatus", content,
                    string.Empty, 540, 1773, 900, 22, 17);
                enemyStatus.color = Ivory;
                Text enemyCondition = BattleLabel("EnemyConditionIndicator", content,
                    string.Empty, 540, 1740, 900, 28, 20);
                enemyCondition.color = Gold;
                enemyCondition.fontStyle = FontStyle.Bold;
                enemyCondition.alignment = TextAnchor.MiddleCenter;
                enemyCondition.raycastTarget = false;
                enemyCondition.gameObject.SetActive(false);

                Button muteButton = ActionButton("BattleSoundButton", content, "SOUND: ON", 166, 1870, 180, 38);
                Button motionButton = ActionButton("BattleMotionButton", content, "MOTION: FULL", 863, 1870, 270, 38);
                Text muteLabel = muteButton.GetComponentInChildren<Text>();
                Text motionLabel = motionButton.GetComponentInChildren<Text>();
                muteLabel.fontSize = muteLabel.resizeTextMaxSize = 16;
                muteLabel.resizeTextMinSize = 16;
                motionLabel.fontSize = motionLabel.resizeTextMaxSize = 16;
                motionLabel.resizeTextMinSize = 16;
                Image intentStrip = Surface("Battle Intent Strip", enemyPanel.rectTransform,
                    505, 29, 954, 48, new Color(0.012f, 0.029f, 0.045f, 1f));
                RectTransform intentFace = intentStrip.transform.Find("Navy Glass").GetComponent<RectTransform>();
                Text enemyIntent = BattleLabel("EnemyIntent", intentFace,
                    "INTENT: Preparing a move", 475, 23, 900, 42, 32);
                enemyIntent.color = Ivory;
                enemyIntent.resizeTextMinSize = enemyIntent.resizeTextMaxSize = enemyIntent.fontSize = 32;
                AudioSource skillAudio = canvas.gameObject.AddComponent<AudioSource>();
                skillAudio.playOnAwake = false;
                skillAudio.spatialBlend = 0f;
                skillAudio.loop = false;
                skillAudio.volume = 0.8f;
                skillAudio.priority = 64;
                var cinematic = new SerializedObject(cinematicPlayer);
                Set(cinematic, "_catalog", skillCatalog);
                Set(cinematic, "_arena", arena);
                Set(cinematic, "_effectRoot", skillEffectRect);
                Set(cinematic, "_audio", skillAudio);
                Set(cinematic, "_feedback", skillFeedback);
                Set(cinematic, "_muteButton", muteButton);
                Set(cinematic, "_motionButton", motionButton);
                Set(cinematic, "_muteLabel", muteLabel);
                Set(cinematic, "_motionLabel", motionLabel);
                cinematic.ApplyModifiedPropertiesWithoutUndo();
                cinematicPlayer.AuthorVoices();

                Surface("Player Status Panel", content, 388, 706, 670, 120);
                Text playerName = BattleLabel("PlayerName", content,
                    player.DisplayName, 388, 735, 590, 36, 29, true);
                RectTransform playerFill = HpTrack("Player", content, 332, 700, 435, 18);
                Text playerHp = BattleLabel("PlayerHp", content,
                    player.MaxHp + " / " + player.MaxHp, 623, 700, 132, 30, 23);
                Text playerCondition = BattleLabel("PlayerConditionIndicator", content,
                    string.Empty, 388, 660, 590, 28, 20);
                playerCondition.color = Gold;
                playerCondition.fontStyle = FontStyle.Bold;
                playerCondition.alignment = TextAnchor.MiddleLeft;
                playerCondition.raycastTarget = false;
                playerCondition.gameObject.SetActive(false);
                Text energyCaption = BattleLabel("PlayerEnergyCaption", content,
                    "EP", 126, 686, 54, 34, 22);
                energyCaption.color = Cyan;
                RectTransform energyFill = EnergyTrack(content, 355, 686, 386, 16);
                Text energyText = BattleLabel("PlayerEnergy", content,
                    "60 / 60", 623, 686, 132, 34, 25);
                energyText.color = Cyan; energyCaption.gameObject.SetActive(false); energyFill.parent.gameObject.SetActive(false); energyText.gameObject.SetActive(false);
                // Status counters live beside the action row, directly above
                // Retreat/Switch rather than underneath the monster or skill cards.
                Text playerStatus = BattleLabel("PlayerBattleStatus", content,
                    string.Empty, 800, 601, 540, 58, 21);
                playerStatus.alignment = TextAnchor.MiddleRight;
                playerStatus.color = Ivory;
                playerStatus.raycastTarget = false;
                playerStatus.gameObject.SetActive(false);

                Image hitFlash = CreateImage("Battle Hit Flash", content, null);
                Stretch(hitFlash.rectTransform);
                hitFlash.color = Color.clear;
                RectTransform captureOrb = CreateRect("Capture Orb", content);
                AdventureUiBuilder.Place(captureOrb, 725, 1400, 310, 310);
                Ring("Capture Outer Ring", captureOrb, 155, 155, 300, 300, new Color(0.18f, 0.85f, 1f, 0.96f));
                Ring("Capture Inner Ring", captureOrb, 155, 155, 250, 250, new Color(0.75f, 1f, 1f, 0.8f));
                Text captureMark = BattleLabel("Capture Rune", captureOrb,
                    "+", 155, 155, 150, 160, 120);
                captureMark.color = Color.white;
                captureOrb.gameObject.SetActive(false);
                Text feedback = BattleLabel("BattleDamageFeedback", content,
                    string.Empty, 725, 1590, 270, 100, 62, true);
                feedback.color = Gold;
                feedback.gameObject.SetActive(false);

                Surface("Battle Message Panel", content, 540, 615, 1010, 62);
                Text message = BattleLabel("BattleMessage", content,
                    "A wild companion appeared! Weaken it to improve your capture chance.",
                    540, 615, 936, 48, 23);
                Button fight=null, skill=null;
                Button capture=ActionButton("BattleCaptureButton",content,"CAPTURE",285,55,460,68);
                Button retreat=ActionButton("BattleRetreatButton",content,"RETREAT",795,55,460,68);
                BattleSkillPanel skillPanel=SkillPanel(content,skillCatalog,capture,retreat);

                var resultOverlay = new GameObject("Battle Result Content", typeof(RectTransform));
                resultOverlay.transform.SetParent(content, false);
                RectTransform resultRoot = (RectTransform)resultOverlay.transform;
                Stretch(resultRoot);
                Text resultDescription = BattleLabel("ResultDescription", resultRoot, "The path ahead is now open.", 540, 1545, 810, 116, 29);
                ProgressionSequenceController progression = PostBattleProgressionBuilder.Build(resultRoot);
                Text growthSummary = progression.transform.Find("BattleGrowthSummary").GetComponent<Text>();
                Text growthProgress = progression.transform.Find("BattleGrowthProgress").GetComponent<Text>();
                RectTransform growthFill = progression.transform.Find("Battle XP Track/Battle XP Fill") as RectTransform;
                Image evolutionBefore = progression.transform.Find("ProgressionPortrait").GetComponent<Image>();
                Image evolutionAfter = progression.transform.Find("ProgressionAfterPortrait").GetComponent<Image>();
                Text evolutionCaption = progression.transform.Find("ProgressionStage").GetComponent<Text>();
                Button returnButton = ActionButton("BattleReturnButton", resultRoot, "RETURN TO MAP", 540, 222, 800, 104);
                resultOverlay.SetActive(false);

                var serialized = new SerializedObject(screen);
                SerializedProperty definitions = serialized.FindProperty("_monsters");
                definitions.arraySize = monsters.Length;
                for (int i = 0; i < monsters.Length; i++) definitions.GetArrayElementAtIndex(i).objectReferenceValue = monsters[i];
                Set(serialized, "_background", background);
                Set(serialized, "_stageLayout", stageLayout);
                Set(serialized, "_enemyArt", enemyArt);
                Set(serialized, "_playerArt", playerArt);
                Set(serialized, "_encounterType", encounterType);
                Set(serialized, "_locationLabel", location);
                Set(serialized, "_enemyName", enemyName);
                Set(serialized, "_playerName", playerName);
                Set(serialized, "_enemyHp", enemyHp);
                Set(serialized, "_playerHp", playerHp);
                Set(serialized, "_enemyCondition", enemyCondition);
                Set(serialized, "_playerCondition", playerCondition);
                Set(serialized, "_enemyHpFill", enemyFill);
                Set(serialized, "_playerHpFill", playerFill);
                Set(serialized, "_energyText", energyText);
                Set(serialized, "_energyFill", energyFill);
                Set(serialized, "_skillPanel", skillPanel);
                Set(serialized, "_skillEffect", skillEffect);
                Set(serialized, "_cinematicPlayer", cinematicPlayer);
                Set(serialized, "_enemyIntent", enemyIntent);
                Set(serialized, "_enemyStatus", enemyStatus);
                Set(serialized, "_playerStatus", playerStatus);
                Set(serialized, "_message", message);
                Set(serialized, "_feedback", feedback);
                Set(serialized, "_captureOrb", captureOrb);
                Set(serialized, "_hitFlash", hitFlash);
                Set(serialized, "_fightButton", fight);
                Set(serialized, "_skillButton", skill);
                Set(serialized, "_captureButton", capture);
                Set(serialized, "_retreatButton", retreat);
                Set(serialized, "_resultPanel", resultOverlay);
                BattleHudArtworkAuthoring.ConfigureResultTransition(resultOverlay, serialized);
                Set(serialized, "_resultDescription", resultDescription);
                Set(serialized, "_growthSummary", growthSummary);
                Set(serialized, "_growthProgress", growthProgress);
                Set(serialized, "_growthFill", growthFill);
                Set(serialized, "_returnButton", returnButton);
                Set(serialized, "_progressionController", progression);
                Set(serialized, "_evolutionCelebration", evolutionAfter.gameObject);
                Set(serialized, "_evolutionBeforeArt", evolutionBefore);
                Set(serialized, "_evolutionAfterArt", evolutionAfter);
                Set(serialized, "_evolutionCaption", evolutionCaption);
                serialized.ApplyModifiedPropertiesWithoutUndo();
                EventSystem events = UnityEngine.Object.FindAnyObjectByType<EventSystem>();
                if (events != null) events.firstSelectedGameObject = skillPanel.GetComponentsInChildren<Button>(true)[0].gameObject;
                EditorFirstHybridAuthoring.AuthorRoot(canvas.gameObject);
                screen.PreviewBattle(map, enemy, player, true);
                canvas.GetComponent<PortraitFrame>().ApplyLayout();
                Canvas.ForceUpdateCanvases();
                EnsureFolder("Assets/_Aevareth_Monster_Realm/Scenes/Battle");
                FantasyUiStyle.ApplyToScene(scene);
                BattleHudStyle.Apply(canvas.transform);
                BattleHudArtworkAuthoring.ConfigureResultModal(screen);
                PostBattleProgressionBuilder.ConfigureCinematic(progression, false);
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            finally
            {
                RestoreScenes(previous);
            }
        }

        private static RectTransform HpTrack(string prefix, RectTransform parent, float x, float y, float width, float height)
        {
            Image track = CreateImage(prefix + " HP Track", parent, null);
            AdventureUiBuilder.Place(track.rectTransform, x, y, width, height);
            track.color = new Color(0.018f, 0.044f, 0.075f, 0.98f);
            Image fill = CreateImage(prefix + " HP Fill", track.rectTransform, null);
            Stretch(fill.rectTransform);
            fill.color = new Color(0.36f, 0.83f, 0.61f);
            return fill.rectTransform;
        }

        private static RectTransform EnergyTrack(RectTransform parent, float x, float y, float width, float height)
        {
            Image track = CreateImage("Player EP Track", parent, null);
            AdventureUiBuilder.Place(track.rectTransform, x, y, width, height);
            track.color = new Color(0.015f, 0.035f, 0.075f, 0.98f);
            Image fill = CreateImage("Player EP Fill", track.rectTransform, null);
            Stretch(fill.rectTransform);
            fill.color = Cyan;
            return fill.rectTransform;
        }

        private static RectTransform GrowthTrack(RectTransform parent, float x, float y, float width, float height)
        {
            Image track = CreateImage("Battle XP Track", parent, null);
            AdventureUiBuilder.Place(track.rectTransform, x, y, width, height);
            track.color = new Color(0.015f, 0.035f, 0.075f, 0.98f);
            Image fill = CreateImage("Battle XP Fill", track.rectTransform, null);
            Stretch(fill.rectTransform);
            fill.color = Gold;
            return fill.rectTransform;
        }

        private static BattleSkillPanel SkillPanel(RectTransform parent,BattleSkillPresentationCatalog catalog,Button capture,Button retreat)
        {
            Image glass=CreateImage("Battle Skill Panel",parent,null);
            AdventureUiBuilder.Place(glass.rectTransform,540,376,984,232); glass.color=Color.clear; glass.raycastTarget=false;
            var panel=glass.gameObject.AddComponent<BattleSkillPanel>(); var root=glass.rectTransform;
            Text title=BattleLabel("BattleSkillTitle",root,"EQUIPPED SKILLS",505,480,900,28,22);
            Text energy=BattleLabel("BattleSkillEnergy",root,"MOVE USES",505,480,900,28,22);
            Text hint=BattleLabel("BattleSkillHint",root,"Uses carry between battles. Refill free at the farm.",505,8,960,22,17);
            title.gameObject.SetActive(false); energy.gameObject.SetActive(false); hint.gameObject.SetActive(false);
            var buttons=new Button[4]; var labels=new Text[4]; var cards=new BattleSkillCardView[4];
            Sprite[] frames=FantasyUiStyle.ElementCards();
            for(int i=0;i<4;i++)
            {
                float x=116.25f+i*250.5f, y=116f;
                Button button=ActionButton("BattleMoveButton"+i,root,"Equipped move",x,y,232.5f,232);
                Image face=button.GetComponent<Image>(); face.sprite=frames[0]; face.type=Image.Type.Sliced; face.pixelsPerUnitMultiplier=3f;
                Text label=button.GetComponentInChildren<Text>(); label.name="BattleMoveLabel"+i;
                AdventureUiBuilder.Place(label.rectTransform,116.25f,62,218.5f,40); label.alignment=TextAnchor.MiddleCenter;
                label.fontSize=label.resizeTextMaxSize=27; label.resizeTextMinSize=21; label.supportRichText=false;
                Image rune=CreateImage("Skill Rune",button.transform,null); AdventureUiBuilder.Place(rune.rectTransform,116.25f,147,178,154); rune.preserveAspect=true;
                Image marker=CreateImage("Element Accent",button.transform,null); marker.enabled=false;
                Text cost=BattleLabel("SkillCost",button.transform,"25/25",116.25f,29,212.5f,33,26); cost.alignment=TextAnchor.MiddleCenter; cost.color=Ivory;
                Text metadata=BattleLabel("SkillMetadata",button.transform,string.Empty,292,135,330,20,18); metadata.alignment=TextAnchor.MiddleLeft;
                Text effect=BattleLabel("SkillEffect",button.transform,string.Empty,292,107,330,45,21); effect.alignment=TextAnchor.MiddleLeft; effect.resizeTextMinSize=18;
                Text affinity=BattleLabel("SkillAffinity",button.transform,string.Empty,292,76,330,20,18); affinity.alignment=TextAnchor.MiddleLeft;
                Text available=BattleLabel("SkillAvailability",button.transform,string.Empty,292,56,330,20,18); available.alignment=TextAnchor.MiddleLeft;
                var card=button.gameObject.AddComponent<BattleSkillCardView>(); var c=new SerializedObject(card);
                Set(c,"_rune",rune); Set(c,"_elementAccent",marker); Set(c,"_name",label); Set(c,"_cost",cost);
                Set(c,"_metadata",metadata); Set(c,"_effect",effect); Set(c,"_affinity",affinity); Set(c,"_availability",available);
                var frameArray=c.FindProperty("_elementFrames"); frameArray.arraySize=10;
                for(int j=0;j<10;j++) frameArray.GetArrayElementAtIndex(j).objectReferenceValue=frames[j];
                c.ApplyModifiedPropertiesWithoutUndo(); buttons[i]=button; labels[i]=label; cards[i]=card;
            }
            var so=new SerializedObject(panel);
            var bs=so.FindProperty("_moveButtons"); var ls=so.FindProperty("_moveLabels"); var cs=so.FindProperty("_moveCards"); bs.arraySize=ls.arraySize=cs.arraySize=4;
            for(int i=0;i<4;i++) { bs.GetArrayElementAtIndex(i).objectReferenceValue=buttons[i]; ls.GetArrayElementAtIndex(i).objectReferenceValue=labels[i]; cs.GetArrayElementAtIndex(i).objectReferenceValue=cards[i]; }
            Set(so,"_title",title); Set(so,"_energy",energy); Set(so,"_hint",hint); Set(so,"_catalog",catalog);
            Set(so,"_soundButton",GameObject.Find("BattleSoundButton").GetComponent<Button>());
            Set(so,"_motionButton",GameObject.Find("BattleMotionButton").GetComponent<Button>());
            Set(so,"_captureButton",capture); Set(so,"_closeButton",retreat); so.FindProperty("_inline").boolValue=true;
            so.ApplyModifiedPropertiesWithoutUndo(); glass.gameObject.SetActive(true); return panel;
        }

        private static Button ActionButton(string name, RectTransform parent, string label,
            float x, float y, float width, float height, bool primary = false)
        {
            Image face = Surface(name, parent, x, y, width, height,
                primary ? new Color(0.19f, 0.13f, 0.065f, 1f) : Ink);
            face.color = Color.white;
            face.raycastTarget = true;
            var button = face.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.14f, 1.2f, 1.25f);
            colors.selectedColor = new Color(1.2f, 1.3f, 1.4f);
            colors.pressedColor = new Color(0.7f, 0.82f, 0.94f);
            colors.disabledColor = new Color(0.52f, 0.51f, 0.46f, 1f);
            colors.fadeDuration = 0.12f;
            button.colors = colors;
            Text text = BattleLabel("Label", face.transform, label, width * 0.5f, height * 0.5f,
                width - 24, height - 20, primary ? 34 : 30);
            text.color = primary ? Gold : Ivory;
            button.gameObject.AddComponent<BattleButtonMotion>();
            return button;
        }

        private static Image Surface(string name, Transform parent, float x, float y, float width, float height,
            Color? fill = null)
        {
            Image border = CreateImage(name, parent, null);
            AdventureUiBuilder.Place(border.rectTransform, x, y, width, height);
            FantasyUiStyle.Panel(border,height<140 ? 12f : 7f);
            Image face = CreateImage("Navy Glass", border.transform, null);
            Stretch(face.rectTransform);
            face.rectTransform.offsetMin = new Vector2(2f, 2f);
            face.rectTransform.offsetMax = new Vector2(-2f, -2f);
            face.color = fill ?? Ink; face.enabled=false;
            Image inlay = CreateImage("Gold Inlay", border.transform, null);
            AdventureUiBuilder.Place(inlay.rectTransform, width * 0.5f, height - 3f, width * 0.62f, 1f);
            inlay.enabled=false;
            return border;
        }

        private static Text BattleLabel(string name, Transform parent, string text, float x, float y,
            float width, float height, int size, bool heading = false)
        {
            Text label = AdventureUiBuilder.Label(name, parent, text, x, y, width, height, size, heading);
            label.color = Ivory;
            label.resizeTextMinSize = Mathf.Max(14, size - 5);
            return label;
        }

        private static void ConfigureSpriteBounds(BattleStageLayout stage, MonsterDefinition[] monsters)
        {
            Sprite[] sprites = monsters.SelectMany(monster => new[] { monster.Front, monster.Back }
                    .Concat(monster.EvolutionFront).Concat(monster.EvolutionBack))
                .Where(sprite => sprite != null).Distinct().ToArray();
            var visibleRects = new Rect[sprites.Length];
            var sources = new Dictionary<string, SourcePixels>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < sprites.Length; i++)
            {
                Sprite sprite = sprites[i];
                string path = AssetDatabase.GetAssetPath(sprite);
                if (!sources.TryGetValue(path, out SourcePixels source))
                {
                    source = ReadSourcePixels(path);
                    sources.Add(path, source);
                }
                visibleRects[i] = VisibleRect(sprite, source);
            }
            stage.ConfigureSpriteBounds(sprites, visibleRects);
        }

        private static SourcePixels ReadSourcePixels(string path)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave
            };
            try
            {
                if (!texture.LoadImage(File.ReadAllBytes(path), false))
                    throw new InvalidOperationException("Cannot decode battle sprite source: " + path);
                return new SourcePixels(texture.width, texture.height, texture.GetPixels32());
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }

        private static Rect VisibleRect(Sprite sprite, SourcePixels source)
        {
            Rect full = new Rect(0, 0, 1, 1);
            if (sprite.texture == null || sprite.rect.width <= 0 || sprite.rect.height <= 0) return full;
            Vector2 scale = new Vector2(source.Width / (float)sprite.texture.width,
                source.Height / (float)sprite.texture.height);
            Rect sourceRect = new Rect(sprite.rect.x * scale.x, sprite.rect.y * scale.y,
                sprite.rect.width * scale.x, sprite.rect.height * scale.y);
            int left = Mathf.Clamp(Mathf.FloorToInt(sourceRect.xMin), 0, source.Width);
            int right = Mathf.Clamp(Mathf.CeilToInt(sourceRect.xMax), 0, source.Width);
            int bottom = Mathf.Clamp(Mathf.FloorToInt(sourceRect.yMin), 0, source.Height);
            int top = Mathf.Clamp(Mathf.CeilToInt(sourceRect.yMax), 0, source.Height);
            int minX = right, minY = top, maxX = -1, maxY = -1;
            for (int y = bottom; y < top; y++)
            {
                int row = y * source.Width;
                for (int x = left; x < right; x++)
                {
                    // Discard faint export residue while retaining the visible silhouette.
                    if (source.Pixels[row + x].a < 32) continue;
                    minX = Mathf.Min(minX, x);
                    minY = Mathf.Min(minY, y);
                    maxX = Mathf.Max(maxX, x);
                    maxY = Mathf.Max(maxY, y);
                }
            }
            if (maxX < minX || maxY < minY) return full;
            return Rect.MinMaxRect(
                Mathf.Clamp01((minX - sourceRect.xMin) / sourceRect.width),
                Mathf.Clamp01((minY - sourceRect.yMin) / sourceRect.height),
                Mathf.Clamp01((maxX + 1 - sourceRect.xMin) / sourceRect.width),
                Mathf.Clamp01((maxY + 1 - sourceRect.yMin) / sourceRect.height));
        }

        private readonly struct SourcePixels
        {
            internal readonly int Width;
            internal readonly int Height;
            internal readonly Color32[] Pixels;

            internal SourcePixels(int width, int height, Color32[] pixels)
            {
                Width = width;
                Height = height;
                Pixels = pixels;
            }
        }

        private static RectTransform ContactShadow(string name, RectTransform parent)
        {
            RectTransform rect = CreateRect(name, parent);
            var shadow = rect.gameObject.AddComponent<BattleShadowGraphic>();
            shadow.raycastTarget = false;
            shadow.color = new Color(0.015f, 0.025f, 0.035f, 0.5f);
            return rect;
        }

        private static BattleAtmosphereGraphic AtmosphereLayer(string name, RectTransform parent)
        {
            RectTransform rect = CreateRect(name, parent);
            Stretch(rect);
            var graphic = rect.gameObject.AddComponent<BattleAtmosphereGraphic>();
            graphic.raycastTarget = false;
            return graphic;
        }

        private static RectTransform GroundHalo(string name, RectTransform parent, Color outerColor, Color innerColor)
        {
            RectTransform root = CreateRect(name, parent);
            BattleRingGraphic outer = Ring(name + " Outer", root, 0, 0, 1, 1, outerColor);
            Stretch(outer.rectTransform);
            BattleRingGraphic inner = Ring(name + " Inner", root, 0, 0, 1, 1, innerColor);
            Stretch(inner.rectTransform);
            // Retain the authored sockets for compatibility without drawing
            // artificial standing rings over the natural battlefield.
            outer.enabled = false;
            inner.enabled = false;
            inner.rectTransform.anchorMin = new Vector2(0.06f, 0.12f);
            inner.rectTransform.anchorMax = new Vector2(0.94f, 0.88f);
            return root;
        }

        private static BattleRingGraphic Ring(string name, RectTransform parent, float x, float y,
            float width, float height, Color color)
        {
            RectTransform rect = CreateRect(name, parent);
            AdventureUiBuilder.Place(rect, x, y, width, height);
            var ring = rect.gameObject.AddComponent<BattleRingGraphic>();
            ring.raycastTarget = false;
            ring.color = color;
            return ring;
        }

        private static MonsterDefinition Find(MonsterDefinition[] monsters, string id)
        {
            foreach (MonsterDefinition monster in monsters)
                if (monster != null && string.Equals(monster.Id, id, StringComparison.Ordinal)) return monster;
            return null;
        }

        private static void Set(SerializedObject target, string name, UnityEngine.Object value)
        {
            SerializedProperty property = target.FindProperty(name);
            if (property == null) throw new InvalidOperationException("Battle scene field missing: " + name);
            property.objectReferenceValue = value;
        }
    }
}
