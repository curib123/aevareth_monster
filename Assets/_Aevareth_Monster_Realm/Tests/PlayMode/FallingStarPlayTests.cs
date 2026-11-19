using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.PlayMode
{
    /// <summary>
    /// The Falling Star in a live course: the arrow and the question mark follow the active step through left and right turns, never
    /// follow where the player walks, survive a save and reload, and a finished step shows its change once.
    /// </summary>
    public sealed class FallingStarPlayTests
    {
        private const string World = "fs-play";

        // Three places. Step 1 is on the left, step 2 far to the right, step 3 back on the left.
        private sealed class Place : IDisposable
        {
            public string Folder, Path;
            public WorldSession Session;
            public RealmAdventureCatalog Catalog;
            public CommerceCatalog Commerce;
            public MapDefinition Map;
            public MonsterDefinition Monster;
            public GameObject OwnerObject, Course;
            public WorldMapScreen Owner;
            public PlatformerQuestGuide Guide;
            public PlatformerQuestMarker Marker;
            public Rigidbody2D Body;
            public PlatformerStoryPresentation Presentation;
            public readonly string[] Ids = { World + "-star-1", World + "-star-2", World + "-star-3" };
            public readonly float[] X = { 0f, 20f, -15f };

            public void Build(bool freeRoam = false)
            {
                Folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "aevareth-fs-play-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(Folder);
                Path = System.IO.Path.Combine(Folder, "world.json");
                File.WriteAllText(Path, "{\"version\":13,\"currentMapId\":\"" + World + "\",\"coins\":0,\"monsterHealth\":[{\"monsterId\":\"leafkit\",\"hp\":100}]}");
                Commerce = CommerceCatalog.CreateDefaults();
                Monster = ScriptableObject.CreateInstance<MonsterDefinition>();
                Monster.Id = "leafkit"; Monster.DisplayName = "Leafkit"; Monster.MaxHp = 100; Monster.Attack = 12;
                Monster.SkillProgression = new[] { BattleSkills.ForElement(Monster.Element)[0].Id };
                var beats = Enumerable.Range(0, 3).Select(i => new StoryBeat
                {
                    Id = Ids[i], Number = i + 1, WorldId = World, NodeId = "n" + (i + 1), Kind = StoryBeatKind.Talk, Speaker = "A",
                    Title = "Step " + (i + 1), Objective = "Go to place number " + (i + 1) + " now", Coins = 10, Response = new[] { "A: ok" },
                }).ToArray();
                Catalog = ScriptableObject.CreateInstance<RealmAdventureCatalog>();
                Catalog.Activities = beats.Select(FallingStarStory.CreateActivity).ToArray();
                Catalog.Chapters = new[] { new RealmChapter { MapId = World, MainActivityIds = Ids } };
                Catalog.Quests = new[] { new RealmQuest { Id = World + "-star", MapId = World, ActivityIds = Ids } };
                Map = ScriptableObject.CreateInstance<MapDefinition>();
                Map.Id = World;
                Map.Nodes = beats.Select(b => new MapNodeDefinition
                {
                    Id = b.NodeId, Title = b.Title, AdventureId = b.Id, AllowReplay = false, IsStory = true,
                    AdventureRequiredFlags = b.Number > 1 ? new[] { AdventureFlags.Done(Ids[b.Number - 2]) } : Array.Empty<string>(),
                }).ToArray();
                if (freeRoam)
                {
                    Catalog.Chapters[0].MainActivityIds = Array.Empty<string>();
                    Catalog.Quests = new[] { new RealmQuest
                    {
                        Id = "bank-job", MapId = World, OfferActivityId = Ids[0], ActivityIds = new[] { Ids[0], Ids[1] }
                    } };
                    Catalog.Activities[0].QuestId = Catalog.Activities[1].QuestId = "bank-job";
                }
                Load();
            }

            private void Load()
            {
                Session = new WorldSession(Path);
                Assert.That(Session.TryInitializeAdventure(Catalog, Commerce, "leafkit", new[] { Monster }), Is.True, Session.LastError);
                Session.SelectMap(Map);
            }

            /// <summary>A fresh app run over the same save: new session, new course, same files.</summary>
            public void Reload(float playerX)
            {
                Teardown();
                Load();
                Assemble(playerX);
            }

            public void Assemble(float playerX)
            {
                OwnerObject = new GameObject("Story owner");
                OwnerObject.SetActive(false);
                Owner = OwnerObject.AddComponent<WorldMapScreen>();
                Set(Owner, "_session", Session);
                Set(Owner, "_currentMap", Map);
                Course = new GameObject("Course");
                Course.SetActive(false);
                var view = Course.AddComponent<PlatformerAdventureView>();
                Set(view, "_owner", Owner);
                Presentation = Course.AddComponent<PlatformerStoryPresentation>();
                Set(Presentation, "_owner", Owner);
                var sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(.5f, 0f), 4f);
                var actors = new PlatformerStoryPresentation.Actor[3];
                for (int i = 0; i < 3; i++)
                {
                    var visual = new GameObject("Actor " + (i + 1));
                    visual.transform.SetParent(Course.transform);
                    visual.transform.position = new Vector3(X[i], 0f, 0f);
                    var art = new GameObject("Sprite").AddComponent<SpriteRenderer>();
                    art.transform.SetParent(visual.transform, false);
                    art.sprite = sprite;
                    var pointObject = new GameObject("Point " + (i + 1));
                    pointObject.transform.SetParent(Course.transform);
                    pointObject.transform.position = new Vector3(X[i], 0f, 0f);
                    pointObject.AddComponent<BoxCollider2D>().isTrigger = true;
                    var point = pointObject.AddComponent<PlatformerStoryPoint>();
                    Set(point, "_owner", Owner);
                    Set(point, "_worldId", World);
                    Set(point, "_locationId", "n" + (i + 1));
                    actors[i] = new PlatformerStoryPresentation.Actor { Visual = visual, Trigger = pointObject.GetComponent<Collider2D>(), WorldId = World, LocationId = "n" + (i + 1) };
                }
                Set(Presentation, "_actors", actors);
                var player = new GameObject("Player");
                player.transform.position = new Vector3(playerX, 0f, 0f);
                Body = player.AddComponent<Rigidbody2D>();
                Body.gravityScale = 0f;
                player.AddComponent<BoxCollider2D>();
                var markerObject = new GameObject("Marker");
                markerObject.transform.SetParent(Course.transform);
                var icon = markerObject.AddComponent<SpriteRenderer>();
                icon.sprite = sprite;
                Marker = markerObject.AddComponent<PlatformerQuestMarker>();
                Set(Marker, "_icon", icon);
                var guideObject = new GameObject("Guide");
                guideObject.SetActive(false);
                guideObject.transform.SetParent(Course.transform);
                Guide = guideObject.AddComponent<PlatformerQuestGuide>();
                Set(Guide, "_player", Body);
                Set(Guide, "_fade", guideObject.AddComponent<CanvasGroup>());
                Set(Guide, "_marker", Marker);
                Set(view, "_questGuide", Guide);
                guideObject.SetActive(true);
                Course.SetActive(true);
                view.Bind(Owner);
                // The owner stays inactive, like the other story tests: starting a real WorldMapScreen builds an app root and loads scenes.
            }

            public void Complete(int step)
            {
                var node = Map.Nodes[step - 1];
                var progress = Session.Progress;
                typeof(WorldProgress).GetMethod("SetCurrentNode", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
                    .Invoke(progress, new object[] { World, node.Id });
                Session.GetAdventureActivity(Map, node);
                Assert.That(Session.TryResolveAdventureActivity(Catalog, Ids[step - 1], FallingStarStory.ContinueChoice, "leafkit",
                    new[] { Monster }, Guid.NewGuid().ToString("N")), Is.True, Session.LastError);
            }

            public void MovePlayer(float x)
            {
                Body.position = new Vector2(x, 0f);
                Body.transform.position = new Vector3(x, 0f, 0f);
                Physics2D.SyncTransforms();
            }

            private void Teardown()
            {
                // Close the course first so the owner has nothing to suspend while it goes away.
                if (Course != null) { Course.SetActive(false); Object.Destroy(Course); }
                if (Body != null) Object.Destroy(Body.gameObject);
                if (OwnerObject != null) Object.Destroy(OwnerObject);
            }

            public void Dispose()
            {
                Teardown();
                if (Catalog != null) Object.Destroy(Catalog);
                if (Commerce != null) Object.Destroy(Commerce);
                if (Map != null) Object.Destroy(Map);
                if (Monster != null) Object.Destroy(Monster);
                if (Folder != null && Directory.Exists(Folder)) Directory.Delete(Folder, true);
            }
        }

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);

        private static IEnumerator Until(Func<bool> condition, string what, float seconds = 2f)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < until) yield return null;
            Assert.That(condition(), Is.True, what);
        }

        [UnityTest]
        public IEnumerator NearbyOfferClearsOnTheFrameThePlayerLeavesItsRange()
        {
            using (var place = new Place())
            {
                place.Build(freeRoam: true);
                place.Assemble(4.9f);
                yield return null;
                place.Guide.SendMessage("LateUpdate");
                Assert.That(place.Guide.MarkedLocationId, Is.EqualTo("n1"));
                place.MovePlayer(5.1f);
                place.Guide.SendMessage("LateUpdate");
                Assert.That(place.Guide.MarkedLocationId, Is.Null);
                Assert.That(place.Marker.Icon.enabled, Is.False);
                place.MovePlayer(4.9f);
                place.Guide.SendMessage("LateUpdate");
                Assert.That(place.Guide.MarkedLocationId, Is.EqualTo("n1"));
                Assert.That(place.Marker.Anchor.x, Is.EqualTo(place.X[0]).Within(.1f));
            }
        }

        [UnityTest]
        public IEnumerator TheArrowAndTheQuestionMarkAlwaysPointAtTheActiveStepWhateverWayThePlayerWalks()
        {
            using (var place = new Place())
            {
                place.Build();
                place.Assemble(5f);
                // Step 1 is behind the player on the left: the arrow points left and only step 1's character is marked.
                place.Guide.RefreshTarget();
                yield return Until(() => place.Guide.MarkedLocationId == "n1", "The question mark is over the first step's character.");
                Assert.That(place.Guide.CurrentAim, Is.EqualTo(PlatformerQuestGuide.Aim.Left));
                Assert.That(place.Marker.Anchor.x, Is.EqualTo(place.X[0]).Within(.5f));

                // Walking right, straight past the later steps, changes nothing and completes nothing.
                place.MovePlayer(40f);
                place.Guide.RefreshTarget();
                yield return null; yield return null;
                Assert.That(place.Guide.MarkedLocationId, Is.EqualTo("n1"),
                    "marker showing=" + place.Marker.IsShowing + " travelling=" + place.Owner.IsTravelling + " modal=" + place.Owner.IsModalOpen +
                    " loading=" + place.Owner.IsLoading + " hasTarget=" + place.Guide.HasTarget + " map=" + place.Owner.CurrentMap?.Id +
                    " step2done=" + place.Session.IsAdventureComplete(place.Ids[1]) + " node=" + place.Session.GetCurrentNode(place.Map)?.Id);
                Assert.That(place.Guide.CurrentAim, Is.EqualTo(PlatformerQuestGuide.Aim.Left));
                Assert.That(place.Session.IsAdventureComplete(place.Ids[1]), Is.False);

                // Finishing step 1 moves both to step 2, which now lies ahead on the right.
                place.MovePlayer(5f);
                place.Complete(1);
                place.Guide.RefreshTarget();
                yield return Until(() => place.Guide.MarkedLocationId == "n2", "The question mark moved to step 2.");
                yield return null;
                Assert.That(place.Guide.CurrentAim, Is.EqualTo(PlatformerQuestGuide.Aim.Right));
                Assert.That(place.Marker.Anchor.x, Is.EqualTo(place.X[1]).Within(.5f));

                // Step 3 is back on the left: the arrow turns around, the mark leaves step 2 and nobody else is marked.
                place.Complete(2);
                place.MovePlayer(25f);
                place.Guide.RefreshTarget();
                yield return Until(() => place.Guide.MarkedLocationId == "n3", "The question mark moved back to the left.");
                yield return null;
                Assert.That(place.Guide.CurrentAim, Is.EqualTo(PlatformerQuestGuide.Aim.Left));
                Assert.That(place.Marker.Anchor.x, Is.EqualTo(place.X[2]).Within(.5f));

                // All done: nothing is marked and the arrow rests.
                place.Complete(3);
                place.Guide.RefreshTarget();
                yield return Until(() => place.Guide.MarkedLocationId == null, "No question mark once the story is finished.");
                Assert.That(place.Guide.HasTarget, Is.False);
            }
        }

        [UnityTest]
        public IEnumerator SavingAndReloadingMidBacktrackRestoresTheSameTargetAndMark()
        {
            using (var place = new Place())
            {
                place.Build();
                place.Assemble(0f);
                place.Complete(1);
                place.Complete(2);
                place.MovePlayer(30f);
                place.Guide.RefreshTarget();
                yield return Until(() => place.Guide.MarkedLocationId == "n3", "Step 3 (behind the player) is marked.");

                // A new app run over the same save, with the player still far on the right.
                place.Reload(30f);
                place.Guide.RefreshTarget();
                yield return Until(() => place.Guide.MarkedLocationId == "n3", "The same step is marked after loading.");
                yield return null;
                Assert.That(place.Guide.CurrentAim, Is.EqualTo(PlatformerQuestGuide.Aim.Left));
                Assert.That(place.Session.IsAdventureComplete(place.Ids[0]), Is.True);
                Assert.That(place.Session.IsAdventureComplete(place.Ids[2]), Is.False);
            }
        }

        [UnityTest]
        public IEnumerator OnlyTheActiveStepsCharacterIsShownAndFinishedOnesLeave()
        {
            using (var place = new Place())
            {
                place.Build();
                place.Assemble(0f);
                yield return null; yield return null;
                var actors = Enumerable.Range(1, 3).Select(i => place.Course.transform.Find("Actor " + i).gameObject).ToArray();
                Assert.That(actors.Select(a => a != null && a.activeSelf), Is.EqualTo(new[] { true, false, false }), "Only the first step's character is out.");
                place.Complete(1);
                yield return null; yield return null;
                Assert.That(actors.Select(a => a != null && a.activeSelf), Is.EqualTo(new[] { false, true, false }));
            }
        }

        [UnityTest]
        public IEnumerator AFinishedStepShowsItsChangeOnceAndALaterVisitJustShowsTheSavedState()
        {
            using (var place = new Place())
            {
                place.Build();
                place.Assemble(0f);
                // A prop: a solid obstacle before step 1, gone after it.
                var holder = new GameObject("Prop");
                holder.transform.SetParent(place.Course.transform);
                var before = new GameObject("Before").AddComponent<SpriteRenderer>();
                var after = new GameObject("After").AddComponent<SpriteRenderer>();
                before.transform.SetParent(holder.transform); after.transform.SetParent(holder.transform);
                before.sprite = after.sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(.5f, 0f), 4f);
                var solid = before.gameObject.AddComponent<BoxCollider2D>();
                var prop = holder.AddComponent<PlatformerStoryProp>();
                Set(prop, "_steps", new[] { place.Ids[0] });
                Set(prop, "_stages", new[]
                {
                    new PlatformerStoryProp.Stage { Show = new[] { before.gameObject }, Solid = new Collider2D[] { solid } },
                    new PlatformerStoryProp.Stage { Show = new[] { after.gameObject } },
                });
                Set(prop, "_transitionSeconds", .3f);
                // The course view tracks the props it bound; bind again so it knows this one.
                place.Course.GetComponent<PlatformerAdventureView>().Bind(place.Owner);
                Assert.That(before.gameObject.activeSelf && solid.enabled && !after.gameObject.activeSelf, Is.True, "Before the step, the obstacle stands and blocks.");

                place.Complete(1);
                Assert.That(place.Session.HasPendingStoryChange(place.Ids[0]), Is.True);
                yield return Until(() => prop.IsTransitioning, "The change plays in front of the player.");
                yield return Until(() => prop.IsSettled && !before.gameObject.activeSelf && after.gameObject.activeSelf, "The change ends in the after look.", 3f);
                Assert.That(solid.enabled, Is.False, "The obstacle no longer blocks.");
                yield return Until(() => !place.Session.HasPendingStoryChange(place.Ids[0]), "The change is not replayed: it is forgotten once shown.");

                // Next visit (a reload): the saved state appears at once, with no animation.
                prop.BindOwner(place.Owner);
                Assert.That(prop.IsTransitioning, Is.False);
                Assert.That(!before.gameObject.activeSelf && after.gameObject.activeSelf, Is.True);
            }
        }
    }
}
