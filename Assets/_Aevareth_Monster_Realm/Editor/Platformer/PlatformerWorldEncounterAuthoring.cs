using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>Explicit additive encounter authoring for one successor world at a time.</summary>
    public static partial class PlatformerWorldEncounterAuthoring
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private static readonly string[] WorldIds = { "verdant-reach", "tideglass-coast", "emberfall-peaks", "zephyr-heights",
            "stormforge-reach", "frostveil-expanse", "dawnspire-sanctuary", "umbral-hollow", "venomfen-marsh", "astral-reverie" };
        private static readonly string[] RetiredGuardians = { "oakwarden", "abysswarden", "emberwarden", "galewarden", "stormwarden",
            "glacierwarden", "dawnwarden", "duskwarden", "thornwarden", "mindwarden" };
        private static readonly string[] OriginalGuardians = { "tuskroot", "tideclaw", "pyrekit", "zephmoth", "voltalet",
            "snowlet", "prismwyr", "vesperbat", "venslug", "somni" };
        private static readonly string[] Legendaries = { "kodorei", "selendra", "fengyra", "garuvia", "raijun",
            "skadyr", "simuriel", "sphyris", "naginara", "quetzelle" };
        private static readonly string[] Refuges = { "Hidden Canopy", "Pearlheart Grotto", "Ashen Phoenix Roost", "Cloudroot Aerie",
            "Silent Coil Sanctuary", "Aurora Antler Den", "Firstlight Bower", "Moonless Eyrie", "Orchid Heart Refuge", "Unwritten Observatory" };

        public static string SecretLocationId(string worldId)
        {
            int index = Array.IndexOf(WorldIds, worldId);
            if (index < 0) throw new ArgumentException("Unknown campaign world.", nameof(worldId));
            return index == 0 ? "secret-kodorei-canopy" : "secret-" + Legendaries[index] + "-refuge";
        }

        // Mutates only the selected in-memory map. The owning explicit tool saves it after course validation succeeds.
        public static bool ConfigureMap(MapDefinition map)
        {
            var content = ValidateMap(map, out int index, out var guardian, out var legendary);
            string secretId = SecretLocationId(map.Id);
            var existing = map.Nodes.SingleOrDefault(node => node.Id == secretId);
            if (existing != null && legendary != null) ValidateSecret(existing, legendary, allowDisabled: true);
            else if (legendary != null && map.Nodes.Any(node => node.Trigger == NodeTrigger.Wild &&
                (node.WildPool ?? Array.Empty<MonsterDefinition>()).Any(monster => monster == legendary)))
                throw new InvalidOperationException("Preserve the existing canonical Legendary encounter instead of duplicating it.");

            if (legendary == null && existing != null && existing.Trigger != NodeTrigger.None &&
                (existing.Trigger != NodeTrigger.Wild || existing.WildPool == null || existing.WildPool.Length != 1 ||
                 existing.WildPool[0] == null || existing.WildPool[0].Id != Legendaries[index] || existing.IsStory))
                throw new InvalidOperationException("Preserve an unexpected replacement of the retired hidden encounter.");
            bool changed = content.TrainerMonster != guardian || (legendary != null ? existing == null || existing.Trigger == NodeTrigger.None :
                existing != null && (existing.Trigger != NodeTrigger.None || existing.Legendary ||
                    (existing.WildPool?.Length ?? 0) != 0 || existing.FixedMonster != null));
            if (!changed) return false;
            // All guards run before either assignment; existing node identities, story flags and rewards are retained.
            content.TrainerMonster = guardian;
            if (legendary == null && existing != null)
            {
                existing.Trigger = NodeTrigger.None;
                existing.WildPool = Array.Empty<MonsterDefinition>();
                existing.FixedMonster = null;
                existing.Legendary = false;
            }
            else if (legendary != null && existing != null && existing.Trigger == NodeTrigger.None)
            {
                existing.Trigger = NodeTrigger.Wild;
                existing.WildPool = new[] { legendary };
                existing.Legendary = true;
            }
            else if (legendary != null && existing == null)
            {
                var milestone = map.Nodes.Single(node => node.Id == "wild-ruins");
                map.Nodes = map.Nodes.Concat(new[] { new MapNodeDefinition
                {
                    Id = secretId, Title = Refuges[index], Position = milestone.Position, FieldPosition = milestone.FieldPosition,
                    Trigger = NodeTrigger.Wild, HideUntilUnlocked = true, AllowReplay = true,
                    PrerequisiteNodeIds = new[] { milestone.Id }, WildPool = new[] { legendary }, Level = 1,
                    EventId = map.Id + "/" + secretId, CaptureResistance = 1.65f, Legendary = true
                } }).ToArray();
            }
            EditorUtility.SetDirty(map);
            return true;
        }

        // Called before the selected world's explicit terrain/presentation pass, which can elevate the authored refuge.
        public static void ConfigureCourse(GameObject course, MapDefinition map, float secretX, float groundY)
        {
            var guardianNode = ValidateMap(map, out _, out var guardian, out var legendary);
            string secretId = SecretLocationId(map.Id);
            var secret = map.Nodes.SingleOrDefault(node => node.Id == secretId);
            if (guardianNode.TrainerMonster != guardian || legendary != null && secret == null)
                throw new InvalidOperationException("Configure the selected map before authoring its course encounters.");
            if (legendary != null) ValidateSecret(secret, legendary);
            if (course == null || course.transform.Find("Authored Campaign Course") == null ||
                float.IsNaN(secretX) || float.IsInfinity(secretX) || float.IsNaN(groundY) || float.IsInfinity(groundY))
                throw new InvalidOperationException("Only the selected authored campaign course can receive encounter bindings.");
            var view = course.GetComponent<PlatformerAdventureView>();
            var motor = course.GetComponentInChildren<PlatformerMotor>(true);
            var body = motor != null ? motor.GetComponent<Rigidbody2D>() : null;
            var respawn = course.GetComponent<PlatformerRespawn>();
            var presenter = course.GetComponent<PlatformerStoryPresentation>();
            if (view == null || body == null || respawn == null || presenter == null ||
                course.GetComponentsInChildren<PlatformerStoryPoint>(true).Any(point =>
                    new SerializedObject(point).FindProperty("_worldId").stringValue != map.Id))
                throw new InvalidOperationException("Preserve the course's world, player, respawn and story owners.");
            var guardianPoint = course.GetComponentsInChildren<PlatformerStoryPoint>(true)
                .SingleOrDefault(point => point.Matches(map.Id, "guardian"));
            if (guardianPoint == null) throw new InvalidOperationException("The selected course needs its original final Guardian story point.");
            var existing = course.GetComponentsInChildren<PlatformerStoryPoint>(true).Where(point => point.Matches(map.Id, secretId)).ToArray();
            if (existing.Length > 1) throw new InvalidOperationException("The selected course has duplicate hidden encounter points.");
            if (legendary == null)
            {
                SetMonsterVisual(presenter, map.Id, "guardian", guardian, guardianNode.Level);
                return;
            }
            if (existing.Length == 0)
                PlatformerWorldSceneAuthoring.AppendCourseLocations(course, map, new[] { secret }, secretX, 8f, groundY);
            var point = course.GetComponentsInChildren<PlatformerStoryPoint>(true).Single(item => item.Matches(map.Id, secretId));
            var fields = new SerializedObject(point);
            var checkpoint = fields.FindProperty("_checkpoint").objectReferenceValue as Transform;
            var trigger = point.GetComponent<BoxCollider2D>();
            if (checkpoint == null || trigger == null || fields.FindProperty("_player").objectReferenceValue != body ||
                fields.FindProperty("_respawn").objectReferenceValue != respawn)
                throw new InvalidOperationException("Preserve the hidden encounter's saved player, checkpoint and respawn bindings.");
            checkpoint.localPosition = new Vector3(secretX, groundY + .03f, 0f);
            point.transform.localPosition = new Vector3(secretX, groundY + 2.55f, 0f);
            trigger.isTrigger = true; trigger.size = new Vector2(.8f, .45f); trigger.offset = Vector2.zero;
            fields.FindProperty("_onlyWhenAvailable").boolValue = true; fields.ApplyModifiedPropertiesWithoutUndo();
            PlatformerWorldSceneAuthoring.AppendActorBindings(view, map);
            SetMonsterVisual(presenter, map.Id, "guardian", guardian, guardianNode.Level);
            SetMonsterVisual(presenter, map.Id, secretId, legendary, 1);
        }

        private static void SetMonsterVisual(PlatformerStoryPresentation presenter, string worldId, string locationId, MonsterDefinition monster, int level)
        {
            Sprite sprite = monster.GetFrontForLevel(level);
            var actors = new SerializedObject(presenter).FindProperty("_actors");
            var matches = Enumerable.Range(0, actors.arraySize).Select(i => actors.GetArrayElementAtIndex(i))
                .Where(actor => actor.FindPropertyRelative("WorldId").stringValue == worldId &&
                    actor.FindPropertyRelative("LocationId").stringValue == locationId).ToArray();
            var visual = matches.Length == 1 ? matches[0].FindPropertyRelative("Visual").objectReferenceValue as GameObject : null;
            var renderer = visual != null ? visual.GetComponentInChildren<SpriteRenderer>(true) : null;
            if (renderer == null || sprite == null) throw new InvalidOperationException("The canonical encounter needs exactly one authored actor visual: " + locationId);
            renderer.sprite = sprite;
            renderer.transform.localScale = Vector3.one;
            renderer.transform.localPosition = Vector3.zero;
            var art = renderer.transform.parent;
            var theme = CommerceUiTheme.Load();
            Rect visible = theme != null ? theme.VisibleBounds(sprite) : new Rect(0, 0, 1, 1);
            var sizing = MonsterStageSizing.Load();
            if (sizing != null) visible = sizing.VisibleBounds(sprite, visible);
            Vector2 contact = sizing != null ? sizing.GroundContact(sprite, visible) : new Vector2(visible.center.x, visible.yMin);
            Bounds bounds = sprite.bounds; float scale = 2.1f / Mathf.Max(.01f, bounds.size.y * visible.height);
            art.localScale = Vector3.one * scale;
            art.localPosition = new Vector3(-(bounds.min.x + bounds.size.x * contact.x) * scale,
                -(bounds.min.y + bounds.size.y * contact.y) * scale, 0f);
            if (sizing != null) MonsterStageSizingAuthoring.FitWorld(renderer, sizing);
        }

        private static MapNodeDefinition ValidateMap(MapDefinition map, out int index, out MonsterDefinition guardian, out MonsterDefinition legendary)
        {
            index = map != null ? Array.IndexOf(WorldIds, map.Id) : -1;
            if (index <= 0 || map.Element != (MapElement)index || map.Nodes == null || map.Nodes.Any(node => node == null) ||
                map.Nodes.Select(node => node.Id).Distinct(StringComparer.Ordinal).Count() != map.Nodes.Length)
                throw new InvalidOperationException("Select one canonical successor world; Verdant Reach is preserved unchanged.");
            guardian = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "Data/Adventure/Monsters/" + OriginalGuardians[index] + ".asset");
            legendary = map.Element == MapElement.Water || map.Element == MapElement.Dark
                ? AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "Data/Adventure/Monsters/" + Legendaries[index] + ".asset") : null;
            ValidateMonster(guardian, OriginalGuardians[index], map.Element, MonsterType.Common, MonsterAcquisitionMethods.Legacy);
            if (map.Element == MapElement.Water || map.Element == MapElement.Dark)
            {
                ValidateMonster(legendary, Legendaries[index], map.Element, MonsterType.Legendary, MonsterAcquisitionMethods.SecretEncounter);
                if (legendary.LockedEvolutionStage != 0 || legendary.EncounterLevelOverride != 1 || legendary.AcquiredLevelOverride != 1)
                    throw new InvalidOperationException("Preserve level-one Legendary acquisition.");
            }
            var guardians = map.Nodes.Where(node => node.Id == "guardian").ToArray();
            var milestone = map.Nodes.SingleOrDefault(node => node.Id == "wild-ruins");
            if (guardians.Length != 1 || milestone == null) throw new InvalidOperationException("The existing final Guardian and exploration milestone are required.");
            var boss = guardians[0];
            if (boss.Trigger != NodeTrigger.Boss || !boss.IsStory || boss.Level <= 1 || boss.Level > MonsterGrowth.MaxLevel || boss.Legendary ||
                boss.TrainerMonster == null || (boss.TrainerMonster != guardian && (boss.TrainerMonster.Id != RetiredGuardians[index] ||
                    boss.TrainerMonster.Type != MonsterType.AncientGuardian)) || (boss.TrainerTeam != null && boss.TrainerTeam.Length != 0) ||
                string.IsNullOrWhiteSpace(boss.RequiredStoryFlag) || boss.PrerequisiteNodeIds == null || boss.PrerequisiteNodeIds.Length == 0)
                // Its main-story gates were cleared with the deleted story.
                throw new InvalidOperationException("Preserve the final Guardian's authored level, story gates, rewards and single-monster encounter.");
            if ((map.EncounterPool ?? Array.Empty<MonsterDefinition>()).Any(monster => monster != null && monster.Type == MonsterType.AncientGuardian) || map.Nodes.Any(node =>
                node.Trigger == NodeTrigger.Wild && (node.WildPool ?? Array.Empty<MonsterDefinition>()).Any(monster => monster != null && monster.Type == MonsterType.AncientGuardian)))
                throw new InvalidOperationException("Ancient Guardians are rewards and must not enter wild encounter pools.");
            return boss;
        }

        private static void ValidateMonster(MonsterDefinition monster, string id, MapElement element, MonsterType type, MonsterAcquisitionMethods acquisition)
        {
            if (monster == null || monster.Id != id || monster.Element != element || monster.Type != type ||
                monster.AcquisitionMethods != acquisition || monster.Front == null || monster.Back == null ||
                monster.EvolutionFront == null || monster.EvolutionBack == null || monster.EvolutionFront.Length != 5 || monster.EvolutionBack.Length != 5 ||
                monster.EvolutionFront.Any(sprite => sprite == null) || monster.EvolutionBack.Any(sprite => sprite == null))
                throw new InvalidOperationException("The canonical elemental monster and all five authored forms are required: " + id);
        }

        private static void ValidateSecret(MapNodeDefinition secret, MonsterDefinition legendary, bool allowDisabled = false)
        {
            bool disabled = allowDisabled && secret.Trigger == NodeTrigger.None && !secret.Legendary &&
                secret.WildPool != null && secret.WildPool.Length == 0;
            if ((!disabled && (secret.Trigger != NodeTrigger.Wild || !secret.Legendary || secret.WildPool == null ||
                 secret.WildPool.Length != 1 || secret.WildPool[0] != legendary)) ||
                !secret.HideUntilUnlocked || secret.IsStory || !secret.AllowReplay ||
                secret.Level != 1 || secret.TrainerMonster != null || secret.FixedMonster != null ||
                secret.PrerequisiteNodeIds == null || !secret.PrerequisiteNodeIds.SequenceEqual(new[] { "wild-ruins" }) ||
                !string.IsNullOrEmpty(secret.AdventureId) || !string.IsNullOrEmpty(secret.RequiredStoryFlag) ||
                (secret.AdventureRequiredFlags != null && secret.AdventureRequiredFlags.Length != 0) ||
                float.IsNaN(secret.CaptureResistance) || secret.CaptureResistance < 1.65f || secret.CaptureResistance > 3f)
                throw new InvalidOperationException("Preserve the existing optional canonical hidden Legendary configuration.");
        }
    }
}
