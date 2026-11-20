using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        [UnityTest, Timeout(300000)]
        public IEnumerator TheLocalRemedyIsVisibleWhileTheFinalConflictRemainsUnresolved(
            [ValueSource(typeof(RealmAdventureContent), nameof(RealmAdventureContent.WorldIds))] string worldId)
        {
            ValidationSession.RequireSafeStorage();
            var story = FallingStarStory.Find(worldId);
            SeedRestorationChapter(story,false);
            yield return OpenMap();
            var map = CurrentMapScreen().CurrentMap;
            var course = ActiveCampaignCourse();
            var local = course.transform.Find("Local restorations/Local crisis").GetComponent<PlatformerStoryProp>();
            var final = course.transform.Find("Local restorations/Recovered landmark").GetComponent<PlatformerStoryProp>();
            Assert.That(local.ShownStage,Is.Zero);
            Assert.That(final.ShownStage,Is.Zero);
            yield return CaptureRestoration(course,local,worldId+"-local-crisis-before");
            FinishStepAsFixture(map,2);
            yield return WaitFor(()=>local.ShownStage==1 && !local.IsTransitioning,worldId+" locally restored",15f);
            Assert.That(local.transform.Find("Local remedy").gameObject.activeInHierarchy,Is.True);
            Assert.That(local.transform.Find("Unresolved source").gameObject.activeInHierarchy,Is.True);
            Assert.That(final.ShownStage,Is.Zero);
            yield return CaptureRestoration(course,local,worldId+"-local-crisis-partial");
            if (worldId == "verdant-reach") yield return CheckSpringButterfly(course,local);
            AppRoot.Instance.ReloadJourneyFromDisk();
            yield return ReloadExploration();
            course = ActiveCampaignCourse();
            local = course.transform.Find("Local restorations/Local crisis").GetComponent<PlatformerStoryProp>();
            Assert.That(local.ShownStage,Is.EqualTo(1));
            Assert.That(local.IsTransitioning,Is.False);
        }

        private static IEnumerator CheckSpringButterfly(PlatformerAdventureView course, PlatformerStoryProp local)
        {
            var perch = local.transform.Find("Local remedy/Butterfly resting at the flowing spring");
            var art = perch.GetComponentInChildren<SpriteRenderer>();
            var camera = course.CourseCamera;
            var follow = camera.GetComponent<PlatformerCamera>();
            var saved = camera.transform.position;
            follow.enabled = false;
            try
            {
                camera.transform.position = new Vector3(perch.position.x,perch.position.y,saved.z);
                float right = float.MinValue, left = float.MaxValue;
                var wings = new System.Collections.Generic.HashSet<Sprite>();
                float until = Time.realtimeSinceStartup + 12f;
                while (Time.realtimeSinceStartup < until && (right - left < 1.2f || wings.Count < 3))
                {
                    yield return null;
                    right = Mathf.Max(right,perch.localPosition.x);
                    left = Mathf.Min(left,perch.localPosition.x);
                    wings.Add(art.sprite);
                }
                Assert.That(right-left,Is.GreaterThan(1.2f),"The butterfly approaches and lands on its spring perch.");
                Assert.That(wings.Count,Is.GreaterThanOrEqualTo(3),"Authored wing poses alternate during the approach.");
            }
            finally
            {
                camera.transform.position = saved;
                follow.enabled = true;
            }
        }

        private static void SeedRestorationChapter(StoryWorld story, bool beforeGuardian)
        {
            var flags = story.Beats.Take(beforeGuardian ? 5 : 1).Select(b => AdventureFlags.Done(b.Id));
            if (beforeGuardian) flags = flags.Concat(LocalAdventure.Investigations(story.Index).Select(t => AdventureFlags.Done(t.Id(story.Id))))
                .Concat(new[]{story.Id+"-shrine"});
            flags = flags.Concat(new[]{"adventure-system-initialized", "adventure-expanded-journey", FallingStarStory.MigratedFlag});
            string completed = beforeGuardian ? story.Id+"/arrival\",\""+story.Id+"/shrine" : story.Id+"/arrival";
            File.WriteAllText(WorldPath, "{\"version\":" + WorldSession.CurrentSaveVersion + ",\"currentMapId\":\""+story.Id+"\",\"monsterExperience\":[{\"monsterId\":\"flampio\",\"experience\":"+MonsterGrowth.MaxExperience+"}],\"currentNodes\":[{\"mapId\":\""+
                story.Id+"\",\"nodeId\":\"arrival\"}],\"completedNodes\":[\""+completed+
                "\"],\"storyFlags\":[\""+string.Join("\",\"", flags)+"\"]}");
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator EachLocalRepairAndGuardianTransformSurvivesAColdCourseRevisit(
            [ValueSource(typeof(RealmAdventureContent), nameof(RealmAdventureContent.WorldIds))] string worldId)
        {
            ValidationSession.RequireSafeStorage();
            // Start just before the Guardian. The awards below use normal session entry and commit.
            var story = FallingStarStory.Find(worldId);
            SeedRestorationChapter(story,true);
            yield return OpenMap();
            var map = CurrentMapScreen().CurrentMap;
            var catalog = RealmAdventureCatalog.Load();
            var world = AppRoot.Instance.World;
            string starter = AppRoot.Instance.Profile.StarterId;
            var monsters = Resources.FindObjectsOfTypeAll<MonsterDefinition>();
            var course = ActiveCampaignCourse();
            var root = course.transform.Find("Local restorations");
            void Travel(string id)
            {
                if (world.GetCurrentNode(map)?.Id == id) return;
                Assert.That(world.TryBeginPlatformerTravel(map,id), Is.True, id+" "+world.LastError);
                Assert.That(world.ArriveAtNode(), Is.True, world.LastError);
            }
            void Answer(string id, string choice)
            {
                var activity = catalog.FindActivity(id);
                Travel(activity.NodeId);
                Assert.That(world.TryResolveAdventureActivity(catalog, id, choice, starter, monsters,
                    Guid.NewGuid().ToString("N")), Is.True, id+" "+world.LastError);
            }
            var finale = root.Find("Recovered landmark").GetComponent<PlatformerStoryProp>();
            Assert.That(finale.ShownStage, Is.Zero);
            yield return CaptureRestoration(course, finale, worldId+"-guardian-before");
            foreach (var task in LocalAdventure.Jobs(story.Index))
            {
                var job = catalog.FindQuest(task.Id(worldId));
                var prop = root.Find(task.Key).GetComponent<PlatformerStoryProp>();
                Assert.That(prop.ShownStage, Is.Zero, task.Key);
                Assert.That(prop.transform.Find("Restored").gameObject.activeInHierarchy, Is.False);
                yield return CaptureRestoration(course, prop, worldId+"-"+task.Key+"-before");
                Assert.That(world.TryTrackLocalJob(job.Id,true), Is.True,world.LastError);
                yield return null;
                AssertRestorationMarker(course,worldId,task.GiverNode);
                Answer(job.OfferActivityId, "accept");
                yield return null;
                AssertRestorationMarker(course,worldId,world.NextLocalJobNode(job));
                yield return WaitFor(() => prop.ShownStage == 1 && !prop.IsTransitioning, task.Key+" working", 15f);
                Assert.That(prop.transform.Find("Working resident").gameObject.activeInHierarchy, Is.True);
                yield return CaptureRestoration(course, prop, worldId+"-"+task.Key+"-working");
                if (task == LocalAdventure.Jobs(story.Index)[0])
                {
                    // The path is scoped by RequireSafeStorage. A directory occupying the document prevents commit.
                    string original = WorldPath+"."+Guid.NewGuid().ToString("N")+".held";
                    var beforeFailure = world.Progress;
                    File.Move(WorldPath,original);
                    try
                    {
                        Directory.CreateDirectory(WorldPath);
                        Assert.That(world.TryAbandonLocalJob(job.Id),Is.False,"A failed disk write must retain the accepted job.");
                    }
                    finally
                    {
                        if (Directory.Exists(WorldPath)) Directory.Delete(WorldPath);
                        File.Move(original,WorldPath);
                    }
                    Assert.That(world.Progress,Is.SameAs(beforeFailure));
                    yield return null;
                    AssertRestorationMarker(course,worldId,world.NextLocalJobNode(job));
                    Assert.That(world.TryAbandonLocalJob(job.Id),Is.True,world.LastError);
                    yield return null;
                    AssertRestorationMarker(course,worldId,ExplorationGuidance.Destination(world,map).Id);
                    Answer(job.OfferActivityId,"accept");
                    yield return null;
                    AssertRestorationMarker(course,worldId,world.NextLocalJobNode(job));
                }
                foreach (string slot in job.EncounterNodeIds ?? Array.Empty<string>())
                {
                    Travel(slot);
                    Assert.That(world.VisitNode(map, slot, 17), Is.EqualTo(NodeVisitResult.Battle), world.LastError);
                    Assert.That(world.ResolveEncounter(true, false), Is.True, world.LastError);
                    yield return null;
                    AssertRestorationMarker(course,worldId,world.NextLocalJobNode(job));
                }
                Answer(task.Id(worldId), "restore");
                yield return null;
                AssertRestorationMarker(course,worldId,ExplorationGuidance.Destination(world,map).Id);
                if (task.Key == "shelter-flue")
                    yield return CaptureRestoration(course, prop, worldId+"-"+task.Key+"-crossfade", duringTransition: true);
                yield return WaitFor(() => prop.ShownStage == 2 && !prop.IsTransitioning, task.Key+" finished", 15f);
                AssertRestoredLocal(prop, task.Key);
                yield return CaptureRestoration(course, prop, worldId+"-"+task.Key+"-after");
            }
            Travel("guardian");
            Assert.That(world.VisitNode(map, "guardian", 19), Is.EqualTo(NodeVisitResult.Battle),world.LastError);
            WinRestorationGuardian(world,starter,monsters);
            yield return WaitFor(() => finale.ShownStage == 1 && !finale.IsTransitioning, worldId+" restored",15f);
            Assert.That(finale.transform.Find("Restored district").gameObject.activeInHierarchy,Is.True);
            Assert.That(ActorAt(course,"guardian").Visual.activeInHierarchy,Is.False);
            yield return CaptureRestoration(course, finale, worldId+"-guardian-after");

            // Drop the in-memory authority as well as the course; read the production-format test document again.
            AppRoot.Instance.ReloadJourneyFromDisk();
            yield return ReloadExploration();
            course = ActiveCampaignCourse();
            root = course.transform.Find("Local restorations");
            foreach (var task in LocalAdventure.Jobs(story.Index))
            {
                Assert.That(AppRoot.Instance.World.IsLocalJobFinished(catalog.FindQuest(task.Id(worldId))), Is.True, task.Key);
                var prop = root.Find(task.Key).GetComponent<PlatformerStoryProp>();
                AssertRestoredLocal(prop, task.Key);
                yield return CaptureRestoration(course, prop, worldId+"-"+task.Key+"-revisit");
            }
            finale = root.Find("Recovered landmark").GetComponent<PlatformerStoryProp>();
            Assert.That(finale.ShownStage, Is.EqualTo(1));
            Assert.That(finale.IsTransitioning, Is.False);
            AssertRestorationMarker(course,worldId,ExplorationGuidance.Destination(AppRoot.Instance.World,map).Id);
            Assert.That(ActorAt(course,"guardian").Visual.activeInHierarchy,Is.False);
            yield return CaptureRestoration(course, finale, worldId+"-guardian-revisit");
            var returnedRemedy = root.Find("Local crisis").GetComponent<PlatformerStoryProp>();
            Assert.That(returnedRemedy.ShownStage, Is.EqualTo(2));
            Assert.That(returnedRemedy.transform.Find("Unresolved source").gameObject.activeInHierarchy,Is.False);
            yield return CaptureRestoration(course,returnedRemedy,worldId+"-local-crisis-restored");
        }

        private static void WinRestorationGuardian(WorldSession world, string starter, MonsterDefinition[] monsters)
        {
            var node = world.Encounter.Node;
            string guardian = world.Encounter.Enemy.Id;
            // This is a presentation fixture. Keep combat balance in its role-appropriate first-clear trials.
            var strongLead = UnityEngine.Object.Instantiate(monsters.First(m=>m.Id == starter));
            strongLead.Attack = 10000;
            var catalog = monsters.Select(m=>m.Id == starter ? strongLead : m).ToArray();
            try
            {
                Assert.That(world.TryBindEncounterCompanion(starter,starter,catalog),Is.True,world.LastError);
                var battle = world.CreateBattle(starter,catalog,19);
                for (int turn = 0; !battle.IsOver && turn < 30; turn++)
                    Assert.That(world.TryBattleAttack(battle),Is.True,world.LastError);
                Assert.That(battle.IsOver && battle.Victory,Is.True,guardian+" Guardian victory");
            }
            finally { UnityEngine.Object.Destroy(strongLead); }
            Assert.That(world.HasUnclaimedGuardianReward(node),Is.False,guardian);
            Assert.That(world.Progress.CapturedMonsterIds,Does.Contain(guardian));
        }

        private static void AssertRestorationMarker(PlatformerAdventureView course,string worldId,string expected)
        {
            var guide = course.GetComponentInChildren<PlatformerQuestGuide>();
            Assert.That(guide.GuidedLocationId,Is.EqualTo(expected),worldId+" guided destination");
            Assert.That(guide.MarkedLocationId,Is.EqualTo(expected),worldId+" visible quest marker");
            Assert.That(guide.Marker.Icon.enabled && guide.Marker.Icon.gameObject.activeInHierarchy,Is.True,expected);
            Bounds bounds;
            var presentation = course.GetComponent<PlatformerStoryPresentation>();
            if (!presentation.TryGetVisibleBounds(worldId,expected,out bounds))
            {
                var owner = course.GetComponentsInChildren<PlatformerStoryProp>(true)
                    .FirstOrDefault(prop => prop.MarkerLocationId == expected && prop.TryGetShownBounds(out _));
                Assert.That(owner,Is.Not.Null,expected+" should have visible artwork above which to place a marker");
                Assert.That(owner.TryGetShownBounds(out bounds),Is.True);
            }
            Assert.That(Vector2.Distance(guide.Marker.Anchor,new Vector2(bounds.center.x,bounds.max.y)),
                Is.LessThan(.25f),worldId+"/"+expected+" marker anchor must follow the current body or worksite");
        }

        private static void AssertRestoredLocal(PlatformerStoryProp prop, string key)
        {
            Assert.That(prop.ShownStage, Is.EqualTo(2), key);
            Assert.That(prop.transform.Find("Damaged").gameObject.activeInHierarchy, Is.False, key);
            var restored = prop.transform.Find("Restored");
            Assert.That(restored.gameObject.activeInHierarchy, Is.True, key);
            Assert.That(restored.childCount, Is.GreaterThan(1), key+" must show its authored outcome beyond the repaired picture");
            Assert.That(prop.GetComponent<PlatformerRestorationMotion>(), Is.Not.Null, key);
            foreach (var deck in restored.GetComponentsInChildren<BoxCollider2D>(true))
                Assert.That(deck.isActiveAndEnabled && deck.usedByEffector, Is.True, key+" restored crossing");
        }

        private static bool ResidentArtworkInView(Camera camera, SpriteRenderer artwork)
        {
            if (artwork == null || !artwork.enabled || !artwork.gameObject.activeInHierarchy || artwork.sprite == null ||
                artwork.color.a <= .01f) return false;
            var bounds = artwork.bounds;
            var lower = camera.WorldToViewportPoint(bounds.min);
            var upper = camera.WorldToViewportPoint(bounds.max);
            return upper.z > 0f && lower.x < 1f && upper.x > 0f && lower.y < 1f && upper.y > 0f;
        }

        private static void AssertSingleVisibleResident(PlatformerAdventureView course, PlatformerStoryProp prop,
            bool duringTransition)
        {
            var camera = course.CourseCamera;
            var residents = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            int stagedBodies = 0;
            void Count(string identity, SpriteRenderer[] artwork)
            {
                if (string.IsNullOrEmpty(identity) || !artwork.Any(sprite => ResidentArtworkInView(camera, sprite))) return;
                stagedBodies++;
                residents.TryGetValue(identity, out int visible);
                residents[identity] = visible + (artwork.Any(sprite => !sprite.forceRenderingOff &&
                    ResidentArtworkInView(camera, sprite)) ? 1 : 0);
            }

            var worker = prop.transform.Find("Working resident");
            if (worker != null)
            {
                var activity = RealmAdventureCatalog.Load().FindActivity(prop.Steps[prop.Steps.Length-1]);
                Count(activity?.Speaker, worker.GetComponentsInChildren<SpriteRenderer>());
            }

            var motion = prop.GetComponent<PlatformerRestorationMotion>();
            if (motion != null)
            {
                var tracks = (PlatformerRestorationMotion.Track[])typeof(PlatformerRestorationMotion)
                    .GetField("_tracks",NonPublicInstance).GetValue(motion);
                foreach (var track in tracks)
                {
                    if (string.IsNullOrEmpty(track.Resident) || track.Artwork == null || track.Part == null ||
                        tracks.Any(parent => parent.Part != null && parent.Part != track.Part &&
                            string.Equals(parent.Resident, track.Resident, StringComparison.OrdinalIgnoreCase) &&
                            track.Part.IsChildOf(parent.Part))) continue;
                    Count(track.Resident, track.Part.GetComponentsInChildren<SpriteRenderer>());
                    var world = FallingStarStory.Find(prop.WorldId);
                    if (prop.ShownStage == 2 && ResidentArtworkInView(camera, track.Artwork) &&
                        !world.Beats.Any(beat => beat.Speaker == track.Resident))
                    {
                        Assert.That(track.Artwork.forceRenderingOff,Is.False,prop.name+" must show "+track.Resident+" at the repaired worksite");
                        AssertTradeArtwork(course,prop,track);
                        var job = LocalAdventure.Jobs(world.Index).FirstOrDefault(task=>task.Key == prop.name);
                        if (job != null)
                        {
                            var oldGiver = ActorAt(course,job.GiverNode);
                            Assert.That(oldGiver.Visual.activeInHierarchy || oldGiver.Trigger.enabled,Is.False,
                                prop.name+" no longer has a resident or an offer trigger at the former giver's spot");
                        }
                    }
                }
            }
            if (duringTransition)
                Assert.That(stagedBodies, Is.EqualTo(2), "Both stage bodies must overlap in the camera during the crossfade.");

            var cast = CourseActors(course);
            foreach (var resident in residents)
            {
                int visibleCast = cast.Count(actor => actor.Visual != null &&
                    string.Equals(actor.Identity, resident.Key, StringComparison.OrdinalIgnoreCase) &&
                    actor.Visual.GetComponentsInChildren<SpriteRenderer>().Any(sprite => !sprite.forceRenderingOff &&
                        ResidentArtworkInView(camera, sprite)));
                if (duringTransition)
                    Assert.That(resident.Value + visibleCast, Is.EqualTo(1), prop.name+" should show one "+resident.Key);
                else
                    Assert.That(resident.Value + visibleCast, Is.LessThanOrEqualTo(1), prop.name+" duplicates "+resident.Key);
            }
        }

        private static void AssertTradeArtwork(PlatformerAdventureView course,PlatformerStoryProp site,
            PlatformerRestorationMotion.Track resident)
        {
            int variant = site.name switch
            {
                "shelter-flue" => 2,
                "station-lamp" or "supply-sled" => 3,
                "windsock" or "medicine-landing" => 4,
                _ => 0
            };
            if (variant == 0 || resident.Movement != PlatformerRestorationMotion.Action.Walk) return;
            var chapter = FallingStarStory.Find(site.WorldId);
            var job = LocalAdventure.Jobs(chapter.Index).Single(j=>j.Key == site.name);
            var body = resident.Artwork.sprite;
            Assert.That(body.name,Is.EqualTo("SupportChibi"+variant),site.name+" regional body");
            var giver = ActorAt(course,job.GiverNode);
            Assert.That(giver.Visual.GetComponentsInChildren<SpriteRenderer>(true).Any(s=>s.sprite==body),Is.True);
            Assert.That(site.transform.Find("Working resident").GetComponentInChildren<SpriteRenderer>(true).sprite,Is.EqualTo(body));
            foreach (var actor in CourseActors(course))
            {
                if (actor.Visual == null || !actor.Visual.activeInHierarchy) continue;
                foreach (var other in actor.Visual.GetComponentsInChildren<SpriteRenderer>())
                {
                    if (!other.enabled || other.forceRenderingOff || other.sprite != body) continue;
                    var screen = course.CourseCamera.WorldToViewportPoint(other.bounds.center);
                    Assert.That(screen.z > 0f && screen.x >= 0f && screen.x <= 1f && screen.y >= 0f && screen.y <= 1f,
                        Is.False,site.name+" shares its local worker artwork with nearby "+actor.LocationId);
                }
            }
            var dialogue = Resources.Load<StoryDialogueCatalog>(StoryDialogueCatalog.ResourcePath);
            string id = "activity/"+job.Id(chapter.Id);
            foreach (string key in new[] {id+"-offer/prompt",id+"/response/restore"})
            {
                var line = dialogue.Resolve(key,null,null,null).Single();
                Assert.That(line.Speaker,Is.EqualTo(job.Speaker));
                var face = dialogue.PortraitFor(line);
                Assert.That(face.name,Is.EqualTo("SupportPortrait"+variant));
                Assert.That(face.texture,Is.SameAs(body.texture),"Body and portrait must be the same local cast.");
            }
        }

        private static IEnumerator CaptureRestoration(PlatformerAdventureView course, PlatformerStoryProp prop, string name,
            bool duringTransition = false)
        {
            string output = Environment.GetEnvironmentVariable("AEVARETH_RESTORATION_EVIDENCE");
            bool record = !string.IsNullOrWhiteSpace(output);
            string directory = record ? Path.GetFullPath(output) : null;
            if (record)
            {
                Assert.That(directory.StartsWith(Path.GetFullPath(Application.dataPath),StringComparison.OrdinalIgnoreCase),Is.False);
                Directory.CreateDirectory(directory);
            }
            var camera = course.CourseCamera;
            var position = camera.transform.position;
            var target = camera.targetTexture;
            var active = RenderTexture.active;
            var follow = camera.GetComponent<PlatformerCamera>();
            bool wasFollowing = follow.enabled;
            var image = record ? new Texture2D(540,960,TextureFormat.RGB24,false) : null;
            var frame = record ? RenderTexture.GetTemporary(540,960,24) : null;
            var courseLayers = course.GetComponentsInChildren<PlatformerParallax>(true);
            var sync = typeof(PlatformerParallax).GetMethod("ApplyCameraMotion", NonPublicInstance);
            try
            {
                follow.enabled = false;
                camera.transform.position = new Vector3(prop.transform.position.x, prop.transform.position.y+1.55f, position.z);
                // Allow the visible residents and their restored-site substitutes to see the actual camera.
                if (duringTransition)
                    yield return WaitFor(() => prop.IsTransitioning && prop.RestorationProgress >= .25f, name, 15f);
                else
                    yield return null;
                AssertSingleVisibleResident(course, prop, duringTransition);
                if (!record) yield break;
                camera.targetTexture = frame;
                foreach (var layer in courseLayers) sync.Invoke(layer,null);
                camera.Render();
                RenderTexture.active = frame;
                image.ReadPixels(new Rect(0,0,540,960),0,0);
                image.Apply();
                File.WriteAllBytes(Path.Combine(directory, name+".png"),image.EncodeToPNG());
            }
            finally
            {
                follow.enabled = wasFollowing;
                camera.transform.position = position;
                camera.targetTexture = target;
                RenderTexture.active = active;
                foreach (var layer in courseLayers) sync.Invoke(layer,null);
                if (frame != null) RenderTexture.ReleaseTemporary(frame);
                if (image != null) UnityEngine.Object.Destroy(image);
            }
        }
    }
}
