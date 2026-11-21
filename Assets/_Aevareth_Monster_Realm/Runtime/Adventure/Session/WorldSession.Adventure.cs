using System;
using System.Collections.Generic;
namespace Aevareth.Adventure
{
    /// <summary>Authored choices, evidence, camps and earned postgame share the existing immutable progress transaction.</summary>
    public sealed partial class WorldSession
    {
        private RealmAdventureCatalog _adventureCatalog;
        private CommerceCatalog _adventureCommerce;
        private readonly Dictionary<string,MapDefinition> _adventureMaps=new Dictionary<string,MapDefinition>(StringComparer.Ordinal);
        private string _adventureResponseId,_adventureResponse;
        /// <summary>
        /// Enables the retained legacy adventure. Disabling presentation never erases progression.
        /// New scenarios have a separate, catalog-authored opt-in.
        /// </summary>
        public bool ExplorationContent{get;set;}=true;
        public const string ExplorationResetFlag="exploration-content-reset-v1";
        private static RealmAdventureCatalog _noAdventure;
        internal RealmAdventureCatalog AdventureCatalog=>!ExplorationContent || ScenariosEnabled
            ?(_noAdventure!=null?_noAdventure:_noAdventure=UnityEngine.ScriptableObject.CreateInstance<RealmAdventureCatalog>())
            :_adventureCatalog!=null?_adventureCatalog:RealmAdventureCatalog.Load();
        internal AdventureActivity FirstUnfinishedMainActivity(string mapId)
        {
            foreach(var chapter in AdventureCatalog?.Chapters??Array.Empty<RealmChapter>())
                if(chapter!=null&&chapter.MapId==mapId)
                    foreach(string id in chapter.MainActivityIds??Array.Empty<string>())
                        if(!IsAdventureComplete(id))return AdventureCatalog.FindActivity(id);
            return null;
        }
        private string MainActivityOrderReason(AdventureActivity activity)
        {
            if (activity == null || IsAdventureComplete(activity.Id)) return string.Empty;
            var first = FirstUnfinishedMainActivity(activity.MapId);
            if (first == null || first.Id == activity.Id) return string.Empty;
            foreach (var chapter in AdventureCatalog?.Chapters ?? Array.Empty<RealmChapter>())
                if (chapter != null && chapter.MapId == activity.MapId &&
                    Array.IndexOf(chapter.MainActivityIds ?? Array.Empty<string>(), activity.Id) >= 0)
                    return "Continue " + first.Title + " first.";
            return string.Empty;
        }
        private bool HasCompletedWorldStory(string mapId)
        {
            // Existing victories remain valid for saves predating the expanded chapters.
            if (!Progress.HasStoryFlag(AdventureFlags.Initialized) || PostgameRules.IsLegacy(Progress)) return true;
            var catalog = AdventureCatalog;
            if (catalog == null || !catalog.IsWorldStoryValid(mapId)) return false;
            bool chapterComplete = false;
            foreach (var chapter in catalog?.Chapters ?? Array.Empty<RealmChapter>())
            {
                if (chapter == null || chapter.MapId != mapId) continue;
                if (chapter.MainActivityIds == null || chapter.MainActivityIds.Length == 0) return false;
                foreach (string id in chapter.MainActivityIds)
                    if (!IsAdventureComplete(id)) return false;
                chapterComplete = true;
                break;
            }
            if (!chapterComplete) return false;
            foreach (var quest in catalog.Quests ?? Array.Empty<RealmQuest>())
            {
                // A retired quest was taken out of play (the earlier world story); its saved ids and flags stay valid.
                if (quest == null || quest.MapId != mapId || quest.Optional || quest.Retired) continue;
                if (quest.ActivityIds == null || quest.ActivityIds.Length == 0) return false;
                foreach (string id in quest.ActivityIds)
                    if (!IsAdventureComplete(id)) return false;
            }
            return true;
        }
        private bool MainStoryComplete
        {
            get
            {
                if (!PostgameRules.MainAdventureComplete(Progress)) return false;
                foreach (string worldId in PostgameRules.WorldIds)
                    if (!HasCompletedWorldStory(worldId)) return false;
                return true;
            }
        }
        public bool PostgameUnlocked=>MainStoryComplete&&Progress.HasStoryFlag(AdventureFlags.EpilogueDone);
        public bool IsAdventureComplete(string id)=>!string.IsNullOrWhiteSpace(id)&&
            (id.StartsWith("scenario:",StringComparison.Ordinal)?IsScenarioActivityComplete(id):Progress.HasStoryFlag(AdventureFlags.Done(id)));

