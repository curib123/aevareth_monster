using System;
using System.Collections.Generic;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;
using Motion = Aevareth.UI.PlatformerRestorationMotion;

namespace Aevareth.Editor
{
    public static partial class LocalAdventureAuthoring
    {
        private const string DetailsPath = Root + "Art/Worlds/Platformer/Adventure/restoration-details.png";
        private static readonly string[] DetailNames = { "open-gate", "open-refuge", "reading-alcove", "daisies",
            "brazier", "reeds", "hare", "frog", "sail", "organ", "smoke", "aurora", "pointer", "star", "beam", "roses" };

        [MenuItem("Tools/Aevareth/Story/Fit Verdant Groundskeeper Artwork")]
        public static void FitVerdantGroundskeeperArtwork()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Run this explicit tool in an isolated batch Editor.");
            ApplyCourse(FallingStarStory.Find("verdant-reach"), null, null, (course, world, damaged, restored) =>
            {
                var job = LocalAdventure.Jobs(world.Index).Single(task => task.Key == "boardwalk");
                var actors = new SerializedObject(course.GetComponent<PlatformerStoryPresentation>()).FindProperty("_actors");
                var giver = (GameObject)Actor(actors, job.GiverNode).FindPropertyRelative("Visual").objectReferenceValue;
                FitGroundskeeperArtwork(giver);
            });
        }

        private static void FitGroundskeeperArtwork(GameObject visual)
        {
            const float height = 1.8f;
            var artwork = visual.transform.Find("Artwork");
            var body = artwork.Find("Sprite").GetComponent<SpriteRenderer>();
            var bounds = body.sprite.bounds;
            float scale = height / bounds.size.y;

            // The idle clip keys the Sprite's local scale, so the parent owns the standing size.
            body.transform.localScale = Vector3.one;
            artwork.localScale = Vector3.one * scale;
            artwork.localPosition = new Vector3(-bounds.center.x * scale, -bounds.min.y * scale, 0f);

            var label = visual.transform.Find("Location Label");
            var shadow = visual.transform.Find("Location Label Shadow");
            var shadowOffset = shadow.localPosition - label.localPosition;
            label.localPosition = new Vector3(0f, height + .25f, label.localPosition.z);
            shadow.localPosition = label.localPosition + shadowOffset;
        }

