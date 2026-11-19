using System;
using System.Collections.Generic;
using System.Linq;

namespace Aevareth.Adventure
{
    /// <summary>Seed content for the explicit course author. The saved world story owns each shipped activity.</summary>
    public static class LocalAdventure
    {
        public sealed class Task
        {
            public string Key, Socket, Title, Speaker, Request, Result;
            public bool Required;
            public string CorrectAction, WrongAction, Hint;
            public bool CorrectOnRight;
            public AdventureChoice[] Actions()
            {
                var correct = new AdventureChoice { Id = "restore", Caption = Required ? CorrectAction : Title, Response = Result };
                if (!Required) return new[] { correct };
                var wrong = new AdventureChoice { Id = "inspect", Caption = WrongAction, Correct = false, Response = Hint };
                return CorrectOnRight ? new[] { wrong, correct } : new[] { correct, wrong };
            }
            public string GiverNode => Required ? null : "adv-" + Socket + "-evidence";
            public string SiteNode => "adv-" + Socket + (Required ? "-resolution" : "-mechanism");
            public string Id(string world) => world + (Required ? "-inquiry-" : "-local-") + Key;
            public int CoinBudget(int world)
            {
                if (Required) return 0;
                int basis = 25 + 3 * world;
                switch (Key)
                {
                    case "medicine-landing": return 2 * basis;
                    case "dive-bell":
                    case "garden-span":
                    case "supply-sled":
                    case "refuge-door":
                    case "sky-walk":
                        return (3 * basis + 1) / 2;
                    default: return basis;
                }
            }
        }

        private static Task Job(string key, string socket, string title, string speaker, string request, string result) =>
            new Task { Key = key, Socket = socket, Title = title, Speaker = speaker, Request = request, Result = result };
        private static Task Inquiry(string key, string socket, string title, string speaker, string request, string result,
            string correctAction, string wrongAction, string hint, bool correctOnRight)
        {
            var task = Job(key, socket, title, speaker, request, result);
            task.Required = true;
            task.CorrectAction = correctAction;
            task.WrongAction = wrongAction;
            task.Hint = hint;
            task.CorrectOnRight = correctOnRight;
            return task;
        }

