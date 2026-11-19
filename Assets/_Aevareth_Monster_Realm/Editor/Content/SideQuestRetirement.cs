using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>
    /// Explicit, additive authoring: marks the optional side-quest investigations as retired. Their ids, flags,
    /// map nodes and any saved progress stay exactly as they were; they simply never open, are never guided to and
    /// are not listed. The hidden-guardian investigations stay in play because they lead to monster captures.
    /// </summary>
    public static class SideQuestRetirement
    {
        private const string StoryFolder = "Assets/_Aevareth_Monster_Realm/Data/Adventure/WorldStories";
        public const string HiddenGuardianSuffix = "-legendary-investigation";

        /// <summary>The optional quests that count as side quests: everything optional except hidden-guardian trails.</summary>
        public static bool IsSideQuest(RealmQuest quest) =>
            quest != null && quest.Optional && !quest.IsLocalJob && !quest.Id.EndsWith(HiddenGuardianSuffix, StringComparison.Ordinal);

        [MenuItem("Tools/Aevareth/Story/Retire Side Quests")]
        public static void Apply()
        {
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Run in a closed batch Unity Editor with an isolated AEVARETH_TEST_SESSION.");
            for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
                if (UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Preserve unsaved scenes before authoring the story.");
            int retired = 0, kept = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:RealmWorldStory", new[] { StoryFolder }))
            {
                var story = AssetDatabase.LoadAssetAtPath<RealmWorldStory>(AssetDatabase.GUIDToAssetPath(guid));
                string before = SimpleStoryAuthoring.Signature(story);
                foreach (var quest in story.Quests.Where(q => q != null))
                {
                    if (IsSideQuest(quest)) { quest.Retired = true; retired++; }
                    else { quest.Retired = false; if (quest.Optional) kept++; }
                }
                if (SimpleStoryAuthoring.Signature(story) != before)
                    throw new InvalidOperationException(story.WorldId + ": retiring side quests must not change identifiers, flags or rewards.");
                EditorUtility.SetDirty(story);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("SIDE_QUESTS_RETIRED retired=" + retired + " hiddenGuardianInvestigationsKept=" + kept);
        }
    }
}
