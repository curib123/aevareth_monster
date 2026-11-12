using System.Collections.Generic;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    /// <summary>Every existing character portrait must be framed uniformly, inside the safe area, never stretched.</summary>
    public sealed class DialoguePortraitLayoutTests
    {
        private const string LayoutPath = "Assets/_Aevareth_Monster_Realm/Resources/Aevareth/UI/DialoguePortraitLayout.asset";
        private const string PrefabPath = "Assets/_Aevareth_Monster_Realm/Resources/Aevareth/UI/StoryDialogue.prefab";

        // safe width, available height above the panel, panel top (canvas units), scale
        private static readonly object[] Screens =
        {
            new object[] { 1080f, 1500f, 520f, 1f },   // 9:16 phone
            new object[] { 720f, 1000f, 380f, .67f },   // small phone
            new object[] { 540f, 760f, 300f, .5f },     // very narrow Android screen
            new object[] { 1080f, 1700f, 520f, 1f },    // tall 9:21 phone
            new object[] { 1536f, 1350f, 520f, 1.1f },  // tablet portrait
        };

        private static DialoguePortraitLayout Layout() => AssetDatabase.LoadAssetAtPath<DialoguePortraitLayout>(LayoutPath);

        [Test]
        public void EveryExistingPortraitHasAMeasuredEntry()
        {
            var layout = Layout();
            Assert.That(layout, Is.Not.Null, "Run Tools/Aevareth/Story/Measure Dialogue Portraits in a clean batch Editor.");
            var missing = DialoguePortraitAuthoring.CollectPortraits().Where(s => !layout.TryGetEntry(s, out _)).Select(s => s.name).ToList();
            Assert.That(missing, Is.Empty, "Portraits without a measured frame: " + string.Join(", ", missing));
        }

        [Test, TestCaseSource(nameof(Screens))]
        public void EveryPortraitFitsUniformlyInsideTheSafeAreaWithSideMargins(float safeWidth, float availableHeight, float panelTop, float scale)
        {
            var layout = Layout();
            Assert.That(layout.Entries.Length, Is.GreaterThan(30));
            foreach (var entry in layout.Entries)
            {
                layout.Fit(entry.Sprite, scale, safeWidth, availableHeight, panelTop, out var size, out var position);
                Vector2 pixels = entry.Sprite.rect.size;
                Assert.That(size.x / size.y, Is.EqualTo(pixels.x / pixels.y).Within(.005f), entry.Sprite.name + " must not be stretched.");
                float halfVisible = entry.Visible.width * size.x * .5f;
                Assert.That(halfVisible, Is.LessThanOrEqualTo(safeWidth * .5f - layout.SideMargin * scale + .5f),
                    entry.Sprite.name + " needs comfortable side margins.");
                float top = position.y + (entry.Visible.yMax) * size.y;
                float bottom = position.y + entry.Visible.yMin * size.y;
                Assert.That(top, Is.LessThanOrEqualTo(panelTop + availableHeight + .5f), entry.Sprite.name + " must stay on screen.");
                Assert.That(bottom, Is.EqualTo(panelTop - 4f * scale).Within(.5f), entry.Sprite.name + " rests on the dialogue panel.");
                float visibleCenter = position.x + (entry.Visible.center.x - .5f) * size.x;
                Assert.That(visibleCenter, Is.EqualTo(0f).Within(.5f), entry.Sprite.name + " is centred on what can be seen.");
            }
        }

        [Test]
        public void ArtworkWithTransparentPaddingIsScaledFromItsVisibleBounds()
        {
            var layout = Layout();
            var lira = layout.Entries.Single(e => e.Sprite != null && e.Sprite.name == "guide-lira");
            Assert.That(lira.Visible.yMax - lira.Visible.yMin, Is.LessThan(.99f), "Lira's transparent top margin is recorded.");
            layout.Fit(lira.Sprite, 1f, 1080f, 1500f, 520f, out var size, out _);
            float visibleHeight = lira.Visible.height * size.y;
            Assert.That(visibleHeight, Is.LessThanOrEqualTo(layout.MaxSize.y + .5f));
            Assert.That(visibleHeight, Is.GreaterThan(layout.MaxSize.y * .6f), "The visible art, not the padding, fills the slot.");
        }

        [Test]
        public void VillagersNoLongerBorrowThePlayableCharactersIllustrations()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:MapDefinition", new[] { "Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps" }))
            {
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                foreach (var node in map.Nodes.Where(n => n != null && n.Portrait != null))
                    Assert.That(AssetDatabase.GetAssetPath(node.Portrait), Does.Not.Contain("/Art/UI/Selection/"),
                        map.Id + "/" + node.Id + " (" + node.Speaker + ") must not show a playable character's art.");
            }
            var catalog = AssetDatabase.LoadAssetAtPath<StoryDialogueCatalog>("Assets/_Aevareth_Monster_Realm/Resources/Aevareth/UI/StoryDialogueCatalog.asset");
            foreach (var conversation in catalog.Conversations)
                foreach (var line in conversation.Lines.Where(l => l != null && l.Portrait != null))
                    Assert.That(AssetDatabase.GetAssetPath(line.Portrait), Does.Not.Contain("/Art/UI/Selection/"), conversation.Key);
        }

        [Test]
        public void SavedDialoguePrefabCarriesTheSharedLayout()
        {
            var contents = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var view = contents.GetComponentInChildren<StoryDialogueView>(true);
                var layoutField = new SerializedObject(view).FindProperty("_portraitLayout");
                Assert.That(layoutField.objectReferenceValue, Is.SameAs(Layout()));
            }
            finally { PrefabUtility.UnloadPrefabContents(contents); }
        }
    }
}