        private static readonly Task[][] JobsByWorld =
        {
            new[] { Job("boardwalk","lost-cartographer","Mend the washed-out boardwalk","Grove Groundskeeper","The spring took three boards. Will you lay the spares across the gap?","The planks hold. I can carry seedlings across the boardwalk again!") },
            new[] { Job("dive-bell","diver-salvage","Recover the diver's bell","Harbor Diver","Without my bell the boat can't hear me surface. Can you lift it from the landing?","Hear that ring? The boat is back on watch. We can dive together again.") },
            new[] { Job("shelter-flue","shared-furnace","Clear the shelter flue","Shelter Cook","Smoke keeps rolling into my kitchen. Will you clear the ash from the roof vent?","There goes the smoke, straight up the chimney. Soup can go back on the stove!") },
            new[] { Job("windsock","courier-testimony","Retie the courier windsock","Sky Courier","Our post lost its windsock. Can you fasten the red ribbon before we send another letter?","The ribbon lifts. I'll send this rescue knot on to Eira in Frostveil."),
                Job("garden-span","lower-gardens","Secure the garden span","Pella, Sky Gardener","My cart fits the span if someone wedges the loose plank. Could you try?","No more rocking! The first load of seedlings is going across.") },
            new[] { Job("station-lamp","power-theft","Mend the platform lamp","Station Attendant","The waiting platform stays dark even when the rails hum. Can you seat its loose lamp?","People can see the platform edge. Here come the first passengers."),
                Job("loading-arm","automaton-name","Free the jammed loading arm","Rail Mechanic","That crate has jammed the crane's elbow. Can you release the catch?","The arm lifts. There's room to walk on the loading landing again.") },
            new[] { Job("supply-sled","food-route","Recover the supply sled","Shelter Cook","Our flour and blankets are on a sled behind the drift. Could you pull it out?","The shelves are full again. Stay by the stove as long as you like."),
                Job("windbreak","migration-refuge","Raise the fallen windbreak","Snow Scout","The wind knocked our willow screen flat. Can you stand it up by the burrow?","Listen to the quiet on this side. The snow hares are coming out.") },
            new[] { Job("garden-rill","aqueduct-garden","Open the garden rill","Terrace Gardener","Sand is choking the rill. Could you clear its little sluice?","Water reaches the beds. Those closed leaves are already unfolding."),
                Job("gate-latch","travelers-petition","Repair the visitors' gate","Gate Tender","Our welcome gate sticks halfway. Can you lift the brass latch into its socket?","It swings freely. The waiting travelers can come inside."),
                Job("sundial","shadow-archive","Polish the shaded sundial","Sun Reader","The dial casts a crooked shadow. Could you wipe the dusty rim?","Look where the straight shadow falls. There's a reading alcove in the wall!") },
            new[] { Job("watch-lamp","watchkeepers-name","Mend the watch lantern","Doorstep Watcher","Someone keeps a light in every doorway here. Will you fit a wick in our last dark lamp?","The doorstep glows. Our neighbors can find their way home."),
                Job("choir-bell","lost-choir","Rehang the little choir bell","Choir Listener","The choir sings without a starting note. Could you hang its bell on the hook?","One clear note! The listeners are gathering by the steps."),
                Job("refuge-door","buried-refuge","Release the refuge door","Refuge Caretaker","Roots pushed the latch sideways. Can you lift it free without breaking the door?","The hinges turn. Come inside, there's a dry place for travelers again.") },
            new[] { Job("clinic-tap","apothecary-case","Restore the clinic tap","Fern, Clinic Neighbor","Clean water reaches the clinic but none comes from our tap. Can you turn the stiff wheel?","A clear stream! We can fill the clean bottles again."),
                Job("medicine-landing","medicine-caravan","Clear the medicine landing","Reed Ferrier","Two frightened marsh creatures guard our dock. Calm or befriend both, then raise the landing signal.","The signal is up. Our medicine boat has a safe place to land."),
                Job("nesting-mat","fungal-partners","Replant the reed nesting mat","Reed Weaver","The bank lost its floating reeds. Can you anchor this woven mat in the shallows?","The mat floats level. Little frogs are climbing aboard already.") },
            new[] { Job("quiet-lamp","companion-memory","Relight the quiet-room lantern","Memory Keeper","The quiet room has one dark lantern. Will you return its missing light?","A soft glow settles over the cushions. This room feels safe again."),
                Job("star-dial","star-cartographer","Restart the moving star dial","Star Cartographer","My dial stopped between two stars. Could you seat its silver pointer?","It follows the stars again. Now the young readers can practice here."),
                Job("sky-walk","dream-sequence","Repair the observatory walkway","Observatory Mason","Two steps broke off the sky walk. Can you fit these spare stones into the gap?","The stones hold! Walk across and see the whole sky from here."),
                Job("memory-alcove","assembly-seat","Restore the missing memory seat","Aster, Memory Witness","An empty alcove holds a witness's name. Will you turn its seat toward the star bridge?","The witness has come home. Every voice belongs in this hall.") }
        };

        private static readonly Task[][] Links =
        {
            Array.Empty<Task>(), Array.Empty<Task>(), Array.Empty<Task>(), Array.Empty<Task>(),
            new[] { Inquiry("tram-current", "power-theft", "Route current to the tram", "Tessa, Tram Neighbor", "The yard rail hums. The tram rail is dark. Where should I send the relay current?", "The first carriage lights up. The far rail goes dark by the dynamo.", "Power the tram rail", "Power the yard rail", "The yard is already lit. Watch the dark carriage.", true) },
            new[] { Inquiry("rescue-line", "food-route", "Set the glacier rescue line", "Nessa, Fjord Neighbor", "The shelter post stands on rock. The flag beside me leans on cracking ice. Where can our rope hold?", "The knot holds. Frost is creeping past it from the glacier.", "Anchor to the rock post", "Anchor to the ice flag", "That flag shifts with the ice. Find an anchor on rock.", false) },
            new[] { Inquiry("reflector", "aqueduct-garden", "Turn the second garden reflector", "Oriel, Garden Neighbor", "The tower beam crosses the east mirror. A shadow cuts through it toward the council hall. Where should the return beam go?", "Both lights cross the council hall. One black crystal still leaves a shadow.", "Aim at the council hall", "Aim back at the tower", "The tower already supplies the light. Follow the shadow.", true) },
            new[] { Inquiry("safe-lights", "watchkeepers-name", "Carry light between the safe pools", "Lumi, Vigil Neighbor", "The first lamp burns blue. The next has a wet wick. A dry lantern stands between them. How can we carry a flame across?", "They burn side by side, but one shadow stretches into the crypt.", "Light the dry lantern", "Light the wet wick", "The wet wick hisses. The dry lantern can carry a flame.", false) },
            new[] { Inquiry("water-trail", "apothecary-case", "Trace the plume past the reeds", "Vela, Mire Tracker", "The east channel runs clear. Dark grit collects along the upstream reed roots. Which trail should we follow?", "The plume comes from upstream. Fern can compare it with the clinic water.", "Follow the reed roots", "Follow the clear channel", "That water runs clear. Look for grit at the roots.", true),
                Inquiry("two-outflows", "research-station", "Compare the two clinic outflows", "Fern, Clinic Neighbor", "The clinic cup is clear. The cup from the old drain leaves black grit on the cloth. Which outlet needs sealing?", "Only the old drain's sample carries black grit. That's our source.", "Seal the old drain", "Seal the clinic intake", "Closing the clean intake would cut off our drinking water.", false) },
            new[] { Inquiry("first-bearing", "star-cartographer", "Set the first missing star bearing", "Lira, Grove Keeper", "From the grove the star rose just east of the root arch. The green needle is still pointing west. Which bearing matches my sighting?", "The green needle holds. Mira saw a second bearing at sea.", "Set the eastern bearing", "Set the western bearing", "That points behind the arch. The star rose in the east.", true),
                Inquiry("second-bearing", "keepers-history", "Test both bearings at the Orrery", "Mira, Tide Keeper", "The pearl lens places the star above the bridge. Lira's green line crosses mine there. Where do we set the Orrery?", "There! Both needles point beyond the Orrery to the star bridge.", "Align above the bridge", "Align above the harbor", "Only one line crosses the harbor. Find where both meet.", false) }
        };

