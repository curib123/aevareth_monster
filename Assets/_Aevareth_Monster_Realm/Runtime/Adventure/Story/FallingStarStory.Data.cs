using System;
using System.Collections.Generic;
using System.Linq;

namespace Aevareth.Adventure
{
    public static partial class FallingStarStory
    {
        private static readonly string[] Prisms = { "land", "water", "fire", "air", "electric", "ice", "light", "dark", "poison", "psychic" };
        private static readonly string[] KeeperShort = { "Lira", "Mira", "Kael", "Sora", "Iona", "Eira", "Avel", "Nyra", "Tavi", "Selene" };

        private static StoryWorld[] Build() => new[]
        {
            Verdant(), Tideglass(), Emberfall(), Zephyr(), Stormforge(), Frostveil(), Dawnspire(), Umbral(), Venomfen(), Astral()
        };

        private static string[] T(params string[] turns) => turns;

        /// <summary>Writes one world as seven short steps. Turns read "K> text"; K is the keeper, D the duelist, N the neighbor, G the Guardian, Y you.</summary>
        private sealed class WorldScript
        {
            private readonly int _index;
            private readonly Dictionary<string, string> _who;
            private readonly List<StoryBeat> _beats = new List<StoryBeat>();
            public WorldScript(int index, string keeper, string duelist, string neighbor, string guardian, params string[] extra)
            {
                _index = index;
                _who = new Dictionary<string, string> { ["K"] = keeper, ["D"] = duelist, ["N"] = neighbor, ["G"] = guardian };
                for (int i = 0; i + 1 < extra.Length; i += 2) _who[extra[i]] = extra[i + 1];
            }

            private string Fill(string turn)
            {
                string keeper = _index + 1 < KeeperShort.Length ? KeeperShort[_index + 1] : "my friends";
                string world = _index + 1 < RealmAdventureContent.WorldNames.Length ? RealmAdventureContent.WorldNames[_index + 1] : "home";
                return turn.Replace("{nextKeeper}", keeper).Replace("{nextWorld}", world);
            }

            public WorldScript Beat(int number, string node, StoryBeatKind kind, string speaker, string heading, string objective, string[] prompt, string[] response = null)
            {
                string id = RealmAdventureContent.WorldIds[_index];
                string[] Turns(string[] source) => (source ?? Array.Empty<string>()).Select(t =>
                {
                    var s = SplitTurn(Fill(t), _who);
                    return s.speaker + ": " + s.text;
                }).ToArray();
                int coins = number switch { 1 => 30, 2 => 50, 3 => 50, 4 => 40, 5 => 60, 6 => 0, _ => 80 };
                int experience = number switch { 1 => 120, 2 => 160, 4 => 140, 5 => 180, 7 => 260, _ => 0 };
                // The four pre-Guardian discoveries fund levels 3â€“10, reaching 11 with the meadow's solo battle reward.
                experience = CampaignExperience(_index, number, experience > 0 ? experience + _index * 40 : 0);
                var beat = new StoryBeat
                {
                    Id = BeatId(id, number), Number = number, WorldId = id, NodeId = node, Kind = kind, Speaker = _who[speaker], Title = heading, Objective = objective,
                    Prompt = Turns(prompt), Response = Turns(response),
                    Coins = coins > 0 ? coins + _index * 10 : 0,
                    Experience = experience,
                };
                if (number == 4) beat.Rewards = new[] { Item(ItemIds.VitalDraught, 1) };
                if (number == BeatsPerWorld) beat.Rewards = new[] { Item("prism-" + Prisms[_index], 2 + _index / 3), Item(ItemIds.EmpowerElixir, 1), Item(ItemIds.WeakeningFlask, 1) };
                _beats.Add(beat);
                return this;
            }

            public StoryWorld Done(string title, string summary) => new StoryWorld
            {
                Id = RealmAdventureContent.WorldIds[_index], Name = RealmAdventureContent.WorldNames[_index], Index = _index,
                Title = title, Summary = summary, Keeper = _who["K"], Beats = _beats.ToArray(),
            };
        }

