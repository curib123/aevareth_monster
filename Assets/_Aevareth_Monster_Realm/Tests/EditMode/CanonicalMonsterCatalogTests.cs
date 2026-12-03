using System;
using System.Collections.Generic;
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

        [Serializable] private sealed class NameCatalog { public NamedFamily[] monsters, compatibilityNames; }
        [Serializable] private sealed class NamedFamily { public string id, name; public NamedForm[] stages; }
        [Serializable] private sealed class NamedForm { public int stage; public string name; }

        [Test] public void EveryMonsterAndRetainedFormHasOneUniqueAuthoredName()
        {
            var names = JsonUtility.FromJson<NameCatalog>(File.ReadAllText(Root + "Art/Monsters/manifest.json"));
            var definitions = AssetDatabase.FindAssets("t:MonsterDefinition", new[] { Root + "Data/Adventure/Monsters" })
                .Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<MonsterDefinition>)
                .ToDictionary(monster => monster.Id);
            Assert.That(names.monsters.Concat(names.compatibilityNames).Select(family => family.id),
                Is.EquivalentTo(definitions.Keys));
            var assigned = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var family in names.monsters)
            {
                var monster = definitions[family.id];
                Assert.That(monster.DisplayName, Is.EqualTo(family.name));
                Assert.That(monster.DisplayName, Is.EqualTo(monster.GetFormName(1)));
                Assert.That(monster.EvolutionNames, Has.Length.EqualTo(monster.EvolutionFront.Length));
                Assert.That(monster.EvolutionNames, Is.EqualTo(family.stages.Select(form => form.name)));
                foreach (var form in family.stages)
                {
                    Assert.That(monster.GetFormName(form.stage), Is.EqualTo(form.name));
                    CheckUnique(form.name);
                }
            }
            foreach (var family in names.compatibilityNames)
            {
                Assert.That(definitions[family.id].IsRemovedFromRoster, Is.True, family.id);
                Assert.That(definitions[family.id].GetFormName(1), Is.EqualTo(family.name));
                CheckUnique(family.name);
            }

            void CheckUnique(string name)
            {
                Assert.That(name, Does.Match("^[A-Za-z]+$"), "Each form has one alphabetic display name.");
                Assert.That(assigned.Add(name), Is.True, name);
            }
        }

        [Test] public void PublishedDivineFamiliesHaveThreeCanonicalFormsAndUseGatedHabitats()
        {
            var production = ElementalWorldContent.ReadProductionMonsters().ToDictionary(family => family.id);
            var divine = AssetDatabase.FindAssets("t:MonsterDefinition", new[] { Root + "Data/Adventure/Monsters" })
                .Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<MonsterDefinition>)
                .Where(monster => monster.Kind == MonsterKind.Divine).ToArray();
            Assert.That(divine, Has.Length.EqualTo(52));
            Assert.That(divine.Select(monster => monster.Id), Is.Unique);

            var sizing = MonsterStageSizing.Load();
            Assert.That(sizing, Is.Not.Null);
            var maps = RealmAdventureCatalog.Load().Worlds;
            var commerce = CommerceCatalog.Load();
            var session = new WorldSession();
            var sprites = new System.Collections.Generic.HashSet<Sprite>();
            foreach (var monster in divine)
            {
                Assert.That(monster.IsRetired, Is.False, monster.Id);
                Assert.That(session.MonsterPurchaseError(commerce, monster, "leafkit", maps),
                    Is.EqualTo("This companion is unavailable."), monster.Id);
                Assert.That(production.TryGetValue(monster.Id, out var family), Is.True, monster.Id);
                Assert.That(family.kind, Is.EqualTo(MonsterKind.Divine), monster.Id);
                Assert.That(family.finalStage, Is.EqualTo(3), monster.Id);
                Assert.That(monster.EvolutionFront, Has.Length.EqualTo(3), monster.Id);
                Assert.That(monster.EvolutionBack, Is.EqualTo(monster.EvolutionFront), monster.Id);
                Assert.That(monster.Front, Is.SameAs(monster.EvolutionFront[0]), monster.Id);
                Assert.That(monster.Back, Is.SameAs(monster.Front), monster.Id);
                Assert.That(monster.BattlePresentation, Has.Length.EqualTo(3), monster.Id);
                for (int stage = 1; stage <= 3; stage++)
                {
                    var sprite = monster.EvolutionFront[stage - 1];
                    string path = Root + $"Art/Monsters/{monster.Id}/stage_{stage}/front.png";
                    Assert.That(sprite, Is.Not.Null, path);
                    Assert.That(AssetDatabase.GetAssetPath(sprite), Is.EqualTo(path));
                    Assert.That(sprites.Add(sprite), Is.True, path);
                    var android = ((TextureImporter)AssetImporter.GetAtPath(path)).GetPlatformTextureSettings("Android");
                    Assert.That(android.overridden && android.maxTextureSize <= 1024, Is.True, path);
                    Assert.That(android.format, Is.EqualTo(TextureImporterFormat.ETC2_RGBA8), path);
                    Assert.That(monster.BattlePresentation[stage - 1].IsValid, Is.True, path);
                    Assert.That(sizing.TryGetForm(sprite, out var form), Is.True, path);
                    Assert.That(form.Monster, Is.SameAs(monster), path);
                    Assert.That(form.Stage, Is.EqualTo(stage), path);
                }
            }

            foreach (var map in maps)
            {
                Assert.That(map.EncounterPool.All(monster => monster.Kind == MonsterKind.Wild), Is.True, map.Id);
                foreach (var node in map.Nodes.Where(node => node.Trigger == NodeTrigger.Wild))
                {
                    string location = map.Id + "/" + node.Id;
                    bool divineHabitat = node.FixedMonster?.Kind == MonsterKind.Divine ||
                        node.WildPool.Any(monster => monster.Kind == MonsterKind.Divine);
                    if (divineHabitat)
                    {
                        Assert.That(node.RequiresCapture, Is.True, location);
                        if (!node.PostgameGameplay && !node.EndlessGameplay)
                            Assert.That(node.StandaloneGameplay && node.GameplayRequirements?.All.Any(requirement =>
                                requirement.Kind == ScenarioConditionKind.DefeatedEncounter && requirement.Key == map.GuardianChallengeNodeId) == true,
                                Is.True, location + " must require the local Guardian before appearing in the campaign.");
                    }
                    var expectedKind = divineHabitat ? MonsterKind.Divine : MonsterKind.Wild;
                    Assert.That(node.WildPool.All(monster => monster.Kind == expectedKind && !monster.IsRetired), Is.True,
                        location);
                    if (node.FixedMonster != null)
                        Assert.That(node.FixedMonster.Kind, Is.EqualTo(expectedKind), location);
                }
            }
        }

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
                if (monster.IsRemovedFromRoster) continue;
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
            Assert.That(stages, Is.EqualTo(300));
        }

        [Test] public void ShippingAtlasesContainEachRemainingCanonicalStageExactlyOnce()
        {
            var remaining = ElementalWorldContent.ReadProductionMonsters().SelectMany(family =>
                AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "Data/Adventure/Monsters/" + family.id + ".asset").EvolutionFront).ToArray();
            var atlases = AssetDatabase.FindAssets("t:SpriteAtlas", new[] { Root + "Art/Atlases/Monsters" })
                .Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<SpriteAtlas>).ToArray();
            Assert.That(atlases, Is.Not.Empty);
            var packed = atlases.SelectMany(atlas => atlas.GetPackables().OfType<Sprite>()).ToArray();
            Assert.That(packed.Distinct().Count(), Is.EqualTo(packed.Length));
            Assert.That(packed, Is.EquivalentTo(remaining));
            foreach (var atlas in atlases)
                Assert.That(atlas.GetPlatformSettings("Android").format, Is.EqualTo(TextureImporterFormat.ASTC_6x6), atlas.name);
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
                    if (monster.IsRemovedFromRoster) continue;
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
