namespace Aevareth.Adventure
{
    /// <summary>Derives the next story step from existing, migration-safe world milestones.</summary>
    public static class CampaignJournal
    {
        internal static readonly string[] SigilWorldIds = { "emberfall-peaks", "zephyr-heights", "stormforge-reach",
            "frostveil-expanse", "dawnspire-sanctuary", "umbral-hollow", "venomfen-marsh", "astral-reverie" };
        internal static readonly string[] SigilWorldNames = { "Emberfall Peaks", "Zephyr Heights", "Stormforge Reach",
            "Frostveil Expanse", "Dawnspire Sanctuary", "Umbral Hollow", "Venomfen Marsh", "Astral Reverie" };
        internal static readonly string[] Keepers = { "Kael", "Sora", "Iona", "Eira", "Avel", "Nyra", "Tavi", "Selene" };
        internal static readonly string[] Promises = { "the Hearthkeepers' Vow", "the Wind Organ", "the First Smiths' Circuit",
            "the Glacier's Memory", "the Sanctuary's First Vow", "the Forgotten Names", "the Apothecaries' Balance", "the Concord's Missing Memory" };

        public static string Title => "Concord of the Ten Realms";

        /// <summary>The one primary HUD objective for a chapter's next main stop: its short instruction when authored.</summary>
        public static string StopObjective(RealmChapter chapter, AdventureActivity activity) =>
            chapter.Title + " · " + (string.IsNullOrWhiteSpace(activity.Objective)
                ? activity.Title + ". Follow its clue in the Journey Journal." : activity.Objective);

        /// <summary>Location of the existing journal milestone; this reads saved evidence only.</summary>
        public static bool TryGetDestination(WorldProgress p, out string mapId, out string nodeId)
        {
            mapId="verdant-reach";nodeId="keeper";
            if(p==null||!p.HasStoryFlag("lanterns-heart-failing"))return true;
            if(!p.HasCompleted(mapId,"guardian")){nodeId="guardian";return true;}
            if(!p.HasStoryFlag("lanterns-sea-beacon")){mapId="tideglass-coast";return true;}
            if(!p.HasStoryFlag("lanterns-echo-pearl")){mapId="tideglass-coast";nodeId="echo-pearl";return true;}
            if(!p.HasStoryFlag("lanterns-hidden-root-open"))return true;
            if(!p.HasStoryFlag("lanterns-root-spark")){nodeId="hidden-root";return true;}
            if(!p.HasStoryFlag("lanterns-beacon-restored")){mapId="tideglass-coast";return true;}
            if(!p.HasStoryFlag("lanterns-homecoming"))return true;
            if(!p.HasStoryFlag("sanctuary-epilogue")){mapId="home";nodeId=null;return true;}
            nodeId="guardian";
            if(!p.HasCompleted("tideglass-coast",nodeId)){mapId="tideglass-coast";return true;}
            foreach(string id in SigilWorldIds)if(!p.HasCompleted(id,nodeId)){mapId=id;return true;}
            if(!p.HasStoryFlag("concord-homecoming")){mapId="astral-reverie";nodeId="world-passage";return true;}
            mapId="home";nodeId=null;
            return !p.HasStoryFlag(AdventureFlags.EpilogueDone);
        }

        /// <summary>Short, plain next step in the form "Place — what to do". Reading it never writes a save.</summary>
        public static string Objective(WorldProgress p)
        {
            if (p == null || !p.HasStoryFlag("lanterns-heart-failing"))
                return "Verdant Reach — meet Lira at the forest lantern.";
            if (!p.HasCompleted("verdant-reach", "guardian"))
                return "Verdant Reach — follow the forest trail to the Crown Guardian.";
            if (!p.HasStoryFlag("lanterns-sea-beacon"))
                return "Tideglass Coast — take the lantern road and meet Mira.";
            if (!p.HasStoryFlag("lanterns-echo-pearl"))
                return "Tideglass Coast — find the Echo Pearl in the shipwreck.";
            if (!p.HasStoryFlag("lanterns-hidden-root-open"))
                return "Verdant Reach — bring the Echo Pearl to Lira.";
            if (!p.HasStoryFlag("lanterns-root-spark"))
                return "Verdant Reach — find the root-spark at the Hollow Heart.";
            if (!p.HasStoryFlag("lanterns-beacon-restored"))
                return "Tideglass Coast — bring the root-spark to Mira.";
            if (!p.HasStoryFlag("lanterns-homecoming"))
                return "Verdant Reach — tell Lira the beacon shines again.";
            if (!p.HasStoryFlag("sanctuary-epilogue"))
                return "Home — celebrate with your companions. Rest happens automatically.";
            if (!p.HasCompleted("tideglass-coast", "guardian"))
                return "Tideglass Coast — defeat the Crown Guardian to open the road to Emberfall Peaks.";
            for (int i = 0; i < SigilWorldIds.Length; i++)
            {
                string id = SigilWorldIds[i], name = SigilWorldNames[i];
                // Completed guardian records also cover earlier Fire saves which predate the new sigil flags.
                if (p.HasCompleted(id, "guardian")) continue;
                if (!p.HasCompleted(id, "keeper") && !p.HasStoryFlag(id + "-welcomed"))
                    return name + " — meet " + Keepers[i] + " the keeper.";
                if (!p.HasCompleted(id, "lorekeeper") && !p.HasStoryFlag(id + "-oath"))
                    return name + " — hear " + Keepers[i] + "'s promise.";
                if (!p.HasCompleted(id, "sentinel"))
                    return name + " — take the promise to the shrine sentinel.";
                if (!p.HasCompleted(id, "shrine"))
                    return name + " — visit the sigil shrine above the gate.";
                return name + " — challenge the Crown Guardian. " +
                    (i + 1 < SigilWorldIds.Length ? "It opens the road to " + SigilWorldNames[i + 1] + "."
                        : "Then follow the road back to Verdant Reach.");
            }
            if (!p.HasStoryFlag("concord-homecoming"))
                return "Concord Homecoming — all ten guardians answered. Take the Astral Reverie passage to Verdant Reach, then go Home.";
            return "The concord shines — story complete. All ten realms answer one another. Return Home and enjoy your companions.";
        }
        public static string Story => "Lira's forest lanterns are fading, and Mira's sea beacon has lost its song. " +
            "The old bond between root and wave can only be restored by a keeper who earns the guardians' trust. " +
            "Carry the echo pearl's memory to the hidden forest heart, then bring its living light back to the coast. " +
            "Their restored lantern road reaches eight more sigil realms: Emberfall Peaks, Zephyr Heights, Stormforge Reach, " +
            "Frostveil Expanse, Dawnspire Sanctuary, Umbral Hollow, Venomfen Marsh and Astral Reverie. " +
            "Learn each keeper's promise, earn every guardian's trust, and bring the concord of all ten realms home. " +
            "Every companion you befriend has a place waiting at Home.";
    }
}