        private static int CampaignExperience(int world, int step, int original)
        {
            if (world == 0)
                return step switch { 1 => 1000, 2 => 1250, 4 => 5000, 5 => 7000, _ => original };
            int percent = step switch { 1 => 20, 2 => 27, 4 => 23, 5 => 30, _ => 0 };
            var rules = GameBalance.Current;
            if (rules.QuestExperienceScale <= 0) return original;
            if (world == RealmAdventureContent.WorldIds.Length - 1 && step == BeatsPerWorld)
            {
                // The last level band is shorter. Put the remaining solo progression after the final
                // Guardian, so the fight retains its authored difficulty and the celebration funds postgame.
                int ready = rules.GuardianReadyLevel(world);
                int afterGuardian = MonsterGrowth.ExperienceForLevel(ready) +
                    MonsterGrowth.RewardExperience(rules.CampaignMaximum(world), true, true, ready);
                int remaining = Math.Max(0, MonsterGrowth.MaxExperience - afterGuardian);
                return Math.Max(original, (int)Math.Min(int.MaxValue, Math.Ceiling(remaining / (double)rules.QuestExperienceScale)));
            }
            if (percent == 0) return original;
            int lastGuardian = rules.CampaignMaximum(world - 1), guardian = rules.CampaignMaximum(world);
            int previousTarget = rules.GuardianReadyLevel(world - 1);
            int duel = Math.Max(1, Math.Min(rules.CampaignMinimum(world) + 4, guardian - 4));
            int budget = MonsterGrowth.ExperienceForLevel(rules.GuardianReadyLevel(world)) - MonsterGrowth.ExperienceForLevel(previousTarget);
            budget -= MonsterGrowth.RewardExperience(lastGuardian, true, true, previousTarget);
            budget -= MonsterGrowth.RewardQuestExperience(260 + (world - 1) * 40);
            budget -= MonsterGrowth.RewardExperience(duel, true, false, duel);
            // Store ordinary configured quest XP. The existing activity transaction converts it once when earned.
            return Math.Max(original, (int)Math.Min(int.MaxValue, Math.Round(budget * (percent / 100d) / rules.QuestExperienceScale)));
        }

        private static StoryWorld Verdant() => new WorldScript(0, "Lira, Grove Keeper", "The Practical Keeper", "Neri, Local Villager", "The Crown Guardian")
            .Beat(1, "keeper", StoryBeatKind.Talk, "K", "Lira's Plea", "Meet Lira at the village edge",
                T("K> Hey! Can you help me?", "Y> What's wrong?", "K> A dark star fell last night. Now strange vines block our forest spring!", "Y> I'll take a look!"),
                T("K> Thank you! Follow the path. I'll run ahead and wait at the spring!"))
            .Beat(2, "trail-keeper-path-brook-2", StoryBeatKind.Restore, "K", "The Blocked Spring", "Clear the dark vines at the spring",
                T("K> I got here first! Look at those dark vines.", "Y> They're choking the spring. Let's pull!", "K> Pull... pull... Ew, they feel icy cold!"),
                T("K> They're gone! The water is flowing again!", "K> But the monsters still look upset. Can you calm the wild one at Emerald Falls?"))
            .Beat(3, "wild-meadow", StoryBeatKind.Battle, "K", "The Restless Monster", "Calm the restless monster at Emerald Falls", T())
            .Beat(4, "adv-verdant-reach-act-ranger-network-trial-b", StoryBeatKind.Talk, "N", "Neri's Clue", "Ask Neri about the black spark",
                T("N> Hi, {player}! Did you see a black spark fly by?", "Y> Yes! It popped out of that monster.", "N> I saw where it landed. Near the Ancient Grove!", "N> Be careful. Dark things make monsters grumpy."),
                T("N> Here, take this potion for the road. Good luck!"))
            .Beat(5, "adv-verdant-reach-act-hollow-witness-action", StoryBeatKind.Discover, "K", "The Dark Fragment", "Find the dark fragment in the grove",
                T("K> Over here, {player}! Do you see it?", "Y> A black crystal, stuck in the roots!", "K> It's a piece of the fallen star. It makes the forest sad.", "K> The Crown Guardian is hurting too. Let's help!"),
                T("K> Be brave! The Guardian waits by the shrine."))
            .Beat(6, "guardian", StoryBeatKind.Battle, "G", "The Crown Guardian", "Calm the Crown Guardian at the shrine",
                T("G> The dark light hurts... I can't think! Please help me!"))
            .Beat(7, "lorekeeper", StoryBeatKind.Celebrate, "K", "Lira's Thanks", "Return to Lira and share the news",
                T("K> {player}! Look around! The forest is waking up!", "Y> The vines are gone and the flowers are back!", "K> You and your monsters were so brave.", "K> More star pieces fell far away. My friend {nextKeeper} needs help at {nextWorld}.", "Y> Then let's go find them!"),
                T("K> Take this letter to {nextKeeper}. See you soon, friend!"))
            .Done("The Forest Needs Help", "A dark star fell, and its pieces scattered. In Verdant Reach, strange vines choke the forest spring.");

