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

        public static string Objective(WorldProgress p)
        {
            if (p == null || !p.HasStoryFlag("lanterns-heart-failing"))
                return "A fading light — meet Lira at the forest lantern in Verdant Reach.";
            if (!p.HasCompleted("verdant-reach", "guardian"))
                return "The forest's trust — follow the forest trail and earn the Crown Guardian's blessing.";
            if (!p.HasStoryFlag("lanterns-sea-beacon"))
                return "Across root and wave — take the lantern passage to Tideglass Coast and speak to Mira.";
            if (!p.HasStoryFlag("lanterns-echo-pearl"))
                return "The lost song — explore the Sunken Ruins and recover the echo pearl from the shipwreck.";
            if (!p.HasStoryFlag("lanterns-hidden-root-open"))
                return "A memory in the roots — bring the pearl's song back to Lira in Verdant Reach.";
            if (!p.HasStoryFlag("lanterns-root-spark"))
                return "The hidden heart — find the Hollow Heart, face the Root Warden, and collect the living root-spark.";
            if (!p.HasStoryFlag("lanterns-beacon-restored"))
                return "Lanterns beneath the tide — return the living root-spark to Mira at Tideglass Harbor.";
            if (!p.HasStoryFlag("lanterns-homecoming"))
                return "A new dawn — visit Lira once more to share the restored lantern song.";
            if (!p.HasStoryFlag("sanctuary-epilogue"))
                return "A place to belong — return Home to celebrate your homecoming with your companions. Rest happens automatically.";
            if (!p.HasCompleted("tideglass-coast", "guardian"))
                return "The tidekeeper's trust — return to Tideglass Coast, follow the upper coast trail and defeat its Crown Guardian to open the road to Emberfall Peaks.";
            for (int i = 0; i < SigilWorldIds.Length; i++)
            {
                string id = SigilWorldIds[i], name = SigilWorldNames[i];
                // Completed guardian records also cover earlier Fire saves which predate the new sigil flags.
                if (p.HasCompleted(id, "guardian")) continue;
                if (!p.HasCompleted(id, "keeper") && !p.HasStoryFlag(id + "-welcomed"))
                    return name + " — follow the lantern road from " + (i == 0 ? "Tideglass Coast" : SigilWorldNames[i - 1]) +
                        " and meet " + Keepers[i] + " to learn how its sigil can join the concord.";
                if (!p.HasCompleted(id, "lorekeeper") && !p.HasStoryFlag(id + "-oath"))
                    return name + " — follow the wild trails, befriend its native companions and listen at " + Promises[i] + ".";
                if (!p.HasCompleted(id, "sentinel"))
                    return name + " — carry the keeper's promise to the shrine sentinel and earn passage to the sigil altar.";
                if (!p.HasCompleted(id, "shrine"))
                    return name + " — the sentinel has opened the way. Visit the sigil shrine above its gate.";
                return name + " — challenge the crown guardian to unite its sigil with the concord. " +
                    (i + 1 < SigilWorldIds.Length ? "Its blessing opens the road to " + SigilWorldNames[i + 1] + "."
                        : "Then follow the Concord Homecoming road back to Verdant Reach.");
            }
            if (!p.HasStoryFlag("concord-homecoming"))
                return "Concord Homecoming — all ten guardians have answered. Follow the passage beside Astral Reverie's crown back to Verdant Reach, then bring your companions Home.";
            return "The concord shines — story complete. All ten realms now answer one another. Return Home, enjoy time with your companions and explore every road together.";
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