        [MenuItem("Tools/Aevareth/Story/Apply Authored Restoration Scenes")]
        public static void ApplyRestorationScenes()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Run this explicit tool in an isolated batch Editor.");
            var damaged = Import("damaged");
            var restored = Import("restored");
            foreach (var world in FallingStarStory.Worlds) ApplyCourse(world, damaged, restored);
            AssetDatabase.SaveAssets();
            Debug.Log("RESTORATION_SCENES_AUTHORED 10 worlds, 22 local jobs");
        }

        [MenuItem("Tools/Aevareth/Story/Apply Local Crisis Stages")]
        public static void ApplyLocalCrisisStages()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Run this explicit tool in an isolated batch Editor.");
            var damaged = Import("damaged");
            var restored = Import("restored");
            foreach (var world in FallingStarStory.Worlds) ApplyCourse(world, damaged, restored, DressLocalCrisis);
            AssetDatabase.SaveAssets();
            Debug.Log("LOCAL_CRISIS_STAGES_AUTHORED 10 worlds");
        }

        [MenuItem("Tools/Aevareth/Story/Relocate Residents At Repaired Worksites")]
        public static void RelocateRestoredResidents()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Run this explicit tool in an isolated batch Editor.");
            foreach (var world in FallingStarStory.Worlds)
                ApplyCourse(world,null,null,(course,chapter,damaged,restored) => ReleaseRelocatedGivers(course,chapter));
            Debug.Log("RESTORED_RESIDENTS_RELOCATED 10 courses");
        }

        private static void ReleaseRelocatedGivers(PlatformerAdventureView course, StoryWorld world)
        {
            var presentation = new SerializedObject(course.GetComponent<PlatformerStoryPresentation>());
            var actors = presentation.FindProperty("_actors");
            var root = course.transform.Find("Local restorations");
            foreach (var job in LocalAdventure.Jobs(world.Index))
            {
                var motion = new SerializedObject(root.Find(job.Key).GetComponent<Motion>());
                var tracks = motion.FindProperty("_tracks");
                for (int i=0; i<tracks.arraySize; i++)
                {
                    if (tracks.GetArrayElementAtIndex(i).FindPropertyRelative("Resident").stringValue != job.Speaker) continue;
                    // The same resident now works at the repaired site. Other speaking roles keep their own conditions.
                    Actor(actors,job.GiverNode).FindPropertyRelative("StaysAfterStepId").stringValue = string.Empty;
                    break;
                }
            }
            presentation.ApplyModifiedPropertiesWithoutUndo();
        }

        [MenuItem("Tools/Aevareth/Story/Align Reopened Doorsteps")]
        public static void AlignReopenedDoorsteps()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Run this explicit tool in an isolated batch Editor.");
            foreach (var world in FallingStarStory.Worlds.Where(w => w.Index == 6 || w.Index == 7))
                ApplyCourse(world,null,null,(course,chapter,damaged,restored) =>
                {
                    foreach (var job in LocalAdventure.Jobs(chapter.Index))
                    {
                        var repaired = course.transform.Find("Local restorations/"+job.Key+"/Restored");
                        if (repaired.Find("Opened landing") != null) AlignDoorstep(repaired,job.Key);
                    }
                });
            Debug.Log("REOPENED_DOORSTEPS_ALIGNED three landings");
        }

        private static void AlignDoorstep(Transform repaired,string job)
        {
            var landing = repaired.Find("Opened landing");
            var slab = landing.GetComponent<BoxCollider2D>();
            var at = landing.localPosition;
            // The gate sits on an existing supported discovery or road. Its doorstep extends that same floor.
            at.y = -slab.offset.y - slab.size.y * .5f;
            landing.localPosition = at;
            var visitor = repaired.Find(job == "sundial" ? "Reader visiting the alcove" :
                job == "gate-latch" ? "Visitor through the open gate" : "Refuge caretaker");
            var feet = visitor.localPosition;
            feet.y = 0f;
            visitor.localPosition = feet;
        }

        [MenuItem("Tools/Aevareth/Story/Bind Worksite Trades")]
        public static void BindWorksiteTrades() => BindWorksiteTrades("shelter-flue", "windsock", "supply-sled");

        [MenuItem("Tools/Aevareth/Story/Distinguish Nearby Worksite Residents")]
        public static void BindDistinctWorksiteResidents() => BindWorksiteTrades("station-lamp", "supply-sled", "medicine-landing");

        private static void BindWorksiteTrades(params string[] jobKeys)
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Run this explicit tool in an isolated batch Editor.");
            var catalog = AssetDatabase.LoadAssetAtPath<StoryDialogueCatalog>(Root+"Resources/Aevareth/UI/StoryDialogueCatalog.asset");
            foreach (var world in FallingStarStory.Worlds)
            {
                var job = LocalAdventure.Jobs(world.Index).SingleOrDefault(task => jobKeys.Contains(task.Key));
                if (job == null) continue;
                BindTradePortrait(catalog, world, job);
                ApplyCourse(world, null, null, (course, chapter, damaged, restored) =>
                {
                    var cast = new SerializedObject(course.GetComponent<PlatformerStoryPresentation>()).FindProperty("_actors");
                    var body = Resident(chapter, job, cast);
                    var giver = (GameObject)Actor(cast, job.GiverNode).FindPropertyRelative("Visual").objectReferenceValue;
                    var site = course.transform.Find("Local restorations/" + job.Key);
                    AssignSprite(giver, body);
                    AssignSprite(site.Find("Working resident").gameObject, body);
                    AssignSprite(site.Find("Restored/" + TradeRestoredBody(job.Key)).gameObject, body);
                });
            }
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            Debug.Log("WORKSITE_TRADES_BOUND " + string.Join(", ", jobKeys));
        }

        private static int SupportVariant(StoryWorld world,LocalAdventure.Task task) => task.Key switch
        {
            "shelter-flue" => 2, // The regional baker carries loaves.
            "windsock" => 4,     // The courier's winged jacket differs from the nearby surveyor's scroll.
            "station-lamp" or "supply-sled" => 3, // Keep the first body variant for the nearby camp resident.
            "medicine-landing" => 4, // Fern uses the second body variant at the clinic.
            _ => Array.IndexOf(LocalAdventure.Jobs(world.Index),task) % 4 + 1
        };

        private static string TradeRestoredBody(string jobKey) => jobKey switch
        {
            "shelter-flue" => "Cook by the stove",
            "windsock" => "Courier at the reopened post",
            "station-lamp" => "Waiting passenger",
            "supply-sled" => "Shelter cook receiving the sled",
            "medicine-landing" => "Ferrier receiving medicine",
            _ => null
        };

        private static void BindTradePortraits(StoryDialogueCatalog catalog,StoryWorld world)
        {
            foreach (var job in LocalAdventure.Jobs(world.Index))
                if (TradeRestoredBody(job.Key) != null) BindTradePortrait(catalog, world, job);
        }

        private static void BindTradePortrait(StoryDialogueCatalog catalog, StoryWorld world, LocalAdventure.Task job)
        {
            string id = "activity/" + job.Id(world.Id);
            var face = SpriteAt(Root + "Art/Worlds/Platformer/" + world.Name + "/" + world.Id + "-cast.png",
                "SupportPortrait" + SupportVariant(world, job));
            // The shared Shelter Cook character keeps the Emberfall portrait as its default.
            if (job.Key != "supply-sled") catalog.Characters.Single(character => character.Name == job.Speaker).Portrait = face;
            foreach (var conversation in catalog.Conversations)
                if (conversation.Key.StartsWith(id + "/", StringComparison.Ordinal) ||
                    conversation.Key.StartsWith(id + "-offer/", StringComparison.Ordinal))
                    foreach (var line in conversation.Lines)
                        if (line.Speaker == job.Speaker) line.Portrait = face;
        }

        [MenuItem("Tools/Aevareth/Story/Apply Verdant Spring Butterfly")]
        public static void ApplyVerdantSpringButterfly()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Run this explicit tool in an isolated batch Editor.");
            ApplyCourse(FallingStarStory.Worlds[0], null, null, (course, world, damaged, restored) =>
                BindSpringButterfly(course));
            Debug.Log("VERDANT_SPRING_BUTTERFLY_AUTHORED four wing poses");
        }

        private static void BindSpringButterfly(PlatformerAdventureView course)
        {
            var root = course.transform.Find("Local restorations/Local crisis");
            var rig = new SerializedObject(root.GetComponent<Motion>());
            var track = rig.FindProperty("_tracks").GetArrayElementAtIndex(0);
            var part = (Transform)track.FindPropertyRelative("Part").objectReferenceValue;
            if (part.name != "Butterfly resting at the flowing spring")
                throw new InvalidOperationException("Preserve the authored butterfly at the spring.");
            track.FindPropertyRelative("Movement").enumValueIndex = (int)Motion.Action.Alight;
            track.FindPropertyRelative("Distance").vector2Value = new Vector2(-1.45f,.9f);
            track.FindPropertyRelative("Period").floatValue = 4.8f;
            var frames = rig.FindProperty("_wingFrames");
            frames.arraySize = 4;
            for (int i = 0; i < frames.arraySize; i++)
                frames.GetArrayElementAtIndex(i).objectReferenceValue = SpriteAt(
                    Root + "Art/Worlds/Platformer/Adventure/wildlife-flight.png", "Butterfly" + i);
            rig.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void DressRegionalDetails(PlatformerAdventureView course, StoryWorld world,
            Dictionary<string, Sprite> damaged, Dictionary<string, Sprite> restored)
        {
            var art = AssetDatabase.LoadAllAssetsAtPath(DetailsPath).OfType<Sprite>().ToDictionary(s => s.name);
            if (!DetailNames.All(art.ContainsKey))
            {
                PlatformerWorldArtImport.ImportAtlas(DetailsPath, DetailNames, 4, 4, true);
                art = AssetDatabase.LoadAllAssetsAtPath(DetailsPath).OfType<Sprite>().ToDictionary(s => s.name);
            }
            var root = course.transform.Find("Local restorations");
            var cast = new SerializedObject(course.GetComponent<PlatformerStoryPresentation>()).FindProperty("_actors");
            foreach (var job in LocalAdventure.Jobs(world.Index))
            {
                var group = root.Find(job.Key);
                var result = group.Find("Restored");
                var worker = group.Find("Working resident");
                var resident = Resident(world, job, cast);
                var artLayer = result.Find("Artwork").GetComponent<SpriteRenderer>();
                var tracks = new List<Motion.Track>();
                // Give each working resident a small, anchored task gesture and a full-size silhouette.
                Track(tracks, worker, Motion.Action.Sway, new Vector2(.04f, .025f), 2.4f, 4f);
                Transform Add(string name, Sprite sprite, float width, float x, float y = 0f)
                    => Detail(result, name, sprite, width, x, y, artLayer);
                Transform Visitor(string name, float x, float y = 0f)
                {
                    var visitor = Add(name, resident, BodyWidth(resident), x, y);
                    var role = Track(tracks, visitor, Motion.Action.Walk, new Vector2(.55f, 0f), 8.5f);
                    role.Resident = job.Speaker;
                    return visitor;
                }
                void Sway(Transform part, float x, float y, float seconds, float angle = 0f)
                    => Track(tracks, part, Motion.Action.Sway, new Vector2(x, y), seconds, angle);
                switch (job.Key)
                {
                    case "boardwalk":
                        var carrier = Visitor("Groundskeeper crossing", -.85f, .20f);
                        tracks[tracks.Count-1].Distance = new Vector2(1.5f, 0f);
                        var seedlings = Detail(carrier, "Carried seedlings", art["reeds"], .36f, .24f, .42f, artLayer);
                        var carried = Track(tracks, seedlings, Motion.Action.Sway, Vector2.up * .025f, 2.5f);
                        carried.Resident = job.Speaker;
                        break;
                    case "dive-bell": Visitor("Harbor diver on watch", 1.15f); break;
                    case "shelter-flue":
                        Sway(Add("Smoke above the working chimney", art["smoke"], .55f, .46f, 1.48f), .07f, .12f, 4f, 5f);
                        Visitor("Cook by the stove", -1.4f); break;
                    case "windsock":
                        Sway(result.Find("Artwork"), 0f, 0f, 4.5f, 2f); Visitor("Courier at the reopened post", 1.05f); break;
                    case "garden-span":
                        var cart = Add("Produce cart crossing the span", restored["garden-span"], 1.05f, -.68f, .21f);
                        Track(tracks, cart, Motion.Action.Walk, Vector2.right * 1.25f, 10f); break;
                    case "station-lamp": Visitor("Waiting passenger", .98f); break;
                    case "loading-arm":
                        var crane = result.Find("Artwork");
                        Sway(crane, 0f, .025f, 6f, 1.8f);
                        AddLanding(result, 1.2f, .42f, 1.1f);
                        Add("Cleared loading landing", restored["boardwalk"], 1.38f, 1.2f); break;
                    case "supply-sled": Visitor("Shelter cook receiving the sled", -1.4f); break;
                    case "windbreak":
                        var hare = Add("Hare leaving the shelter", art["hare"], .50f, .80f);
                        Track(tracks, hare, Motion.Action.Walk, Vector2.right * .63f, 7f); break;
                    case "garden-rill":
                        Sway(Add("Flowers beside the filled rill", art["roses"], .81f, 1.0f), .018f, 0f, 5f, 2f); break;
                    case "gate-latch":
                    case "refuge-door":
                    case "sundial":
                        bool dial = job.Key == "sundial";
                        bool gate = job.Key == "gate-latch";
                        float alcoveX = dial ? 1.65f : 0f;
                        if (dial)
                        {
                            Add("Discovered reading alcove", art["reading-alcove"], 1.65f, alcoveX);
                            var shadow = Add("Sundial shadow toward the alcove", art["beam"], 1.25f, .85f, .05f);
                            shadow.Find("Artwork").GetComponent<SpriteRenderer>().color = new Color(.25f, .20f, .26f);
                            shadow.localScale = new Vector3(1f, .16f, 1f);
                        }
                        else Draw(group, "Restored", art[gate ? "open-gate" : "open-refuge"], 2.1f, artLayer);
                        AddLanding(result, alcoveX, .36f, 1.35f);
                        Visitor(dial ? "Reader visiting the alcove" : gate ? "Visitor through the open gate" : "Refuge caretaker", alcoveX - .62f, .38f);
                        break;
                    case "watch-lamp": Visitor("Watcher by the lit doorstep", -.95f); break;
                    case "choir-bell":
                        Sway(result.Find("Artwork"), 0f, 0f, 5f, 2f);
                        Visitor("Listener at the choir steps", 1.05f); break;
                    case "clinic-tap": Visitor("Fern filling bottles", -1.06f); break;
                    case "medicine-landing":
                        Sway(result.Find("Artwork"), .03f, .045f, 4.5f, 1.4f); Visitor("Ferrier receiving medicine", -1.3f); break;
                    case "nesting-mat":
                        Sway(Add("Frog on the floating mat", art["frog"], .32f, -.35f, .32f), .04f, .045f, 4f); break;
                    case "quiet-lamp": Visitor("Resident resting by the light", 1.02f); break;
                    case "star-dial":
                        var pointer = Add("Moving star pointer", art["pointer"], .73f, 0f, .65f);
                        Track(tracks, pointer, Motion.Action.Rotate, Vector2.zero, 15f); break;
                    case "sky-walk": Visitor("Mason crossing the sky walk", -.72f, .20f); break;
                    case "memory-alcove": Visitor("Aster returns to the memory seat", .28f); break;
                    default: throw new InvalidOperationException("Author the local result for " + job.Key);
                }
                BindTracks(group, course, tracks);
            }
            ReleaseRelocatedGivers(course,world);
            DressFinale(course, world, root, cast, art, restored);
            DressLocalCrisis(course,world,damaged,restored);
        }

        private static void DressLocalCrisis(PlatformerAdventureView course, StoryWorld world,
            Dictionary<string, Sprite> damaged, Dictionary<string, Sprite> restored)
        {
            var root = course.transform.Find("Local restorations");
            foreach (var task in LocalAdventure.Jobs(world.Index))
            {
                var site = root.Find(task.Key);
                var rig = site.GetComponent<Motion>();
                if (rig == null) throw new InvalidOperationException("Author restoration scenes first: "+task.Key);
                var fields = new SerializedObject(rig);
                var worker = fields.FindProperty("_tracks").GetArrayElementAtIndex(0);
                float reach, bend, seconds;
                bool carries;
                switch (task.Key)
                {
                    case "boardwalk": case "supply-sled": case "sky-walk": case "medicine-landing":
                        (reach,bend,seconds,carries) = (.31f,0f,5.3f,true); break;
                    case "loading-arm": case "clinic-tap": case "star-dial": case "gate-latch":
                        (reach,bend,seconds,carries) = (.075f,7.5f,2.2f,false); break;
                    case "nesting-mat": case "garden-rill": case "garden-span": case "sundial":
                        (reach,bend,seconds,carries) = (.052f,8.5f,3.5f,false); break;
                    default: (reach,bend,seconds,carries) = (.025f,3f,4.1f,false); break;
                }
                worker.FindPropertyRelative("Movement").enumValueIndex = (int)(carries ? Motion.Action.Walk : Motion.Action.Sway);
                worker.FindPropertyRelative("Distance").vector2Value = new Vector2(reach,carries ? 0f : .035f);
                worker.FindPropertyRelative("Degrees").floatValue = bend;
                worker.FindPropertyRelative("Period").floatValue = seconds;
                if (task.Key == "boardwalk" || task.Key == "garden-span" || task.Key == "sky-walk")
                {
                    // Heights follow the painted walking line, excluding the rail posts and the water beneath it.
                    bool wooden = task.Key != "sky-walk";
                    float midpoint = wooden ? 1.03f : 1.16f, slope = wooden ? .31f : .07f;
                    var deck = site.Find("Restored/Crossing");
                    deck.localPosition = new Vector3(0f,midpoint-.05f,0f);
                    deck.localRotation = Quaternion.Euler(0f,0f,Mathf.Atan(slope)*Mathf.Rad2Deg);
                    var track = fields.FindProperty("_tracks").GetArrayElementAtIndex(1);
                    var body = (Transform)track.FindPropertyRelative("Part").objectReferenceValue;
                    var offset = body.localPosition;
                    offset.y = midpoint+slope*offset.x;
                    body.localPosition = offset;
                    var distance = track.FindPropertyRelative("Distance").vector2Value;
                    track.FindPropertyRelative("Distance").vector2Value = new Vector2(distance.x,slope*distance.x);
                }
                if (task.Key == "gate-latch" || task.Key == "refuge-door" || task.Key == "sundial")
                {
                    var landing = site.Find("Restored/Opened landing");
                    var kit = Root+"Art/Worlds/Platformer/"+world.Name+"/"+world.Id+"-kit.png";
                    var ledge = Draw(landing,"Doorstep",SpriteAt(kit,"Platform"),1.58f,null);
                    // Flatten this authored doorstep under the open doorway. Its painted top meets the one-way lip.
                    AlignDoorstep(site.Find("Restored"),task.Key);
                    var paint = ledge.Find("Artwork").GetComponent<SpriteRenderer>();
                    var scale = paint.transform.localScale;
                    scale.y = .3f/paint.sprite.bounds.size.y;
                    paint.transform.localScale = scale;
                    paint.transform.localPosition = new Vector3(0f,-paint.sprite.bounds.max.y*scale.y+.08f,0f);
                }
                fields.ApplyModifiedPropertiesWithoutUndo();
            }
            var sprite = AssetDatabase.LoadAllAssetsAtPath(DetailsPath).OfType<Sprite>().ToDictionary(s=>s.name);
            var sitePoint = course.GetComponentsInChildren<PlatformerStoryPoint>(true).Single(p=>p.Matches(world.Id,world.Beats[1].NodeId));
            var group = Child(root,"Local crisis");
            group.position = sitePoint.GuidePosition + new Vector2(-1.65f,-.03f);
            var before = Child(group,"Troubled");
            var after = Child(group,"Local remedy");
            var scar = Child(group,"Unresolved source");
            var regrowth = Child(group,"Restored source");
            var sourceScar = AssetDatabase.LoadAssetAtPath<Sprite>(Root+"Art/Worlds/Platformer/Star/star-shard-dark.png");
            Detail(scar,"Distant fragment stain",sourceScar,.41f,-1.37f,.02f,null);
            var slot = new[] {"garden-rill","station-lamp","shelter-flue","windsock","station-lamp",
                "rescue-line","reflector","watch-lamp","garden-rill","star-dial"}[world.Index];
            Detail(before,"Damaged local landmark",damaged[slot],1.55f,0f,0f,null);
            Detail(after,"Working local landmark",restored[slot],1.55f,0f,0f,null);
            var tracks = new List<Motion.Track>();
            var blossom = world.Index == 0 || world.Index == 6 ? "daisies" : world.Index == 8 ? "reeds" : "star";
            Detail(regrowth,"Clear source marker",sprite[blossom],blossom == "star" ? .23f : .59f,-1.35f,.03f,null);
            void Sign(string name,Sprite body,float width,float x,float y,Vector2 offset,float seconds,float tilt = 0f)
            {
                var detail = Detail(after,name,body,width,x,y,null);
                Track(tracks,detail,Motion.Action.Sway,offset,seconds,tilt);
            }
            switch (world.Index)
            {
                case 0: Sign("Butterfly resting at the flowing spring",SpriteAt(Root+"Art/Worlds/Platformer/Adventure/wildlife-flight.png","Butterfly0"),
                    .32f,.59f,.55f,new Vector2(.025f,.035f),3.8f,5f); break;
                case 1: Sign("Weak beacon glow",sprite["star"],.30f,.12f,1.1f,Vector2.zero,5f); break;
                case 2: Sign("First hearth drawing smoke",sprite["smoke"],.44f,.37f,1.45f,new Vector2(.03f,.07f),4.4f,4f); break;
                case 3: Sign("First wind-organ pipes",sprite["organ"],.99f,1.16f,0f,Vector2.zero,5f); break;
                case 4: Sign("Current at the first relay",sprite["star"],.35f,-.47f,.32f,Vector2.right*.08f,2.9f); break;
                case 5: Sign("Traveler's route flag",restored["windsock"],.61f,.82f,0f,Vector2.zero,4.5f,3f); break;
                case 6: Sign("Ray caught by the first mirror",sprite["beam"],1.12f,.67f,.70f,Vector2.zero,7f,2f); break;
                case 7: Sign("First safe lantern pool",sprite["beam"],1.24f,.63f,.16f,Vector2.zero,9f); break;
                case 8: Sign("New reeds at the filtered pool",sprite["reeds"],.46f,.75f,.06f,Vector2.zero,5f,3f); break;
                case 9: Sign("First recovered bearing",sprite["star"],.32f,.13f,.96f,Vector2.up*.025f,5.6f); break;
            }
            var field = new SerializedObject(Ensure<PlatformerStoryProp>(group));
            field.FindProperty("_worldId").stringValue = world.Id;
            field.FindProperty("_cue").stringValue = string.Empty;
            var steps = field.FindProperty("_steps");
            steps.arraySize = 2;
            steps.GetArrayElementAtIndex(0).stringValue = world.Beats[1].Id;
            steps.GetArrayElementAtIndex(1).stringValue = world.Beats[5].Id;
            var stages = field.FindProperty("_stages");
            stages.arraySize = 3;
            SetStage(stages,0,before.gameObject,scar.gameObject);
            SetStage(stages,1,after.gameObject,scar.gameObject);
            SetStage(stages,2,after.gameObject,regrowth.gameObject);
            field.ApplyModifiedPropertiesWithoutUndo();
            after.gameObject.SetActive(false);
            regrowth.gameObject.SetActive(false);
            BindTracks(group,course,tracks);
            if (world.Index == 0) BindSpringButterfly(course);
        }

        private static void DressFinale(PlatformerAdventureView course, StoryWorld world, Transform root,
            SerializedProperty cast, Dictionary<string, Sprite> art, Dictionary<string, Sprite> restored)
        {
            var locations = course.GetComponentsInChildren<PlatformerStoryPoint>(true);
            Vector2 At(int beat) => locations.Single(p => p.Matches(world.Id, world.Beats[beat-1].NodeId)).GuidePosition;
            var guardian = At(6);
            var final = Child(root, "Recovered landmark");
            var quiet = Child(final, "Quiet");
            var awake = Child(final, "Awake");
            var district = Child(final, "Restored district");
            if (world.Index == 0) final.position = guardian + new Vector2(2.6f, -.03f);
            var binding = new SerializedObject(Ensure<PlatformerStoryProp>(final));
            binding.FindProperty("_worldId").stringValue = world.Id;
            var steps = binding.FindProperty("_steps");
            steps.arraySize = 1;
            steps.GetArrayElementAtIndex(0).stringValue = world.Beats[5].Id;
            var stages = binding.FindProperty("_stages");
            stages.arraySize = 2;
            SetStage(stages, 0, quiet.gameObject);
            SetStage(stages, 1, awake.gameObject, district.gameObject);
            binding.FindProperty("_transitionSeconds").floatValue = 2.65f;
            if (world.Index == 3) binding.FindProperty("_cue").stringValue = "sfx_world_wind_organ";
            binding.ApplyModifiedPropertiesWithoutUndo();
            var tracks = new List<Motion.Track>();
            var layer = awake.GetComponentInChildren<SpriteRenderer>(true);
            var kit = Root + "Art/Worlds/Platformer/" + world.Name + "/" + world.Id + "-cast.png";
            Transform Place(string name, Sprite sprite, float width, Vector2 at)
            {
                Vector2 local = district.InverseTransformPoint(at);
                return Detail(district, name, sprite, width, local.x, local.y, layer);
            }
            Transform Piece(string name, string key, float width, Vector2 at) => Place(name, art[key], width, at);
            void Bloom(string name, Vector2 at, string key = "daisies") =>
                Track(tracks, Piece(name, key, .85f, at), Motion.Action.Sway, Vector2.right*.015f, 4.6f, 2f);
            void Resident(string name, int variant, Vector2 at, bool arrive)
            {
                var resident = SpriteAt(kit, "SupportChibi"+variant);
                Track(tracks, Place(name, resident, BodyWidth(resident), at),
                    arrive ? Motion.Action.Arrive : Motion.Action.Walk, new Vector2(arrive ? 2.4f : 1.35f, 0), 11f);
            }
            switch (world.Index)
            {
                case 0:
                    Bloom("Crown shrine flowers", guardian + Vector2.right * 2.4f);
                    Bloom("Emerald Falls flowers", At(3) + Vector2.left * 1.7f);
                    Bloom("Ancient Grove flowers", At(5) + Vector2.right * 1.7f);
                    Bloom("Mossmere spring flowers", At(2) + Vector2.right * 1.9f);
                    break;
                case 1:
                    var beam = Piece("Sweeping lighthouse beacon", "beam", 5f, At(2) + new Vector2(2f, 2.2f));
                    beam.Find("Artwork").localPosition += Vector3.right * 2.4f;
                    Track(tracks, beam, Motion.Action.Sway, Vector2.zero, 6.5f, 14f);
                    var seaMist = Detail(quiet, "Fog over the wreck", art["smoke"], 3f, 0, .65f, layer);
                    seaMist.localScale = new Vector3(1f, .48f, 1f);
                    break;
                case 2:
                    for (int i = 0; i < 4; i++)
                    {
                        var fire = Piece("Kiln brazier " + (i+1), "brazier", .71f, guardian + new Vector2(-2.7f + 1.65f*i, .1f));
                        Track(tracks, fire, Motion.Action.Kindle, Vector2.zero, phase: .08f + .21f*i);
                    }
                    Track(tracks, Piece("Smoke above the restored hearth", "smoke", .74f, At(2) + new Vector2(1.5f, 1.5f)),
                        Motion.Action.Sway, new Vector2(.06f,.14f), 4.2f, 5f);
                    break;
                case 3:
                    Piece("Restored Wind Organ", "organ", 1.65f, At(2) + new Vector2(1.65f,0));
                    for (int i = 0; i < 2; i++)
                        Track(tracks, Piece("Filled aerie sail "+(i+1), "sail", 1.15f, guardian + new Vector2(2f+i*1.7f,.1f)),
                            Motion.Action.Sway, Vector2.zero, 4.3f+i*.5f, 5f);
                    break;
                case 4:
                    for (int i = 0; i < 4; i++)
                    {
                        var current = Piece("Current reaching rail "+(i+1), "star", .28f, guardian+new Vector2(-1.8f+i*1.2f,.23f));
                        current.localScale = new Vector3(2f, .4f, 1f);
                        Track(tracks,current,Motion.Action.Kindle,Vector2.zero,phase:.04f+i*.18f);
                    }
                    var signal = Piece("Eira's distress signal", "star", .55f, At(7)+new Vector2(1.45f,1.65f));
                    signal.GetComponentInChildren<SpriteRenderer>().color = new Color(.65f,.9f,1f);
                    break;
                case 5:
                    Piece("Aurora over the cleared glacier", "aurora", 6.2f, guardian + new Vector2(.5f,2.55f));
                    Resident("First rescuer across the line", 3, guardian+new Vector2(2.6f,0), true);
                    Resident("Second rescuer across the line", 4, guardian+new Vector2(1.25f,0), true);
                    break;
                case 6:
                    for (int i = 0; i < 3; i++)
                    {
                        var terrace = At(2+i*2)+new Vector2(1.75f,0);
                        Bloom("Terrace roses "+(i+1), terrace, "roses");
                        var light = Piece("Terrace sunlight "+(i+1), "beam", 2.2f, terrace+Vector2.up*1.45f);
                        light.localRotation = Quaternion.Euler(0,0,-28f);
                    }
                    Resident("Returning terrace visitor", 4, guardian + Vector2.left*1.65f, false);
                    break;
                case 7:
                    for (int i = 0; i < 3; i++)
                    {
                        Vector2 lane = guardian + new Vector2(-2.3f + i*2.05f, 0);
                        Place("Vigil lantern "+(i+1), restored["watch-lamp"], .9f, lane);
                        var pool = Piece("Connected pool of light "+(i+1), "beam", 2.35f, lane+new Vector2(.65f,.1f));
                        pool.localScale = new Vector3(1f,.19f,1f);
                    }
                    Resident("Night watch resumes its round", 4, guardian+Vector2.left*1.25f, false);
                    break;
                case 8:
                    Bloom("Reed bed beyond the old drain", guardian + Vector2.right*1.9f, "reeds");
                    Bloom("Clear water at the clinic", At(4) + Vector2.right*1.6f, "reeds");
                    Bloom("New reeds beside the intake", At(2) + Vector2.right*2.1f, "reeds");
                    break;
                case 9:
                    var stars = new[] {new Vector2(-4.2f,2.8f),new Vector2(-3.1f,3.45f),new Vector2(-1.65f,2.95f),
                        new Vector2(-.25f,3.8f),new Vector2(1.35f,3.1f),new Vector2(2.65f,3.7f),new Vector2(4f,2.85f)};
                    var line = Ensure<LineRenderer>(Child(district,"Continuous constellation"));
                    line.useWorldSpace = false;
                    line.sharedMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
                    line.startColor = line.endColor = new Color(1f,.89f,.52f,.85f);
                    line.startWidth = line.endWidth = .035f;
                    line.sortingOrder = 3;
                    line.positionCount = stars.Length;
                    for (int i=0; i<stars.Length; i++)
                    {
                        var star = Piece("Constellation star "+(i+1), "star", .20f, guardian + stars[i]);
                        line.SetPosition(i,line.transform.InverseTransformPoint(star.position+Vector3.up*.10f));
                    }
                    break;
            }
            BindTracks(final, course, tracks);
            quiet.gameObject.SetActive(true);
            awake.gameObject.SetActive(false);
            district.gameObject.SetActive(false);
        }

        private static Transform Detail(Transform parent, string name, Sprite sprite, float width, float x, float y, SpriteRenderer layer)
        {
            var part = Draw(parent, name, sprite, width, layer);
            part.localPosition = new Vector3(x, y, 0f);
            part.Find("Artwork").GetComponent<SpriteRenderer>().sortingOrder = layer != null ? layer.sortingOrder + 1 : 5;
            return part;
        }

        private static void AddLanding(Transform parent, float x, float height, float width)
        {
            var landing = Child(parent, "Opened landing");
            landing.localPosition = new Vector3(x, height, 0f);
            var box = Ensure<BoxCollider2D>(landing);
            box.size = new Vector2(width, .08f);
            box.usedByEffector = true;
            Ensure<PlatformEffector2D>(landing).useOneWay = true;
        }

        private static Motion.Track Track(List<Motion.Track> tracks, Transform part, Motion.Action movement,
            Vector2 distance, float seconds = 3f, float degrees = 0f, float phase = 0f)
        {
            var track = new Motion.Track { Part = part, Artwork = part.GetComponentInChildren<SpriteRenderer>(true),
                Movement = movement, Distance = distance, Period = seconds, Degrees = degrees, Phase = phase };
            tracks.Add(track);
            return track;
        }

        private static void BindTracks(Transform group, PlatformerAdventureView course, List<Motion.Track> tracks)
        {
            var rig = Ensure<Motion>(group);
            var data = new SerializedObject(rig);
            data.FindProperty("_course").objectReferenceValue = course;
            data.FindProperty("_stage").objectReferenceValue = group.GetComponent<PlatformerStoryProp>();
            var entries = data.FindProperty("_tracks");
            entries.arraySize = tracks.Count;
            for (int i = 0; i < entries.arraySize; i++)
            {
                var entry = entries.GetArrayElementAtIndex(i);
                var track = tracks[i];
                entry.FindPropertyRelative("Part").objectReferenceValue = track.Part;
                entry.FindPropertyRelative("Artwork").objectReferenceValue = track.Artwork;
                entry.FindPropertyRelative("Resident").stringValue = track.Resident ?? string.Empty;
                entry.FindPropertyRelative("Movement").enumValueIndex = (int)track.Movement;
                entry.FindPropertyRelative("Distance").vector2Value = track.Distance;
                entry.FindPropertyRelative("Period").floatValue = track.Period;
                entry.FindPropertyRelative("Degrees").floatValue = track.Degrees;
                entry.FindPropertyRelative("Phase").floatValue = track.Phase;
            }
            data.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
