using System;
using Aevareth.Core;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    public static class DialogueTestIdentity
    {
        public static void Set()
        {
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor and scoped test session.");
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            PlayerSettings.companyName = "CodexValidation";
            PlayerSettings.productName = "AevarethExplorationValidated";
            AssetDatabase.SaveAssets();
        }
    }
}
