using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class MonsterEnergyRenderingTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";

        [TestCase(1, 960)]
        [TestCase(100, 1200)]
        public void EveryItemAndSupportRendersInSavedPortraitBattleWithReadableSprites(int level, int height)
        {
            Assert.That(SystemInfo.graphicsDeviceType, Is.Not.EqualTo(GraphicsDeviceType.Null), "Rendering requires a graphics-enabled batch Editor.");
            var scene = EditorSceneManager.OpenPreviewScene(Root + "Scenes/Battle/Battle.unity");
            try
            {
                var screen = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<BattleScreen>(true)).Single();
                var data = new SerializedObject(screen);
                var player = (Image)data.FindProperty("_playerArt").objectReferenceValue;
                var enemy = (Image)data.FindProperty("_enemyArt").objectReferenceValue;
                var rig = (MonsterEnergyVfx)data.FindProperty("_playerItemEnergy").objectReferenceValue;
                Assert.That(rig, Is.Not.Null); Assert.That(data.FindProperty("_enemyItemEnergy").objectReferenceValue, Is.Not.Null);
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/verdant-reach.asset");
                var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "Data/Adventure/Monsters/leafkit.asset");
                screen.PreviewBattle(map, map.EncounterPool[0], monster, false, MonsterGrowth.ExperienceForLevel(level), level);
                var canvas = screen.GetComponent<Canvas>();
                canvas.worldCamera.scene = scene;
                var styles = rig.Catalog.Styles.Where(s => !s.Id.StartsWith("status-")).ToArray();
                Directory.CreateDirectory("Logs/MonsterEnergy/Previews");
                foreach (var style in styles)
                {
                    rig.Stop();
                    Color32[] baseline = Capture(canvas, screen.GetComponent<BattleStageLayout>(), null, null, null, height);
                    var target = style.Id.Contains("thornbind") || style.Id.Contains("weakening") ? enemy : player;
                    rig.Bind(target, style.Id, false);
                    Color32[] energy = Capture(canvas, screen.GetComponent<BattleStageLayout>(), rig, style,
                        "Logs/MonsterEnergy/Previews/" + style.Id + "-level" + level + "-" + height + ".jpg", height);
                    int changed = 0, magenta = 0;
                    for (int i = 0; i < energy.Length; i++)
                    {
                        var a = baseline[i]; var b = energy[i];
                        if (Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) > 12) changed++;
                        if (b.r > 240 && b.b > 240 && b.g < 12) magenta++;
                    }
                    Assert.That(changed, Is.InRange(16, energy.Length / 4), style.Id + " must visibly render around the monster without washing out the screen.");
                    Assert.That(magenta, Is.LessThan(4), style.Id + " shader error pixels");
                    Assert.That(ShaderUtil.ShaderHasError(rig.Rim.sharedMaterial.shader), Is.False, style.Id);
                    Assert.That(rig.Particles.particleCount, Is.LessThanOrEqualTo(28));
                }
                rig.Stop();
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        private static Color32[] Capture(Canvas canvas, BattleStageLayout layout, MonsterEnergyVfx rig,
            MonsterEnergyCatalog.Style style, string path, int height)
        {
            const int width = 540;
            var camera = canvas.worldCamera;
            var scaler = canvas.GetComponent<CanvasScaler>();
            bool enabled = scaler.enabled; float scale = canvas.scaleFactor;
            var priorTarget = camera.targetTexture; var priorActive = RenderTexture.active;
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var capture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            try
            {
                target.Create(); camera.targetTexture = target; camera.aspect = width / (float)height; scaler.enabled = false;
                canvas.scaleFactor = Mathf.Sqrt(width / scaler.referenceResolution.x * height / scaler.referenceResolution.y);
                Canvas.ForceUpdateCanvases(); canvas.GetComponent<PortraitFrame>()?.ApplyLayout();
                layout.RefreshItemDrawerLayout(); Canvas.ForceUpdateCanvases();
                if (rig != null)
                {
                    rig.SampleAge(style.Buildup + .01f, false, false);
                    rig.SampleAge(style.Buildup + .12f, false, false);
                }
                RenderPipeline.SubmitRenderRequest(camera, new RenderPipeline.StandardRequest { destination = target });
                RenderTexture.active = target; capture.ReadPixels(new Rect(0, 0, width, height), 0, 0); capture.Apply();
                if (path != null) File.WriteAllBytes(path, capture.EncodeToJPG(90));
                return capture.GetPixels32();
            }
            finally
            {
                camera.targetTexture = priorTarget; camera.ResetAspect(); RenderTexture.active = priorActive;
                scaler.enabled = enabled; canvas.scaleFactor = scale;
                Object.DestroyImmediate(capture); target.Release(); Object.DestroyImmediate(target);
            }
        }
    }
}