        private static StoryWorld Tideglass() => new WorldScript(1, "Mira, Tide Keeper", "Captain Neris", "Neri, Harbor Neighbor", "The Crown Guardian")
            .Beat(1, "trail-keeper-path-brook-1", StoryBeatKind.Talk, "K", "Mira's Dark Harbor", "Meet Mira at the harbor",
                T("K> Welcome to Tideglass Harbor! I'm Mira.", "K> Our lighthouse beacon went dark last night. Ships are lost in the fog!", "Y> That sounds scary. Let's find out why!", "K> The lighthouse is a short walk east. I'll meet you there."),
                T("K> Good luck! Mind the slippery rocks."))
            .Beat(2, "adv-tideglass-coast-act-harbor-ledger-dispute", StoryBeatKind.Restore, "K", "The Dark Lighthouse", "Check the dark lighthouse",
                T("K> See? The lamp is cold and dark.", "Y> There's a black crack in the glass.", "K> The beacon pearl is missing! Something took it. Let's wake the lamp a little."),
                T("K> It glows a bit! Captain Neris saw the thief. But she's acting dazed. Can you help her?"))
            .Beat(3, "adv-tideglass-coast-act-reef-air-trial-a", StoryBeatKind.Battle, "D", "Captain Neris", "Wake Captain Neris with a friendly duel",
                T("D> A dark light is spinning my head! Duel me, sailor, and snap me out of it!"))
            .Beat(4, "adv-tideglass-coast-act-harbor-ledger-trial-b", StoryBeatKind.Talk, "N", "Neri's Clue", "Ask Neri where the pearl went",
                T("N> The Captain looks like herself again. Thank you!", "Y> Do you know where the beacon pearl went?", "N> A crab dragged it to the old wreck, far east.", "N> Here, take this potion. The sea is cranky today."),
                T("N> Be careful out there, {player}!"))
            .Beat(5, "adv-tideglass-coast-act-wreck-voices-balance", StoryBeatKind.Discover, "K", "The Dark Fragment", "Find the beacon pearl at the wreck",
                T("Y> I found the beacon pearl!", "K> Oh no. A dark fragment is stuck inside it!", "Y> It cracked the pearl. It must be a piece of the fallen star!", "K> The Crown Guardian of the coast is trapped in the same dark light."),
                T("K> Please help it. The Guardian waits at the Tidekeeper's Crown."))
            .Beat(6, "guardian", StoryBeatKind.Battle, "G", "Tidekeeper's Crown", "Calm the Crown Guardian of the coast",
                T("G> The sea has gone quiet... I am so tired. Help me!"))
            .Beat(7, "lorekeeper", StoryBeatKind.Celebrate, "K", "Mira's Bright Thanks", "Return to Mira and see the beacon",
                T("K> You did it, {player}! Listen. The sea is singing again!", "Y> The lighthouse is shining!", "K> See that sail come through the fog? Our boats have found us!", "K> Our pearl burned cold. Tell {nextKeeper} in {nextWorld} before the same thing takes the hearth."),
                T("K> Take this note to {nextKeeper}. Sail safe, friend!"))
            .Done("The Silent Coast", "The coast's lighthouse went dark and its beacon pearl is gone. A dark fragment is the cause.");

