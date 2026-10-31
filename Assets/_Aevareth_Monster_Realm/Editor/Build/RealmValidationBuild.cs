using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
namespace Aevareth.Editor
{
    /// <summary>Explicit nondevelopment build of the disposable realm validation project.</summary>
    public static class RealmValidationBuild
    {
        [Serializable] private sealed class Receipt
        {public string result,unity,platform,path,identity;public int errors,warnings;public ulong bytes;public double seconds;public bool development;public string[] messages,scenes;}
        public static void BuildWindows()
        {
            string project=Path.GetFullPath(Path.Combine(Application.dataPath,"..")).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
            if(!string.Equals(project,Path.GetFullPath("C:/Users/studi/aevareth-sigil-validation"),StringComparison.OrdinalIgnoreCase)||PlayerSettings.companyName!="CodexValidation"||PlayerSettings.productName!="AevarethExplorationValidated")throw new InvalidOperationException("Use the disposable validation project and save identity.");
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Build from the idle validation Editor.");
            for(int i=0;i<UnityEngine.SceneManagement.SceneManager.sceneCount;i++){var scene=UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);if(scene.isLoaded&&scene.isDirty&&scene.rootCount>0)throw new InvalidOperationException("Preserve modified validation scenes before building.");}
            string output=Path.Combine(project,"Builds/RealmAdventureWindows/AevarethRealmValidation.exe");Directory.CreateDirectory(Path.GetDirectoryName(output));
            string[] scenes=EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path).ToArray();
            string[] established={"Bootstrap/Bootstrap","Onboarding/Onboarding","Character Creation/Character Creation",
                "Starter Selection/Starter Selection","Home/Home","World Map/World Map","Battle/Battle"};
            if(!scenes.Take(established.Length).SequenceEqual(established.Select(path=>"Assets/_Aevareth_Monster_Realm/Scenes/"+path+".unity"))||
                !scenes.Contains("Assets/_Aevareth_Monster_Realm/Scenes/Platformer/Verdant Reach.unity")||
                !scenes.Contains("Assets/_Aevareth_Monster_Realm/Scenes/Platformer/Tideglass Coast.unity"))
                throw new InvalidOperationException("Preserve the established build scenes and independent courses.");
            var previous=PlayerSettings.GetScriptingBackend(NamedBuildTarget.Standalone);
            try
            {
                PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone,ScriptingImplementation.Mono2x);
                var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=scenes,target=BuildTarget.StandaloneWindows64,locationPathName=output,options=BuildOptions.CompressWithLz4HC});
                var receipt=new Receipt{result=report.summary.result.ToString(),unity=Application.unityVersion,platform="Windows64 Mono",path=output,identity=PlayerSettings.companyName+"/"+PlayerSettings.productName,errors=report.summary.totalErrors,warnings=report.summary.totalWarnings,bytes=report.summary.totalSize,seconds=report.summary.totalTime.TotalSeconds,development=false,scenes=scenes,messages=report.steps.SelectMany(s=>s.messages).Where(m=>m.type==LogType.Error||m.type==LogType.Warning||m.type==LogType.Exception).Select(m=>m.content).Distinct().ToArray()};
                File.WriteAllText(Path.Combine(project,"Builds/RealmAdventureWindows/receipt.json"),JsonUtility.ToJson(receipt,true));
                if(report.summary.result!=BuildResult.Succeeded)throw new InvalidOperationException("Realm validation build failed; read the receipt.");
            }
            finally{PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone,previous);}
        }
    }
}
