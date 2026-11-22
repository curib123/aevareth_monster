using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static Aevareth.Editor.StartupSceneBuilder;
using static Aevareth.Editor.SanctuaryUi;
using Object = UnityEngine.Object;

namespace Aevareth.Editor
{
    /// <summary>Explicit native panel authoring. No asset or scene work runs on import.</summary>
    internal static class CelestialPanelBuilder
    {
        private const string Components = "Assets/_Aevareth_Monster_Realm/Prefabs/UI/Components/";
        private static readonly Dictionary<Sprite, Rect> Bounds = new Dictionary<Sprite, Rect>();

        internal static MonsterCardPanel CreateMonster(Transform parent, string name, MonsterDefinition[] catalog)
        {
            RectTransform root = CreateRect(name, parent);
            root.sizeDelta = new Vector2(920, 340);
            CelestialPanelGraphic shell = root.gameObject.AddComponent<CelestialPanelGraphic>();
            shell.Shape = CelestialPanelShape.Shell; shell.raycastTarget = true;
            Button button = Button(root, shell);
            var card = root.gameObject.AddComponent<MonsterCardPanel>();

            var sigil = Geometry("Elemental Constellation", root, CelestialPanelShape.Sigil);
            Region(sigil.rectTransform, .01f, .21f, .60f, .98f);
            Image sigilGlyph = CreateImage("Constellation Glyph", root, null);
            Region(sigilGlyph.rectTransform, .17f, .39f, .40f, .79f); sigilGlyph.preserveAspect = true;
            Image portrait = CreateImage("Monster Portrait", root, null);
            portrait.preserveAspect = true;

            Image band = CreateImage("Celestial Name Band", root, null);
            Region(band.rectTransform, .012f, .012f, .988f, .235f);
            band.color = new Color(.012f, .026f, .057f, .94f);
            Image rule = CreateImage("Name Band Rule", root, null);
            Region(rule.rectTransform, .028f, .234f, .972f, .239f); rule.color = new Color(.88f, .74f, .45f, .55f);
            Text title = Label("Monster Name", root, "Unknown creature", 42, true);
            Region(title.rectTransform, .035f, .025f, .70f, .225f); title.alignment = TextAnchor.MiddleLeft;
            Image glyph = CreateImage("Element Glyph", root, null);
            Region(glyph.rectTransform, .72f, .048f, .80f, .205f); glyph.preserveAspect = true;
            Text element = Label("Monster Element", root, "Grass", 28, true);
            Region(element.rectTransform, .81f, .025f, .965f, .225f); element.alignment = TextAnchor.MiddleRight;

            Text condition = Label("Monster Condition", root, string.Empty, 23);
            Region(condition.rectTransform, .035f, .79f, .58f, .94f); condition.alignment = TextAnchor.MiddleLeft;
            condition.color = new Color(.94f, .84f, .59f);
            RectTransform health = CreateRect("Monster Health Context", root);
            Region(health, .035f, .25f, .97f, .38f);
            Image veil = CreateImage("Health Readability", health, null); Stretch(veil.rectTransform);
            veil.color = new Color(.008f, .021f, .045f, .83f);
            Text healthLabel = Label("Monster Health", health, string.Empty, 23);
            Region(healthLabel.rectTransform, .01f, .19f, .99f, 1); healthLabel.alignment = TextAnchor.MiddleLeft;
            Image track = CreateImage("Monster Health Track", health, null);
            Region(track.rectTransform, .01f, .02f, .99f, .13f); track.color = new Color(.16f, .22f, .29f);
            Image fill = CreateImage("Monster Health Fill", track.transform, null);
            Stretch(fill.rectTransform); fill.color = new Color(.40f, .88f, .68f);

            Image selected = CreateImage("Selection Check", root, FantasyUiStyle.Sprite("Icons/States/state_check.png"));
            Region(selected.rectTransform, .875f, .76f, .974f, .965f); selected.preserveAspect = true;
            var focus = Geometry("Celestial Focus", root, CelestialPanelShape.Focus);
            Region(focus.rectTransform, .004f, .009f, .996f, .991f);

            var serialized = new SerializedObject(card);
            Set(serialized, "_button", button); Set(serialized, "_portrait", portrait);
            Set(serialized, "_elementGlyph", glyph); Set(serialized, "_sigilGlyph", sigilGlyph);
            Set(serialized, "_name", title); Set(serialized, "_elementLabel", element); Set(serialized, "_condition", condition);
            Set(serialized, "_shell", shell); Set(serialized, "_sigil", sigil);
            Set(serialized, "_selected", selected.gameObject); Set(serialized, "_focus", focus.gameObject);
            Set(serialized, "_healthRoot", health.gameObject); Set(serialized, "_healthLabel", healthLabel); Set(serialized, "_healthFill", fill.rectTransform);
            Array(serialized, "_elementSprites", Elements.All.Select(e => FantasyUiStyle.Sprite("Elements/element_" + Key(e) + ".png")).ToArray());
            Sprite[] sprites = (catalog ?? System.Array.Empty<MonsterDefinition>()).Where(m => m != null)
                .SelectMany(m => new[] { m.Front }.Concat(m.EvolutionFront ?? System.Array.Empty<Sprite>()))
                .Where(s => s != null).Distinct().ToArray();
            Array(serialized, "_sprites", sprites);
            SerializedProperty rects = serialized.FindProperty("_visibleRects"); rects.arraySize = sprites.Length;
            for (int i = 0; i < sprites.Length; i++) rects.GetArrayElementAtIndex(i).rectValue = Visible(sprites[i]);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            focus.gameObject.SetActive(false); selected.gameObject.SetActive(false);
            card.Show(null, 1, false, false);
            return card;
        }