        private static StoryWorld Emberfall() => new WorldScript(2, "Kael, Hearth Keeper", "Rhea, Cinder Duelist", "Anya, Hearth Neighbor", "Caldera Crown Guardian")
            .Beat(1, "trail-keeper-path-brook-1", StoryBeatKind.Talk, "K", "Kael's Cold Hearth", "Meet Kael at Basalt Landing",
                T("K> Hey, traveler! I'm Kael.", "K> The great flame of our mountain is almost out!", "Y> Without it, everyone gets cold.", "K> Yes! Go see the old hearth. I'll catch up."),
                T("K> Thanks! Stay warm out there."))
            .Beat(2, "adv-emberfall-peaks-act-mine-breath-conclusion", StoryBeatKind.Restore, "K", "The Fading Hearth", "Feed the fading hearth",
                T("K> Look at the hearth. Only a tiny ember is left.", "Y> It's so dim, and the stones are gray.", "K> Something dark is eating the fire. Let's feed it warm coal!"),
                T("K> Whoosh! The flame jumps up, a little stronger!", "K> Rhea saw the dark thing. But she's acting strange. Please check on her!"))
            .Beat(3, "adv-emberfall-peaks-act-nursery-cradle-trial-a", StoryBeatKind.Battle, "D", "Rhea's Fiery Duel", "Wake Rhea with a friendly duel",
                T("D> The dark light is in my head! Fight me and wake me up!"))
            .Beat(4, "adv-emberfall-peaks-act-mine-breath-trial-b", StoryBeatKind.Talk, "N", "Anya's Clue", "Ask Anya where the dark light fell",
                T("N> Rhea looks like herself again. Thank you!", "Y> Do you know where the dark light fell?", "N> Yes! Past the tall chimney, near the old kiln.", "N> Take this potion. The way is hot!"),
                T("N> Be careful, {player}!"))
            .Beat(5, "adv-emberfall-peaks-act-public-flue-extension-1", StoryBeatKind.Discover, "K", "The Dark Fragment", "Find the fragment near the old kiln",
                T("Y> There! A black crystal sucks up all the heat!", "K> That's a piece of the fallen star! It eats fire.", "Y> The mountain's own flame must be stuck inside the Guardian.", "K> The Caldera Guardian is guarding the last warmth."),
                T("K> Please help it. The Guardian waits at the Crown."))
            .Beat(6, "guardian", StoryBeatKind.Battle, "G", "Caldera Crown Guardian", "Calm the Caldera Crown Guardian",
                T("G> The cold light burns me... Help me!"))
            .Beat(7, "lorekeeper", StoryBeatKind.Celebrate, "K", "Kael's Warm Thanks", "Return to Kael by the hearth",
                T("K> {player}! The flame is roaring again!", "Y> It's so warm and bright!", "K> The whole mountain is cheering. Hear that crackle?", "K> Our chimney works, but look at the still smoke above {nextWorld}. Ask {nextKeeper} where the wind went."),
                T("K> Take this letter to {nextKeeper}. Stay warm, friend!"))
            .Done("The Fading Flame", "The mountain's great flame is almost out. A dark fragment is eating its fire.");

        private static StoryWorld Zephyr() => new WorldScript(3, "Sora, Bell Keeper", "Taren, Sky Racer", "Pella, Sky Gardener", "Cloudcrown Guardian")
            .Beat(1, "trail-keeper-path-brook-1", StoryBeatKind.Talk, "K", "Sora's Silent Bells", "Meet Sora at Cloudstep Dock",
                T("K> Oh, hello! I'm Sora, keeper of the bells.", "K> Listen... no wind. The bells can't ring!", "Y> The wind just stopped? That's odd.", "K> Since a dark star fell, travelers are stuck all over the sky!"),
                T("K> Please check the Wind Organ ahead for me."))
            .Beat(2, "adv-zephyr-heights-act-anchor-rights-conclusion", StoryBeatKind.Restore, "K", "The Silent Wind Organ", "Wake the silent Wind Organ",
                T("K> This is the Wind Organ. It makes our wind.", "Y> Its pipes are cold and gray!", "K> A dark cloud clogs them. Let's blow it out together!"),
                T("K> Hoo-hoo-HOO! The pipes hum and a breeze comes back!", "K> Taren is stuck on the racing deck. Can you cheer her up?"))
            .Beat(3, "adv-zephyr-heights-act-weather-record-trial-a", StoryBeatKind.Battle, "D", "Taren's Sky Duel", "Cheer up Taren with a friendly duel",
                T("D> I can't race without wind! Duel me. I need to move!"))
            .Beat(4, "adv-zephyr-heights-act-anchor-rights-trial-b", StoryBeatKind.Talk, "N", "Pella's Stuck Cart", "Help stranded Pella near the gardens",
                T("N> Oh, thank goodness! My sail cart is stuck.", "Y> Don't worry, we'll push it free!", "N> You're strong! The wind is coming back.", "N> The dark wind started near the Belfry. Here, take this potion."),
                T("N> Fly safe, {player}!"))
            .Beat(5, "adv-zephyr-heights-act-garden-access-action", StoryBeatKind.Discover, "K", "The Dark Fragment", "Find the fragment above the garden",
                T("Y> That black crystal is spinning like a top!", "K> A piece of the fallen star. It scatters the wind!", "Y> So that's why everything is calm.", "K> The Cloudcrown Guardian is guarding it."),
                T("K> Please help our Guardian."))
            .Beat(6, "guardian", StoryBeatKind.Battle, "G", "Cloudcrown Guardian", "Calm the Cloudcrown Guardian",
                T("G> The wind is gone... I am lost! Help me!"))
            .Beat(7, "lorekeeper", StoryBeatKind.Celebrate, "K", "Sora's Windy Thanks", "Return to Sora and hear the bells",
                T("K> The wind is back! Hear all the bells?", "Y> They sound beautiful!", "K> Travelers can fly safely again. Thank you, {player}!", "K> Those seedwings are riding east. Follow them to {nextKeeper} in {nextWorld}, where every lamp has gone dark."),
                T("K> Take this note to {nextKeeper}. Catch a good wind, friend!"))
            .Done("The Missing Wind", "The wind has stopped and travelers are stranded. A dark fragment scatters the breeze.");

