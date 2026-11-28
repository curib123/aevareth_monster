using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static Aevareth.Editor.StartupSceneBuilder;
using Object = UnityEngine.Object;

namespace Aevareth.Editor
{
    public static partial class FirstJourneySceneBuilder
    {
        [MenuItem("Tools/Aevareth/Project/Author Journey Cinematics")]
        public static void AuthorCinematics()
        {
            string output = Environment.GetEnvironmentVariable("AEVARETH_PREVIEW_DIR");
            if (Application.isBatchMode && !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use an isolated AEVARETH_TEST_SESSION.");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ExperiencePath);
            if (!string.IsNullOrEmpty(output))
            {
                output = Path.GetFullPath(output);
                if (output.StartsWith(Path.GetFullPath(Application.dataPath), StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Write previews outside Assets.");
                Directory.CreateDirectory(output);
                var before = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                var intro = before.GetComponentInChildren<JourneyIntroductionView>(true);
                try
                {
                    if (intro.transform.Find("Cinematic Portrait") != null)
                    {
                        intro.gameObject.SetActive(true);
                        Render(before.GetComponent<Canvas>(), output, "before-opening", null);
                    }
                }
                finally { Object.DestroyImmediate(before); }
            }

            var contents = PrefabUtility.LoadPrefabContents(ExperiencePath);
            try
            {
                var intro = contents.GetComponentInChildren<JourneyIntroductionView>(true);
                AuthorIntroduction(intro);
                intro.gameObject.SetActive(false);
                PrefabUtility.SaveAsPrefabAsset(contents, ExperiencePath);
            }
            finally { PrefabUtility.UnloadPrefabContents(contents); }
            AuthorOpeningReplay();
            AssetDatabase.SaveAssets();
            if (!string.IsNullOrEmpty(output)) RenderCinematics(output);
        }

        private static void AuthorOpeningReplay()
        {
            string path = CommerceShellBuilder.PrefabPath;
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var settings = root.GetComponentInChildren<SharedSettingsView>(true);
                var fields = new SerializedObject(settings);
                var opening = fields.FindProperty("_replayOpeningButton");
                if (opening.objectReferenceValue != null) return;
                var tutorial = (Button)fields.FindProperty("_replayTutorialButton").objectReferenceValue;
                if (tutorial == null) throw new InvalidOperationException("The shared Help tutorial action is missing.");
                var copy = Object.Instantiate(tutorial, tutorial.transform.parent);
                copy.onClick = new Button.ButtonClickedEvent();
                copy.name = "Replay Opening";
                copy.GetComponentInChildren<Text>(true).text = "Replay Opening";
                copy.transform.SetSiblingIndex(tutorial.transform.GetSiblingIndex() + 1);
                var rect = (RectTransform)tutorial.transform;
                var replay = (RectTransform)copy.transform;
                float mid = (rect.anchorMin.x + rect.anchorMax.x) * .5f;
                replay.anchorMin = new Vector2(mid + .01f, rect.anchorMin.y);
                rect.anchorMax = new Vector2(mid - .01f, rect.anchorMax.y);
                opening.objectReferenceValue = copy;
                fields.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static void RenderCinematics(string output)
        {
            var preview = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(ExperiencePath));
            bool reduced = AevarethUiPreferences.ReducedMotion;
            try
            {
                var intro = preview.GetComponentInChildren<JourneyIntroductionView>(true);
                var theme = CommerceUiTheme.Load();
                var starter = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "Data/Adventure/Monsters/leafkit.asset")?.GetFrontForStage(1);
                var canvas = preview.GetComponent<Canvas>();
                foreach (var moment in new[] { .09f, .29f, .49f, .72f, .92f })
                    Render(canvas, output, "opening-" + Mathf.RoundToInt(moment * 100), () => intro.Preview(moment, false, theme.Wayfarer, starter));
                Render(canvas, output, "ending-convergence", () => intro.Preview(.19f, true, null, null));
                Render(canvas, output, "ending-origin", () => intro.Preview(.84f, true, null, null));
                AevarethUiPreferences.ReducedMotion = true;
                Render(canvas, output, "opening-reduced-motion", () => intro.Preview(.72f, false, theme.Wanderer, starter));
                intro.ShowRecovery("Your journey could not be saved. Retry to continue.", null);
                Render(canvas, output, "opening-save-recovery", null);
            }
            finally
            {
                AevarethUiPreferences.ReducedMotion = reduced;
                Object.DestroyImmediate(preview);
            }
        }

        private static void AuthorIntroduction(JourneyIntroductionView intro)
        {
            var root = (RectTransform)intro.transform;
            root.name = "Journey Cinematic";
            Stretch(root);
            foreach (Transform child in root.Cast<Transform>().ToArray()) Object.DestroyImmediate(child.gameObject);

            var backdrop = CreateImage("Cinematic Input Backdrop", root, null);
            Stretch(backdrop.rectTransform);
            backdrop.color = new Color(.025f, .046f, .074f);
            var safe = CreateRect("Cinematic Safe Area", root);
            var film = CreateRect("Film", safe);
            Stretch(film);
            var dark = CreateImage("Film Backdrop", film, null);
            Stretch(dark.rectTransform);
            dark.color = new Color(.025f, .046f, .074f);
            var frame = CreateRect("Composition", film);
            frame.gameObject.AddComponent<RectMask2D>();
            var environment = CreateImage("Environment", frame, null);
            Stretch(environment.rectTransform);
            environment.gameObject.AddComponent<AspectRatioFitter>().aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            var landmark = CreateImage("Landmark or Adventurer", frame, null);
            Region(landmark.rectTransform, .03f, .13f, .65f, .86f);
            var companion = CreateImage("Companion or Distant Realm", frame, null);
            Region(companion.rectTransform, .43f, .12f, .99f, .81f);
            landmark.preserveAspect = companion.preserveAspect = true;
            var particles = CreateRect("Elemental Motes", frame).gameObject.AddComponent<JourneyStarfield>();
            Stretch(particles.rectTransform);
            particles.raycastTarget = false;
            var scrim = CreateImage("Crossfade", frame, null);
            Stretch(scrim.rectTransform);
            environment.raycastTarget = landmark.raycastTarget = companion.raycastTarget = scrim.raycastTarget = false;
            var title = FitText("Shot Title", film, 61, true, new Color(.99f, .92f, .74f));
            var caption = FitText("Shot Caption", film, 39, false, Color.white);

            var arrival = CreateRect("World Arrival", safe);
            Stretch(arrival);
            var curtain = CreateImage("World Curtain", arrival, null);
            Stretch(curtain.rectTransform);
            var card = GildedArtBuilder.Surface("Arrival Title Card", arrival);
            var arrivalFade = card.gameObject.AddComponent<CanvasGroup>();
            var element = CreateRect("World Element", card.transform).gameObject.AddComponent<MapElementGraphic>();
            Region(element.rectTransform, .445f, .64f, .555f, .92f);
            element.raycastTarget = false;
            var arrivalTitle = FitText("World Name", card.transform, 48, true, GildedArtBuilder.Ink);
            Region(arrivalTitle.rectTransform, .06f, .28f, .94f, .63f);
            var chapter = FitText("Chapter", card.transform, 30, false, GildedArtBuilder.Ink);
            Region(chapter.rectTransform, .07f, .07f, .93f, .28f);

            var recovery = CreateImage("Journey Save Recovery", root, null);
            Stretch(recovery.rectTransform);
            recovery.color = new Color(.025f, .046f, .074f, .96f);
            var failure = GildedArtBuilder.Surface("Recovery Card", recovery.transform);
            Region(failure.rectTransform, .08f, .34f, .92f, .65f);
            var error = FitText("Save Error", failure.transform, 36, false, GildedArtBuilder.Ink);
            Region(error.rectTransform, .08f, .35f, .92f, .88f);
            var retry = Primary("Retry Journey Save", failure.transform, "Retry");
            Region((RectTransform)retry.transform, .18f, .08f, .82f, .32f);
            var next = Primary("IntroductionContinueButton", safe, "Skip");

            foreach (var binding in new (string name, Object value)[] {
                ("_opening", AuthorSequence(false)), ("_ending", AuthorSequence(true)), ("_inputBackdrop", backdrop),
                ("_film", film.gameObject), ("_environment", environment), ("_landmark", landmark),
                ("_companion", companion), ("_scrim", scrim), ("_particles", particles), ("_title", title), ("_caption", caption),
                ("_arrival", arrival.gameObject), ("_arrivalBackdrop", curtain), ("_arrivalFade", arrivalFade),
                ("_arrivalElement", element), ("_arrivalTitle", arrivalTitle), ("_arrivalChapter", chapter),
                ("_failure", recovery.gameObject), ("_error", error), ("_retry", retry), ("_continue", next) })
                Set(intro, binding.name, binding.value);

            Layout(intro, safe,
                (frame, new Rect(0, 12, 941, 1190)),
                (title.rectTransform, new Rect(36, 1202, 869, 104)),
                (caption.rectTransform, new Rect(66, 1300, 809, 158)),
                ((RectTransform)next.transform, new Rect(318, 1498, 305, 95)),
                (card.rectTransform, new Rect(92, 1135, 757, 240)));
            arrival.gameObject.SetActive(false);
            recovery.gameObject.SetActive(false);
        }

        private static Text FitText(string name, Transform parent, int size, bool heading, Color color)
        {
            var text = Text(name, parent, "", size, heading, color);
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = Mathf.Min(size, 29);
            text.resizeTextMaxSize = size;
            return text;
        }

        private static JourneyCinematicSequence AuthorSequence(bool ending)
        {
            string name = ending ? "CampaignEnding" : "JourneyOpening";
            string path = Root + "Data/Adventure/" + name + ".asset";
            var sequence = AssetDatabase.LoadAssetAtPath<JourneyCinematicSequence>(path);
            if (sequence != null) return sequence;

            sequence = ScriptableObject.CreateInstance<JourneyCinematicSequence>();
            sequence.Music = ending ? "bgm_epilogue_concord_homecoming" : "bgm_title_lanterns_at_dawn";
            Sprite Island(string id) => AssetDatabase.LoadAssetAtPath<Sprite>(Root + "Art/Worlds/Atlas/Continents/" + id + ".png");
            MapDefinition World(string id) => AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/" + id + ".asset");
            var verdant = World("verdant-reach");
            var eclipse = World("eclipse-eternum");
            var origin = World("aevareth-origin-realm");
            var guardian = eclipse.Nodes.FirstOrDefault(n => n.Id == eclipse.GuardianChallengeNodeId)?.TrainerMonster;
            if (guardian == null || guardian.Kind != MonsterKind.Divine)
                guardian = AssetDatabase.FindAssets("t:MonsterDefinition", new[] { Root + "Data/Adventure/Monsters" })
                    .Select(guid => AssetDatabase.LoadAssetAtPath<MonsterDefinition>(AssetDatabase.GUIDToAssetPath(guid)))
                    .FirstOrDefault(monster => monster.Kind == MonsterKind.Divine && !monster.IsRetired);
            Sprite divine = guardian?.GetFrontForStage(3);
            JourneyCinematicSequence.Shot Shot(float duration, Sprite art, string title, string caption, string sound = null) =>
                new JourneyCinematicSequence.Shot { Seconds = duration, Environment = art, Heading = title, Caption = caption, Sound = sound };
            if (ending)
            {
                var victory = Shot(4, eclipse.BattleArt, "Eclipse Eternum", "Together, you faced the final convergence.", "sfx_world_puzzle_success");
                victory.Companion = divine;
                var connection = Shot(4, origin.BattleArt, "The realms reconnect", "The Origin Realm awakens. Its passages join every elemental world.", "sfx_world_portal");
                connection.Landmark = Island("eclipse-eternum");
                connection.Companion = Island("aevareth-origin-realm");
                var endless = Shot(5, origin.BattleArt, "Endless Adventure", "Beyond these portals, new battles and undiscovered Divine companions await.");
                endless.Motion = JourneyCinematicSequence.HeroMotion.Approach;
                sequence.Shots = new[] { victory, connection, endless };
            }
            else
            {
                var creation = Shot(4, origin.BattleArt, "GodMon", "Monsters of the Gods\nLong ago, the gods created Aevareth.", "sfx_intro_lantern_ignite");
                creation.Landmark = Island("verdant-reach");
                creation.Companion = Island("emberfall-peaks");
                var awakening = Shot(4, eclipse.BattleArt, "The Awakening of the Divine", "The gods' power took living form.");
                awakening.Companion = divine;
                awakening.Silhouette = true;
                var portals = Shot(4, origin.BattleArt, "Elemental Convergence", "As the balance shifted, passages between realms began to awaken.", "sfx_world_portal");
                portals.Landmark = Island("eclipse-eternum");
                portals.Companion = Island("aevareth-origin-realm");
                var firstBond = Shot(5, verdant.BattleArt, "Your first bond", "Find new companions and grow stronger together.");
                firstBond.ShowFirstBond = true;
                var arrival = Shot(3, verdant.BattleArt, "Verdant Reach", "Your adventure has only begun.");
                arrival.Motion = JourneyCinematicSequence.HeroMotion.Approach;
                sequence.Shots = new[] { creation, awakening, portals, firstBond, arrival };
            }
            AssetDatabase.CreateAsset(sequence, path);
            return sequence;
        }
    }
}