        // Main-story steps finished during this app session whose visible change (a cleared obstacle, a lit lamp) has not been
        // shown yet. Never saved: after a restart the course simply loads in its saved state.
        private readonly HashSet<string> _pendingStoryChanges=new HashSet<string>(StringComparer.Ordinal);
        public bool HasPendingStoryChange(string beatId)=>!string.IsNullOrEmpty(beatId)&&_pendingStoryChanges.Contains(beatId);
        /// <summary>Called by the course once every prop has finished showing its change, so it is never replayed.</summary>
        public void ClearPendingStoryChanges()=>_pendingStoryChanges.Clear();
        public bool HasAnyPendingStoryChange=>_pendingStoryChanges.Count>0;

        /// <summary>
        /// A main-story battle (a Challenge step bound to a trainer, wild or Guardian node) is finished by winning it. The grant joins the
        /// battle's own atomic save and only counts while that step is the active one, so an early or out-of-order win earns nothing.
        /// </summary>
        private string GrantChallengeBeat(WorldProgress updated,MapDefinition map,MapNodeDefinition node)
        {
            var catalog=AdventureCatalog;if(catalog==null||updated==null||map==null||node==null)return null;
            var activity=!string.IsNullOrWhiteSpace(node.AdventureId)?catalog.FindActivity(node.AdventureId):catalog.FindAt(map.Id,node.Id);
            if(activity==null||activity.Kind!=AdventureKind.Challenge||activity.MapId!=map.Id||activity.NodeId!=node.Id||catalog.IsRetired(activity))return null;
            string done=AdventureFlags.Done(activity.Id);
            if(updated.HasStoryFlag(done)||!PostgameRules.HasFlags(Progress,activity.RequiredFlags)||MainActivityOrderReason(activity).Length>0)return null;
            if(ClaimLegacyActivityReward(updated,activity.Id))
            {
                updated.AddCoins(Math.Max(0,activity.RewardCoins));
                updated.AddCrystals(Math.Max(0,activity.RewardCrystals));
                if(activity.Rewards!=null)foreach(var grant in activity.Rewards)
                    if(grant!=null&&grant.Count>0&&_adventureCommerce?.FindItem(grant.ItemId)!=null)updated.GrantRewardItem(grant.ItemId,grant.Count);
            }
            foreach(var choice in activity.Choices??Array.Empty<AdventureChoice>())
                if(choice!=null&&choice.Correct&&choice.GrantedFlags!=null)
                    foreach(string flag in choice.GrantedFlags)if(!string.IsNullOrWhiteSpace(flag))updated.GrantStoryFlag(flag);
            updated.GrantStoryFlag(done);
            return activity.Id;
        }

        /// <summary>The one-time world crystals, claimed by whichever finishes the world last: its Guardian or its final story step.</summary>
        private void ClaimWorldCompletion(WorldProgress updated,MapDefinition map)
        {
            if(updated==null||map==null)return;
            string worldClaim="world-complete:"+map.Id;
            if(updated.HasCommerceClaim(worldClaim))return;
            // IsWorldCompleted reads the session's current Progress; briefly point it at the in-progress update
            // so this first-time check sees the milestone just earned.
            var previousProgress=Progress;Progress=updated;bool worldDone;
            try{worldDone=IsWorldCompleted(map);}finally{Progress=previousProgress;}
            if(!worldDone)return;
            updated.AddCrystals(GameBalance.Current.WorldCompletionCrystalReward);
            updated.ClaimCommerce(worldClaim);
        }
        public string LastAdventureResponse(string id)=>id==_adventureResponseId?_adventureResponse??string.Empty:string.Empty;
        private bool AdventureFail(string id,string text){_adventureResponseId=id;_adventureResponse=text;return CommerceFail(text);}

