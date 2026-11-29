using System;
using System.Globalization;
using System.Linq;

namespace Aevareth.Adventure
{
    public sealed partial class WorldSession
    {
        // Presentation reads do not create spawns or consume combat randomness. A resolved individual
        // advances its saved generation in the same transaction as its battle result.
        private int WildEncounterSeed(MapDefinition map, MapNodeDefinition node, string purpose)
        {
            if (IsEndlessSlot(map, node)) return EndlessSeed(map, node, purpose);
            string location = WorldProgress.NodeKey(map.Id, node.Id);
            var definition = ScenarioEncounterFor(map, node);
            int generation = Progress.GetWildEncounterGeneration(map.Id, node.Id);
            if (purpose == "species" && definition == null && generation == 0 &&
                (node.IsFiniteWild || node.PracticeReserve && !Progress.HasCompleted(map.Id, node.Id)))
                return SkillLearning.Seed(Progress.SkillSeed, location);
            // Training attempts advance their scenario occurrence at battle start. The same individual
            // remains after retreat or defeat, so only a successfully resolved generation changes its roll.
            if (definition != null) location += "/scenario/" + Uri.EscapeDataString(definition.Id);
            return SkillLearning.Seed(Progress.SkillSeed, location + "/wild/" +
                generation.ToString(CultureInfo.InvariantCulture) + "/" + purpose);
        }

        private MonsterDefinition BaggedWildSpecies(MapDefinition map,MapNodeDefinition node,MonsterDefinition[] pool)
        {
            string signature=string.Join("/",pool.Select(monster=>monster.Id).Distinct().OrderBy(id=>id,StringComparer.Ordinal));
            int regionalSeed=SkillLearning.Seed(Progress.SkillSeed,map.Id+"/wild-bag/"+signature);
            int ordinal=0;
            foreach(var site in map.Nodes??Array.Empty<MapNodeDefinition>())
            {
                if(site==node)break;
                if(site==null||site.IsRetired||site.Trigger!=NodeTrigger.Wild||site.FixedMonster!=null||
                    !string.IsNullOrEmpty(site.ScenarioEncounterId))continue;
                var candidates=site.WildPool!=null&&site.WildPool.Length>0?site.WildPool:map.EncounterPool;
                string other=string.Join("/",(candidates??Array.Empty<MonsterDefinition>())
                    .Where(monster=>monster!=null&&!monster.IsRetired&&monster.Kind==MonsterKind.Wild)
                    .Select(monster=>monster.Id).Distinct().OrderBy(id=>id,StringComparer.Ordinal));
                if(other==signature)ordinal++;
            }
            var first=EncounterShuffleBag.Pick(pool,regionalSeed,ordinal);
            int seed=SkillLearning.Seed(Progress.SkillSeed,WorldProgress.NodeKey(map.Id,node.Id)+"/species-bag");
            return EncounterShuffleBag.Pick(pool,seed,Progress.GetWildEncounterGeneration(map.Id,node.Id),first?.Id);
        }

        private EncounterContext CreateWildEncounter(MapDefinition map, MapNodeDefinition node, MonsterDefinition monster,
            string scenarioOccurrenceId = null)
        {
            if (!TryResolveWildForm(map, node, monster, out int level, out int stage))
                throw new InvalidOperationException("The wild encounter needs a valid species, level and form configuration.");
            var encounter = new EncounterContext(map, node, monster, level, scenarioOccurrenceId, stage);
            if (IsEndlessSlot(map, node)) encounter.EndlessOccurrenceId = EndlessOccurrenceId(map, node);
            return encounter;
        }

