using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    // Temporary measurement; not committed.
    public sealed class ScratchDepthMeasure
    {
        const string Root = "Assets/_Aevareth_Monster_Realm/";
        static readonly Vector2 BaseNear = new Vector2(428.5714f, 420.7792f) * 3f, BaseFar = new Vector2(291.4286f, 296.1039f) * 3f;

        [Test] public void Report()
        {
            var flags = BindingFlags.NonPublic | BindingFlags.Static;
            var visible = typeof(ReferenceBattleHudTests).GetMethod("VisibleBounds", flags);
            var prepare = typeof(ReferenceBattleHudTests).GetMethod("PreparePreviewCanvas", flags);
            var candidates = new (string Label, Vector2 Player, Vector2 Enemy, float Near, float Far)[]
            {
                ("old", new Vector2(.27f, .15f), new Vector2(.81f, .43f), 1f, 1f),
                ("e72.66", new Vector2(.33f, .10f), new Vector2(.72f, .66f), 1.1f, .75f),
                ("e75.62", new Vector2(.33f, .10f), new Vector2(.75f, .62f), 1.1f, .75f),
                ("e76.64", new Vector2(.33f, .10f), new Vector2(.76f, .64f), 1.1f, .75f),
                ("e78.60", new Vector2(.33f, .10f), new Vector2(.78f, .60f), 1.1f, .75f),
                ("e78.56", new Vector2(.33f, .10f), new Vector2(.78f, .56f), 1.1f, .75f),
                ("e80.58", new Vector2(.33f, .10f), new Vector2(.80f, .58f), 1.1f, .75f),
                ("e76.64f8", new Vector2(.33f, .10f), new Vector2(.76f, .64f), 1.1f, .8f),
            };
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/verdant-reach.asset");
            var leafkit = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "Data/Adventure/Monsters/leafkit.asset");
            float[,] oldNear = new float[2, 2];
            foreach (var candidate in candidates)
            {
                string line = candidate.Label;
                for (int h = 0; h < 2; h++)
                {
                    float height = h == 0 ? 1920f : 2400f;
                    var scene = EditorSceneManager.OpenPreviewScene(Root + "Scenes/Battle/Battle.unity");
                    try
                    {
                        var stage = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<BattleStageLayout>(true)).Single();
                        prepare.Invoke(null, new object[] { stage, 1080f, height });
                        var content = (RectTransform)stage.transform.Find("Portrait Content");
                        content.sizeDelta = new Vector2(1080f, height);
                        var data = new SerializedObject(stage);
                        data.FindProperty("_referencePlayerContact").vector2Value = candidate.Player;
                        data.FindProperty("_referenceEnemyContact").vector2Value = candidate.Enemy;
                        data.FindProperty("_nearCompanionSize").vector2Value = BaseNear * candidate.Near;
                        data.FindProperty("_farCompanionSize").vector2Value = BaseFar * candidate.Far;
                        data.FindProperty("_waterFarCompanionSize").vector2Value = BaseFar * candidate.Far;
                        data.ApplyModifiedPropertiesWithoutUndo();
                        var images = content.GetComponentsInChildren<Image>(true);
                        var near = images.Single(i => i.name == "Player Back Art");
                        var far = images.Single(i => i.name == "Enemy Front Art");
                        for (int s = 0; s < 2; s++)
                        {
                            int level = s == 0 ? 1 : 100;
                            stage.Configure(map, leafkit, leafkit, level, level);
                            Canvas.ForceUpdateCanvases();
                            Rect n = (Rect)visible.Invoke(null, new object[] { stage, content, near });
                            Rect f = (Rect)visible.Invoke(null, new object[] { stage, content, far });
                            float ne = Mathf.Max(n.width, n.height), fe = Mathf.Max(f.width, f.height);
                            if (candidate.Label == "old") oldNear[h, s] = ne;
                            line += $" | h{height} s{(s == 0 ? 1 : 5)} ratio {ne / fe:F2} nearVsOld {ne / oldNear[h, s]:F2} farTop {f.yMax:F0} nearLeft {n.xMin:F0}";
                        }
                    }
                    finally { EditorSceneManager.ClosePreviewScene(scene); }
                }
                TestContext.WriteLine(line);
            }
        }
    }
}
