using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class MonsterStageSizingTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";

        [Test] public void EveryEvolvingFamilyGetsLargerOnBothBattleSidesWithoutCameraCancellation()
        {
            var scene = EditorSceneManager.OpenPreviewScene(Root + "Scenes/Battle/Battle.unity");
            try
            {
                var layout = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<BattleStageLayout>(true)).Single();
                var canvas = layout.GetComponent<Canvas>(); canvas.renderMode = RenderMode.WorldSpace;
                var canvasRect = (RectTransform)canvas.transform;
                canvasRect.localScale = Vector3.one; canvasRect.localPosition = Vector3.zero;
                canvasRect.sizeDelta = new Vector2(1080, 1920);
                layout.GetComponent<PortraitFrame>().ApplyLayout();
                var policy = new SerializedObject(layout).FindProperty("_monsterSizing").objectReferenceValue as MonsterStageSizing;
                Assert.That(policy, Is.SameAs(MonsterStageSizing.Load()));
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/verdant-reach.asset");
                var images = layout.GetComponentsInChildren<Image>(true);
                var near = images.Single(image => image.name == "Player Back Art");
                var far = images.Single(image => image.name == "Enemy Front Art");
                var theme = CommerceUiTheme.Load();
                int families = 0;
                foreach (string guid in AssetDatabase.FindAssets("t:MonsterDefinition", new[] { Root + "Data/Adventure/Monsters" }))
                {
                    var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                    if (monster.Type == MonsterType.AncientGuardian || monster.LockedEvolutionStage > 0) continue;
                    float lastNear = 0, lastFar = 0;
                    Vector3 cameraScale = Vector3.zero;
                    for (int stage = 1; stage <= monster.EvolutionFront.Length; stage++)
                    {
                        int level = Enumerable.Range(1, 100).First(value => monster.GetEvolutionStage(value) == stage);
                        layout.Configure(map, monster, monster, level, level);
                        float nearSize = Size(near, theme), farSize = Size(far, theme);
                        Assert.That(nearSize, Is.GreaterThan(lastNear * 1.001f), monster.Id + " near stage " + stage);
                        Assert.That(farSize, Is.GreaterThan(lastFar * 1.001f), monster.Id + " far stage " + stage);
                        Assert.That(near.rectTransform.anchoredPosition, Is.EqualTo(layout.PlayerGround));
                        Assert.That(far.rectTransform.anchoredPosition, Is.EqualTo(layout.EnemyGround));
                        if (stage > 1) Assert.That(near.transform.parent.localScale, Is.EqualTo(cameraScale));
                        cameraScale = near.transform.parent.localScale;
                        lastNear = nearSize; lastFar = farSize;
                    }
                    families++;
                }
                Assert.That(families, Is.GreaterThanOrEqualTo(70));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        private static float Size(Image image, CommerceUiTheme theme)
        {
            Vector2 visible = Vector2.Scale(image.rectTransform.sizeDelta, theme.VisibleBounds(image.sprite).size);
            return Mathf.Max(visible.x, visible.y) * image.transform.parent.lossyScale.x;
        }

        [Test] public void SavedGuardianCoursesUseTheFinalFormAtItsAuthoredSize()
        {
            string[] worldIds = RealmAdventureCatalog.Load().Worlds.Where(map => !map.IsEndless).Select(map => map.Id).ToArray();
            Assert.That(worldIds, Has.Length.EqualTo(24));
            foreach (string worldId in worldIds)
            {
                string mapPath = Root + "Data/Adventure/Maps/" + worldId + ".asset";
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(mapPath);
                var scene = EditorSceneManager.OpenPreviewScene(Root + "Scenes/Platformer/" + map.DisplayName + ".unity");
                try
                {
                    map = AssetDatabase.LoadAssetAtPath<MapDefinition>(mapPath);
                    var guardian = map.Nodes.Single(node => node.Id == "guardian").TrainerMonster;
                    var point = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PlatformerStoryPoint>(true))
                        .Single(value => value.Matches(worldId, "guardian"));
                    var renderer = (SpriteRenderer)new SerializedObject(point).FindProperty("_tapArtwork").objectReferenceValue;
                    Assert.That(renderer, Is.Not.Null, worldId);
                    Assert.That(renderer.sprite, Is.SameAs(guardian.GetFrontForStage(3)), worldId);
                    var policy = MonsterStageSizing.Load();
                    Rect visible = policy.VisibleBounds(renderer.sprite, new Rect(0, 0, 1, 1));
                    Vector2 expected = policy.FitSpriteSize(renderer.sprite, visible, policy.WorldReferenceSize * policy.MaximumScale, MonsterSizeContext.World);
                    Assert.That(renderer.bounds.size.x, Is.EqualTo(expected.x).Within(.002f), worldId);
                    Assert.That(renderer.bounds.size.y, Is.EqualTo(expected.y).Within(.002f), worldId);
                }
                finally { EditorSceneManager.ClosePreviewScene(scene); }
            }
        }

        [Test] public void WorldSizingPreservesFeetUnderScaledParentsAndDoesNotAccumulate()
        {
            var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "Data/Adventure/Monsters/leafkit.asset");
            var parent = new GameObject("Scaled course socket");
            var child = new GameObject("Monster", typeof(SpriteRenderer));
            child.transform.SetParent(parent.transform, false);
            parent.transform.localScale = Vector3.one * 1.7f;
            child.transform.localPosition = new Vector3(2, 4, 0);
            var renderer = child.GetComponent<SpriteRenderer>(); renderer.sprite = monster.GetFrontForLevel(100);
            try
            {
                Rect rect = CommerceUiTheme.Load().VisibleBounds(renderer.sprite); Bounds bounds = renderer.sprite.bounds;
                Vector3 foot = new Vector3(bounds.min.x + bounds.size.x * rect.center.x, bounds.min.y + bounds.size.y * rect.yMin, 0);
                Vector3 original = child.transform.TransformPoint(foot);
                Assert.That(MonsterStageSizingAuthoring.FitWorld(renderer, new Vector2(2.5f, 2.5f)), Is.True);
                Assert.That(Vector3.Distance(original, child.transform.TransformPoint(foot)), Is.LessThan(.0001f));
                Assert.That(MonsterStageSizingAuthoring.FitWorld(renderer, new Vector2(2.5f, 2.5f)), Is.False);
            }
            finally { Object.DestroyImmediate(parent); }
        }
    }
}
