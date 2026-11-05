using System;
using System.Collections.Generic;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    public static partial class StoryDialogueBuilder
    {
        private const string CampIntroduction = "A sheltered camp is open beside the next challenge. Rest freely to restore every owned companion's HP and actual configured skill uses. You may return whenever you need; no clock, currency or purchase controls this shelter.";
        private const string CampConfirmation = "Every owned companion can recover here. Continue when you choose; the road asks for no waiting.";
        private const string WitnessConfirmation = " The testimony is recorded with its source; compare it with the independent record before deciding the case.";
        private const string RecordConfirmation = " Its symbols and conditions remain available in your journal for the mechanisms ahead.";
        private const string EvidenceConfirmation = " This observation is now recorded for the investigation.";
        private const string MarginIntroduction = " This independent margin changes how the act's first conclusion must be preserved; inspect it before the final hearing.";
        private const string MarginConfirmation = " Its practical requirement is recorded: ";

        private sealed class RoutineText
        {
            public string Key, Original, Concise;
        }

        [MenuItem("Tools/Aevareth/Story/Shorten Repeated Routine Dialogue")]
        public static void AuthorRoutineDialogue()
        {
            if (!Application.isBatchMode || !Aevareth.Core.JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Author routine dialogue in a closed batch Editor with an explicit AEVARETH_TEST_SESSION token.");
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var stories = RealmAdventureContent.WorldIds.Select(id => AssetDatabase.LoadAssetAtPath<RealmWorldStory>(
                Root + "Data/Adventure/WorldStories/" + id + ".asset")).ToArray();
            var catalog = AssetDatabase.LoadAssetAtPath<StoryDialogueCatalog>(Ui + "StoryDialogueCatalog.asset");
            if (catalog == null || stories.Any(story => story == null) ||
                !stories.Select(story => story.WorldId).SequenceEqual(RealmAdventureContent.WorldIds))
                throw new InvalidOperationException("Preserve the ten existing world stories and their shared dialogue catalog.");
            if (EditorUtility.IsDirty(catalog) || stories.Any(EditorUtility.IsDirty))
                throw new InvalidOperationException("Preserve unsaved story or dialogue asset edits before shortening routine dialogue.");
            int before = DialogueWordCount(catalog);
            int changed = ConfigureRoutineDialogue(stories, catalog);
            if (changed > 0) AssetDatabase.SaveAssetIfDirty(catalog);
            Debug.Log("ROUTINE_DIALOGUE_AUTHORED conversations=" + changed + " wordsRemoved=" + (before - DialogueWordCount(catalog)));
        }

        /// <summary>Shortens recognized repeated presentation only; full journal evidence and gameplay data stay authored.</summary>
        public static int ConfigureRoutineDialogue(RealmWorldStory[] stories, StoryDialogueCatalog catalog)
        {
            if (stories == null || stories.Any(story => story == null || string.IsNullOrEmpty(story.WorldId)) ||
                stories.Select(story => story.WorldId).Distinct(StringComparer.Ordinal).Count() != stories.Length ||
                stories.Any(story => story.Activities == null || story.Activities.Any(activity => activity == null || activity.MapId != story.WorldId)) ||
                catalog == null || catalog.Conversations == null || catalog.Conversations.Any(conversation => conversation == null || string.IsNullOrEmpty(conversation.Key)) ||
                catalog.Conversations.Select(conversation => conversation.Key).Distinct(StringComparer.Ordinal).Count() != catalog.Conversations.Length)
                throw new InvalidOperationException("Routine dialogue requires distinct world stories and conversation keys.");
            var candidates = new List<RoutineText>();
            foreach (var story in stories)
                foreach (var activity in story.Activities)
                    CollectRoutineText(activity, candidates);
            if (candidates.Select(item => item.Key).Distinct(StringComparer.Ordinal).Count() != candidates.Count)
                throw new InvalidOperationException("Preserve duplicate activity identities for review before editing dialogue.");
            var conversations = catalog.Conversations.ToDictionary(conversation => conversation.Key, StringComparer.Ordinal);
            var edits = new List<KeyValuePair<DialogueLine, string>>();
            foreach (var candidate in candidates)
            {
                if (!conversations.TryGetValue(candidate.Key, out var conversation) || conversation.Lines == null ||
                    conversation.Lines.Length != 1 || conversation.Lines[0] == null) continue;
                var line = conversation.Lines[0];
                // Preserve custom prose and every authored multi-page conversation instead of guessing what to cut.
                if (line.Text != candidate.Original || line.Text == candidate.Concise) continue;
                edits.Add(new KeyValuePair<DialogueLine, string>(line, candidate.Concise));
            }
            foreach (var edit in edits) edit.Key.Text = edit.Value;
            if (edits.Count > 0) EditorUtility.SetDirty(catalog);
            return edits.Count;
        }

        private static void CollectRoutineText(AdventureActivity activity, List<RoutineText> texts)
        {
            if (string.IsNullOrEmpty(activity.Id) || activity.Choices == null || activity.Choices.Length != 1 ||
                activity.Choices[0] == null || !activity.Choices[0].Correct) return;
            var choice = activity.Choices[0];
            string prefix = "activity/" + activity.Id;
            void Add(string key, string original, string concise)
            { texts.Add(new RoutineText { Key = prefix + key, Original = original, Concise = concise }); }
            if (activity.Kind == AdventureKind.Camp && choice.Id == "rest")
            {
                if (activity.Prompt == CampIntroduction)
                    Add("/prompt", activity.Prompt, "Rest here for free to restore every owned companion's HP and skill uses. Return whenever you need.");
                if (choice.Response == CampConfirmation)
                    Add("/response/rest", choice.Response, "Your companions' HP and skill uses are restored. Continue when you choose.");
                return;
            }
            if (activity.Kind != AdventureKind.Discovery || string.IsNullOrEmpty(activity.Prompt)) return;
            bool act = activity.Id.IndexOf("-act-", StringComparison.Ordinal) >= 0;
            if (act && activity.Id.EndsWith("-witness", StringComparison.Ordinal) && choice.Id == "listen" &&
                choice.Response == activity.Prompt + WitnessConfirmation)
                Add("/response/listen", choice.Response, "The testimony is recorded with its source. Compare it with the independent record before deciding the case.");
            else if (act && activity.Id.EndsWith("-record", StringComparison.Ordinal) && choice.Id == "inspect" &&
                choice.Response == activity.Prompt + RecordConfirmation)
                Add("/response/inspect", choice.Response, "The evidence's symbols and conditions are recorded in your journal for the mechanisms ahead.");
            else if (activity.Id.EndsWith("-evidence", StringComparison.Ordinal) && choice.Id == "preserve" &&
                choice.Response == activity.Prompt + EvidenceConfirmation)
                Add("/response/preserve", choice.Response, "The evidence is recorded for this investigation.");
            else if (act && activity.Id.EndsWith("-extension-1", StringComparison.Ordinal) && choice.Id == "inspect" &&
                activity.Prompt.EndsWith(MarginIntroduction, StringComparison.Ordinal))
            {
                string observation = activity.Prompt.Substring(0, activity.Prompt.Length - MarginIntroduction.Length);
                string repeated = observation + MarginConfirmation;
                if (!string.IsNullOrWhiteSpace(observation) && choice.Response != null && choice.Response.StartsWith(repeated, StringComparison.Ordinal))
                    Add("/response/inspect", choice.Response, "The margin's practical requirement is recorded: " + choice.Response.Substring(repeated.Length));
            }
        }

        private static int DialogueWordCount(StoryDialogueCatalog catalog) => catalog.Conversations.Sum(conversation =>
            (conversation.Lines ?? Array.Empty<DialogueLine>()).Sum(line => (line?.Text ?? string.Empty)
                .Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Length));
    }
}
