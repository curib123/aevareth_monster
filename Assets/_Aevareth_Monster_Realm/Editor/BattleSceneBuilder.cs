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

                // The arena shares the portrait composition with the fighters; the outer
                // environment remains an ambient fill for tablet and landscape displays.
                background.sprite = map.BattleArt;
                background.color = new Color(0.12f, 0.17f, 0.23f, 1f);
                RectTransform arena = CreateRect("Battle Arena", content);
                Stretch(arena);
                Image stageBackground = CreateImage("Battle Stage Environment", arena, map.BattleArt);
                Stretch(stageBackground.rectTransform);
                stageBackground.rectTransform.SetAsFirstSibling();
                var backdrop = stageBackground.gameObject.AddComponent<BattleBackdropMesh>();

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
                stageLayout.Configure(map, enemy, player);

                Text location = BattleLabel("BattleLocation", content,
                    "VERDANT REACH", 540, 1898, 960, 32, 28);
                location.color = Gold;
                Image enemyPanel = Surface("Enemy Status Panel", content, 540, 1745, 976, 250);
                Text encounterType = BattleLabel("EncounterType", content,
                    "WILD ENCOUNTER", 540, 1848, 900, 28, 22);
                encounterType.color = Gold;
                Text enemyName = BattleLabel("EnemyName", content,
                    enemy.DisplayName + "  Lv. 5", 540, 1804, 880, 52, 40, true);
                RectTransform enemyFill = HpTrack("Enemy", content, 480, 1755, 730, 18);
                Text enemyHp = BattleLabel("EnemyHp", content,
                    enemy.MaxHp + " / " + enemy.MaxHp, 921, 1755, 136, 34, 26);
                Text enemyStatus = BattleLabel("EnemyBattleStatus", content,
                    "EP 60 / 60", 540, 1717, 900, 28, 22);
                enemyStatus.color = Ivory;

                Button muteButton = ActionButton("BattleSoundButton", content, "SOUND: ON", 165, 44, 224, 56);
                Button motionButton = ActionButton("BattleMotionButton", content, "MOTION: FULL", 850, 44, 320, 56);
                Text muteLabel = muteButton.GetComponentInChildren<Text>();
                Text motionLabel = motionButton.GetComponentInChildren<Text>();
                muteLabel.fontSize = muteLabel.resizeTextMaxSize = 21;
                muteLabel.resizeTextMinSize = 18;
                motionLabel.fontSize = motionLabel.resizeTextMaxSize = 21;
                motionLabel.resizeTextMinSize = 18;
                Image intentStrip = Surface("Battle Intent Strip", enemyPanel.rectTransform,
                    488, 45, 928, 66, new Color(0.012f, 0.029f, 0.045f, 1f));
                RectTransform intentFace = intentStrip.transform.Find("Navy Glass").GetComponent<RectTransform>();
                Text enemyIntent = BattleLabel("EnemyIntent", intentFace,
                    "INTENT: Preparing a move", 462, 31, 864, 48, 32);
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

                Surface("Player Status Panel", content, 388, 727, 670, 174);
                Text playerName = BattleLabel("PlayerName", content,
                    player.DisplayName, 388, 784, 590, 45, 34, true);
                RectTransform playerFill = HpTrack("Player", content, 332, 735, 435, 20);
                Text playerHp = BattleLabel("PlayerHp", content,
                    player.MaxHp + " / " + player.MaxHp, 623, 735, 132, 36, 25);
                Text energyCaption = BattleLabel("PlayerEnergyCaption", content,
                    "EP", 126, 686, 54, 34, 22);
                energyCaption.color = Cyan;
                RectTransform energyFill = EnergyTrack(content, 355, 686, 386, 16);
                Text energyText = BattleLabel("PlayerEnergy", content,
                    "60 / 60", 623, 686, 132, 34, 25);
                energyText.color = Cyan;
                Text playerStatus = BattleLabel("PlayerBattleStatus", content,
                    string.Empty, 388, 654, 610, 28, 22);
                playerStatus.color = Gold;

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

                Surface("Battle Message Panel", content, 540, 547, 976, 164);
                Text message = BattleLabel("BattleMessage", content,
                    "A wild companion appeared! Weaken it to improve your capture chance.",
                    540, 547, 896, 132, 29);
                Text actionHint = BattleLabel("BattleActionHint", content,
                    "CHOOSE YOUR ACTION", 540, 430, 960, 46, 22);
                actionHint.color = Ivory;
                Button fight = ActionButton("BattleFightButton", content, "FIGHT\n+15 EP", 190, 325, 266, 140);
                Button skill = ActionButton("BattleSkillButton", content, "SKILLS\nChoose a move", 540, 325, 356, 156, true);
                Button capture = ActionButton("BattleCaptureButton", content, "CAPTURE\nWild only", 890, 325, 266, 140);
                Button retreat = ActionButton("BattleRetreatButton", content, "RETREAT TO SAFETY", 540, 152, 976, 90);
                BattleLabel("BattleFooter", content,
                    "YOUR NEXT CHAPTER", 494, 44, 370, 30, 16).color = Gold;

                BattleSkillPanel skillPanel = SkillPanel(content, skillCatalog);

                Image resultOverlay = CreateImage("Battle Result Overlay", content, null);
                Stretch(resultOverlay.rectTransform);
                resultOverlay.color = new Color(0.008f, 0.025f, 0.065f, 0.88f);
                resultOverlay.raycastTarget = true;
                RectTransform resultRoot = resultOverlay.rectTransform;
                Surface("Battle Result Card", resultRoot, 540, 1020, 940, 900);
                Text resultEyebrow = BattleLabel("ResultEyebrow", resultRoot,
                    "A CHAPTER OF YOUR JOURNEY", 540, 1370, 850, 50, 22);
                resultEyebrow.color = Gold;
                Text resultTitle = BattleLabel("ResultTitle", resultRoot,
                    "Victory", 540, 1280, 830, 106, 64, true);
                Text resultDescription = BattleLabel("ResultDescription", resultRoot,
                    "The path ahead is now open.", 540, 1140, 810, 140, 32);
                Text growthSummary = BattleLabel("BattleGrowthSummary", resultRoot,
                    string.Empty, 540, 980, 810, 135, 29);
                growthSummary.color = Gold;
                Text growthProgress = BattleLabel("BattleGrowthProgress", resultRoot,
                    string.Empty, 540, 885, 810, 42, 27);
                growthProgress.color = Cyan;
                RectTransform growthFill = GrowthTrack(resultRoot, 540, 835, 760, 22);
                Image evolutionCard = Surface("EvolutionCelebration", resultRoot,
                    540, 1110, 860, 640);
                evolutionCard.color = new Color(0.82f, 0.69f, 0.32f, 1f);
                evolutionCard.transform.Find("Navy Glass").GetComponent<Image>().color =
                    new Color(0.015f, 0.05f, 0.1f, 1f);
                evolutionCard.raycastTarget = true;
                RectTransform evolutionRoot = evolutionCard.rectTransform;
                BattleLabel("EvolutionTitle", evolutionRoot,
                    "A NEW FORM AWAKENS", 430, 580, 800, 64, 40, true).color = Gold;
                Image evolutionBefore = CreateImage("Evolution Before", evolutionRoot, player.Front);
                AdventureUiBuilder.Place(evolutionBefore.rectTransform, 220, 350, 340, 340);
                evolutionBefore.preserveAspect = true;
                Image evolutionAfter = CreateImage("Evolution After", evolutionRoot, player.Front);
                AdventureUiBuilder.Place(evolutionAfter.rectTransform, 640, 350, 340, 340);
                evolutionAfter.preserveAspect = true;
                Text evolutionCaption = BattleLabel("EvolutionCaption", evolutionRoot,
                    string.Empty, 430, 105, 790, 130, 30, true);
                evolutionCaption.color = Gold;
                evolutionCard.gameObject.SetActive(false);
                Button returnButton = ActionButton("BattleReturnButton", resultRoot, "RETURN TO MAP", 540, 715, 800, 112);
                resultOverlay.gameObject.SetActive(false);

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
                Set(serialized, "_resultPanel", resultOverlay.gameObject);
                Set(serialized, "_resultTitle", resultTitle);
                Set(serialized, "_resultDescription", resultDescription);
                Set(serialized, "_growthSummary", growthSummary);
                Set(serialized, "_growthProgress", growthProgress);
                Set(serialized, "_growthFill", growthFill);
                Set(serialized, "_returnButton", returnButton);
                Set(serialized, "_evolutionCelebration", evolutionCard.gameObject);
                Set(serialized, "_evolutionBeforeArt", evolutionBefore);
                Set(serialized, "_evolutionAfterArt", evolutionAfter);
                Set(serialized, "_evolutionCaption", evolutionCaption);
                serialized.ApplyModifiedPropertiesWithoutUndo();
                EventSystem events = UnityEngine.Object.FindFirstObjectByType<EventSystem>();
                if (events != null) events.firstSelectedGameObject = fight.gameObject;
                canvas.GetComponent<PortraitFrame>().ApplyLayout();
                Canvas.ForceUpdateCanvases();
                EnsureFolder("Assets/_Aevareth_Monster_Realm/Scenes/Battle");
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

        private static BattleSkillPanel SkillPanel(RectTransform parent, BattleSkillPresentationCatalog catalog)
        {
            // Keep the grounded fighters and HP/EP status visible above the chooser.
            Image glass = Surface("Battle Skill Panel", parent, 540, 325, 976, 620);
            // The chooser replaces the controls below it; an opaque navy backing
            // prevents their message and button labels showing through the cards.
            glass.color = new Color(glass.color.r, glass.color.g, glass.color.b, 1f);
            Image backing = glass.transform.Find("Navy Glass").GetComponent<Image>();
            backing.color = new Color(backing.color.r, backing.color.g, backing.color.b, 1f);
            glass.raycastTarget = true;
            var panel = glass.gameObject.AddComponent<BattleSkillPanel>();
            RectTransform root = glass.rectTransform;
            Text title = BattleLabel("BattleSkillTitle", root,
                "EQUIPPED SKILLS", 303, 580, 546, 50, 32, true);
            title.alignment = TextAnchor.MiddleLeft;
            title.color = Gold;
            Text energy = BattleLabel("BattleSkillEnergy", root,
                "60 / 60 EP", 772, 580, 344, 44, 26);
            energy.color = Ivory;
            energy.alignment = TextAnchor.MiddleRight;
            Text hint = BattleLabel("BattleSkillHint", root,
                "Normal-hit damage shown. Fight restores 15 EP.", 488, 528, 916, 42, 24);
            hint.color = new Color(0.78f, 0.81f, 0.80f);
            hint.alignment = TextAnchor.MiddleLeft;

            var buttons = new Button[4];
            var labels = new Text[4];
            var cards = new BattleSkillCardView[4];
            for (int i = 0; i < buttons.Length; i++)
            {
                float x = i % 2 == 0 ? 251 : 725;
                float y = i < 2 ? 397 : 179;
                Button button = ActionButton("BattleMoveButton" + i, root,
                    "Equipped move", x, y, 442, 204);
                Text label = button.GetComponentInChildren<Text>();
                label.name = "BattleMoveLabel" + i;
                AdventureUiBuilder.Place(label.rectTransform, 224, 169, 234, 60);
                label.alignment = TextAnchor.MiddleLeft;
                label.fontSize = label.resizeTextMaxSize = 30;
                label.resizeTextMinSize = 26;
                label.supportRichText = false;
                Image rune = CreateImage("Skill Rune", button.transform, null);
                AdventureUiBuilder.Place(rune.rectTransform, 54, 158, 82, 82);
                rune.preserveAspect = true;
                rune.raycastTarget = false;
                Image marker = CreateImage("Element Accent", button.transform, null);
                AdventureUiBuilder.Place(marker.rectTransform, 3, 102, 3, 184);
                marker.color = Gold;
                marker.raycastTarget = false;
                Text cost = BattleLabel("SkillCost", button.transform, "10 EP", 390, 172, 80, 36, 26);
                cost.alignment = TextAnchor.MiddleRight;
                cost.color = Gold;
                Text metadata = BattleLabel("SkillMetadata", button.transform, string.Empty, 267, 125, 318, 24, 21);
                metadata.alignment = TextAnchor.MiddleLeft;
                Text effect = BattleLabel("SkillEffect", button.transform, string.Empty, 221, 84, 394, 54, 24);
                effect.alignment = TextAnchor.MiddleLeft;
                effect.resizeTextMinSize = 22;
                Text affinity = BattleLabel("SkillAffinity", button.transform, string.Empty, 221, 43, 394, 24, 21);
                affinity.alignment = TextAnchor.MiddleLeft;
                Text availability = BattleLabel("SkillAvailability", button.transform, string.Empty, 221, 17, 394, 24, 20);
                availability.alignment = TextAnchor.MiddleLeft;
                availability.resizeTextMinSize = 19;
                var card = button.gameObject.AddComponent<BattleSkillCardView>();
                var cardSerialized = new SerializedObject(card);
                Set(cardSerialized, "_rune", rune);
                Set(cardSerialized, "_elementAccent", marker);
                Set(cardSerialized, "_name", label);
                Set(cardSerialized, "_cost", cost);
                Set(cardSerialized, "_metadata", metadata);
                Set(cardSerialized, "_effect", effect);
                Set(cardSerialized, "_affinity", affinity);
                Set(cardSerialized, "_availability", availability);
                cardSerialized.ApplyModifiedPropertiesWithoutUndo();
                buttons[i] = button;
                labels[i] = label;
                cards[i] = card;
            }
            Button close = ActionButton("BattleSkillCloseButton", root, "BACK TO ACTIONS", 488, 40, 916, 60);
            var serialized = new SerializedObject(panel);
            SerializedProperty moveButtons = serialized.FindProperty("_moveButtons");
            SerializedProperty moveLabels = serialized.FindProperty("_moveLabels");
            SerializedProperty moveCards = serialized.FindProperty("_moveCards");
            moveButtons.arraySize = moveLabels.arraySize = moveCards.arraySize = buttons.Length;
            for (int i = 0; i < buttons.Length; i++)
            {
                moveButtons.GetArrayElementAtIndex(i).objectReferenceValue = buttons[i];
                moveLabels.GetArrayElementAtIndex(i).objectReferenceValue = labels[i];
                moveCards.GetArrayElementAtIndex(i).objectReferenceValue = cards[i];
            }
            Set(serialized, "_title", title);
            Set(serialized, "_energy", energy);
            Set(serialized, "_hint", hint);
            Set(serialized, "_closeButton", close);
            Set(serialized, "_catalog", catalog);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            glass.gameObject.SetActive(false);
            return panel;
        }

        private static Button ActionButton(string name, RectTransform parent, string label,
            float x, float y, float width, float height, bool primary = false)
        {
            Image face = Surface(name, parent, x, y, width, height,
                primary ? new Color(0.19f, 0.13f, 0.065f, 1f) : Ink);
            face.color = primary ? Gold : new Color(0.46f, 0.41f, 0.30f, 1f);
            face.raycastTarget = true;
            var button = face.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.2f, 1.15f, 1.03f);
            colors.selectedColor = new Color(1.25f, 1.18f, 1.02f);
            colors.pressedColor = new Color(0.78f, 0.69f, 0.49f);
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
            border.color = new Color(0.46f, 0.41f, 0.30f, 1f);
            Image face = CreateImage("Navy Glass", border.transform, null);
            Stretch(face.rectTransform);
            face.rectTransform.offsetMin = new Vector2(2f, 2f);
            face.rectTransform.offsetMax = new Vector2(-2f, -2f);
            face.color = fill ?? Ink;
            Image inlay = CreateImage("Gold Inlay", border.transform, null);
            AdventureUiBuilder.Place(inlay.rectTransform, width * 0.5f, height - 3f, width * 0.62f, 1f);
            inlay.color = new Color(Gold.r, Gold.g, Gold.b, 0.55f);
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