        public static Task[] Jobs(int index) => JobsByWorld[index];
        public static Task[] Investigations(int index) => Links[index];
        public const string MarshLandingCamp = "adv-venomfen-marsh-act-clinic-samples-trial-b-camp";
        public const string SunTerraceCamp = "adv-dawnspire-sanctuary-act-founders-gate-trial-a-camp";
        public const string ReedbedCamp = "adv-venomfen-marsh-act-spore-foundation-trial-b-camp";
        public const string SpringCamp = "adv-venomfen-marsh-act-research-drain-trial-b-camp";
        public static bool ConfigureDistrictRest(AdventureActivity camp)
        {
            if (camp.Kind != AdventureKind.Camp) return false;
            (string title, string prompt) rest = camp.NodeId switch
            {
                SunTerraceCamp => ("Sun Terrace Rest", "The canopy casts a cool shadow. Rest your team before you climb to the mirror terraces."),
                ReedbedCamp => ("Reedbed Field Station", "A clean water barrel stands above the reeds. Rest your team here before entering the clinic channel."),
                SpringCamp => ("Warden Spring Shelter", "Warm stones ring the spring. Rest your team before the Warden's walk."),
                _ => default
            };
            if (rest.title == null || camp.Title == rest.title && camp.Prompt == rest.prompt && camp.RequiredFlags.Length == 0)
                return false;
            camp.Title = rest.title;
            camp.Prompt = rest.prompt;
            camp.RequiredFlags = Array.Empty<string>();
            return true;
        }
        public static readonly string[] MarshEncounters = { "local-medicine-landing-wild-1", "local-medicine-landing-wild-2" };

        public static string[] ChapterOrder(StoryWorld world)
        {
            return world.Beats.Take(4).Select(b => b.Id).Concat(Investigations(world.Index).Select(t => t.Id(world.Id)))
                .Concat(world.Beats.Skip(4).Select(b => b.Id)).ToArray();
        }

