using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class MonsterPresentationBoundsTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private List<ExpandedFormOwner> _expandedFormOwners;

        [OneTimeTearDown]
        public void ReleaseExpandedFormBindings() => _expandedFormOwners = null;

        [Test] public void AdditiveBoundsMergePreservesOtherFieldsAndRejectsChangedEntries()
        {
            const string before = "--- !u!114 &7\nMonoBehaviour:\n  m_Name: Original\n  _sprites:\n  - first\n  _visibleRects:\n  - firstRect\n  m_Enabled: 1\n";
            const string authored = "--- !u!114 &7\nMonoBehaviour:\n  m_Name: Changed\n  _sprites:\n  - first\n  - second\n  _visibleRects:\n  - firstRect\n  - secondRect\n  m_Enabled: 0\n";
            var merge = typeof(MonsterPresentationBoundsBuilder).GetMethod("MergeAuthoredBounds", BindingFlags.Static | BindingFlags.NonPublic);
            var original = System.Text.Encoding.UTF8.GetBytes(before);
            var result = (byte[])merge.Invoke(null, new object[] { original, System.Text.Encoding.UTF8.GetBytes(authored) });
            Assert.That(System.Text.Encoding.UTF8.GetString(result), Is.EqualTo(before.Replace("  - first\n", "  - first\n  - second\n")
                .Replace("  - firstRect\n", "  - firstRect\n  - secondRect\n")));
            var error = Assert.Throws<TargetInvocationException>(() => merge.Invoke(null, new object[] {
                original, System.Text.Encoding.UTF8.GetBytes(authored.Replace("  - first\n", "  - altered\n")) }));
            Assert.That(error.InnerException, Is.TypeOf<System.InvalidOperationException>());
            var invalid = Assert.Throws<TargetInvocationException>(() => merge.Invoke(null,
                new object[] { new byte[] { 0xff }, System.Text.Encoding.UTF8.GetBytes(authored) }));
            Assert.That(invalid.InnerException, Is.TypeOf<System.Text.DecoderFallbackException>());
        }

        [Test] public void FramingAuthoringRejectsProductionAssetsAsEvidenceOutput()
        {
            var setup = EditorSceneManager.GetSceneManagerSetup();
            string previous = System.Environment.GetEnvironmentVariable("AEVARETH_MONSTER_FRAMING_OUTPUT");
            try
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                System.Environment.SetEnvironmentVariable("AEVARETH_MONSTER_FRAMING_OUTPUT", "C:/Users/studi/aevareth_monster/Assets");
                var guard = typeof(MonsterPresentationBoundsBuilder).GetMethod("Guard", BindingFlags.Static | BindingFlags.NonPublic);
                var error = Assert.Throws<TargetInvocationException>(() => guard.Invoke(null, null));
                Assert.That(error.InnerException, Is.TypeOf<System.InvalidOperationException>());
                Assert.That(error.InnerException.Message, Does.Contain("outside Assets"));
            }
            finally
            {
                System.Environment.SetEnvironmentVariable("AEVARETH_MONSTER_FRAMING_OUTPUT", previous);
                if (setup.Any(s => s.isActive && s.isLoaded && !string.IsNullOrEmpty(s.path))) EditorSceneManager.RestoreSceneManagerSetup(setup);
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }

        [Test] public void AuthoredSilhouetteBoundsMatchTheCurrentMonsterArtwork()
        {
            var sprite = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "Data/Adventure/Monsters/leafkit.asset").Front;
            Rect expected = MonsterSourcePixels.VisibleRect(sprite);
            Equal(CommerceUiTheme.Load().VisibleBounds(sprite), expected, "Shared commerce/training theme");
            int owners = 0;
            foreach (string path in new[] { "Home/Home", "World Map/World Map", "Battle/Battle", "Starter Selection/Starter Selection" })
            {
                var scene = EditorSceneManager.OpenPreviewScene(Root + "Scenes/" + path + ".unity");
                try
                {
                    foreach (var owner in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MonoBehaviour>(true)))
                        owners += Check(owner, Reference(), expected, path);
                }
                finally { EditorSceneManager.ClosePreviewScene(scene); }
            }
            foreach (string name in new[] { "AevarethCelestialMonsterCard", "AevarethGildedMonsterCard" })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Prefabs/UI/Components/" + name + ".prefab");
                foreach (var owner in prefab.GetComponentsInChildren<MonoBehaviour>(true)) owners += Check(owner, Reference(), expected, name);
            }
            Assert.That(owners, Is.GreaterThan(4), "Check the actual field, battle, Home, cards and codex bindings.");
        }

        [TestCase("toxitoad", 2, false)]
        [TestCase("pyrekit", 3, false)]
        [TestCase("glimbug", 1, false)]
        [TestCase("stormkid", 4, true)]
        [TestCase("coilfin", 5, false)]
        [TestCase("coilfin", 5, true)]
        [TestCase("mosshellet", 4, false)]
        [TestCase("mosshellet", 5, true)]
        public void RetainedSpriteCropContainsTheCurrentVisibleArtwork(string id, int stage, bool back)
        {
            var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "Data/Adventure/Monsters/" + id + ".asset");
            Assert.That(monster.EvolutionFront.Length, Is.GreaterThanOrEqualTo(stage), id + " configured front stages");
            Assert.That(monster.EvolutionBack.Length, Is.GreaterThanOrEqualTo(stage), id + " configured back stages");
            var sprite = (back ? monster.EvolutionBack : monster.EvolutionFront)[stage - 1];
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                Assert.That(texture.LoadImage(System.IO.File.ReadAllBytes(AssetDatabase.GetAssetPath(sprite)), false), Is.True);
                var pixels = texture.GetPixels32(); int left = texture.width, bottom = texture.height, right = -1, top = -1;
                for (int y = 0; y < texture.height; y++)
                    for (int x = 0; x < texture.width; x++)
                    {
                        if (pixels[y * texture.width + x].a < 32) continue;
                        left = Mathf.Min(left, x); bottom = Mathf.Min(bottom, y); right = Mathf.Max(right, x); top = Mathf.Max(top, y);
                    }
                Rect crop = MonsterSourcePixels.SourceRect(sprite, texture);
                Assert.That(right, Is.GreaterThanOrEqualTo(left), id + " nonempty source silhouette");
                Assert.That(crop.xMin, Is.LessThanOrEqualTo(left + 2), id + " left edge");
                Assert.That(crop.yMin, Is.LessThanOrEqualTo(bottom + 2), id + " feet");
                Assert.That(crop.xMax, Is.GreaterThanOrEqualTo(right - 1), id + " right edge");
                Assert.That(crop.yMax, Is.GreaterThanOrEqualTo(top - 1), id + " top edge");
            }
            finally { Object.DestroyImmediate(texture); }
        }

        private static Sprite Reference() => AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "Data/Adventure/Monsters/leafkit.asset").Front;

        [TestCase("coilfin", 5)]
        [TestCase("mosshellet", 4)]
        [TestCase("mosshellet", 5)]
        public void RestoredStagesHaveSavedBoundsInSharedPresentations(string id, int stage)
        {
            var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "Data/Adventure/Monsters/" + id + ".asset");
            var sprite = monster.EvolutionFront[stage - 1];
            Rect expected = MonsterSourcePixels.VisibleRect(sprite);
            Equal(CommerceUiTheme.Load().VisibleBounds(sprite), expected, id + " commerce");
            int owners = 0;
            foreach (string path in new[] { "Home/Home", "World Map/World Map", "Battle/Battle", "Starter Selection/Starter Selection" })
            {
                var scene = EditorSceneManager.OpenPreviewScene(Root + "Scenes/" + path + ".unity");
                try
                {
                    foreach (var owner in scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MonoBehaviour>(true)))
                        owners += Check(owner, sprite, expected, path);
                }
                finally { EditorSceneManager.ClosePreviewScene(scene); }
            }
            foreach (string name in new[] { "AevarethCelestialMonsterCard", "AevarethGildedMonsterCard" })
                foreach (var owner in AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Prefabs/UI/Components/" + name + ".prefab").GetComponentsInChildren<MonoBehaviour>(true))
                    owners += Check(owner, sprite, expected, name);
            Assert.That(owners, Is.GreaterThan(4));
        }

        [TestCase("mosswhisp", 1)]
        [TestCase("aurapaca", 3)]
        [TestCase("somnibun", 5)]
        [TestCase("zephyrlynx", 5)]
        [TestCase("barkskip", 3)]
        [TestCase("leafkit", 2)]
        [TestCase("tuskroot", 2)]
        [TestCase("mosshellet", 3)]
        [TestCase("bramblekin", 1)]
        [TestCase("shalecrest", 1)]
        [TestCase("siltwhisk", 2)]
        [TestCase("dunelarva", 3)]
        [TestCase("relicub", 2)]
        [TestCase("dawnfen", 3)]
        [TestCase("glasswing", 1)]
        [TestCase("sharddrake", 2)]
        [TestCase("prismotter", 3)]
        [TestCase("gleamgecko", 2)]
        [TestCase("coilglass", 3)]
        [TestCase("barkhart", 1)]
        [TestCase("boughowl", 2)]
        [TestCase("grovetort", 3)]
        [TestCase("mossleap", 2)]
        [TestCase("cedarhare", 3)]
        [TestCase("sapphirlynx", 1)]
        [TestCase("geodepaw", 2)]
        [TestCase("facetwing", 3)]
        [TestCase("quartzdrake", 2)]
        [TestCase("opalume", 3)]
        [TestCase("circuitbun", 1)]
        [TestCase("voltsable", 2)]
        [TestCase("neonraptor", 3)]
        [TestCase("pulsefin", 2)]
        [TestCase("bytebell", 3)]
        [TestCase("garnetdrake", 1)]
        [TestCase("cloudcoil", 2)]
        [TestCase("verdantwing", 3)]
        [TestCase("jadeplate", 2)]
        [TestCase("veildrake", 3)]
        [TestCase("petalpixie", 1)]
        [TestCase("auroracorn", 2)]
        [TestCase("halogryph", 3)]
        [TestCase("blossomvixen", 1)]
        [TestCase("bloomhart", 2)]
        [TestCase("cogwyrm", 1)]
        [TestCase("bronzetalon", 2)]
        [TestCase("hammerclad", 3)]
        [TestCase("rivetsnout", 1)]
        [TestCase("anviljack", 2)]
        [TestCase("rimeflare", 1)]
        [TestCase("frostmane", 2)]
        [TestCase("torchfrost", 3)]
        [TestCase("rimecoil", 1)]
        [TestCase("snowbrand", 2)]
        [TestCase("prismwyrm", 1)]
        [TestCase("shrineback", 2)]
        [TestCase("coralaria", 3)]
        [TestCase("tidepelt", 1)]
        [TestCase("finflare", 2)]
        [TestCase("inkspire", 3)]
        [TestCase("thunderbough", 1)]
        [TestCase("voltgrove", 2)]
        [TestCase("sparkbloom", 3)]
        [TestCase("flashplume", 1)]
        [TestCase("rootshock", 2)]
        [TestCase("dualtalon", 1)]
        [TestCase("equinohart", 2)]
        [TestCase("steamwhisk", 3)]
        [TestCase("duodawn", 1)]
        [TestCase("tidegem", 2)]
        [TestCase("prismwyrm", 4)]
        [TestCase("psionhart", 1)]
        [TestCase("nexusfennec", 2)]
        [TestCase("mindstone", 3)]
        [TestCase("prismcrest", 1)]
        [TestCase("thoughtcoil", 2)]
        [TestCase("eclipsedrake", 1)]
        [TestCase("umbrahale", 2)]
        [TestCase("duskphinx", 3)]
        [TestCase("novarook", 1)]
        [TestCase("mooncoil", 2)]
        public void ExpandedFormsHaveSavedBoundsInTheirPresentationOwners(string id, int stage)
        {
            var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "Data/Adventure/Monsters/" + id + ".asset");
            var front = monster.EvolutionFront[stage - 1];
            var back = monster.EvolutionBack[stage - 1];
            Rect frontRect = MonsterSourcePixels.VisibleRect(front);
            Rect backRect = MonsterSourcePixels.VisibleRect(back);
            Equal(CommerceUiTheme.Load().VisibleBounds(front), frontRect, id + " commerce front");
            Equal(CommerceUiTheme.Load().VisibleBounds(back), backRect, id + " commerce back");

            _expandedFormOwners ??= ReadExpandedFormOwners();
            foreach (var owner in _expandedFormOwners)
            {
                owner.Check(front, frontRect);
                if (owner.NeedsBack) owner.Check(back, backRect);
            }
        }

        private static List<ExpandedFormOwner> ReadExpandedFormOwners()
        {
            // Keep only serialized values and persistent sprite references after each preview scene closes.
            var result = new List<ExpandedFormOwner>();
            Sprite reference = Reference();
            foreach (string path in new[] { "Home/Home", "World Map/World Map", "Battle/Battle" })
            {
                var scene = EditorSceneManager.OpenPreviewScene(Root + "Scenes/" + path + ".unity");
                try
                {
                    var owners = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MonoBehaviour>(true)).ToArray();
                    foreach (var owner in owners.Where(o => o is MonsterCodexView || o is HomeHubScreen || o is BattleStageLayout))
                        result.Add(new ExpandedFormOwner(owner, path, reference, needsBack: true));
                    foreach (var owner in owners.OfType<MonsterCardPanel>())
                        result.Add(new ExpandedFormOwner(owner, path, reference, needsBack: owner.GetComponent<MonsterRestCard>() != null));
                }
                finally { EditorSceneManager.ClosePreviewScene(scene); }
            }
            foreach (string name in new[] { "AevarethCelestialMonsterCard", "AevarethGildedMonsterCard" })
            {
                var panel = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Prefabs/UI/Components/" + name + ".prefab").GetComponent<MonsterCardPanel>();
                result.Add(new ExpandedFormOwner(panel, name, reference, needsBack: true));
            }
            return result;
        }

        private sealed class ExpandedFormOwner
        {
            private readonly string _context;
            private readonly int _spriteCount;
            private readonly int _rectCount;
            private readonly bool _hasReference;
            private readonly Dictionary<Sprite, Rect> _bounds;

            public bool NeedsBack { get; }

            public ExpandedFormOwner(MonoBehaviour owner, string context, Sprite reference, bool needsBack)
            {
                _context = owner == null ? context : context + "/" + owner.name;
                NeedsBack = needsBack;
                if (owner == null) return;
                using var fields = new SerializedObject(owner);
                var rects = fields.FindProperty("_visibleRects");
                var sprites = fields.FindProperty("_sprites") ?? fields.FindProperty("_groundSprites");
                if (rects == null || sprites == null) return;
                _spriteCount = sprites.arraySize;
                _rectCount = rects.arraySize;
                _bounds = new Dictionary<Sprite, Rect>();
                if (_spriteCount != _rectCount) return;
                for (int i = 0; i < _spriteCount; i++)
                {
                    var sprite = sprites.GetArrayElementAtIndex(i).objectReferenceValue as Sprite;
                    if (sprite == null || _bounds.ContainsKey(sprite)) continue;
                    _bounds.Add(sprite, rects.GetArrayElementAtIndex(i).rectValue);
                }
                _hasReference = reference != null && _bounds.ContainsKey(reference);
            }

            public void Check(Sprite sprite, Rect expected)
            {
                Assert.That(_bounds, Is.Not.Null, _context + " has serialized sprite and bounds tables");
                Assert.That(_rectCount, Is.EqualTo(_spriteCount), _context);
                Assert.That(_hasReference, Is.True, _context + " contains the shared reference artwork");
                Assert.That(_bounds.TryGetValue(sprite, out Rect actual), Is.True, _context + " is missing configured artwork " + sprite.name);
                Equal(actual, expected, _context);
            }
        }

        private static int Check(MonoBehaviour owner, Sprite sprite, Rect expected, string context)
        {
            if (owner == null) return 0;
            var fields = new SerializedObject(owner);
            var rects = fields.FindProperty("_visibleRects");
            var sprites = fields.FindProperty("_sprites") ?? fields.FindProperty("_groundSprites");
            if (rects == null || sprites == null) return 0;
            Assert.That(rects.arraySize, Is.EqualTo(sprites.arraySize), context);
            if (!Enumerable.Range(0, sprites.arraySize).Any(i => sprites.GetArrayElementAtIndex(i).objectReferenceValue == Reference())) return 0;
            for (int i = 0; i < sprites.arraySize; i++)
                if (sprites.GetArrayElementAtIndex(i).objectReferenceValue == sprite)
                { Equal(rects.GetArrayElementAtIndex(i).rectValue, expected, context + "/" + owner.name); return 1; }
            Assert.Fail(context + "/" + owner.name + " is missing configured artwork " + sprite.name);
            return 0;
        }

        private static void Equal(Rect actual, Rect expected, string context)
        {
            Assert.That(actual.x, Is.EqualTo(expected.x).Within(.002f), context + " left");
            Assert.That(actual.y, Is.EqualTo(expected.y).Within(.002f), context + " feet");
            Assert.That(actual.width, Is.EqualTo(expected.width).Within(.002f), context + " width");
            Assert.That(actual.height, Is.EqualTo(expected.height).Within(.002f), context + " height");
        }
    }

    internal static class MonsterSourcePixels
    {
        internal static Rect SourceRect(Sprite sprite, Texture2D source)
        {
            var importer = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(sprite)) as TextureImporter;
            Assert.That(importer, Is.Not.Null, "Monster artwork needs its original texture importer.");
            Rect rect;
            if (importer.spriteImportMode == SpriteImportMode.Single)
                rect = new Rect(0, 0, source.width, source.height);
            else
            {
                Assert.That(importer.spriteImportMode, Is.EqualTo(SpriteImportMode.Multiple));
                var factories = new SpriteDataProviderFactories(); factories.Init();
                var provider = factories.GetSpriteEditorDataProviderFromObject(importer);
                provider.InitSpriteEditorDataProvider();
                var matches = provider.GetSpriteRects().Where(candidate => candidate.name == sprite.name).ToArray();
                Assert.That(matches, Has.Length.EqualTo(1), "Resolve the native source slice independently of its packed atlas.");
                rect = matches[0].rect;
            }
            Assert.That(rect.width, Is.GreaterThan(0));
            Assert.That(rect.height, Is.GreaterThan(0));
            Assert.That(rect.xMin, Is.GreaterThanOrEqualTo(0));
            Assert.That(rect.yMin, Is.GreaterThanOrEqualTo(0));
            Assert.That(rect.xMax, Is.LessThanOrEqualTo(source.width));
            Assert.That(rect.yMax, Is.LessThanOrEqualTo(source.height));
            return rect;
        }

        internal static Rect VisibleRect(Sprite sprite)
        {
            var source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                Assert.That(source.LoadImage(System.IO.File.ReadAllBytes(AssetDatabase.GetAssetPath(sprite)), false), Is.True);
                Rect rect = SourceRect(sprite, source);
                Color32[] pixels = source.GetPixels32();
                int left = (int)rect.xMax, bottom = (int)rect.yMax, right = -1, top = -1;
                for (int y = (int)rect.yMin; y < (int)rect.yMax; y++)
                    for (int x = (int)rect.xMin; x < (int)rect.xMax; x++)
                    {
                        if (pixels[y * source.width + x].a < 32) continue;
                        left = Mathf.Min(left, x); bottom = Mathf.Min(bottom, y);
                        right = Mathf.Max(right, x); top = Mathf.Max(top, y);
                    }
                Assert.That(right, Is.GreaterThanOrEqualTo(left), "Monster source slice must contain visible artwork.");
                return Rect.MinMaxRect((left - rect.x) / rect.width, (bottom - rect.y) / rect.height,
                    (right + 1 - rect.x) / rect.width, (top + 1 - rect.y) / rect.height);
            }
            finally { Object.DestroyImmediate(source); }
        }
    }
}
