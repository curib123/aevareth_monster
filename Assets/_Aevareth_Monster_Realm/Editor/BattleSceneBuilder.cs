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
        private static readonly Color Cyan = new Color(0.2f, 0.85f, 1f);
        private static readonly Color Gold = new Color(1f, 0.84f, 0.43f);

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
                MonsterDefinition player = Find(monsters, "flampio") ?? monsters[0];
                MonsterDefinition enemy = map.EncounterPool[0];

                // The arena shares the portrait composition with the fighters; the outer
                // environment remains an ambient fill for tablet and landscape displays.
                background.sprite = map.BattleArt;
                background.color = new Color(0.12f, 0.17f, 0.23f, 1f);
                Image stageBackground = CreateImage("Battle Stage Environment", content, map.BattleArt);
                Stretch(stageBackground.rectTransform);
                stageBackground.rectTransform.SetAsFirstSibling();
                var backdrop = stageBackground.gameObject.AddComponent<BattleBackdropMesh>();

                Image atmosphere = CreateImage("Battle Atmosphere", content, null);
                Stretch(atmosphere.rectTransform);
                atmosphere.color = new Color(0.015f, 0.05f, 0.09f, 0.1f);
                BattleAtmosphereGraphic distantEffects = AtmosphereLayer("Battle Distant Effects", content);
                Image controlShade = CreateImage("Battle Control Shade", content, null);
                AdventureUiBuilder.Place(controlShade.rectTransform, 540, 325, 1080, 650);
                controlShade.color = new Color(0.012f, 0.036f, 0.075f, 0.83f);

                RectTransform enemyShadow = ContactShadow("Enemy Contact Shadow", content);
                RectTransform enemyHalo = GroundHalo("Enemy Ground Halo", content,
                    new Color(0.2f, 0.85f, 1f, 0.075f), new Color(0.8f, 1f, 1f, 0.10f));
                Image enemyArt = CreateImage("Enemy Front Art", content, enemy.Front);
                enemyArt.preserveAspect = true;

                RectTransform playerShadow = ContactShadow("Player Contact Shadow", content);
                RectTransform playerHalo = GroundHalo("Player Ground Halo", content,
                    new Color(1f, 0.84f, 0.43f, 0.065f), new Color(0.95f, 0.86f, 0.6f, 0.09f));
                Image playerArt = CreateImage("Player Back Art", content, player.Back != null ? player.Back : player.Front);
                playerArt.preserveAspect = true;
                // Foreground atmosphere passes in front of the fighters, while every
                // status panel, message and control stays above its decorative mesh.
                BattleAtmosphereGraphic foregroundEffects = AtmosphereLayer("Battle Foreground Effects", content);
                RectTransform skillEffectRect = CreateRect("Battle Elemental Skill Effect", content);
                Stretch(skillEffectRect);
                var skillEffect = skillEffectRect.gameObject.AddComponent<BattleSkillGraphic>();
                skillEffect.raycastTarget = false;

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

                Text location = AdventureUiBuilder.Label("BattleLocation", content,
                    "VERDANT REACH", 540, 1877, 960, 48, 24);
                location.color = Gold;
                AdventureUiBuilder.Panel("Enemy Status Panel", content, 540, 1745, 976, 184);
                Text encounterType = AdventureUiBuilder.Label("EncounterType", content,
                    "WILD ENCOUNTER", 540, 1802, 900, 40, 23);
                encounterType.color = Cyan;
                Text enemyName = AdventureUiBuilder.Label("EnemyName", content,
                    enemy.DisplayName + "  Lv. 5", 540, 1755, 880, 62, 42, true);
                RectTransform enemyFill = HpTrack("Enemy", content, 480, 1694, 730, 20);
                Text enemyHp = AdventureUiBuilder.Label("EnemyHp", content,
                    enemy.MaxHp + " / " + enemy.MaxHp, 921, 1694, 136, 40, 25);

                AdventureUiBuilder.Panel("Player Status Panel", content, 388, 727, 670, 174);
                Text playerName = AdventureUiBuilder.Label("PlayerName", content,
                    player.DisplayName, 388, 784, 590, 45, 34, true);
                RectTransform playerFill = HpTrack("Player", content, 332, 735, 435, 20);
                Text playerHp = AdventureUiBuilder.Label("PlayerHp", content,
                    player.MaxHp + " / " + player.MaxHp, 623, 735, 132, 36, 25);
                Text energyCaption = AdventureUiBuilder.Label("PlayerEnergyCaption", content,
                    "EP", 126, 686, 54, 34, 22);
                energyCaption.color = Cyan;
                RectTransform energyFill = EnergyTrack(content, 355, 686, 386, 16);
                Text energyText = AdventureUiBuilder.Label("PlayerEnergy", content,
                    "60 / 60", 623, 686, 132, 34, 25);
                energyText.color = Cyan;

                Image hitFlash = CreateImage("Battle Hit Flash", content, null);
                Stretch(hitFlash.rectTransform);
                hitFlash.color = Color.clear;
                RectTransform captureOrb = CreateRect("Capture Orb", content);
                AdventureUiBuilder.Place(captureOrb, 725, 1400, 310, 310);
                Ring("Capture Outer Ring", captureOrb, 155, 155, 300, 300, new Color(0.18f, 0.85f, 1f, 0.96f));
                Ring("Capture Inner Ring", captureOrb, 155, 155, 250, 250, new Color(0.75f, 1f, 1f, 0.8f));
                Text captureMark = AdventureUiBuilder.Label("Capture Rune", captureOrb,
                    "+", 155, 155, 150, 160, 120);
                captureMark.color = Color.white;
                captureOrb.gameObject.SetActive(false);
                Text feedback = AdventureUiBuilder.Label("BattleDamageFeedback", content,
                    string.Empty, 725, 1590, 270, 100, 62, true);
                feedback.color = Gold;
                feedback.gameObject.SetActive(false);

                AdventureUiBuilder.Panel("Battle Message Panel", content, 540, 547, 976, 164);
                Text message = AdventureUiBuilder.Label("BattleMessage", content,
                    "A wild companion appeared! Weaken it to improve your capture chance.",
                    540, 547, 896, 132, 31);
                Text actionHint = AdventureUiBuilder.Label("BattleActionHint", content,
                    "CHOOSE YOUR ACTION", 540, 430, 960, 46, 22);
                actionHint.color = new Color(0.72f, 0.87f, 0.96f);
                Button fight = ActionButton("BattleFightButton", content, "FIGHT\n+15 EP", 210, 325, 292, 140);
                Button skill = ActionButton("BattleSkillButton", content, "SKILLS\nChoose a move", 540, 325, 292, 140);
                Button capture = ActionButton("BattleCaptureButton", content, "CAPTURE\nWild only", 870, 325, 292, 140);
                Button retreat = ActionButton("BattleRetreatButton", content, "RETREAT TO SAFETY", 540, 152, 976, 102);
                AdventureUiBuilder.Label("BattleFooter", content,
                    "YOUR COMPANION  ·  YOUR NEXT CHAPTER", 540, 44, 960, 30, 18).color = Gold;

                BattleSkillPanel skillPanel = SkillPanel(content);

                Image resultOverlay = CreateImage("Battle Result Overlay", content, null);
                Stretch(resultOverlay.rectTransform);
                resultOverlay.color = new Color(0.008f, 0.025f, 0.065f, 0.88f);
                resultOverlay.raycastTarget = true;
                RectTransform resultRoot = resultOverlay.rectTransform;
                AdventureUiBuilder.Panel("Battle Result Card", resultRoot, 540, 1020, 940, 900);
                Text resultEyebrow = AdventureUiBuilder.Label("ResultEyebrow", resultRoot,
                    "A CHAPTER OF YOUR JOURNEY", 540, 1370, 850, 50, 22);
                resultEyebrow.color = Gold;
                Text resultTitle = AdventureUiBuilder.Label("ResultTitle", resultRoot,
                    "Victory", 540, 1280, 830, 106, 64, true);
                Text resultDescription = AdventureUiBuilder.Label("ResultDescription", resultRoot,
                    "The path ahead is now open.", 540, 1140, 810, 140, 32);
                Text growthSummary = AdventureUiBuilder.Label("BattleGrowthSummary", resultRoot,
                    string.Empty, 540, 980, 810, 100, 31);
                growthSummary.color = Gold;
                Text growthProgress = AdventureUiBuilder.Label("BattleGrowthProgress", resultRoot,
                    string.Empty, 540, 885, 810, 42, 27);
                growthProgress.color = Cyan;
                RectTransform growthFill = GrowthTrack(resultRoot, 540, 835, 760, 22);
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
            fill.color = new Color(0.2f, 0.95f, 0.62f);
            return fill.rectTransform;
        }

        private static RectTransform EnergyTrack(RectTransform parent, float x, float y, float width, float height)
        {
            Image track = CreateImage("Player EP Track", parent, null);
            AdventureUiBuilder.Place(track.rectTransform, x, y, width, height);
            track.color = new Color(0.015f, 0.035f, 0.075f, 0.98f);
            Image fill = CreateImage("Player EP Fill", track.rectTransform, null);
            Stretch(fill.rectTransform);
            fill.color = new Color(0.26f, 0.8f, 1f);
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

        private static BattleSkillPanel SkillPanel(RectTransform parent)
        {
            // Keep the grounded fighters and HP/EP status visible above the chooser.
            Image glass = AdventureUiBuilder.Panel("Battle Skill Panel", parent, 540, 350, 976, 570);
            // The chooser replaces the controls below it; an opaque navy backing
            // prevents their message and button labels showing through the cards.
            glass.color = new Color(glass.color.r, glass.color.g, glass.color.b, 1f);
            Image backing = glass.transform.Find("Navy Glass").GetComponent<Image>();
            backing.color = new Color(backing.color.r, backing.color.g, backing.color.b, 1f);
            glass.raycastTarget = true;
            var panel = glass.gameObject.AddComponent<BattleSkillPanel>();
            RectTransform root = glass.rectTransform;
            Text title = AdventureUiBuilder.Label("BattleSkillTitle", root,
                "ELEMENTAL SKILLS", 325, 529, 570, 52, 32, true);
            title.alignment = TextAnchor.MiddleLeft;
            Text energy = AdventureUiBuilder.Label("BattleSkillEnergy", root,
                "60 / 60 EP", 785, 529, 310, 48, 27);
            energy.color = Cyan;
            energy.alignment = TextAnchor.MiddleRight;
            Text hint = AdventureUiBuilder.Label("BattleSkillHint", root,
                "Choose a move. Fight restores 15 EP.", 488, 474, 896, 54, 24);
            hint.color = new Color(0.73f, 0.88f, 0.97f);
            hint.alignment = TextAnchor.MiddleLeft;

            var buttons = new Button[4];
            var labels = new Text[4];
            for (int i = 0; i < buttons.Length; i++)
            {
                float x = i % 2 == 0 ? 251 : 725;
                float y = i < 2 ? 370 : 206;
                Button button = ActionButton("BattleMoveButton" + i, root,
                    "ELEMENTAL MOVE\nDamage  /  EP", x, y, 442, 148);
                Text label = button.GetComponentInChildren<Text>();
                label.name = "BattleMoveLabel" + i;
                AdventureUiBuilder.Place(label.rectTransform, 221, 74, 402, 124);
                label.alignment = TextAnchor.MiddleLeft;
                label.fontSize = label.resizeTextMaxSize = 30;
                label.resizeTextMinSize = 25;
                label.supportRichText = true;
                Image marker = CreateImage("Element Accent", button.transform, null);
                AdventureUiBuilder.Place(marker.rectTransform, 5, 74, 4, 112);
                marker.color = new Color(0.3f, 0.87f, 1f, 0.9f);
                marker.raycastTarget = false;
                buttons[i] = button;
                labels[i] = label;
            }
            Button close = ActionButton("BattleSkillCloseButton", root, "BACK TO ACTIONS", 488, 70, 904, 74);
            var serialized = new SerializedObject(panel);
            SerializedProperty moveButtons = serialized.FindProperty("_moveButtons");
            SerializedProperty moveLabels = serialized.FindProperty("_moveLabels");
            moveButtons.arraySize = moveLabels.arraySize = buttons.Length;
            for (int i = 0; i < buttons.Length; i++)
            {
                moveButtons.GetArrayElementAtIndex(i).objectReferenceValue = buttons[i];
                moveLabels.GetArrayElementAtIndex(i).objectReferenceValue = labels[i];
            }
            Set(serialized, "_title", title);
            Set(serialized, "_energy", energy);
            Set(serialized, "_hint", hint);
            Set(serialized, "_closeButton", close);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            glass.gameObject.SetActive(false);
            return panel;
        }

        private static Button ActionButton(string name, RectTransform parent, string label,
            float x, float y, float width, float height)
        {
            Button button = AdventureUiBuilder.Button(name, parent, label, x, y, width, height);
            button.gameObject.AddComponent<BattleButtonMotion>();
            return button;
        }

        private static void ConfigureSpriteBounds(BattleStageLayout stage, MonsterDefinition[] monsters)
        {
            Sprite[] sprites = monsters.SelectMany(monster => new[] { monster.Front, monster.Back })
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