        public bool TryInitializeAdventure(RealmAdventureCatalog catalog,CommerceCatalog commerce,string starterId,MonsterDefinition[] monsters,MapDefinition[] maps=null)
        {
            if(catalog==null||catalog.Activities==null||catalog.Chapters==null||commerce==null||!commerce.IsValid)return CommerceFail("The adventure catalog is unavailable. Your save is preserved.");
            _adventureCatalog=catalog;_adventureCommerce=commerce;_recoveryStarter=starterId;_recoveryCatalog=monsters;
            if(maps!=null)
            {
                _scenarioMaps=maps;
                _validatedScenarioCatalog=null;
                foreach(var map in maps)if(map!=null)_adventureMaps[map.Id]=map;
            }
            if(HasPendingBattle||Encounter!=null||IsTravelling)return true;
            var active=GetActiveMonster(starterId,monsters);if(active==null)return CommerceFail("Your saved first bond needs its original monster definition.");
            if(!TryInitializePrisms(commerce,active.Element))return false;
            if(ScenariosEnabled)return TryInitializeScenarios();
            // Empty exploration is a presentation mode, not a destructive save migration.
            if(!ExplorationContent)return true;
            const string marker="adventure-system-initialized";
            const string investigations = "local-investigations-introduced";
            if(Progress.HasStoryFlag(marker)&&Progress.HasStoryFlag(FallingStarStory.MigratedFlag)&&Progress.HasStoryFlag(investigations)
                && !NeedsResolvedMeadowCredit(Progress))return true;
            var updated=Progress.Copy();
            if(!updated.HasStoryFlag(marker))
            {
                updated.GrantStoryFlag(marker);
                if(!PostgameRules.IsLegacy(updated))updated.GrantStoryFlag(AdventureFlags.Initialized);
            }
            // One-time, flags only: a world the player already beat counts as finished in the new story. No reward is granted again.
            FallingStarStory.Migrate(updated);
            LocalAdventure.CreditEarlierInvestigations(updated);
            CreditResolvedMeadow(updated);
            updated.GrantStoryFlag(investigations);
            return CommitCommerce(updated);
        }

        // Earlier saves may have resolved this finite individual before its new chapter existed.
        // Wait for the spring so the Journal shows the chapter in order. Its earlier payout stands.
        private static bool NeedsResolvedMeadowCredit(WorldProgress progress) =>
            progress.HasCompleted("verdant-reach", "wild-meadow") &&
            progress.HasStoryFlag(AdventureFlags.Done("verdant-reach-star-2")) &&
            !progress.HasStoryFlag(AdventureFlags.Done("verdant-reach-star-3"));

