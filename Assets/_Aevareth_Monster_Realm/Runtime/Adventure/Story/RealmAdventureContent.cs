using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Aevareth.Adventure
{
    /// <summary>Authored, finite adventures. Timings are design budgets, never availability gates.</summary>
    public static partial class RealmAdventureContent
    {
        public static readonly string[] WorldIds = { "verdant-reach", "tideglass-coast", "emberfall-peaks", "zephyr-heights", "stormforge-reach", "frostveil-expanse", "dawnspire-sanctuary", "umbral-hollow", "venomfen-marsh", "astral-reverie" };
        public static readonly string[] WorldNames = { "Verdant Reach", "Tideglass Coast", "Emberfall Peaks", "Zephyr Heights", "Stormforge Reach", "Frostveil Expanse", "Dawnspire Sanctuary", "Umbral Hollow", "Venomfen Marsh", "Astral Reverie" };
        private static readonly string[] Keepers = { "Lira", "Mira", "Kael", "Sora", "Iona", "Eira", "Avel", "Nyra", "Tavi", "Selene" };
        private static readonly float[] MinimumHours = { 4, 4.5f, 5, 5.5f, 6, 6.5f, 7, 7.5f, 8, 9 };
        private static readonly float[] MaximumHours = { 5, 6, 7, 7.5f, 8, 8.5f, 9, 10, 11, 12 };
        public static readonly string[] BattleCampTargets = { "wild-meadow", "wild-canopy", "wild-ruins", "sentinel", "guardian" };

        private sealed class Script
        {
            public string Title, Evidence, EvidenceResult, RoutePrompt, RouteA, RouteB, RouteResultA, RouteResultB;
            public string Puzzle, Answer, HintA, HintB, Solved, Resolution, FinishPuzzle, FinishAnswer, FinishHint, FinishResult;
            public Script(string title, string evidence, string evidenceResult, string routePrompt, string routeA, string routeB,
                string routeResultA, string routeResultB, string puzzle, string answer, string hintA, string hintB,
                string solved, string resolution, string finishPuzzle, string finishAnswer, string finishHint, string finishResult)
            {
                Title=title; Evidence=evidence; EvidenceResult=evidenceResult; RoutePrompt=routePrompt; RouteA=routeA; RouteB=routeB;
                RouteResultA=routeResultA; RouteResultB=routeResultB; Puzzle=puzzle; Answer=answer; HintA=hintA; HintB=hintB;
                Solved=solved; Resolution=resolution; FinishPuzzle=finishPuzzle; FinishAnswer=finishAnswer; FinishHint=finishHint; FinishResult=finishResult;
            }
        }

        private static readonly Script[] Scripts =
        {
            new Script("The Refuge Beneath the Roots",
                "Three ranger slates survive beside a dry woodland channel. A fern curls toward running water, a moth faces the sheltered grove, and a crown points uphill. Lira asks you to study their order before moving the sluice stones.",
                "You copy the ranger signs: water first, shelter second, crown last. The channels were built to shelter small creatures, never to drain the grove for the shrine.",
                "The channel can first reach the injured creatures at Fern Refuge or the families trapped at Willow Bridge. Both can be saved; your first route determines who can help restore the shared channel.",
                "Reach Fern Refuge first", "Stabilize Willow Bridge first",
                "The refuge tenders show you how roots carry water without being cut. Their woven supports will hold the final sluice.",
                "The bridge families anchor a safe crossing. Their recovered ranger winch can lift the final sluice without cutting a root.",
                "The fern, moth and crown levers feed three channels. The ranger slates said water, shelter, crown. Which order restores the woodland without emptying the refuge?",
                "Fern, moth, then crown", "Crown first draws water away from the lowest refuge. Read the ranger signs from the river upward.", "The moth marks shelter, not the source. Find the fern's running water first.",
                "The lower channel fills, then the shelter pool, then the shrine basin. Fresh tracks reveal a route toward the Hollow Heart.",
                "The final sluice is jammed against a living root. Use the help earned on your chosen rescue route; cutting the root would silence the woodland channel again.",
                "The heart's three bowls bear river, nest and crown signs. Water already reaches the river bowl. Which bowl must receive the next share before the crown?",
                "The nest shelter bowl", "The crown is last in the ranger promise. The refuge must be safe before the shrine can ask for water.",
                "The refuge and shrine share the same current. Lira marks the safe woodland route on your journal; the guardian can now judge the restored promise."),
            new Script("The Harbor That Remembers",
                "At the old tide-lock, a carved ledger pairs an open shell with the harbor, a closed shell with the wreck and a star with the beacon. Mira points out that these are valve positions, not a schedule tied to the real moon.",
                "The ledger records a safe order: open the harbor inlet, isolate the wreck channel, then feed the beacon stair. You may reset the lock freely.",
                "A diver knows a path below the reef; a harbor pilot can lead you along the broken causeway. Choose whose route to investigate first; neither route requires waiting for a tide.",
                "Explore the diver's reef path", "Survey the pilot's causeway",
                "The diver lends a pressure chart. It reveals which lower valve can release water without flooding the pearl chamber.",
                "The pilot's causeway survey uncovers an emergency bypass. It can drain the pearl chamber through a safe upper channel.",
                "The tide-lock has harbor, wreck and beacon controls. The ledger warns that feeding the wreck before isolating it floods the stair. Set the safe sequence.",
                "Harbor open, wreck closed, beacon fed", "The wreck control isolates the chamber; opening it sends water into the route you need to walk.", "The beacon cannot be supplied until the harbor inlet and isolated wreck establish a safe current.",
                "Water runs beneath the causeway instead of across it. The drowned stair becomes a reversible route to the wreck district.",
                "The pearl chamber still holds pressure. Use the pressure chart or the emergency bypass from your chosen route to release it safely.",
                "Two beacon lenses face sea and forest, while a third faces the empty sky. The pearl's song answers root and wave. Which pair must face one another?",
                "Sea and forest lenses", "The sky lens records weather. The restored bond is between root and wave.",
                "The harbor lights answer the forest. Mira preserves the lock chart so future travelers can cross without waiting or taking a dangerous shortcut."),
            new Script("A Hearth for Every Refuge",
                "The first kiln's wall depicts three vents: a low shelter, a broad shared flue and a narrow crown chimney. The oldest soot lies at the shelter, showing that the mountain once warmed its people before its monuments.",
                "You recover the kiln maker's rule: shelter heat first, excess through the shared flue, crown chimney last. A carrying cradle protects the living coal.",
                "A cold miners' refuge and the upper nursery both need the first coal. Choose a safe route to warm one first; their residents will then help carry warmth to the other.",
                "Warm the miners' refuge", "Warm the upper nursery",
                "The miners repair the cradle's stone feet. You can carry the coal across the basalt gate without drawing heat from living roots.",
                "The nursery tenders line the cradle with ashflower clay. Its gentle heat can cross the basalt gate without burning the refuge bridge.",
                "A shelter vent, shared flue and crown chimney compete for the kiln's first heat. Which configuration follows the oldest soot and preserves the coal?",
                "Shelter open, shared flue balanced, crown low", "The crown chimney draws the strongest draft and can consume the coal before the refuges warm.", "Closing the shared flue traps heat. The kiln needs a balanced outlet after the shelter receives warmth.",
                "The kiln burns steadily instead of flaring. You take a living coal in the protected cradle, not a resource that must be farmed again.",
                "At the basalt gate the hearth's draft pulls toward the shrine. Use the cradle prepared by the people you warmed first and restore the second refuge before approaching the crown.",
                "The altar asks whether the last ember belongs to its crown, its keeper or every cold refuge. The kiln maker's wall shows the answer.",
                "Share the ember among the refuges", "The oldest soot marks the shelter. A crown can witness the promise without owning its warmth.",
                "Both refuges answer with a steady light. Kael carries the renewed hearth's promise to the guardian rather than claiming that a battle alone repaired the mountain."),
            new Script("The Wind Organ's Promise",
                "Three organ pipes bear the marks of anchor, bridge and bell. A pilgrim's rubbing explains that the anchor steadies the terrace, the bridge carries its neighbor and only then can the bell safely call across the heights.",
                "You record anchor, bridge, bell. Wind vanes respond to deliberate turns; there is no weather timer or narrow timing window.",
                "A monastery terrace drifts away from a garden island. You can establish the lower rope anchors or repair the upper bell framework first; each group offers a different way to carry the organ's final note.",
                "Secure the lower rope anchors", "Repair the upper bell framework",
                "The rope pilgrims teach you a paired knot. It lets two terraces share the strain when the organ draws its strongest breath.",
                "The bellwrights lend a resonant brace. It holds the organ's last pipe steady while the neighboring terrace crosses.",
                "Turn the organ vanes to send breath through three marked pipes. Which order prevents the bell's call from pulling apart an unanchored bridge?",
                "Anchor, bridge, then bell", "A bell is the invitation after safety is restored. It cannot substitute for the first anchor.", "The bridge needs a stable terrace on either side. Read the pilgrim's marks from foundation to voice.",
                "The organ's first chord steadies the lower spans. A previously broken loop now has a safe return crossing.",
                "The final pipe shakes as two terraces pull against one another. Apply the paired knot or resonant brace earned on your chosen route.",
                "At the Gale Belfry one rope pulls alone and a second distributes its weight across two terraces. Which arrangement expresses the organ's promise?",
                "Share the pull between both terraces", "The pilgrim's vow says each rope carries another. Pulling harder on one anchor repeats the old failure.",
                "The sky bells ring over stable bridges. Sora hears both islands answer, and the guardian's road opens to a restored community."),
            new Script("The Current We Share",
                "Iona's workshop ledger marks return wires with circles and supply wires with arrows. An old fuse sketch shows why a circuit must close its return before taking storm power. A third symbol marks the homes the forge once served.",
                "You copy the safe circuit: earth the return, connect the homes, then admit the supply. Switches are reversible and wrong circuits discharge harmlessly.",
                "The darkened commons needs safe light, while the stalled tram carries stranded workers. Choose which circuit to repair first; its crew will help finish the central relay.",
                "Light the commons first", "Restore the workers' tram first",
                "Commons electricians give you a measured grounding braid. It can shield the central relay while every district reconnects.",
                "The tram crew recovers a spare return coil. It can complete the central relay without drawing power away from the commons.",
                "The relay has return, homes and supply switches. The fuse sketch warns that an ungrounded supply burns out the useful route. Set the safe connection.",
                "Return grounded, homes connected, supply last", "The supply is last. Grounding is the first protection, not a reward for finishing the circuit.", "Bypassing the homes recreates the hoarded storm. Follow the shared circuit shown in the workshop ledger.",
                "The conductor channels glow in sequence. A safe relay releases the lightning trapped above the forge.",
                "The old central coil has a gap. Fit the grounding braid or spare return coil from your chosen district, then send power to both neighborhoods.",
                "The dynamo's last switch can feed only the crown or split its current through the already grounded homes. Which completes the first smiths' design?",
                "Split the current through the homes", "The circle marks a shared return. A crown-only circuit repeats the failure described in Iona's ledger.",
                "Homes, tram and forge share one safe current. Iona records who helped the relay so the guardian sees a restored circuit rather than a hoarded storm."),
            new Script("Shelters of the Long Aurora",
                "A glacier relief reflects three shelter signs: an open door, a covered lantern and a guiding star. Eira explains that the glacier holds a memory of welcoming a traveler, protecting their light and only then sending them onward.",
                "You trace door, lantern, star. The reflection plates turn by hand and hold their positions until you change them.",
                "Lost surveyors wait on the surface fjord while a family shelters in blue caverns. Choose a route to reach one first; both groups can help reveal the glacier's oldest memory.",
                "Follow the surface shelter route", "Enter the blue caverns",
                "The surveyors lend a shelter map etched on frostglass. It reveals a safe reflection angle through the glacier's outer wall.",
                "The cavern family lends an old covered lantern. Its steady glow reveals the glacier's memory without cracking the ice.",
                "Three reflection plates show door, lantern and star. Which sequence follows the winter relief and guides travelers safely through the glacier?",
                "Open door, covered lantern, guiding star", "A star sends someone onward; first the door must give them shelter.", "The lantern is protected after entry. Turning it toward the star too soon leaves the traveler outside.",
                "The glacier reflects a line of open shelters. A quiet cavern route appears beneath the fjord.",
                "A blank panel interrupts the shelter line. Use the frostglass map or covered lantern from your rescue route to reveal the missing refuge.",
                "The aurora shrine remembers one final traveler outside a crowded shelter. Its door can be barred or its sleeping places shared. What completes the winter vow?",
                "Share the shelter and open its door", "Eira's relief begins with an open door. The guardian's memory concerns care, not possession of a warmer room.",
                "The aurora reflects every open shelter. Eira can guide the lost by a living promise whose final door remains open."),
            new Script("The Garden Without Walls",
                "The sanctuary's founding mural places an empty bench beside a spring and an unbarred gate. Avel asks you to compare it with the newer crest that hides the bench behind a wall. The older garden welcomed travelers before judging their origin.",
                "You sketch bench, spring, open gate: a place to rest, water to recover, then free passage. The newer wall is an alteration, not the first vow.",
                "The gate wardens fear an unlit caravan; the orchard residents fear losing their water. Choose which community to hear first, then bring its evidence to a joint hearing.",
                "Hear the travelers at the gate", "Hear the orchard residents",
                "The travelers show the older entry seal, which promised refuge without a crest. Their testimony can open the joint hearing.",
                "The orchard residents reveal an abandoned public channel. Their survey proves that welcoming travelers need not empty the garden's spring.",
                "The mirror pool offers bench, spring and gate reflections. Arrange them according to the older mural rather than the newer wall crest.",
                "Bench, spring, then open gate", "The newer crest makes a wall look ancient. Check the mural's empty bench before deciding who belongs.", "A gate without rest or water is only a road past the refuge. The founders provided care before departure.",
                "Reflected light reaches the public channel. The garden's closed districts now share a visible source of water.",
                "At the joint hearing, present either the travelers' entry seal or the orchard's public-channel survey. Your chosen evidence must protect both welcome and water.",
                "The Lumen Fountain asks whose reflection belongs in the garden: only its founders, only its keepers or every traveler offered a place. Which restores the first vow?",
                "Every traveler offered a place", "The empty bench waits for someone who has not arrived yet. It is not reserved for the people already inside.",
                "The public channel fills and the garden gate opens. Avel invites the unlit caravan into the same refuge the orchard residents have restored."),
            new Script("Names for the Patient Watch",
                "An old watch ledger records three duties: hear a name, carry its lantern, keep its place. Nyra finds a later register that lists only titles. The missing names were erased by the register, not taken by the darkness itself.",
                "You preserve the watch's order: name, lantern, place. Echoes in the crypt answer deliberate calls; you can listen again without spending an item.",
                "One trail follows the forgotten choir, another the abandoned watch quarters. Choose whose testimony to recover first; each remembers a different part of the erased register.",
                "Follow the choir's echoes", "Search the watch quarters",
                "The choir teaches the lost names as a shared refrain. It can carry the names through the silent cathedral without choosing one voice above the others.",
                "The watch quarters hold a civilian name-roll behind the rank ledger. It can restore names that the official register hid.",
                "Three crypt lanterns bear a blank nameplate, a flame and an empty seat. Which order follows the first watch's duty?",
                "Name the traveler, carry the lantern, keep the seat", "A flame without a name repeats the later register's mistake. Listen before lighting the watch.", "A seat is kept for someone whose name has been heard. Start with the nameplate.",
                "The lanterns answer with names instead of ranks. A forgotten cathedral passage opens without banishing its patient creatures.",
                "At the obsidian register, use the choir's refrain or civilian name-roll to restore the lost names. The watch must remember people, not demand obedience.",
                "The Dusk Reliquary offers a seat to an unfamiliar, feared creature. The watch can extinguish its lantern or keep its place while learning its name. What honors the oldest ledger?",
                "Keep its place and learn its name", "The first duty was to hear a name. Fear cannot tell you who belongs beside the watch.",
                "The cathedral remembers every recovered name. Nyra's vigil becomes a welcome in the dark, and the guardian hears the voices its register once concealed."),
            new Script("Medicine in the Living Fen",
                "At a silent pool, Tavi's field notes compare a bitter leaf, a cleansing reed and clear water. The leaves soothe only after the reed removes stagnant residue. None of the notes ask for a rare drop or repeated harvest.",
                "You record reed-filter, measured leaf, clean water. Tavi provides a reusable test tray; failed mixtures return their samples and reveal a clue.",
                "A village clinic blames the mushroom farmers, while the farmers point toward an abandoned research channel. Choose which evidence route to inspect first before asking either group to change its practice.",
                "Inspect the clinic's water records", "Trace the farmers' research channel",
                "The clinic records reveal the first day the water changed. Its marked sample proves that the remedy must remove residue before soothing symptoms.",
                "The channel survey exposes a blocked research drain. Its clean upstream sample proves that the farms are part of the remedy, not the source of blame.",
                "The test tray holds a cleansing reed, bitter leaf and clean water. What sequence follows Tavi's notes without sealing contamination beneath medicine?",
                "Filter with reed, measure leaf, add clean water", "More bitter leaf cannot remove trapped residue. The reed is the first step, not an optional garnish.", "Adding water first spreads the residue. Clear the filter before balancing the remedy.",
                "The test pool clears and tiny wetland creatures return. You keep a proven recipe rather than consuming a unique quest ingredient.",
                "Present the clinic's dated sample or the research channel survey. Use it to repair the drain and let farmers and healers share the restored pools.",
                "The Mire Spring offers a bitter leaf as poison or medicine. The field notes insist that its effect depends on understanding, preparation and balance. Which response restores the spring?",
                "Prepare the balanced remedy together", "Destroying every bitter plant would remove part of the wetland's medicine. Follow the tested balance, not its frightening name.",
                "The apothecaries and sporekeepers tend the same clear spring. Tavi names the restored drain in the journal so future suspicion can be tested against evidence."),
            new Script("The Memory That Holds the Concord",
                "Selene's library contains ten damaged memory tablets. Their shared margin shows a root sheltering a wave, a hearth warming a bridge and nine promises leaving an empty space for the tenth. The missing memory concerns who benefits from a concord, not who commands it.",
                "You recover the margin rule: remember a promise, hear its neighbor, then leave room for a new voice. The dream rooms move only when you choose their order.",
                "The observatory preserves the keepers' public vows; the library preserves the companions those vows protected. Choose which archive to enter first. Each supplies a different witness for the final assembly.",
                "Study the keepers' observatory", "Enter the companions' memory library",
                "The observatory preserves a signed record of shared promises. It will let the assembly test its leaders against their own words.",
                "The memory library preserves the names of creatures sheltered by those promises. Their testimony will let the assembly judge what the concord actually changed.",
                "Three dream doors bear promise, neighbor and empty seat. Which order reconstructs the damaged margin without making the final room a throne?",
                "Remember the promise, hear the neighbor, leave a seat", "A throne closes the last room to another voice. The margin deliberately leaves a place unfinished.", "The neighbor answers a remembered promise. Start with what was given, then listen to its consequence.",
                "The star bridges reconnect through the missing room. A memory of the Concord's first assembly rises from the dream library.",
                "The assembly's memory tries to replace every imperfect voice with one flawless ruler. Present the signed vows or the companions' testimony to show why a living concord must permit disagreement.",
                "The final orrery offers a single perfect star or ten imperfect lights answering one another. The empty seat remains beside them. Which ending preserves the journeys you witnessed?",
                "Ten answering lights and a place for another", "A single star erases the neighbors the margin asked you to hear. The empty seat is part of the answer.",
                "The missing memory becomes a promise the living can keep. Selene opens the road to the final guardian, then the Concord Homecoming. Return Home after that journey to hear its new epilogue.")
        };

        private sealed class Branch
        {
            public readonly int World;
            public readonly string Id, Title, Evidence, Puzzle, Answer, Hint, ConclusionA, ConclusionB;
            public Branch(int world,string id,string title,string evidence,string puzzle,string answer,string hint,string a,string b)
            { World=world;Id=id;Title=title;Evidence=evidence;Puzzle=puzzle;Answer=answer;Hint=hint;ConclusionA=a;ConclusionB=b; }
        }

        private static readonly Branch[] Branches =
        {
            new Branch(0,"lost-cartographer","The Map Beneath the Moss","A torn ranger map marks smooth bark for a safe bank and clawed bark for a washed-out ford. The cartographer's dropped compass lies beside smooth bark.","Which bank follows the cartographer without crossing the washed-out ford?","Follow the smooth-bark bank","The claw marks warn of missing ground; they are not an invitation to fight a creature.","Escort the cartographer by the bank; their corrected map records a quiet route to the falls.","Ask the rangers to open a rope return; the cartographer marks a new rescue route on their map."),
            new Branch(0,"grove-boundary","A Line Through the Grove","Two village boundary stones disagree, but a shared watering hollow predates both inscriptions. Small companions use trails from both settlements.","Which evidence can settle the boundary without closing the watering hollow?","Use the older shared-hollow inscription","The newest stone claims ownership; compare the older inscription and the trails together.","Keep a shared refuge corridor; both villages name its caretakers in the ranger ledger.","Move the boundary markers around the hollow; the villages preserve their names and the creatures' passage."),
            new Branch(1,"diver-salvage","The Diver's Unclaimed Bell","A wreck bell carries a family seal on its rim and a harbor rescue mark inside. Its salvage record lists the diver as finder, not owner.","Who must be heard before deciding where the recovered bell belongs?","Hear the sealed family and rescue crew","Finding an object and remembering its purpose are different kinds of claim.","Return the bell to the family with a copy of its rescue history for the harbor.","Place the bell at the public rescue pier with the family's name and consent recorded."),
            new Branch(1,"lens-keeper","The Lens That Faces Home","The lighthouse log says the cracked lens still focuses toward the forest, while a polished replacement points out to an empty horizon.","Which clue identifies the keeper's intended signal?","The forest-facing focus in the log","Shine alone does not reveal a lens's purpose. Compare where each beam actually reaches.","Repair the old forest lens; the keeper adds the discovered alignment to the public chart.","Refit the new lens to the recorded alignment; the old lens is preserved in the harbor archive."),
            new Branch(1,"convoy-current","The Quiet Current","A stranded convoy's chart shows ribbonweed bending inland and foam circling the exposed rocks. The sheltered channel runs beside the ribbonweed.","Which route shelters the convoy from the circular current?","Take the ribbonweed channel","The foam circles the hazard. Follow the weed's direction rather than the brightest water.","Guide the convoy personally; the harbor names the channel for its rescued crew.","Give the pilot the chart and organize shore signals; the convoy records a repeatable safe route."),
            new Branch(2,"kiln-crew","Footprints in the Warm Ash","Three sets of kiln boots stop at a vent marked with a shelter sign. The dangerous vent is marked by scorched feathers, not footprints.","Which vent leads toward the missing crew's shelter?","The shelter-marked warm vent","Scorched feathers mark the draft to avoid. The boot trail ends where the crew chose safety.","Open a low rescue passage; the crew restores the shelter map for future miners.","Signal through the shared flue and guide the crew out above; the flue receives a rescue bell."),
            new Branch(2,"shared-furnace","The Furnace with Two Doors","Two hearthkeepers accuse one another of stealing heat. A soot line joins both furnaces to a cracked common chimney.","What explains why both furnaces cooled at the same time?","The cracked common chimney","A shared failure leaves matching soot on both sides; neither keeper's door explains both traces.","Repair the chimney as a shared workshop; both keepers sign a common maintenance ledger.","Give each hearth its own safe outlet while keeping a shared emergency flue."),
            new Branch(2,"ash-relic","The Clay That Carries Fire","An ashflower pot is cool outside but warm within. Its maker's note warns against glazing the breathing holes shut.","How can the relic carry a safe living ember?","Keep the breathing holes open","A sealed vessel traps pressure. The cool outer clay and open vents work together.","Place the restored relic in the nursery; its maker's note becomes a lesson for new tenders.","Donate the relic to the kiln refuge; a copied design lets the nursery make its own."),
            new Branch(3,"courier-testimony","Letters Across the Cloud Sea","A courier is blamed for a missing medicine letter. The delivery knot is intact, but a bell tower's address was repainted after the parcel left.","Which evidence explains the failed delivery without inventing a thief?","Compare the old address with the intact knot","An intact seal does not prove arrival; check whether the destination changed.","Deliver the letter with the old and new addresses recorded; the tower keeps a forwarding ledger.","Ask the tower to collect the medicine with a public correction to the courier's record."),
            new Branch(3,"bell-history","The Unstruck Bell","A small bell has no striker. Its inscription says it rings when a neighboring bell answers through a hollow bridge beam.","What restores the small bell's intended voice?","Align it with the answering bridge beam","Adding a heavy striker would hide the old design. Look for the neighbor in its inscription.","Restore the answering beam; both bells are named together in the monastery record.","Move the small bell beside the bridge's surviving hollow beam and preserve the broken one as evidence."),
            new Branch(3,"lower-gardens","A Path for Grounded Wings","A flightless companion waits beneath an aerial gate. An old gardener's plan shows a ramp hidden behind a folded hanging bed.","Which route lets the companion enter without requiring it to fly?","Unfold the gardener's ramp","The missing ability is not the problem; the garden already contains an accessible route.","Restore the ramp as a public entrance; the gardeners keep it open for every grounded traveler.","Extend the lower garden toward the companion and mark the ramp for a later shared ascent."),
            new Branch(3,"wind-sails","Sails Without a Race","Two practice sails pull opposite ways. Their knots use identical strength, but one vane points at the wind's source and the other at its destination.","Which adjustment lets the training sails share the load?","Align both vanes toward the same source","More force would tighten the disagreement. Compare direction before strength.","Set a cooperative sail exercise; the pilgrims keep its instructions beside the practice bridge.","Turn one sail into a sheltered signal flag and use the other to teach the shared-load knot."),
            new Branch(4,"power-theft","The Missing Light","A workshop meter records a surge while the commons lamp records a loss at exactly the same relay position. A fused return wire bridges both readings.","What should be repaired before accusing the workshop?","The fused shared return wire","Both records can be true without a thief. Follow the wire that joins their meters.","Publish both readings with the repair record; the workshop and commons share an inspection schedule.","Invite both crews to repair the return together and leave the meters visible for future checks."),
            new Branch(4,"automaton-name","A Name Beyond the Serial","A maintenance automaton repeats an old worker's greeting. Its memory strip distinguishes voluntary messages from factory instructions by a small open circle.","Which strip contains the greeting it chose to keep?","The greeting marked with an open circle","A serial number identifies a machine; the open circle identifies the remembered choice.","Give the automaton a place in the workers' hall and preserve its chosen greeting.","Let it choose a new workshop name while archiving the greeting with the worker's family."),
            new Branch(4,"storm-observatory","The Grounded Observatory","An observatory chart shows its telescope cable bypassing a grounding ring. The stars remain visible through a detached manual eyepiece.","How can the observatory reopen safely without waiting for calm weather?","Ground the cable and use the manual eyepiece","The chart shows an electrical fault, not a requirement for the sky to become quiet.","Reopen the observatory as a public school; the grounding chart stays beside the telescope.","Move the eyepiece to the commons and keep the tower for safe instrument maintenance."),
            new Branch(4,"underforge","The Door Below the Tram","A tram service diagram labels a square as a service latch and a triangle as the brake release. The square matches a door beneath the station.","Which control opens the underforge without releasing the tram?","Use the square service latch","The triangle moves the tram. Read the service legend before touching the brake.","Open a public maintenance tour through the underforge with the workers as guides.","Restore the underforge as a quiet repair shelter and publish its safe entrance diagram."),
            new Branch(5,"lost-expedition","The Last Expedition Note","An expedition journal says the party abandoned the exposed summit when its ink began to freeze. Their final sketch shows a low shelter under three blue arches.","Where does the final note place the expedition?","The low shelter beneath three blue arches","The summit was the route they abandoned. Follow the final sketch rather than the expedition's original ambition.","Lead the expedition back through the shelter chain; their corrected journal joins the village archive.","Prepare the blue-arch shelter as a winter base and help the expedition complete a safe survey."),
            new Branch(5,"food-route","The Shared Winter Table","Two villages claim a supply sled. Its packing list marks half the food for each settlement and a third empty compartment for stranded travelers.","What arrangement follows the full packing list?","Share both portions and preserve the traveler compartment","The empty compartment is deliberate provision, not unclaimed space to seize.","Organize a shared delivery and leave the traveler compartment stocked at the central shelter.","Let each village carry the other's portion to establish a mutual shelter route."),
            new Branch(5,"aurora-cipher","The Aurora in the Margins","An astronomer's notes repeat three shapes beside the aurora: a door, a lantern and a star. Their brightness varies, but their order never does.","Which feature decodes the astronomer's message?","Read the fixed order, not the brightness","The glow changes from page to page; the repeated sequence carries the message.","Preserve the decoded shelter directions at the observatory for all winter travelers.","Teach the village the three-shape cipher so each shelter can send a clear message."),
            new Branch(5,"migration-refuge","Tracks Across Thin Ice","A migratory herd avoids a sparkling shortcut. Its older tracks follow a matte ridge with roots visible through the snow.","Which evidence identifies a stable refuge route?","The older tracks along the rooted ridge","Sparkle indicates reflected water here. The repeated tracks and roots show stable ground.","Mark the ridge as a seasonal refuge and remove the misleading shortcut sign.","Build a low guide fence that leads travelers and creatures toward the same rooted ridge."),
            new Branch(5,"frozen-song","The Song Under the Lake","A fisher hears notes beneath a frozen lake. Air holes align with old bridge supports, and each note changes when a support is tapped gently.","What is making the winter song?","Air moving through the old hollow supports","The notes answer the bridge's shape, not a creature trapped below the ice.","Restore the supports as a safe winter instrument and mark the thin ice beyond them.","Record the song in the shelter archive and cushion the supports to protect the fishers' quiet."),
            new Branch(6,"travelers-petition","The Petition at the Gate","A refused traveler's seal matches the founders' unbarred gate, while the modern gate rule demands a later family crest.","Which rule has the oldest claim in the sanctuary?","The founders' unbarred-gate promise","A newer rule can be familiar without being the original vow. Compare the seals' dates.","Restore the founding entry promise and give the petitioners a voice in the garden council.","Create an independent refuge entrance while the council records and corrects the disputed rule."),
            new Branch(6,"mural-forgery","Gold Paint Over an Empty Seat","Fresh gold hides an empty seat in the founding mural. A painter's invoice dates the covering to the year the gates closed.","What should the council see before trusting the newer mural?","The covered seat and dated invoice","Gold does not make an image ancient. The covered feature and its date reveal the change.","Restore the empty seat with the painter explaining the alteration publicly.","Preserve both layers behind a clear panel so visitors can inspect how the vow was changed."),
            new Branch(6,"aqueduct-garden","Water for the Outer Beds","The outer garden withers while the fountain overflows. An aqueduct plan marks a public branch sealed by a decorative crest.","Which change shares water without emptying the spring?","Open the measured public branch","The overflow proves capacity; the sealed branch explains exclusion rather than scarcity.","Restore the outer beds as a shared garden tended by residents and travelers.","Use the public branch for a new refuge nursery while preserving the old outer beds as a memorial."),
            new Branch(6,"shadow-archive","A Letter to the Hollow","A sealed sanctuary letter thanks a dark-realm watchkeeper for sheltering lost children. Its return address points toward the garden's oldest open gate.","What does the letter establish about the two realms?","The sanctuary once relied on the hollow's care","Fearful rumors omit the actual rescue named in the letter. Read the gratitude before choosing an accusation.","Display a copy beside the gate and send the original to the watchkeeper's descendants.","Preserve the original in a joint Light-Dark archive and invite both keepers to add testimony."),
            new Branch(6,"hearing-keeper","The Keeper Who Listened","Three council minutes repeat the same objection, but only the oldest minute records the affected travelers' reply in the margin.","Which record allows a fair new hearing?","The minute containing both objection and reply","Repeated accusation is not additional evidence. The missing reply changes what the council can judge.","Restore the reply to every public copy and reopen the hearing with the travelers present.","Ask an independent garden mediator to record a new hearing beside the unaltered originals."),
            new Branch(7,"watchkeepers-name","The Watchkeeper Without a Name","A rank ledger calls its keeper only Ninth Watch. A child's drawing on the reverse thanks someone named Amren for keeping a lantern lit.","Which evidence can restore a person's name beyond their rank?","The child's thanks on the reverse","The rank records a duty, not the entire person. Turn the page over.","Restore Amren's name beside Ninth Watch and leave room for the names of future keepers.","Return the drawing to Amren's memorial and preserve a copy in the watch ledger."),
            new Branch(7,"village-fear","The Creature at the Threshold","Villagers fear scratches near their door. Lantern soot reveals the same marks beside a repaired latch, while their missing food remains untouched.","Which explanation fits the repaired latch and untouched food?","A visitor repaired the broken threshold","Fear explains the accusation, not the repair. Compare what changed and what was left alone.","Invite the visitor to explain the repair and establish a shared lantern signal.","Leave a named welcome lantern and a thank-you at the threshold while giving the visitor space."),
            new Branch(7,"lost-choir","A Rest Between the Notes","A choir score has three notes followed by an empty measure. A marginal instruction says the silence lets another voice answer.","How should the lost refrain end?","Leave the answering measure silent","The empty measure is an invitation, not damaged music to fill with a louder final note.","Teach the answering refrain to the village and reserve the silence for new voices.","Restore the score in the cathedral and invite travelers to add their own answers."),
            new Branch(7,"buried-refuge","The Door Behind the Reliquary","A floor plan marks a refuge door behind a movable reliquary. Its counterweight is drawn open, while a chain beside it locks the emergency exit.","Which action reveals the refuge without sealing its exit?","Raise the open counterweight","The chain is the lock, not the lifting mechanism. Follow the plan's open counterweight.","Reopen the buried refuge for lost travelers and record its safe exit at every lantern post.","Keep it as an emergency shelter and move its memorials where the village can tend them."),
            new Branch(7,"patient-relic","The Lantern That Keeps a Place","A lantern relic holds one nameplate at a time. Its inscription says a new arrival's name may be welcomed without scraping the old name away.","How can the relic remember more than one traveler?","Add a linked plate instead of erasing a name","The promise concerns keeping places. Erasure would repeat the register's oldest failure.","Create a chain of named plates in the cathedral with space for future arrivals.","Return the original lantern to its family and begin a public linked memorial beside it."),
            new Branch(7,"false-register","The Register's Missing Ink","Two copies of the same watch list differ only in civilian names. A clerk's note orders those names removed to make the watch appear self-sufficient.","Which contradiction exposes the altered register?","Identical duties but missing civilian names","The duties did not change. The erased helpers reveal the story someone wanted to control.","Restore the civilian names with the clerk's note preserved as evidence.","Place both copies in a public hearing and let descendants record the names in a new shared register."),
            new Branch(8,"apothecary-case","The Accused Apothecary","A clinic bottle contains residue absent from the apothecary's sealed batch. A supply note shows both passed through a corroded public tap.","Which source should be tested before assigning blame?","The corroded public tap","A sealed batch and altered bottle point to a shared step after preparation.","Clear the apothecary publicly and repair the tap with the clinic and farmers together.","Hold a joint water-testing lesson and preserve the sealed sample as a reference."),
            new Branch(8,"medicine-caravan","The Caravan's Bitter Cargo","A medicine crate bears a leaf symbol and a measured cup. A warning marks raw samples with a crossed cup; the road inspectors confused the two labels.","Which label identifies prepared medicine rather than raw poison?","The leaf beside the measured cup","The crossed cup warns against use; the measured cup records preparation.","Escort the prepared medicine to the clinic and correct the inspectors' reference labels.","Train the inspectors beside the caravan so later shipments can pass without another escort."),
            new Branch(8,"fungal-partners","The Root and the Glowcap","Glowcaps flourish where old roots touch clean water, but die in the channel's stagnant pocket. The roots remain healthy beside surviving caps.","What relationship fits the paired surviving roots and caps?","A partnership harmed by stagnant water","Removing all fungi would destroy the healthy pair. Compare the water around both sites.","Restore the shared water pocket and mark a protected symbiosis plot.","Help farmers transplant a small paired nursery while the original pocket recovers."),
            new Branch(8,"research-station","The Closed Research Ledger","A research ledger separates tested remedies with a circle from abandoned mixtures with a broken line. A warning page was filed under the wrong symbol.","Which record can be used to repair the old drain safely?","The circled tested drain remedy","An abandoned mixture may have an impressive name; its broken-line symbol records that it failed.","Publish the tested remedy with the abandoned recipes clearly annotated.","Keep the originals in a staffed research archive and teach a safe public version."),
            new Branch(8,"apex-evidence","The Hunter's Empty Net","A hunter blames an apex creature for missing fish, but an unbroken net blocks the spawning channel. The creature's tracks stop before the blockage.","Which change addresses the demonstrated cause of the missing fish?","Open the blocked spawning channel","The tracks show a visitor, while the net physically prevents the fish from returning.","Move the net to an open-water site and preserve the apex's quiet passage.","Replace the net with a shared observation station and teach the hunter a sustainable route."),
            new Branch(8,"reed-village","The Village Above the Water","A stilt village tilts toward a sealed reed channel. Old plans show flexible reeds carrying water beneath it, while recent stone fill pushes against the supports.","Which repair follows the original flexible foundation?","Remove the fill and reopen the reed channel","Heavier stone adds pressure. The old design allowed water to pass rather than holding it back.","Restore the reed foundation with the village and leave the old plan at its public dock.","Move the most fragile rooms to a new flexible platform while preserving the recovered channel."),
            new Branch(9,"keepers-history","The Vows and Their Witnesses","Ten public vows fill the observatory, but several have no witness notes. A companion's margin describes the refuge each vow actually changed.","What makes the history testable beyond its keepers' claims?","Join each vow to its companion witness","A promise can be remembered honestly only when its consequences can also be heard.","Create a paired archive of vows and witnesses with room for disagreement.","Let each realm keep its original vow and circulate the companion testimonies among them."),
            new Branch(9,"companion-memory","The Companion Outside the Dream","A frightened companion appears outside every memory room. In each room an empty place bears the same small paw mark.","Which change lets the companion enter without rewriting its past?","Open the places already marked for it","The repeated paw mark is an invitation left unfinished, not evidence that the companion belongs nowhere.","Invite it to choose its first memory room and keep the remaining doors open.","Build a quiet shared room between the memories so it can enter at its own pace."),
            new Branch(9,"contradictory-archive","Two True Accounts","One archive says the bridge was saved by a keeper; another credits the workers. Their dated sketches show the keeper holding a signal while workers repaired the span.","Which conclusion preserves both pieces of evidence?","The signal and repairs were both necessary","Conflicting credit is not proof that one account is false. Compare the actions shown in both sketches.","Publish the two accounts beside a shared chronology rather than naming one sole hero.","Invite the descendants to annotate a new account while preserving both originals."),
            new Branch(9,"dream-sequence","Rooms That Remember Forward","Three dream rooms display a gift, its consequence and the person who offered it. A note warns that the memory was rearranged to make the consequence look like the cause.","Which order restores the causal memory?","Giver, gift, then consequence","A consequence can explain why a gift mattered; it cannot be the act that came before it.","Restore the sequence and leave the rearranged notes as evidence of the dream's distortion.","Keep both sequences accessible with a clear explanation so visitors can test the difference."),
            new Branch(9,"unwritten-letter","The Letter Selene Never Sent","An unsent letter asks the other keepers for help. Its erased ending claims that asking would make Selene unworthy of the final sigil.","Which ending fits the ten realms' shared promises?","Ask the neighboring keepers for help","The concord was built by answering neighbors. Solitude is not a test of worth written in its vows.","Help Selene send the letter with the erased ending preserved honestly.","Invite the keepers to a conversation and let Selene decide which words remain private."),
            new Branch(9,"star-cartographer","The Star Missing from the Chart","A perfect star chart leaves no space for a newly discovered light. The cartographer's older transparent sheet has open margins and corrections.","Which chart can record a discovery without erasing an existing star?","The older chart with open margins","Perfect completeness is the defect here. The open margin permits another true observation.","Restore the open-margin chart and name its new star for the first observer.","Keep the perfect chart as a historical model and build a new shared observation layer."),
            new Branch(9,"assembly-seat","The Eleventh Seat","The final assembly has ten sigil chairs and an empty plain seat. An inscription beneath the plain seat reads: for the one our present promises have not yet heard.","What should the assembly do with the plain seat?","Keep it open for an unheard traveler","The seat is not a missing throne to fill with the strongest keeper. Its inscription names a future voice.","Leave the seat open and record an invitation in every realm's journal.","Give the seat to a rotating witness while preserving another open place beside the circle.")
        };

        public static RealmAdventureCatalog CreateDefaults()
        {
            var catalog=ScriptableObject.CreateInstance<RealmAdventureCatalog>();
            var activities=new List<AdventureActivity>();var quests=new List<RealmQuest>();var chapters=new List<RealmChapter>();var challenges=new List<RealmChallenge>();
            for(int world=0;world<WorldIds.Length;world++)
            {
                string map=WorldIds[world], quest=map+"-promise";Script s=Scripts[world];
                string[] main=Enumerable.Range(1,5).Select(i=>map+"-main-"+i).ToArray();
                chapters.Add(new RealmChapter{MapId=map,Title=s.Title,Index=world,MinHours=MinimumHours[world],MaxHours=MaximumHours[world],MainActivityIds=main});
                quests.Add(new RealmQuest{Id=quest,MapId=map,Title=s.Title,Summary="Restore this realm's promise through evidence, a chosen approach, reversible mechanisms and a witnessed resolution.",ActivityIds=main});
                activities.Add(Activity(main[0],map,"adv-main-1",s.Title+": The Evidence",Keepers[world],s.Evidence,quest,AdventureKind.Discovery,
                    new[]{Answer("record","Record the evidence",s.EvidenceResult)},experience:180+world*80));
                activities.Add(Activity(main[1],map,"adv-main-2",s.Title+": The First Road",Keepers[world],s.RoutePrompt,quest,AdventureKind.Choice,
                    new[]{Answer("route-a",s.RouteA,s.RouteResultA),Answer("route-b",s.RouteB,s.RouteResultB)},new[]{AdventureFlags.Done(main[0])},experience:220+world*90));
                activities.Add(Puzzle(main[2],map,"adv-main-3",s.Title+": The Mechanism",s.Puzzle,s.Answer,s.HintA,s.HintB,s.Solved,quest,
                    new[]{AdventureFlags.Done(main[1])},300+world*110));
                var a=Answer("route-a","Use the help from: "+s.RouteA,s.RouteResultA+" The second community now receives the same care.");
                a.RequiredFlags=new[]{AdventureFlags.Choice(main[1],"route-a"),AdventureFlags.Done(map+"-route-a")};
                var b=Answer("route-b","Use the help from: "+s.RouteB,s.RouteResultB+" The first community now shares its aid with its neighbor.");
                b.RequiredFlags=new[]{AdventureFlags.Choice(main[1],"route-b"),AdventureFlags.Done(map+"-route-b")};
                activities.Add(Activity(map+"-route-a",map,"adv-route-a",s.RouteA,Keepers[world],
                    s.RouteResultA+" Investigate the route's evidence here before returning to resolve the shared mechanism.",quest,AdventureKind.Quest,
                    new[]{Answer("witness","Work with this route's witnesses",s.RouteResultA)},new[]{AdventureFlags.Choice(main[1],"route-a")},experience:250+world*85));
                activities.Add(Activity(map+"-route-b",map,"adv-route-b",s.RouteB,Keepers[world],
                    s.RouteResultB+" Investigate the route's evidence here before returning to resolve the shared mechanism.",quest,AdventureKind.Quest,
                    new[]{Answer("witness","Work with this route's witnesses",s.RouteResultB)},new[]{AdventureFlags.Choice(main[1],"route-b")},experience:250+world*85));
                activities.Add(Activity(main[3],map,"adv-main-4",s.Title+": The Shared Resolution",Keepers[world],s.Resolution,quest,AdventureKind.Quest,
                    new[]{a,b},new[]{AdventureFlags.Done(main[2])},experience:350+world*120));
                activities.Add(Puzzle(main[4],map,"adv-main-5",s.Title+": The Last Promise",s.FinishPuzzle,s.FinishAnswer,s.FinishHint,
                    "The evidence remains in your journal. Review the first promise and try another arrangement; nothing has been spent.",s.FinishResult,quest,
                    new[]{AdventureFlags.Done(main[3])},450+world*140));
                foreach(string target in BattleCampTargets)
                    activities.Add(Camp(map+"-camp-"+target,map,"adv-camp-"+target,"Shelter before "+target.Replace('-',' '),false));
                foreach(string target in ExtraCampTargets(world))
                    activities.Add(Camp(map+"-camp-"+target,map,"adv-camp-"+target,"Shelter before "+target.Replace('-',' '),false));
                foreach(Branch branch in Branches.Where(item=>item.World==world)) AddBranch(branch,activities,quests);
                AddPostgame(world,activities,quests,challenges);
            }
            activities.Add(Activity("concord-epilogue",WorldIds[0],"adv-concord-epilogue","The Concord Comes Home","Lira and the Ten Keepers",
                "Ten guardians have answered, the forest and sea remember their song, and your companions have returned from the last star road. The keepers ask what the new concord should remember first. Your answer becomes the first entry in a new expedition journal; the champions, hidden guardian investigations and Tower remain voluntary journeys.",
                "concord-homecoming",AdventureKind.Epilogue,new[]{Answer("companions","Remember the companions we sheltered","The keepers name the creatures whose lives changed. The concord leaves a place for every companion and opens its new expedition board."),Answer("neighbors","Remember how neighbors answered","Each keeper thanks another realm. Their shared journal opens the champions' accord, guardian investigations and the Concord Tower.")},
                new[]{"lanterns-beacon-restored","lanterns-homecoming","concord-homecoming"},experience:0));
            for(int floor=1;floor<=20;floor++)
            {
                int world=(floor-1)%10;string id="concord-tower-"+floor.ToString("00");
                string theme=new[]{"Read the Opening","Guard the Recovery","Break the Setup","Preserve Your Uses","Answer the Counter","Weather the Pressure","Choose Your Moment","Protect the Finish","Adapt the Pattern","Keep the Concord"}[(floor-1)%10];
                challenges.Add(new RealmChallenge{Id=id,MapId=WorldIds[world],NodeId="adv-"+id,Title="Concord Tower "+floor+": "+theme,
                    Description=(floor<=10?"Foundation trial. ":"Mastery trial. ")+TowerLessons[(floor-1)%10]+" Free rest is available before this floor. A clear is saved once; leaving preserves every earned floor.",
                    TowerFloor=floor,RequiredFlags=floor==1?new[]{AdventureFlags.EpilogueDone}:new[]{AdventureFlags.EpilogueDone,AdventureFlags.Done("concord-tower-"+(floor-1).ToString("00"))}});
                activities.Add(Camp(id+"-camp",WorldIds[world],"adv-"+id+"-camp","Tower "+floor+" Rest Landing",true));
            }
            string superboss="concord-superboss";
            challenges.Add(new RealmChallenge{Id=superboss,MapId=WorldIds[9],NodeId="adv-concord-superboss",Title="The Unanswered Star",Superboss=true,
                Description="The last star copies a promise without understanding the neighbor who answers it. Read its adaptive sequence, protect your recovery turns and break its setup before committing your strongest move. Defeat permits a free-rest retry; victory preserves the concord's open eleventh seat.",
                RequiredFlags=new[]{AdventureFlags.EpilogueDone,AdventureFlags.Done("concord-tower-20")}.Concat(WorldIds.Select(id=>AdventureFlags.Done(id+"-champion"))).Concat(WorldIds.Select(id=>AdventureFlags.Done(id+"-legendary"))).ToArray()});
            activities.Add(Camp(superboss+"-camp",WorldIds[9],"adv-concord-superboss-camp","The Open Seat Shelter",true));
            foreach (AdventureActivity activity in activities)
            {
                if (activity.Id.EndsWith("-main-5",StringComparison.Ordinal))
                    activity.Rewards=new[]{new ItemGrant{ItemId="prism-"+new[]{"land","water","fire","air","electric","ice","light","dark","poison","psychic"}[Array.IndexOf(WorldIds,activity.MapId)],Count=2}};
                else if(activity.Id.EndsWith("-resolution",StringComparison.Ordinal) && activity.Kind!=AdventureKind.Camp)
                    activity.Rewards=new[]{new ItemGrant{ItemId=ItemIds.VitalDraught,Count=1}};
            }
            AddMainActs(activities,quests,chapters);
            foreach(string map in WorldIds)
            {
                var finale=activities.First(activity=>activity.Id==map+"-main-5");
                finale.Rewards=finale.Rewards.Concat(new[]{new ItemGrant{ItemId=ItemIds.EmpowerElixir,Count=1},new ItemGrant{ItemId=ItemIds.WeakeningFlask,Count=1}}).ToArray();
            }
            catalog.Chapters=chapters.ToArray();catalog.Activities=activities.ToArray();catalog.Quests=quests.ToArray();catalog.Challenges=challenges.ToArray();
            return catalog;
        }

        private static readonly string[] TowerLessons={
            "A balanced opponent alternates pressure and recovery. Observe its first move before spending a scarce skill use.",
            "A guardian protects a heal with a defensive setup. Decide whether to interrupt the setup or prepare your own recovery.",
            "An aggressive challenger commits damage early. Survive its opening and answer while its strongest option cools down.",
            "A controller taxes repeated attacks. Vary your actions and preserve enough uses to finish after the disruption.",
            "An adaptive opponent notices your most repeated tactic. Change the sequence instead of relying on a single move.",
            "A durable challenger invites overcommitment. Let its defensive window pass before using your largest attack.",
            "A fast pressure pattern leaves a short recovery opening. Read the visible turn state and prepare an answer.",
            "A low-health opponent still threatens a counter. Protect your remaining HP rather than assuming the last hit is free.",
            "A mixed tactical pattern changes priorities after healing. Reassess the enemy state instead of repeating an opening script.",
            "The floor combines recovery, pressure and disruption. Every prepared option has a use; no capture or inventory purchase is required."
        };

        private static void AddBranch(Branch branch,List<AdventureActivity> activities,List<RealmQuest> quests)
        {
            string map=WorldIds[branch.World],prefix=map+"-"+branch.Id;string[] ids={prefix+"-evidence",prefix+"-mechanism",prefix+"-resolution"};
            quests.Add(new RealmQuest{Id=prefix,MapId=map,Title=branch.Title,Summary=branch.Evidence,ActivityIds=ids,Optional=true});
            activities.Add(Activity(ids[0],map,"adv-"+branch.Id+"-evidence",branch.Title+": Evidence",Keepers[branch.World],branch.Evidence,prefix,AdventureKind.Discovery,
                new[]{Answer("preserve","Preserve this evidence",branch.Evidence+" This observation is now recorded for the investigation.")},experience:100+branch.World*50));
            activities.Add(Puzzle(ids[1],map,"adv-"+branch.Id+"-mechanism",branch.Title+": Test the Evidence",branch.Puzzle,branch.Answer,branch.Hint,
                "Compare the recorded observation with the claim. You may review the evidence and try again without losing an item or reward.",
                branch.Answer+". The evidence supports this route; the investigation can reach a resolution.",prefix,new[]{AdventureFlags.Done(ids[0])},150+branch.World*65));
            activities.Add(Activity(ids[2],map,"adv-"+branch.Id+"-resolution",branch.Title+": Your Resolution",Keepers[branch.World],
                "The investigation has established what happened. Choose how the people involved will preserve its result.\n\n"+branch.ConclusionA+"\n\n"+branch.ConclusionB,prefix,AdventureKind.Choice,
                new[]{Answer("community",branch.ConclusionA,branch.ConclusionA),Answer("custodians",branch.ConclusionB,branch.ConclusionB)},
                new[]{AdventureFlags.Done(ids[1])},experience:200+branch.World*80,coins:45+branch.World*10));
        }

        private static void AddPostgame(int world,List<AdventureActivity> activities,List<RealmQuest> quests,List<RealmChallenge> challenges)
        {
            string map=WorldIds[world],champion=map+"-champion",elite=map+"-elite",legend=map+"-legendary";
            challenges.Add(new RealmChallenge{Id=champion,MapId=map,NodeId="adv-champion",Title=WorldNames[world]+": Champion's Accord",Champion=true,
                Description=Keepers[world]+" invites a stronger, fair rematch built around "+TowerLessons[world]+" The original guardian blessing and its first reward remain unchanged.",RequiredFlags=new[]{AdventureFlags.EpilogueDone}});
            challenges.Add(new RealmChallenge{Id=elite,MapId=map,NodeId="adv-elite",Title=WorldNames[world]+": The Hidden Trial",
                Description="An optional enclave tests the lesson of "+Scripts[world].Title+". "+TowerLessons[(world+3)%10]+" This encounter is never required to finish the regional story.",RequiredFlags=new[]{AdventureFlags.EpilogueDone,AdventureFlags.Done(champion)}});
            string trace=legend+"-trace",call=legend+"-invitation",resolution=legend+"-resolution";
            quests.Add(new RealmQuest{Id=legend+"-investigation",MapId=map,Title="The Hidden Guardian of "+WorldNames[world],Summary="Revisit the realm's evidence, carry its promise to a hidden guardian, capture it with any elemental Prism, then record its place in the concord.",ActivityIds=new[]{trace,call,resolution},Optional=true});
            var witnessA=Answer("route-a","Revisit: "+Scripts[world].RouteA,Scripts[world].RouteResultA+" The hidden guardian recognizes the care recorded on that road.");
            var witnessB=Answer("route-b","Revisit: "+Scripts[world].RouteB,Scripts[world].RouteResultB+" The hidden guardian recognizes the care recorded on that road.");
            // Old saves may not have chosen either new route. A neutral investigation keeps their earned access intact.
            witnessA.RequiredFlags=new[]{AdventureFlags.Choice(map+"-main-2","route-a")};witnessB.RequiredFlags=new[]{AdventureFlags.Choice(map+"-main-2","route-b")};
            activities.Add(Activity(trace,map,"adv-legendary-trace","A New Trace in "+WorldNames[world],Keepers[world],
                "After the Concord Homecoming, unfamiliar tracks appear beside the evidence of "+Scripts[world].Title+". Trace the promise your journey restored, or inspect the keeper's surviving records if this road predates your new journal.",legend+"-investigation",AdventureKind.Discovery,
                new[]{witnessA,witnessB,Answer("records","Compare the keeper's surviving records",Scripts[world].EvidenceResult+" The keeper identifies the hidden guardian's refuge without inventing choices you never made.")},
                new[]{AdventureFlags.EpilogueDone},experience:250+world*90,postgame:true));
            activities.Add(Puzzle(call,map,"adv-legendary-invitation","An Invitation, Not a Claim",Scripts[world].FinishPuzzle,Scripts[world].FinishAnswer,
                Scripts[world].FinishHint,"The guardian responds to the realm's promise, not possession of a rare object. Review the trace and try another invitation.",
                "The hidden guardian accepts the invitation. Its refuge is now discoverable. Any Prism can succeed; lowering HP and choosing an effective element improve the visible chance.",legend+"-investigation",new[]{AdventureFlags.EpilogueDone,AdventureFlags.Done(trace)},300+world*100,true));
            challenges.Add(new RealmChallenge{Id=legend,MapId=map,NodeId="adv-legendary",Title="The Hidden Guardian of "+WorldNames[world],Legendary=true,
                Description="A revered member of an existing native species answers the restored promise. It uses its canonical produced form and artwork. Capture is the goal; if this species is already owned, a successful capture still completes the investigation without replacing its training.",RequiredFlags=new[]{AdventureFlags.EpilogueDone,AdventureFlags.Done(trace),AdventureFlags.Done(call)}});
            activities.Add(Activity(resolution,map,"adv-legendary-resolution","A Place for the Hidden Guardian",Keepers[world],
                "The hidden guardian has accepted a bond. Record what its investigation taught the realm; its existing species identity and every previously trained companion remain intact.",legend+"-investigation",AdventureKind.Quest,
                new[]{Answer("record","Record the guardian's place in the concord",WorldNames[world]+" adds a living witness to its restored promise. The guardian's refuge remains part of the realm, not a prize removed from its history.")},
                new[]{AdventureFlags.EpilogueDone,AdventureFlags.Done(legend)},experience:400+world*110,coins:180,postgame:true));
            activities.Add(Camp(champion+"-camp",map,"adv-champion-camp","Champion's Rest",true));
            activities.Add(Camp(elite+"-camp",map,"adv-elite-camp","Hidden Trial Shelter",true));
            activities.Add(Camp(legend+"-camp",map,"adv-legendary-camp","Guardian Investigation Camp",true));
        }

        public static AdventureActivity Camp(string id,string map,string node,string title,bool postgame)
            =>Activity(id,map,node,title,"A Lantern Road Tender","A sheltered camp is open beside the next challenge. Rest freely to restore every owned companion's HP and actual configured skill uses. You may return whenever you need; no clock, currency or purchase controls this shelter.",
                string.Empty,AdventureKind.Camp,new[]{Answer("rest","Rest and restore the whole collection","Every owned companion can recover here. Continue when you choose; the road asks for no waiting.")},postgame?new[]{AdventureFlags.EpilogueDone}:Array.Empty<string>(),postgame:postgame);

        public static RealmAdventureCatalog Build() => CreateDefaults();
        public static string[] ExtraCampTargets(int world) => world==0?new[]{"sparring","rival","root-warden"}:world==1?new[]{"sparring","rival"}:new[]{"sparring"};

        private static AdventureActivity Puzzle(string id,string map,string node,string title,string prompt,string answer,string hintA,string hintB,string solved,string quest,string[] required,int experience,bool postgame=false)
        {
            var alternatives=MechanismDistractors(answer);
            return Activity(id,map,node,title,Keepers[Array.IndexOf(WorldIds,map)],prompt+"\n\nA wrong arrangement is safe to reset. Review the recorded clues or use the hint, then try again.",quest,AdventureKind.Puzzle,
                new[]{Answer("solve",answer,solved),Wrong("reverse",alternatives==null?"Keep the current public arrangement":alternatives[0],hintA),
                    Wrong("force",alternatives==null?"Use the most recent claim without its independent record":alternatives[1],hintB),Wrong("hint","Review the clue",hintA+" "+hintB)},required,experience:experience,postgame:postgame);
        }

        private static AdventureChoice Answer(string id,string caption,string response)=>new AdventureChoice{Id=id,Caption=caption,Response=response};
        private static AdventureChoice Wrong(string id,string caption,string response)=>new AdventureChoice{Id=id,Caption=caption,Response=response,Correct=false};
        private static AdventureActivity Activity(string id,string map,string node,string title,string speaker,string prompt,string quest,AdventureKind kind,AdventureChoice[] choices,string[] required=null,int experience=0,int coins=0,bool postgame=false)
        {
            foreach(AdventureChoice choice in choices)if(choice.Correct)choice.GrantedFlags=new[]{AdventureFlags.Choice(id,choice.Id)};
            if(kind==AdventureKind.Puzzle)
            {
                int hash=17;foreach(char letter in id)hash=unchecked(hash*31+letter);
                int offset=(hash&int.MaxValue)%choices.Length;
                choices=choices.Skip(offset).Concat(choices.Take(offset)).ToArray();
            }
            return new AdventureActivity{Id=id,MapId=map,NodeId=node,Title=title,Speaker=speaker,Prompt=prompt,QuestId=quest,Kind=kind,Choices=choices,
                RequiredFlags=required??Array.Empty<string>(),RewardCoins=coins,RewardExperience=experience,Postgame=postgame};
        }
    }
}