        private static StoryWorld Stormforge() => new WorldScript(4, "Iona, Circuit Keeper", "Voss, Relay Striker", "Tessa, Tram Neighbor", "Stormspire Guardian")
            .Beat(1, "trail-keeper-path-brook-1", StoryBeatKind.Talk, "K", "Iona's Dark Station", "Meet Iona at Coppergate Station",
                T("K> Hi! I'm Iona. Welcome to Coppergate Station.", "K> Everything stopped. Lights, trams, all of it!", "Y> A whole station in the dark...", "K> Please help me check the main relay."),
                T("K> It's just up the track. Follow me!"))
            .Beat(2, "adv-stormforge-reach-act-commons-return-conclusion", StoryBeatKind.Restore, "K", "The Dark Relay", "Switch the dark relay back on",
                T("K> This is our main relay. Its crystal is gray.", "Y> There's no light at all.", "K> It needs a jump start. Pull the big lever with me!"),
                T("K> ZAP! Sparks fly and the crystal glows!", "K> Voss tried to fix the next machine, but she's acting wild. Can you calm her?"))
            .Beat(3, "adv-stormforge-reach-act-tram-priority-trial-a", StoryBeatKind.Battle, "D", "Voss's Spark Duel", "Calm Voss with a friendly duel",
                T("D> Too much dark power in my gloves! Duel me before I zap something!"))
            .Beat(4, "adv-stormforge-reach-act-commons-return-trial-b", StoryBeatKind.Talk, "N", "Tessa's Tram", "Check on Tessa and her stalled tram",
                T("N> The tram has been stuck for hours!", "Y> Hold on, the relay is on now!", "N> It moves! You saved us.", "N> Something black fell near the big dynamo. Take this."),
                T("N> Thanks, {player}!"))
            .Beat(5, "adv-stormforge-reach-act-machine-testimony-dispute", StoryBeatKind.Discover, "K", "The Dark Fragment", "Find the fragment by the dynamo",
                T("Y> A black crystal! It's eating the lightning.", "K> A piece of the fallen star! It steals electricity.", "Y> That's why the lights keep dying.", "K> The Stormspire Guardian is stuck with it."),
                T("K> Let's free it. The Guardian waits at the spire."))
            .Beat(6, "guardian", StoryBeatKind.Battle, "G", "Stormspire Guardian", "Calm the Stormspire Guardian",
                T("G> My sparks have all gone dark. Help me!"))
            .Beat(7, "lorekeeper", StoryBeatKind.Celebrate, "K", "Iona's Bright Thanks", "Return to Iona at the relay",
                T("K> Look at Coppergate! Every light is on!", "Y> The trams are running again!", "K> It's the brightest night ever. Thank you, {player}!", "K> That blinking light is a call from {nextKeeper} in {nextWorld}. Someone is trapped in the ice!"),
                T("K> Take this note to {nextKeeper}. Stay charged, friend!"))
            .Done("The Dark Station", "Every light and machine at the station has stopped. A dark fragment is stealing the lightning.");