        private static void CreditResolvedMeadow(WorldProgress progress)
        {
            if (!NeedsResolvedMeadowCredit(progress)) return;
            progress.GrantStoryFlag(AdventureFlags.Done("verdant-reach-star-3"));
            progress.GrantStoryFlag(AdventureFlags.Choice("verdant-reach-star-3", FallingStarStory.VictoryChoice));
        }
        public AdventureActivity GetAdventureActivity(MapDefinition map,MapNodeDefinition node)
        {
            if(map==null||node==null)return null;_adventureMaps[map.Id]=map;
            if(ScenariosEnabled)return GetScenarioActivity(map,node);
            var catalog=AdventureCatalog;var activity=catalog!=null?(!string.IsNullOrWhiteSpace(node.AdventureId)?catalog.FindActivity(node.AdventureId):catalog.FindAt(map.Id,node.Id)):null;
            if(activity==null||activity.MapId!=map.Id||activity.NodeId!=node.Id||catalog.IsRetired(activity))return null;
            return activity.Kind==AdventureKind.Camp||!IsAdventureComplete(activity.Id)?activity:null;
        }
        public string AdventureActivityError(AdventureActivity activity)
        {
            if(activity==null)return "This discovery is unavailable.";
            if(activity.Id!=null&&activity.Id.StartsWith("scenario:",StringComparison.Ordinal))
            {
                if(!ScenarioCommandReady())return LastError;
                var active=GetActiveScenarioNode(activity.QuestId);
                if(active==null||activity.Id!="scenario:"+activity.QuestId+"/"+active.Id)return "This quest step has already changed.";
                return Progress.CurrentMapId==activity.MapId&&Progress.GetCurrentNodeId(activity.MapId)==activity.NodeId
                    ?string.Empty:"Reach this quest's location first.";
            }
            if(!IsLocalJobActionAvailable(activity))return "This job is not ready here.";
            if(HasPendingBattle||Encounter!=null||IsTravelling)return "Finish your current journey action first.";
            // A battle step is finished by winning its battle, never by choosing a dialogue response.
            if(activity.Kind==AdventureKind.Challenge)return "Win the battle to finish this step.";
            if(activity.Kind==AdventureKind.Epilogue)return CanBeginEpilogue(AdventureCatalog)?string.Empty:"Restore the Falling Star in all ten worlds before the Home epilogue.";
            if(activity.Postgame&&!PostgameUnlocked)return "Finish the Concord Home epilogue first.";
            string orderReason = MainActivityOrderReason(activity);
            if (orderReason.Length > 0) return orderReason;
            if(!PostgameRules.HasFlags(Progress,activity.RequiredFlags))return "Follow the earlier clues in this investigation first.";
            if(Progress.CurrentMapId!=activity.MapId||Progress.GetCurrentNodeId(activity.MapId)!=activity.NodeId)return "Explore this location before resolving its discovery.";
            if(_adventureMaps.TryGetValue(activity.MapId,out var map))
            {
                var node=AdventureNode(map,activity.NodeId);
                if(node==null||!IsWorldUnlocked(map)||!IsUnlocked(map,node))return node==null?"This location is unavailable.":GetLockedReason(map,node);
            }
            else return "Open this location on its world map first.";
            return string.Empty;
        }
        public bool TryResolveAdventureActivity(RealmAdventureCatalog catalog,string activityId,string choiceId,string starterId,MonsterDefinition[] monsters,string transactionId)
        {
            _adventureResponseId=activityId;_adventureResponse=string.Empty;
            if(activityId!=null&&activityId.StartsWith("scenario:",StringComparison.Ordinal))
                return TryResolveScenarioActivity(activityId,choiceId,transactionId);
            if(catalog==null||catalog!=AdventureCatalog)return AdventureFail(activityId,"Use the current authored adventure catalog.");
            var activity=catalog.FindActivity(activityId);if(activity==null||catalog.IsRetired(activity))return AdventureFail(activityId,"This activity is unavailable.");
            string operation="adventure:"+activityId+":"+choiceId;
            if(!CheckCommerceReceipt(transactionId,operation,out bool done))return AdventureFail(activityId,LastError);
            if(done){_adventureResponse="Your choice is already saved.";return true;}
            var job = JobFor(activity);
            if (job != null && activityId == job.OfferActivityId)
            {
                string reason = AdventureActivityError(activity);
                if (choiceId != "accept" || reason.Length > 0) return AdventureFail(activityId, reason.Length > 0 ? reason : "Choose whether to take the job.");
                var accepted = Progress.Copy();
                accepted.GrantStoryFlag(LocalJobActiveFlag(job.Id));
                SelectJob(accepted, job);
                accepted.RecordCommerceReceipt(transactionId, operation);
                if (!CommitCommerce(accepted)) return AdventureFail(activityId, LastError);
                _adventureResponse = activity.Choices[0].Response;
                RecoveryRevision++;
                return true;
            }
            if(IsAdventureComplete(activityId)&&activity.Kind!=AdventureKind.Camp)
            {
                if(!Progress.HasStoryFlag(AdventureFlags.Choice(activityId,choiceId)))return AdventureFail(activityId,"Your earlier choice is permanently saved.");
                _adventureResponse="Your choice is already saved.";LastError=string.Empty;return true;
            }
            string error=AdventureActivityError(activity);if(error.Length>0)return AdventureFail(activityId,error);
            AdventureChoice choice=null;if(activity.Choices!=null)foreach(var candidate in activity.Choices)if(candidate!=null&&candidate.Id==choiceId){choice=candidate;break;}
            if(choice==null)return AdventureFail(activityId,"Choose one of this activity's available actions.");
            if(!PostgameRules.HasFlags(Progress,choice.RequiredFlags))return AdventureFail(activityId,"Find the evidence for this approach first.");
            if(!choice.Correct)return AdventureFail(activityId,string.IsNullOrWhiteSpace(choice.Response)?"The mechanism stays still. Review the clues and try another approach.":choice.Response);
            if(activity.RewardCoins<0||activity.RewardCrystals<0)return AdventureFail(activityId,"This activity's rewards need configuration.");
            var updated=Progress.Copy();
            if(activity.Kind==AdventureKind.Camp)
            {
                foreach(var monster in GetOwnedMonsters(starterId,monsters))
                {updated.SetMonsterHp(monster.Id,updated.GetMonsterStats(monster).MaxHp);updated.RestoreSkillUses(monster.Id);updated.ReconcileRecovery(monster,RecoveryNow);}
                MapElement element=_adventureMaps.TryGetValue(activity.MapId,out var campMap)?campMap.Element:MapElement.Grass;
                long total=PrismTotal(updated);int supply=(int)Math.Max(0,GameBalance.Current.FreePrismFloor-total);
                if(supply>0&&!updated.ChangeItem(ItemIds.Prism(element),supply))return AdventureFail(activityId,"The camp supply could not be stored.");
            }
            else if(ClaimLegacyActivityReward(updated,activity.Id))
            {
                updated.AddCoins(activity.RewardCoins);
                updated.AddCrystals(activity.RewardCrystals);
                var active=GetActiveMonster(starterId,monsters);if(active==null)return AdventureFail(activityId,"Choose an owned companion.");
                if(activity.Rewards!=null)foreach(var grant in activity.Rewards)
                {
                    if(grant==null||grant.Count<0||_adventureCommerce?.FindItem(grant.ItemId)==null)return AdventureFail(activityId,"This activity has an invalid configured reward.");
                    updated.GrantRewardItem(grant.ItemId,grant.Count);
                }
            }
            if(choice.GrantedFlags!=null)foreach(string flag in choice.GrantedFlags)
            {if(string.IsNullOrWhiteSpace(flag))return AdventureFail(activityId,"This choice needs a valid saved flag.");updated.GrantStoryFlag(flag);}
            if(_adventureMaps.TryGetValue(activity.MapId??string.Empty,out var sourceMap))
            {var node=AdventureNode(sourceMap,activity.NodeId);if(node!=null)updated.Complete(sourceMap,node);}
            updated.GrantStoryFlag(AdventureFlags.Done(activityId));updated.GrantStoryFlag(AdventureFlags.Choice(activityId,choiceId));
            if (activityId == "verdant-reach-star-2") CreditResolvedMeadow(updated);
            if (job != null && activityId == job.ActivityIds[job.ActivityIds.Length - 1])
            {
                updated.RemoveStoryFlag(LocalJobActiveFlag(job.Id));
                updated.RemoveStoryFlag(TrackedFlag(job.Id));
            }
            if(activity.Kind==AdventureKind.Epilogue)updated.GrantStoryFlag(AdventureFlags.EpilogueDone);
            // A final story step can be what finishes a world whose Guardian is already beaten.
            if(activity.Kind!=AdventureKind.Camp&&_adventureMaps.TryGetValue(activity.MapId??string.Empty,out var claimMap))ClaimWorldCompletion(updated,claimMap);
            updated.RecordCommerceReceipt(transactionId,operation);
            if(!CommitCommerce(updated))return AdventureFail(activityId,LastError);
            if(activity.Kind!=AdventureKind.Camp)_pendingStoryChanges.Add(activity.Id);
#if AEVARETH_ADVENTURE_PROFILE
            Core.AdventurePlaytestProfile.Record("activity", activity.Id, 0, updated);
#endif
            _adventureResponse=choice.Response;RecoveryRevision++;return true;
        }
        public bool CanBeginEpilogue(RealmAdventureCatalog catalog)=>catalog!=null&&MainStoryComplete&&!Progress.HasStoryFlag(AdventureFlags.EpilogueDone)&&!HasPendingBattle&&Encounter==null&&!IsTravelling;
        public bool TryCompleteEpilogue(RealmAdventureCatalog catalog,string transactionId)
        {
            if(PostgameUnlocked)return true;
            if(!CanBeginEpilogue(catalog))return CommerceFail("Complete the ten-realm story before gathering at Home.");
            if(catalog.Activities!=null)foreach(var activity in catalog.Activities)if(activity!=null&&activity.Kind==AdventureKind.Epilogue)
                foreach(var choice in activity.Choices)if(choice!=null&&choice.Correct)return TryResolveAdventureActivity(catalog,activity.Id,choice.Id,_recoveryStarter,_recoveryCatalog,transactionId);
            return CommerceFail("The authored Home epilogue is unavailable.");
        }
        public bool TryBeginAdventureChallenge(RealmAdventureCatalog catalog,string challengeId,MapDefinition[] maps,MonsterDefinition[] monsters,string starterId)
        {
            if(catalog==null||!PostgameUnlocked)return CommerceFail("Complete the Concord Home epilogue before entering postgame.");
            if(!CanManageCommerce())return false;
            var challenge=catalog.FindChallenge(challengeId);if(challenge==null||!PostgameRules.HasFlags(Progress,challenge.RequiredFlags))return CommerceFail("Complete this challenge's investigations and earlier floors first.");
            MapDefinition map=null;if(maps!=null)foreach(var candidate in maps)if(candidate!=null&&candidate.Id==challenge.MapId){map=candidate;break;}
            var node=AdventureNode(map,challenge.NodeId);if(map==null||node==null||!IsWorldUnlocked(map)||!IsUnlocked(map,node))return CommerceFail("This challenge's world or location is unavailable.");
            var active=GetBattleReadyMonster(starterId,monsters);if(active==null||!CanBattleWith(active.Id,starterId,monsters))return CommerceFail("An awake, healthy equipped companion is required for this challenge.");
            MonsterDefinition enemy=node.TrainerMonster;
            int? enemyLevel=null;
            if(node.Trigger==NodeTrigger.Wild)enemy=node.WildPool!=null&&node.WildPool.Length>0?node.WildPool[0]:map.EncounterPool!=null&&map.EncounterPool.Length>0?map.EncounterPool[0]:null;
            else if(node.Trigger==NodeTrigger.Trainer||node.Trigger==NodeTrigger.Boss)
            {if(!node.TryGetTrainerTeam(out var trainerTeam,out string trainerError))return CommerceFail(trainerError);enemy=trainerTeam[0].Monster;enemyLevel=trainerTeam[0].Level;}
            if(enemy==null||(node.Trigger!=NodeTrigger.Wild&&node.Trigger!=NodeTrigger.Trainer&&node.Trigger!=NodeTrigger.Boss))return CommerceFail("This challenge needs a configured encounter.");
            var updated=Progress.Copy();updated.SetCurrentMap(map.Id);updated.SetCurrentNode(map.Id,node.Id);
            if(!CommitCommerce(updated))return false;
            _adventureCatalog=catalog;_adventureMaps[map.Id]=map;Encounter=new EncounterContext(map,node,enemy,enemyLevel);Encounter.BindCompanion(active.Id,starterId);Encounter.CompanionDefinition=active;return true;
        }
        public bool TryClaimCodexRewards(CommerceCatalog commerce,string starterId,MonsterDefinition[] monsters,string transactionId)
        {
            if(!CanManageCommerce()||commerce==null||!commerce.IsValid)return false;
            const string operation="adventure-codex-rewards";if(!CheckCommerceReceipt(transactionId,operation,out bool done))return false;if(done)return true;
            int count=GetOwnedMonsters(starterId,monsters).Count;var updated=Progress.Copy();int[] thresholds={10,25,50};
            var coins=GameBalance.Current.CodexRewardCoins;var prisms=GameBalance.Current.CodexRewardPrisms;var crystals=GameBalance.Current.CodexRewardCrystals;
            for(int i=0;i<thresholds.Length;i++)if(count>=thresholds[i]&&!updated.HasCommerceClaim("codex-owned-"+thresholds[i]))
            {
                updated.AddCoins(coins[i]);updated.AddCrystals(crystals[i]);
                for(int j=0;j<prisms[i];j++)if(!updated.ChangeItem(ItemIds.Prism(Elements.All[j%Elements.All.Count]),1))return CommerceFail("Make room for your Codex reward, then claim again.");
                updated.ClaimCommerce("codex-owned-"+thresholds[i]);updated.GrantStoryFlag("adventure-codex-"+thresholds[i]);
            }
            updated.RecordCommerceReceipt(transactionId,operation);return CommitCommerce(updated);
        }
        /// <summary>True for a road node whose side quest was retired. It stays walkable and unlocked, but has no event.</summary>
        internal bool IsRetiredAdventureNode(MapDefinition map,MapNodeDefinition node)
        {
            var catalog=AdventureCatalog;if(catalog==null||map==null||node==null)return false;
            var activity=!string.IsNullOrWhiteSpace(node.AdventureId)?catalog.FindActivity(node.AdventureId):catalog.FindAt(map.Id,node.Id);
            return activity!=null&&activity.MapId==map.Id&&activity.NodeId==node.Id&&catalog.IsRetired(activity);
        }
        private string AdventureNodeLockedReason(MapDefinition map,MapNodeDefinition node)
        {
            if(map==null||node==null)return string.Empty;_adventureMaps[map.Id]=map;
            if (Progress.HasStoryFlag(AdventureFlags.Initialized) && !PostgameRules.IsLegacy(Progress) &&
                AdventureCatalog != null && !AdventureCatalog.IsWorldStoryValid(map.Id))
                return "This realm's story is unavailable. Your progress is preserved.";
            if(IsRetiredAdventureNode(map,node))return string.Empty;
            var local = !string.IsNullOrEmpty(node.AdventureId) ? AdventureCatalog?.FindActivity(node.AdventureId) : null;
            if (!IsLocalJobActionAvailable(local)) return "This local job is not ready here.";
            // A save from before the expansion was never required to finish the story, so its road stays open.
            if(node.AdventureRequiredFlags!=null&&node.AdventureRequiredFlags.Length>0&&!PostgameRules.IsLegacy(Progress))
                if(!PostgameRules.HasFlags(Progress,node.AdventureRequiredFlags))return "Follow this realm's journal clues and complete the required investigations first.";
            return string.Empty;
        }
        // The Lanterns thread no longer gates any world: each world opens when the one before it is finished (guardian and story).
        private string AdventureWorldLockedReason(MapDefinition map)=>string.Empty;
        private bool ApplyAdventureBattleResult(WorldProgress updated,EncounterContext encounter,BattleState battle,bool victory,bool captured)
        {
            if(!victory||encounter==null)return true;
            var catalog=AdventureCatalog;if(catalog?.Challenges==null)return true;
            foreach(var challenge in catalog.Challenges)
            {
                if(challenge==null||challenge.MapId!=encounter.Map.Id||challenge.NodeId!=encounter.Node.Id)continue;
                if(challenge.Legendary&&!captured)return true;
                string claim="adventure-challenge-"+challenge.Id;
                updated.GrantStoryFlag(AdventureFlags.Done(challenge.Id));
                if(!updated.HasCommerceClaim(claim))
                {
                    int amount=challenge.Superboss?10:challenge.Legendary?5:challenge.Champion?3:2+Math.Max(0,challenge.TowerFloor)/5;
                    string prism=ItemIds.Prism(encounter.Map.Element);int capacity=int.MaxValue-updated.GetItemCount(prism);int grant=Math.Min(capacity,amount);
                    if(grant>0)updated.ChangeItem(prism,grant);if(grant<amount)updated.AddCoins((int)Math.Min(int.MaxValue,(long)(amount-grant)*GameBalance.Current.PrismPrice));
                    // Only named Champion/Legendary/Superboss fights are "major" enough for Crystals; plain tower floors stay Coin/Prism-only.
                    int crystals=challenge.Superboss?GameBalance.Current.SuperbossChallengeCrystalReward:challenge.Legendary?GameBalance.Current.LegendaryChallengeCrystalReward:challenge.Champion?GameBalance.Current.ChampionChallengeCrystalReward:0;
                    if(crystals>0)updated.AddCrystals(crystals);
                    updated.ClaimCommerce(claim);
                }
                return true;
            }
            return true;
        }
        private static MapNodeDefinition AdventureNode(MapDefinition map,string id)
        {if(map?.Nodes!=null)foreach(var node in map.Nodes)if(node!=null&&node.Id==id)return node;return null;}
        private string AdventureObjective()
        {
            var catalog=AdventureCatalog;
            var tracked = TrackedLocalJob(Progress.CurrentMapId);
            if (tracked != null)
            {
                if (!IsLocalJobActive(tracked)) return "Speak to " + catalog.FindActivity(tracked.OfferActivityId).Speaker + " about " + tracked.Title + ".";
                string next = NextLocalJobNode(tracked);
                if (Array.IndexOf(tracked.EncounterNodeIds, next) >= 0) return "Calm or befriend the creatures at the medicine landing.";
                return tracked.Title + ".";
            }
            if(PostgameUnlocked)
            {
                if(catalog?.Challenges!=null)foreach(var c in catalog.Challenges)if(c!=null&&c.TowerFloor>0&&!IsAdventureComplete(c.Id))return "The Concord endures · "+c.Title+" awaits in the Battle Tower. Champion and legendary investigations are available in your Journal.";
                return "The Concord endures · challenge the remaining champions, complete legendary investigations and meet the optional Concord superboss.";
            }
            if(MainStoryComplete)return "Ten voices, one home · gather at Home to hear the Concord epilogue with your companions.";
            if(PostgameRules.MainAdventureComplete(Progress))return "Complete the remaining world stories and required quests before the Concord Homecoming.";
            if(Progress.HasStoryFlag(AdventureFlags.Initialized)&&catalog?.Chapters!=null)
                foreach(var chapter in catalog.Chapters)if(chapter!=null&&chapter.MapId==Progress.CurrentMapId&&chapter.MainActivityIds!=null)
                    foreach(string id in chapter.MainActivityIds)if(!IsAdventureComplete(id)){var activity=catalog.FindActivity(id);if(activity!=null)return CampaignJournal.StopObjective(chapter,activity);}
            return CampaignJournal.Objective(Progress);
        }
    }
}
