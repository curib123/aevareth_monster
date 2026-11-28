using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Editor
{
    public static partial class MonsterPartyCodexAuthoring
    {
        private const string IconRoot = "Assets/_Aevareth_Monster_Realm/Art/UI/Generated/Icons/";
        // A party slot is a plate filling the top of its band, with the Unequip action in the strip beneath it.
        private const float BandBottom = .17f, BandTop = .875f, PlateBottom = .25f;

        /// <summary>
        /// Builds the four-slot Battle Party strip and the replacement sheet. It owns only those two subtrees,
        /// so every run replaces them and leaves the rest of the saved Codex untouched.
        /// </summary>
        internal static bool AuthorPartyOverview(SerializedObject data)
        {
            data.Update();
            Discard(data, "_partyOverview");
            Discard(data, "_exchangeRoot");
            var travellers = data.FindProperty("_partyTravellers");
            for (int i = 0; i < travellers.arraySize; i++)
                if (travellers.GetArrayElementAtIndex(i).objectReferenceValue is Component stale) Object.DestroyImmediate(stale.gameObject);

            var theme = CommerceUiTheme.Load();
            var library = (GameObject)data.FindProperty("_library").objectReferenceValue;
            var frame = (RectTransform)data.FindProperty("_frame").objectReferenceValue;
            var crown = Icon("Party/party_lead_crown.png");
            var sleepIcon = Icon("Navigation/nav_art_sleep.png");
            var healIcon = Icon("Navigation/nav_heal.png");

            var strip = CommerceUi.Rect("Battle Party", library.transform);
            PartyText("Battle Party Title", strip, "Battle Party", theme, .005f, .895f, .7f, 1f, 33).alignment = TextAnchor.MiddleLeft;
            var capacity = PartyText("Party Capacity", strip, "1 / 4", theme, .7f, .895f, .995f, 1f, 31);
            capacity.alignment = TextAnchor.MiddleRight;
            PartyText("Reserve Title", strip, "Reserves", theme, .005f, 0f, .8f, .125f, 31).alignment = TextAnchor.MiddleLeft;
            BattleHudArtworkAuthoring.ResultRule("Party Divider", strip, .005f, .888f, .995f, CommerceUi.Gold, 2f);
            BattleHudArtworkAuthoring.ResultRule("Reserve Divider", strip, .005f, .135f, .995f, CommerceUi.Gold, 2f);
            Bind(data, "_partyOverview", strip); Bind(data, "_partyCapacity", capacity);
            data.FindProperty("_partyOverviewHeight").floatValue = 400f;
            Bind(data, "_sleepIcon", sleepIcon); Bind(data, "_recoveringIcon", healIcon);

            var overlay = CommerceUi.Rect("Party Replacement", frame);
            overlay.gameObject.AddComponent<Image>().color = new Color(.035f, .055f, .055f, .7f);
            var paper = CommerceUi.Surface("Replacement Sheet", overlay, theme, .055f, .19f, .945f, .81f);
            paper.transform.Find("Gilded Frame")?.gameObject.SetActive(false);
            BattleHudArtworkAuthoring.ResultOutline(paper.transform, CommerceUi.Gold);
            CommerceShellBuilder.Entrance(paper.gameObject);
            var panel = paper.transform;
            PartyText("Replacement Title", panel, "Replace companion", theme, .05f, .885f, .95f, .985f, 52);
            CommerceShellBuilder.TitleRule(panel, "Replacement Rule", .875f, CommerceUi.Gold);
            PartyText("Incoming Role", panel, "Joining", theme, .045f, .8f, .48f, .86f, 30);
            PartyText("Outgoing Role", panel, "Leaving", theme, .52f, .8f, .955f, .86f, 30);
            Bind(data, "_exchangeRoot", overlay.gameObject);
            Bind(data, "_incomingArt", PartyArt("Incoming", panel, .06f, .56f, .46f, .8f));
            Bind(data, "_outgoingArt", PartyArt("Outgoing", panel, .54f, .56f, .94f, .8f));
            Bind(data, "_incomingName", PartyText("Incoming Name", panel, "", theme, .03f, .495f, .495f, .56f, 32));
            Bind(data, "_outgoingName", PartyText("Outgoing Name", panel, "", theme, .505f, .495f, .97f, .56f, 32));
            Bind(data, "_exchangeNotice", PartyText("Exchange Notice", panel, "", theme, .04f, .158f, .96f, .217f, 27));
            var cancel = CommerceUi.Button("Cancel Party Replacement", panel, "Cancel", theme, .06f, .044f, .47f, .145f, null, false, 36);
            var confirm = CommerceUi.Button("Confirm Party Replacement", panel, "Replace", theme, .53f, .044f, .94f, .145f, null, true, 36);
            CommerceShellBuilder.Commit(confirm, theme, 36); CommerceShellBuilder.Feedback(cancel);
            Bind(data, "_exchangeConfirm", confirm); Bind(data, "_exchangeCancel", cancel);

            var slots = data.FindProperty("_partySlots"); slots.arraySize = WorldSession.PartyCapacity;
            const float gap = .012f;
            float cell = (1f - gap * (slots.arraySize - 1)) / slots.arraySize;
            for (int i = 0; i < slots.arraySize; i++)
            {
                var field = slots.GetArrayElementAtIndex(i);
                void Set(string key, Object value) => field.FindPropertyRelative(key).objectReferenceValue = value;
                float left = i * (cell + gap), right = left + cell;
                // The slot is its plate: a gilded Celestial shell that borrows the occupant's element colour.
                var slot = PartyPlate("Party Slot " + (i + 1), strip, left, BandBottom + PlateBottom * (BandTop - BandBottom), right, BandTop);
                var parent = slot.transform;
                Set("Inspect", slot); Set("Plate", slot.targetGraphic);
                // Rows are fractions of the plate, bottom to top: health, level, name, then the artwork socket.
                var art = PartyArt("Party Artwork", parent, .06f, .42f, .94f, .97f);
                Set("ArtBounds", art.transform.parent); Set("Art", art);
                Set("Name", PartyText("Party Name", parent, "", theme, .03f, .235f, .97f, .42f, 29));
                var level = PartyText("Party Level", parent, "", theme, .07f, .075f, .52f, .235f, 24);
                level.alignment = TextAnchor.MiddleLeft; Set("Level", level);
                var track = CommerceUi.Rect("Party Health Track", parent, .09f, .035f, .91f, .065f);
                track.gameObject.AddComponent<Image>().color = CommerceUi.Track;
                var fill = CommerceUi.Rect("Party Health", track);
                var health = fill.gameObject.AddComponent<Image>(); health.color = CommerceUi.Progress; health.raycastTarget = false;
                track.GetComponent<Image>().raycastTarget = false; Set("Health", fill);
                Set("Element", Socket("Party Element", parent, .74f, .78f, .97f, .97f));
                Set("Recovery", Socket("Party Recovery", parent, .7f, .42f, .97f, .6f));
                var empty = PartyText("Empty Party Slot", parent, "+", theme, .13f, .2f, .87f, .85f, 80);
                empty.color = CommerceUi.Gold; Set("Empty", empty.gameObject);
                // The crown marks the lead and, dimmed, makes another ready companion lead. Its hit area is larger than the icon.
                var lead = PartyButton("Make Lead", parent, 0f, .72f, .36f, 1f);
                lead.transition = Selectable.Transition.None;
                var marker = CommerceUi.Art("Lead Marker", lead.transform, crown, .14f, .14f, .86f, .86f);
                Set("Lead", lead); Set("Marker", marker);
                // Unequip sits just below the plate, matching the Equip pill under each reserve card.
                var unequip = CommerceUi.Button("Unequip", parent, "Unequip", theme, .08f, -.31f, .92f, -.03f, null, true, 28);
                CommerceShellBuilder.Commit(unequip, theme, 28); CommerceShellBuilder.Feedback(unequip);
                Set("Unequip", unequip);
                CommerceShellBuilder.Feedback(slot); CommerceShellBuilder.Feedback(lead);

                var candidate = PartyPlate("Replace Party Slot " + (i + 1), panel, .035f + .93f * left, .23f, .035f + .93f * right, .485f);
                CommerceShellBuilder.Feedback(candidate);
                Set("Candidate", candidate); Set("CandidatePlate", candidate.targetGraphic);
                Set("CandidateArt", PartyArt("Candidate Artwork", candidate.transform, .06f, .28f, .94f, .96f));
                Set("CandidateName", PartyText("Candidate Name", candidate.transform, "", theme, 0f, .015f, 1f, .27f, 27));
            }
            var ghosts = data.FindProperty("_partyTravellers"); ghosts.arraySize = 2;
            for (int i = 0; i < ghosts.arraySize; i++)
            {
                var image = Socket("Party Journey " + (i + 1), frame, .5f, .5f, .5f, .5f);
                image.enabled = false; ghosts.GetArrayElementAtIndex(i).objectReferenceValue = image;
            }
            AuthorCardRecoveryBadges(data);
            strip.gameObject.SetActive(false); overlay.gameObject.SetActive(false);
            data.ApplyModifiedPropertiesWithoutUndo();
            return true;
        }

        /// <summary>Reserve cards show a sleep or heal badge in place of the old text label; owned monsters carry no other status text.</summary>
        private static void AuthorCardRecoveryBadges(SerializedObject data)
        {
            var cards = data.FindProperty("_cards");
            for (int i = 0; i < cards.arraySize; i++)
            {
                var card = (MonsterCodexCard)cards.GetArrayElementAtIndex(i).objectReferenceValue;
                var saved = new SerializedObject(card);
                var wake = (Button)saved.FindProperty("_wakeButton").objectReferenceValue;
                wake.name = "Wake Reserve"; wake.GetComponentInChildren<Text>(true).text = "Wake";
                wake.gameObject.SetActive(false);
                var stale = card.transform.Find("Party State");
                if (stale != null) Object.DestroyImmediate(stale.gameObject);
                var badge = card.transform.Find("Recovery Badge") as RectTransform ?? CommerceUi.Rect("Recovery Badge", card.transform);
                CommerceUi.Region(badge, .75f, .78f, .98f, .98f);
                var image = badge.GetComponent<Image>() ?? badge.gameObject.AddComponent<Image>();
                image.preserveAspect = true; image.raycastTarget = false;
                badge.gameObject.SetActive(false);
                saved.FindProperty("_recovery").objectReferenceValue = image;
                saved.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static Sprite Icon(string path) =>
            AssetDatabase.LoadAssetAtPath<Sprite>(IconRoot + path) ?? throw new System.InvalidOperationException("Missing Codex icon " + path);

        private static void Discard(SerializedObject data, string field)
        {
            var reference = data.FindProperty(field).objectReferenceValue;
            var target = reference is Component component ? component.gameObject : reference as GameObject;
            if (target != null) Object.DestroyImmediate(target);
        }

        private static void Bind(SerializedObject data, string field, Object value) =>
            data.FindProperty(field).objectReferenceValue = value;

        private static Text PartyText(string name, Transform parent, string value, CommerceUiTheme theme,
            float l, float b, float r, float t, int size)
        {
            var label = CommerceUi.Text(name, parent, value, theme, l, b, r, t, size, true);
            BattleHudArtworkAuthoring.ResultText(label, theme.Heading, size, TextAnchor.MiddleCenter);
            return label;
        }

        // A tinted, selectable shell: the Button's face is the gilded plate itself.
        private static Button PartyPlate(string name, Transform parent, float l, float b, float r, float t)
        {
            var root = CommerceUi.Rect(name, parent, l, b, r, t);
            var plate = root.gameObject.AddComponent<CelestialPanelGraphic>();
            plate.Shape = CelestialPanelShape.Shell; plate.Gilded = true;
            var button = root.gameObject.AddComponent<Button>(); button.targetGraphic = plate;
            var colors = button.colors; colors.normalColor = colors.disabledColor = Color.white;
            colors.highlightedColor = colors.selectedColor = new Color(.97f, .93f, .83f);
            colors.pressedColor = new Color(.84f, .78f, .64f); button.colors = colors;
            return button;
        }

        private static Button PartyButton(string name, Transform parent, float l, float b, float r, float t)
        {
            var root = CommerceUi.Rect(name, parent, l, b, r, t);
            var hit = root.gameObject.AddComponent<Image>(); hit.color = Color.clear;
            var button = root.gameObject.AddComponent<Button>(); button.targetGraphic = hit;
            return button;
        }

        private static Image Socket(string name, Transform parent, float l, float b, float r, float t)
        {
            var image = CommerceUi.Rect(name, parent, l, b, r, t).gameObject.AddComponent<Image>();
            image.preserveAspect = true; image.raycastTarget = false;
            return image;
        }

        private static Image PartyArt(string name, Transform parent, float l, float b, float r, float t)
        {
            var bounds = CommerceUi.Rect(name + " Bounds", parent, l, b, r, t);
            return Socket(name, bounds, 0, 0, 1, 1);
        }
    }
}