        private static StoryWorld Frostveil() => new WorldScript(5, "Eira, Aurora Keeper", "Bjorn, Snow Ranger", "Nessa, Fjord Neighbor", "Glaciercrown Guardian")
            .Beat(1, "trail-keeper-path-brook-1", StoryBeatKind.Talk, "K", "Eira's Aurora Shelter", "Meet Eira at Fjordhaven Landing",
                T("K> Oh! A visitor! I'm Eira.", "K> A traveler never came back from the ice.", "Y> Someone is lost in the snow?", "K> Yes. And strange ice has blocked the path. Please look!"),
                T("K> The icy path is ahead. Be careful!"))
            .Beat(2, "adv-frostveil-expanse-act-shelter-line-extension-3", StoryBeatKind.Restore, "K", "The Frozen Path", "Break the ice blocking the path",
                T("K> See that ice wall? It grew overnight.", "Y> It's so thick and cold!", "K> Let's crack it with warm lantern light!"),
                T("K> Crack! The ice breaks and the path opens!", "K> Bjorn went ahead, but he's acting odd. Please check on him!"))
            .Beat(3, "adv-frostveil-expanse-act-fjord-crossing-trial-a", StoryBeatKind.Battle, "D", "Bjorn's Snowy Duel", "Calm Bjorn with a friendly duel",
                T("D> I can't think clearly! The cold is inside my head. Duel me!"))
            .Beat(4, "adv-frostveil-expanse-act-shelter-line-trial-b", StoryBeatKind.Talk, "N", "The Lost Traveler", "Free the lost traveler Nessa",
                T("Y> Look! Someone is trapped in the ice!", "N> Mmm! Help! I can't move!", "Y> Hold on, Nessa! We'll melt it!", "N> Phew! I was so cold. Thank you!"),
                T("N> A black crystal made this ice, far east near the glacier. Take this potion!"))
            .Beat(5, "adv-frostveil-expanse-act-glacier-exit-action", StoryBeatKind.Discover, "K", "The Dark Fragment", "Find the fragment near the glacier",
                T("Y> The ice crystal is black inside!", "K> A piece of the fallen star. It makes ice spread!", "Y> Everything near it is frozen.", "K> The Glaciercrown Guardian is guarding it."),
                T("K> Let's help it."))
            .Beat(6, "guardian", StoryBeatKind.Battle, "G", "Glaciercrown Guardian", "Calm the Glaciercrown Guardian",
                T("G> So cold... I can't feel the aurora. Help me!"))
            .Beat(7, "lorekeeper", StoryBeatKind.Celebrate, "K", "Eira's Warm Thanks", "Return to Eira under the aurora",
                T("K> The ice is melting and the aurora is back!", "Y> Everyone looks so happy.", "K> Nessa is warm and safe. Thank you, {player}!", "K> Through the clear ice I can see a tower going dim. Take word to {nextKeeper} in {nextWorld}."),
                T("K> Take this note to {nextKeeper}. Stay cozy, friend!"))
            .Done("The Lost Traveler", "A traveler is trapped in spreading ice. A dark crystal is the cause.");

        private static StoryWorld Dawnspire() => new WorldScript(6, "Avel, Garden Keeper", "Ciela, Dawn Duelist", "Oriel, Garden Neighbor", "Dawnspire Guardian")
            .Beat(1, "trail-keeper-path-brook-1", StoryBeatKind.Talk, "K", "Avel's Closed Garden", "Meet Avel at Sunpetal Gate",
                T("K> Welcome to Dawnspire Sanctuary! I'm Avel.", "K> Our great sun tower is fading.", "Y> It looks sad and dim from here.", "K> Part of the garden is too dark to walk. Please check the tower."),
                T("K> The tower is just ahead."))
            .Beat(2, "adv-dawnspire-sanctuary-act-founders-gate-extension-1", StoryBeatKind.Restore, "K", "The Dim Sun Tower", "Relight the dim sun tower",
                T("K> This tower lights the whole garden.", "Y> Its glass is cloudy and gray.", "K> Let's polish it and wake its light!"),
                T("K> Shine! It glows warm gold again, a little!", "K> Ciela guards the gate. She might know why. Ask her!"))
            .Beat(3, "adv-dawnspire-sanctuary-act-public-water-trial-a", StoryBeatKind.Battle, "D", "Ciela's Dawn Duel", "Clear Ciela's head with a friendly duel",
                T("D> The light in my eyes hurts! Duel me and clear my head!"))
            .Beat(4, "adv-dawnspire-sanctuary-act-founders-gate-trial-b", StoryBeatKind.Talk, "N", "Oriel's Lost Path", "Help Oriel, who is lost in the dark",
                T("N> I can't find my way home! It's too dark!", "Y> Follow me, Oriel!", "N> Thank you! I saw a black star piece fall near the council hall.", "N> Take this potion for your trip!"),
                T("N> Good luck, {player}!"))
            .Beat(5, "adv-dawnspire-sanctuary-act-open-council-balance", StoryBeatKind.Discover, "K", "The Dark Fragment", "Find the fragment by the council hall",
                T("Y> The crystal swallowed the light around it!", "K> A piece of the fallen star! It steals sunshine.", "Y> No wonder the tower faded.", "K> The Dawnspire Guardian holds the last light."),
                T("K> Please help it."))
            .Beat(6, "guardian", StoryBeatKind.Battle, "G", "Dawnspire Guardian", "Calm the Dawnspire Guardian",
                T("G> The light is fading... Please help me!"))
            .Beat(7, "lorekeeper", StoryBeatKind.Celebrate, "K", "Avel's Golden Thanks", "Return to Avel in the garden",
                T("K> The sanctuary shines again!", "Y> The sun tower is golden!", "K> Travelers can walk safely again. Thank you, {player}!", "K> Take one of our lamps to {nextKeeper} in {nextWorld}. The paths there have lost their light."),
                T("K> Take this note to {nextKeeper}. Walk in the light, friend!"))
            .Done("The Broken Sanctuary", "The sanctuary's great light tower is fading and part of the garden is dark. A dark fragment steals its sunshine.");