        private bool TryResolveWildForm(MapDefinition map, MapNodeDefinition node, MonsterDefinition monster, out int level, out int stage)
        {
            level = stage = 0;
            if (monster == null || monster.IsRetired || !monster.HasValidLevelPolicy || !node.HasValidWildFormConfiguration) return false;
            bool postgame = IsEndlessSlot(map, node) && UsesInterconnectedPostgame(map);
            if (!postgame && node.GuaranteedWildEvolutionStage > 0 && monster != node.FixedMonster) return false;
            level = monster.ResolveEncounterLevel(IsEndlessSlot(map, node) ? EndlessEncounterLevel(map, node) : node.Level);
            if (postgame)
            {
                var cover = InterconnectedCoverage(map, node);
                if (cover.Monster == monster && monster.CanRestoreWildEvolutionStage(level, cover.Stage)) stage = cover.Stage;
            }
            else stage = node.GuaranteedWildEvolutionStage;
            if (stage == 0) stage = monster.RollWildEvolutionStage(level, WildEncounterSeed(map, node, "form"), node.WildEvolutionStageWeights);
            return true;
        }

        /// <summary>Read-only form and level for one saved wild individual; battle entry uses the same identity.</summary>
        public bool TryGetWildEncounterPreview(MapDefinition map, MapNodeDefinition node,
            out MonsterDefinition monster, out int level, out int stage)
        {
            monster = null;
            level = stage = 0;
            if (map == null || node == null || node.Trigger != NodeTrigger.Wild) return false;
            if (Encounter != null && Encounter.Map.Id == map.Id && Encounter.Node.Id == node.Id)
            {
                if (Encounter.Enemy == null || Encounter.Enemy.IsRetired) return false;
                monster = Encounter.Enemy;
                level = Encounter.Level;
                stage = Encounter.Stage;
                return true;
            }
            var saved = Progress.PendingItemBattle;
            if (saved != null && saved.mapId == map.Id && saved.nodeId == node.Id)
            {
                if (!saved.IsValid || saved.state.trainer || !ValidateEndlessCheckpoint(map, node, saved)) return false;
                monster = FindWildPreviewMonster(_battleCollectionCatalog, saved.enemyId) ??
                    FindWildPreviewMonster(_recoveryCatalog, saved.enemyId);
                var scenarioMonster = ScenarioEncounterFor(map, node)?.Monster;
                if (monster == null && scenarioMonster != null && scenarioMonster.Id == saved.enemyId) monster = scenarioMonster;
                if (monster == null && node.FixedMonster != null && node.FixedMonster.Id == saved.enemyId) monster = node.FixedMonster;
                monster = monster ?? FindWildPreviewMonster(node.WildPool, saved.enemyId) ??
                    FindWildPreviewMonster(map.EncounterPool, saved.enemyId) ?? FindWildPreviewMonster(map.PostgameRoster, saved.enemyId) ??
                    FindWildPreviewMonster(map.PostgameDivineRoster, saved.enemyId);
                if (monster == null || monster.IsRetired) { monster = null; return false; }
                level = saved.state.enemyLevel;
                stage = saved.state.formVersion == 1 ? saved.state.enemyStage :
                    saved.legacyCampaignBalance ? LegacyCheckpointStage(monster, level) : monster.GetEvolutionStage(level);
                if (IsEndlessSlot(map, node) ? IsEndlessCandidate(monster, node.RequiresCapture ? MonsterKind.Divine : MonsterKind.Wild) &&
                    monster.HasEvolutionStage(stage) : CanRestoreCheckpointWildForm(saved, monster, level, stage)) return true;
                monster = null;
                level = stage = 0;
                return false;
            }
            if (!node.HasValidWildFormConfiguration || !HasNodeEvent(map, node)) return false;
            monster = GetWildPreview(map, node, WildEncounterSeed(map, node, "species"));
            return TryResolveWildForm(map, node, monster, out level, out stage);
        }

        private static MonsterDefinition FindWildPreviewMonster(MonsterDefinition[] monsters, string id)
        {
            if (monsters != null)
                foreach (var monster in monsters)
                    if (monster != null && monster.Id == id) return monster;
            return null;
        }
    }
}
