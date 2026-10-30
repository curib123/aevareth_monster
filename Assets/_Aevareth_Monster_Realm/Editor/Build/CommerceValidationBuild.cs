using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
namespace Aevareth.Editor
{
    /// <summary>Explicit disposable Windows validation. Never changes the shipping project identity.</summary>
    public static class CommerceValidationBuild
    {
        [Serializable] private sealed class Receipt { public string result,unity,platform,path,identity; public int errors,warnings; public ulong bytes; public double seconds; public bool development; public string[] messages; }
        public static void BuildWindows()
        {
            string project=Path.GetFullPath(Path.Combine(Application.dataPath,"..")).TrimEnd(Path.DirectorySeparatorChar);
            if(!string.Equals(project,Path.GetFullPath("C:/Users/studi/aevareth-sigil-validation"),StringComparison.OrdinalIgnoreCase)||PlayerSettings.companyName!="CodexValidation"||PlayerSettings.productName!="AevarethExplorationValidated")throw new InvalidOperationException("Use the disposable validation project and save identity.");
            var output=Path.Combine(project,"Builds/CommerceWindows/AevarethValidation.exe");Directory.CreateDirectory(Path.GetDirectoryName(output));
            var previous=PlayerSettings.GetScriptingBackend(NamedBuildTarget.Standalone);
            try
            {
                PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone,ScriptingImplementation.Mono2x);
                var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path).ToArray(),target=BuildTarget.StandaloneWindows64,locationPathName=output,options=BuildOptions.CompressWithLz4HC});
                var receipt=new Receipt{result=report.summary.result.ToString(),unity=Application.unityVersion,platform="Windows64 Mono",path=output,identity=PlayerSettings.companyName+"/"+PlayerSettings.productName,errors=report.summary.totalErrors,warnings=report.summary.totalWarnings,bytes=report.summary.totalSize,seconds=report.summary.totalTime.TotalSeconds,development=false,messages=report.steps.SelectMany(s=>s.messages).Where(m=>m.type==LogType.Error||m.type==LogType.Warning||m.type==LogType.Exception).Select(m=>m.content).Distinct().ToArray()};
                File.WriteAllText(Path.Combine(project,"Builds/CommerceWindows/receipt.json"),JsonUtility.ToJson(receipt,true));
                if(report.summary.result!=BuildResult.Succeeded)throw new InvalidOperationException("Windows validation build failed; read receipt.");
            }
            finally{PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone,previous);}
        }
    }
}