        private static StoryWorld Umbral() => new WorldScript(7, "Nyra, Vigil Keeper", "Corvin, Night Duelist", "Lumi, Vigil Neighbor", "Hollowcrown Guardian")
            .Beat(1, "trail-keeper-path-brook-1", StoryBeatKind.Talk, "K", "Nyra's Nameless Vigil", "Meet Nyra at the crypt gate",
                T("K> Hello. I'm Nyra, keeper of the vigil.", "K> Our lanterns are missing! Now the paths are scary.", "Y> I can't see much at all.", "K> Please help me light the lanterns ahead."),
                T("K> Stay close to the glow."))
            .Beat(2, "adv-umbral-hollow-act-civilian-names-conclusion", StoryBeatKind.Restore, "K", "The Dark Lanterns", "Relight the lanterns along the path",
                T("K> Here are our old lanterns. All dark.", "Y> They look empty and sad.", "K> Let's light them with my tiny spark."),
                T("K> Pop! One by one, the lanterns glow warm and bright!", "K> Corvin watches the crypt gate, but he's upset. Could you talk with him?"))
            .Beat(3, "adv-umbral-hollow-act-answering-choir-trial-a", StoryBeatKind.Battle, "D", "Corvin's Shadow Duel", "Calm Corvin with a friendly duel",
                T("D> The dark makes me jumpy! Duel me to calm my nerves."))
            .Beat(4, "adv-umbral-hollow-act-civilian-names-trial-b", StoryBeatKind.Talk, "N", "Lumi in the Dark", "Help Lumi, who is scared of the dark",
                T("N> It's so dark! I lost my lantern.", "Y> Here, we'll find your way.", "N> You're so kind! I saw a black star piece fall in the old crypt.", "N> Take this potion, brave one."),
                T("N> Be careful, {player}!"))
            .Beat(5, "adv-umbral-hollow-act-refuge-exit-extension-7", StoryBeatKind.Discover, "K", "The Dark Fragment", "Find the fragment in the old crypt",
                T("Y> A black crystal. It swallows all the light!", "K> A piece of the fallen star! It stole our lights.", "Y> So that's where the lanterns went.", "K> The Hollowcrown Guardian watches over it."),
                T("K> Please help it."))
            .Beat(6, "guardian", StoryBeatKind.Battle, "G", "Hollowcrown Guardian", "Calm the Hollowcrown Guardian",
                T("G> The dark is so heavy... Please help me!"))
            .Beat(7, "lorekeeper", StoryBeatKind.Celebrate, "K", "Nyra's Bright Thanks", "Return to Nyra by the lanterns",
                T("K> Look at the Hollow! Every lantern is lit!", "Y> Everything feels warm and safe!", "K> The paths are bright again. Thank you, {player}!", "K> A traveler came through our lit gate. She brings word from {nextKeeper} in {nextWorld} of a poisoned spring."),
                T("K> Take this note to {nextKeeper}. Keep your lantern lit, friend!"))
            .Done("The Lost Lights", "The hollow's lanterns have vanished and the paths are dark. A dark fragment swallowed their light.");

        private static StoryWorld Venomfen() => new WorldScript(8, "Tavi, Fen Apothecary", "Vela, Mire Tracker", "Fern, Clinic Neighbor", "Sporecrown Guardian")
            .Beat(1, "trail-keeper-path-brook-1", StoryBeatKind.Talk, "K", "Tavi's Quiet Apothecary", "Meet Tavi at Reedhaven Dock",
                T("K> Hi, I'm Tavi, the fen apothecary.", "K> Our spring turned dirty and purple. Nobody can drink it!", "Y> Yuck! Where does it come from?", "K> Let's follow the dirty water and find out."),
                T("K> The spring is just ahead."))
            .Beat(2, "adv-venomfen-marsh-act-clinic-samples-extension-6", StoryBeatKind.Restore, "K", "The Dirty Spring", "Clean the dirty spring pool",
                T("K> Look at this pool. All gunky and purple.", "Y> It's bubbling and it smells awful.", "K> Let's scoop out the muck and use my clean reeds."),
                T("K> Splash! The water turns clear and sparkly!", "K> But more dirty water is coming. Vela tracked it. Ask her!"))
            .Beat(3, "adv-venomfen-marsh-act-research-drain-trial-a", StoryBeatKind.Battle, "D", "Vela's Muddy Duel", "Calm Vela with a friendly duel",
                T("D> The sludge made my monsters wild! Duel me to calm us down."))
            .Beat(4, "adv-venomfen-marsh-act-clinic-samples-trial-b", StoryBeatKind.Talk, "N", "Fern's Clinic", "Check on Fern at the little clinic",
                T("N> Everyone got sick from the water!", "Y> Don't worry, the spring is clean now.", "N> That's a relief! The dirty water comes from a black crystal.", "N> It's in the old drain! Take this potion."),
                T("N> Thank you, {player}!"))
            .Beat(5, "adv-venomfen-marsh-act-spore-foundation-action", StoryBeatKind.Discover, "K", "The Dark Fragment", "Find the black crystal in the old drain",
                T("Y> A black crystal is leaking dirty water!", "K> A piece of the fallen star! It poisons the water.", "Y> That's what made the spring dirty.", "K> The Sporecrown Guardian is stuck beside it."),
                T("K> Let's help it."))
            .Beat(6, "guardian", StoryBeatKind.Battle, "G", "Sporecrown Guardian", "Calm the Sporecrown Guardian",
                T("G> The dirty water is in my roots... Help me!"))
            .Beat(7, "lorekeeper", StoryBeatKind.Celebrate, "K", "Tavi's Clear Thanks", "Return to Tavi at the spring",
                T("K> The whole fen is clean again!", "Y> The water is shining!", "K> Everyone can drink safely. Thank you, {player}!", "K> The grit from the drain shines like a star. Take that clue to {nextKeeper} in {nextWorld}."),
                T("K> Take this note to {nextKeeper}. Drink plenty of water, friend!"))
            .Done("The Dirty Spring", "The fen's spring is polluted. A dark fragment in the old drain is the source.");

