using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class AndroidBuilder
{
    public static void Build()
    {
        string[] scenes = new string[] {
            "Assets/_Aevareth_Monster_Realm/Scenes/Bootstrap/Bootstrap.unity",
            "Assets/_Aevareth_Monster_Realm/Scenes/Starter Selection/Starter Selection.unity",
            "Assets/_Aevareth_Monster_Realm/Scenes/Character Creation/Character Creation.unity",
            "Assets/_Aevareth_Monster_Realm/Scenes/Home/Home.unity",
            "Assets/_Aevareth_Monster_Realm/Scenes/World Map/World Map.unity",
            "Assets/_Aevareth_Monster_Realm/Scenes/Platformer/Verdant Reach.unity",
            "Assets/_Aevareth_Monster_Realm/Scenes/Platformer/Zephyr Heights.unity",
            "Assets/_Aevareth_Monster_Realm/Scenes/Platformer/Stormforge Reach.unity",
            "Assets/_Aevareth_Monster_Realm/Scenes/Platformer/Emberfall Peaks.unity",
            "Assets/_Aevareth_Monster_Realm/Scenes/Platformer/Frostveil Expanse.unity",
            "Assets/_Aevareth_Monster_Realm/Scenes/Platformer/Tideglass Coast.unity",
            "Assets/_Aevareth_Monster_Realm/Scenes/Platformer/Umbral Hollow.unity",
            "Assets/_Aevareth_Monster_Realm/Scenes/Platformer/Dawnspire Sanctuary.unity",
            "Assets/_Aevareth_Monster_Realm/Scenes/Platformer/Venomfen Marsh.unity",
            "Assets/_Aevareth_Monster_Realm/Scenes/Platformer/Astral Reverie.unity",
            "Assets/_Aevareth_Monster_Realm/Scenes/Battle/Battle.unity",
            "Assets/_Aevareth_Monster_Realm/Scenes/Onboarding/Onboarding.unity"
        };

        string path = "build/aevareth_monster.apk";

        Debug.Log("Starting Android APK build...");

        BuildPlayerOptions buildPlayerOptions = new BuildPlayerOptions();
        buildPlayerOptions.scenes = scenes;
        buildPlayerOptions.locationPathName = path;
        buildPlayerOptions.target = BuildTarget.Android;
        buildPlayerOptions.options = BuildOptions.None;

        BuildReport report = BuildPipeline.BuildPlayer(buildPlayerOptions);

        if (report.summary.result == BuildResult.Succeeded)
        {
            Debug.Log("✓ Build succeeded: " + path);
            Debug.Log("Build time: " + report.summary.totalTime);
        }
        else
        {
            Debug.LogError("✗ Build failed!");
        }
    }
}