        internal static SkillCardPanel CreateSkill(Transform parent, string name, bool compact = false)
        {
            RectTransform root = CreateRect(name, parent);
            root.sizeDelta = compact ? new Vector2(448, 150) : new Vector2(920, 220);
            CelestialPanelGraphic shell = root.gameObject.AddComponent<CelestialPanelGraphic>();
            shell.Shape = CelestialPanelShape.Shell; shell.raycastTarget = true;
            Button(root, shell);
            SkillCardPanel panel = root.gameObject.AddComponent<SkillCardPanel>();
            RectTransform socketArea = CreateRect("Rune Socket", root);
            var socket = Geometry("Diamond Socket", socketArea, CelestialPanelShape.Diamond); Stretch(socket.rectTransform);
            Image icon = CreateImage("Skill Rune", socketArea, null);
            Region(icon.rectTransform, .20f, .20f, .80f, .80f); icon.preserveAspect = true;
            Text title = Label("Skill Title", root, "Empty slot", 32); title.alignment = TextAnchor.MiddleLeft;
            Text role = Label("Skill Role", root, string.Empty, 24); role.alignment = TextAnchor.MiddleLeft;
            role.color = new Color(.73f, .82f, .94f);
            Text effect = Label("Skill Effect", root, string.Empty, 24); effect.alignment = TextAnchor.MiddleLeft;
            Text uses = Label("Skill Uses", root, string.Empty, 24); uses.alignment = TextAnchor.MiddleRight;
            Text state = Label("Skill State", root, string.Empty, 22); state.alignment = TextAnchor.MiddleLeft;
            foreach (Text text in new[] { title, role, effect, uses, state }) text.resizeTextMinSize = 17;
            var focus = Geometry("Celestial Focus", root, CelestialPanelShape.Focus);
            Region(focus.rectTransform, .004f, .009f, .996f, .991f);
            var serialized = new SerializedObject(panel);
            Set(serialized, "_icon", icon); Set(serialized, "_title", title); Set(serialized, "_role", role);
            Set(serialized, "_effect", effect); Set(serialized, "_uses", uses); Set(serialized, "_state", state);
            Set(serialized, "_shell", shell); Set(serialized, "_socket", socket);
            Set(serialized, "_iconArea", socketArea); Set(serialized, "_focus", focus.gameObject);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            panel.AuthorRoleIcon();
            focus.gameObject.SetActive(false);
            panel.Show(null, null, -1, null, false, compact);
            return panel;
        }

        internal static void BuildAssetsAndPrefabs(MonsterDefinition[] catalog)
        {
            if (PlayerSettings.companyName != "CodexValidation")
                throw new InvalidOperationException("Author Celestial prefabs only in the isolated CodexValidation project.");
            EnsureFolder(Components.TrimEnd('/'));
            MonsterCardPanel monster = CreateMonster(null, "Aevareth Celestial Monster Card", catalog);
            SkillCardPanel skill = null;
            try
            {
                PrefabUtility.SaveAsPrefabAsset(monster.gameObject, Components + "AevarethCelestialMonsterCard.prefab");
                skill = CreateSkill(null, "Aevareth Celestial Skill Card");
                PrefabUtility.SaveAsPrefabAsset(skill.gameObject, Components + "AevarethCelestialSkillCard.prefab");
                AssetDatabase.SaveAssets();
            }
            finally
            {
                Object.DestroyImmediate(monster.gameObject);
                if (skill != null) Object.DestroyImmediate(skill.gameObject);
            }
        }

        private static CelestialPanelGraphic Geometry(string name, Transform parent, CelestialPanelShape shape)
        {
            var graphic = CreateRect(name, parent).gameObject.AddComponent<CelestialPanelGraphic>();
            graphic.Shape = shape; graphic.raycastTarget = false; return graphic;
        }
        private static Button Button(RectTransform root, Graphic shell)
        {
            Button button = root.gameObject.AddComponent<Button>(); button.targetGraphic = shell;
            button.transition = Selectable.Transition.ColorTint;
            ColorBlock colors = button.colors;
            colors.normalColor = colors.selectedColor = Color.white;
            colors.highlightedColor = new Color(1.12f, 1.12f, 1.16f);
            colors.pressedColor = new Color(.72f, .78f, .87f);
            colors.disabledColor = new Color(.51f, .56f, .64f); colors.fadeDuration = .1f;
            button.colors = colors; return button;
        }
        private static string Key(MapElement element) => element == MapElement.Grass ? "land" : element.ToString().ToLowerInvariant();
        private static Rect Visible(Sprite sprite)
        {
            if (Bounds.TryGetValue(sprite, out Rect rect)) return rect;
            string path = AssetDatabase.GetAssetPath(sprite);
            rect = string.IsNullOrEmpty(path) || !File.Exists(path) ? new Rect(0, 0, 1, 1) : FantasyUiStyle.VisibleRect(sprite);
            Bounds[sprite] = rect; return rect;
        }
    }
}