        private static StoryWorld Astral() => new WorldScript(9, "Selene, Dream Keeper", "Lyren, Star Duelist", "Aster, Memory Witness", "Reveriecrown Guardian",
                "L", "Lira, Grove Keeper", "M", "Mira, Tide Keeper", "E", "Kael, Hearth Keeper")
            .Beat(1, "trail-keeper-path-brook-1", StoryBeatKind.Talk, "K", "Selene's Dream Observatory", "Meet Selene at the starlit arrival",
                T("K> I'm Selene, keeper of the dream stars.", "K> You came so far! Lira wrote to me about you.", "Y> The dark star's last piece is here?", "K> Yes. Its core is close. First, let's see how the sky is doing."),
                T("K> The star chart is just ahead."))
            .Beat(2, "adv-astral-reverie-act-vow-provenance-conclusion", StoryBeatKind.Restore, "K", "The Fading Constellation", "Relight the fading constellation",
                T("K> This old star chart holds the sky together.", "Y> The stars are going out, one by one!", "K> Let's light them again with our hope!"),
                T("K> Twinkle! The stars glow bright again!", "K> Lyren, the star duelist, went to look. She seems dazed. Please check!"))
            .Beat(3, "adv-astral-reverie-act-memory-refuge-trial-a", StoryBeatKind.Battle, "D", "Lyren's Star Duel", "Wake Lyren with a friendly duel",
                T("D> The dark star is whispering to me! Duel me and silence it!"))
            .Beat(4, "adv-astral-reverie-act-vow-provenance-trial-b", StoryBeatKind.Talk, "N", "Aster's Memory", "Ask Aster where the star core is",
                T("N> You're the traveler who helped everyone!", "Y> Do you know where the dark star's core is?", "N> At the end of the star bridge, past the Orrery.", "N> Take this potion. You'll need it!"),
                T("N> Good luck, {player}!"))
            .Beat(5, "adv-astral-reverie-act-assembly-neighbor-extension-5", StoryBeatKind.Discover, "K", "The Star Core", "Find the star core on the bridge",
                T("Y> The dark star's core! It's huge!", "K> It's cracked, and it leaks dark light into every world.", "Y> We have to stop it together.", "K> The Reveriecrown Guardian guards it. Please be brave!"),
                T("K> The Guardian waits at the Crown."))
            .Beat(6, "guardian", StoryBeatKind.Battle, "G", "Reveriecrown Guardian", "Calm the Reveriecrown Guardian",
                T("G> The core is breaking my dreams... Please save us!"))
            .Beat(7, "lorekeeper", StoryBeatKind.Celebrate, "K", "The Final Celebration", "Return to Selene and meet your friends",
                T("K> You did it, {player}! The star core is calm!", "L> You did it! The worlds are safe!", "Y> We did it together!", "M> Look! Every keeper came to thank you.", "L> Our adventure was amazing!", "Y> And there's more to discover!"),
                T("K> Thank you, all my friends. The stars are shining again!"))
            .Done("The Final Star", "The last piece of the fallen star, its core, is cracked and hurting every world. Friends from all the worlds gather to help.");
    }
}
