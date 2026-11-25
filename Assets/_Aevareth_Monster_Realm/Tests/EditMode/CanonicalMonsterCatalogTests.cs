using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class CanonicalMonsterCatalogTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";

        private static MonsterCanonicalSpriteAuthoring.Manifest Manifest() =>
            JsonUtility.FromJson<MonsterCanonicalSpriteAuthoring.Manifest>(File.ReadAllText(MonsterCanonicalSpriteAuthoring.ManifestPath));

        [Test] public void EveryProductionStageUsesOneCanonicalSpriteWithItsOriginalGuidAndLocalId()
        {
            var manifest = Manifest();
            Assert.That(manifest.families, Has.Length.EqualTo(80));
            int stages = 0;
            foreach (var family in manifest.families)
            {
                var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(family.definitionPath);
                Assert.That(monster, Is.Not.Null, family.id);
                Assert.That(AssetDatabase.AssetPathToGUID(family.definitionPath), Is.EqualTo(family.definitionGuid));
                Assert.That(monster.EvolutionFront, Has.Length.EqualTo(family.stageCount), family.id);
                Assert.That(monster.EvolutionBack, Has.Length.EqualTo(family.stageCount), family.id);
                Assert.That(monster.BattlePresentation, Has.Length.EqualTo(family.stageCount), family.id);
                Assert.That(monster.Back, Is.SameAs(monster.Front), family.id);
                foreach (var stage in family.stages)
                {
                    Sprite sprite = monster.EvolutionFront[stage.stage - 1];
                    Assert.That(sprite, Is.Not.Null, stage.spriteName);
                    Assert.That(monster.EvolutionBack[stage.stage - 1], Is.SameAs(sprite), stage.spriteName);
                    Assert.That(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(sprite, out string guid, out long localId), Is.True);
                    Assert.That(guid, Is.EqualTo(stage.front.guid), stage.spriteName);
                    Assert.That(localId, Is.EqualTo(stage.front.fileId), stage.spriteName);
                    Assert.That(sprite.rect.size, Is.EqualTo(new Vector2(768, 1024)), stage.spriteName);
                    var presentation = monster.BattlePresentation[stage.stage - 1];
                    Assert.That(presentation.IsValid, Is.True, stage.spriteName);
                    Assert.That(presentation.DefaultFacing, Is.EqualTo(MonsterFacing.Left), stage.spriteName);
                    stages++;
                }
            }
            Assert.That(stages, Is.EqualTo(400));
        }

        [Test] public void FourShippingAtlasesContainEachCanonicalStageExactlyOnce()
        {
            var manifest = Manifest();
            Assert.That(manifest.batches, Has.Length.EqualTo(4));
            foreach (var batch in manifest.batches)
            {
                var atlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(Root + "Art/Atlases/Monsters/" + batch.id + ".spriteatlas");
                Assert.That(atlas, Is.Not.Null, batch.id);
                var expected = batch.cells.Select(cell =>
                    AssetDatabase.LoadAssetAtPath<MonsterDefinition>(manifest.families.Single(family => family.id == cell.familyId).definitionPath)
                        .EvolutionFront[cell.stage - 1]).ToArray();
                var packed = atlas.GetPackables().OfType<Sprite>().ToArray();
                Assert.That(packed, Has.Length.EqualTo(100), batch.id);
                Assert.That(packed.Distinct().Count(), Is.EqualTo(100), batch.id);
                Assert.That(packed, Is.EquivalentTo(expected), batch.id);
                Assert.That(atlas.GetPlatformSettings("Android").format, Is.EqualTo(TextureImporterFormat.ASTC_4x4));
            }
        }

        [Test] public void SavedBattleBindsSharedRenderersAndFacesEveryFamilyTowardItsOpponent()
        {
            var scene = EditorSceneManager.OpenPreviewScene(Root + "Scenes/Battle/Battle.unity");
            try
            {
                var stage = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<BattleStageLayout>(true)).Single();
                var canvas = stage.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                ((RectTransform)canvas.transform).localScale = Vector3.one;
                ((RectTransform)canvas.transform).sizeDelta = new Vector2(1080, 1920);
                stage.GetComponent<PortraitFrame>().ApplyLayout();
                var fields = new SerializedObject(stage);
                var player = fields.FindProperty("_playerVisual").objectReferenceValue as BattleMonsterVisual;
                var enemy = fields.FindProperty("_enemyVisual").objectReferenceValue as BattleMonsterVisual;
                Assert.That(player, Is.Not.Null);
                Assert.That(enemy, Is.Not.Null);
                Assert.That(player.Renderer, Is.Not.Null);
                Assert.That(enemy.Renderer, Is.Not.Null);
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/verdant-reach.asset");
                foreach (var family in Manifest().families)
                {
                    var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(family.definitionPath);
                    stage.Configure(map, monster, monster, 100, 100);
                    player.Synchronize(); enemy.Synchronize();
                    Assert.That(player.Renderer.sprite, Is.SameAs(monster.GetCanonicalForLevel(100)), family.id);
                    Assert.That(enemy.Renderer.sprite, Is.SameAs(player.Renderer.sprite), family.id);
                    Assert.That(player.Renderer.flipX, Is.True, family.id);
                    Assert.That(enemy.Renderer.flipX, Is.False, family.id);
                    Assert.That(stage.PlayerGround.x, Is.LessThan(stage.EnemyGround.x));
                    Assert.That(stage.PlayerGround.y, Is.LessThan(stage.EnemyGround.y));
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