        public static void ApplyWorld(StoryWorld world, List<AdventureActivity> activities, List<RealmQuest> quests)
        {
            foreach (var activity in activities.Where(a => a.MapId == world.Id)) ConfigureDistrictRest(activity);
            if (world.Id == "venomfen-marsh")
            {
                var camp = activities.Find(a => a.MapId == world.Id && a.NodeId == MarshLandingCamp);
                if (camp != null) { camp.Title = "Medicine Landing Camp"; camp.RequiredFlags = Array.Empty<string>(); }
            }
            string previous = world.Beats[3].Id;
            foreach (var task in Jobs(world.Index).Concat(Investigations(world.Index)))
            {
                string id = task.Id(world.Id), offerId = id + "-offer";
                activities.RemoveAll(a => a.Id == id || a.Id == offerId);
                quests.RemoveAll(q => q.Id == id);
                var encounterNodes = task.Key == "medicine-landing" ? MarshEncounters : Array.Empty<string>();
                var quest = new RealmQuest
                {
                    Id = id,
                    MapId = world.Id,
                    Title = task.Title,
                    Summary = task.Request,
                    Optional = !task.Required,
                    OfferActivityId = task.Required ? null : offerId,
                    EncounterNodeIds = encounterNodes,
                    ActivityIds = new[] { id }
                };
                quests.Add(quest);
                if (!task.Required)
                    activities.Add(new AdventureActivity
                    {
                        Id = offerId,
                        MapId = world.Id,
                        NodeId = task.GiverNode,
                        Title = task.Title,
                        QuestId = id,
                        Speaker = task.Speaker,
                        Prompt = task.Request,
                        Objective = "Speak to " + task.Speaker.Split(',')[0],
                        Kind = AdventureKind.Quest,
                        RequiredFlags = new[] { AdventureFlags.Done(world.Beats[0].Id) },
                        Choices = new[] { new AdventureChoice { Id = "accept", Caption = "Take this job", Response = "Thank you! " + task.Title + "." } }
                    });
                string[] flags = task.Required ? new[] { AdventureFlags.Done(previous) } :
                    new[] { WorldSession.LocalJobActiveFlag(id) }.Concat(encounterNodes.Select(n => n + "-cleared")).ToArray();
                activities.Add(new AdventureActivity
                {
                    Id = id,
                    MapId = world.Id,
                    NodeId = task.SiteNode,
                    Title = task.Title,
                    QuestId = id,
                    Speaker = task.Speaker,
                    Prompt = task.Required ? task.Request : task.Title + "?",
                    Objective = task.Title,
                    RequiredFlags = flags,
                    Kind = task.Required ? AdventureKind.Puzzle : AdventureKind.Quest,
                    RewardCoins = task.CoinBudget(world.Index),
                    RewardExperience = task.Required ? 0 : 100 + 15 * world.Index,
                    Choices = task.Actions()
                });
                if (task.Required) previous = id;
            }
            var fragment = activities.Find(a => a.Id == world.Beats[4].Id);
            if (previous != world.Beats[3].Id) fragment.RequiredFlags = new[] { AdventureFlags.Done(previous) };
            if (world.Index == 1)
            {
                const string id = "tideglass-coast-rowan-at-the-pier";
                activities.RemoveAll(a => a.Id == id);
                activities.Add(new AdventureActivity
                {
                    Id = id,
                    MapId = world.Id,
                    NodeId = "adv-lens-keeper-resolution",
                    Title = "Rowan at the pier",
                    Speaker = "Rowan, Traveling Scholar",
                    Objective = "Meet Rowan by the pier",
                    Prompt = "I follow the old footpaths between worlds. Have you noticed how the lighthouse looks down on the wreck?",
                    RequiredFlags = new[] { AdventureFlags.Done(world.Beats[0].Id) },
                    Choices = new[] { new AdventureChoice { Id = "talk", Caption = "Talk to Rowan", Response = "Safe travels. I'll keep the harbor path marked." } }
                });
            }
        }

        public static string ReturningGreeting(AdventureActivity activity, WorldProgress progress)
        {
            if (activity.Id == "tideglass-coast-rowan-at-the-pier" && progress.HasCompleted("verdant-reach", "traveler"))
                return progress.HasCommerceClaim(WorldSession.TutorialCaptureClaim) ?
                    "You used your Prism! How is your new companion enjoying the sea air?" :
                    "It's good to see you again. I heard Emerald Falls is quiet. We've both come a long way since that grove.";
            if (activity.Id == "frostveil-expanse-inquiry-rescue-line" &&
                progress.HasStoryFlag(AdventureFlags.Done("zephyr-heights-local-windsock")))
                return "See that red ribbon? Sora sent the knot you helped the sky post tie. It'll hold our rescue line.";
            if (activity.Id == "astral-reverie-inquiry-first-bearing" && progress.HasStoryFlag(AdventureFlags.Done("verdant-reach-local-boardwalk")))
                return "Remember the boardwalk you mended? I took this bearing from its last plank. The forest looks different from there.";
            if (activity.Id == "astral-reverie-inquiry-second-bearing" && progress.HasStoryFlag(AdventureFlags.Done("tideglass-coast-local-dive-bell")))
                return "Our diver found this pearl lens after you restored the landing. Let's see which star it catches.";
            return null;
        }

        public static bool CreditEarlierInvestigations(WorldProgress progress)
        {
            bool changed = false;
            foreach (var world in FallingStarStory.Worlds)
            {
                if (!progress.HasStoryFlag(AdventureFlags.Done(world.Beats[4].Id))) continue;
                foreach (var task in Investigations(world.Index))
                {
                    string flag = AdventureFlags.Done(task.Id(world.Id));
                    if (progress.HasStoryFlag(flag)) continue;
                    progress.GrantStoryFlag(flag);
                    changed = true;
                }
            }
            return changed;
        }
    }
}
