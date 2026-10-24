using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class UiAuditBuild
{
    public static void BuildWeb()
    {
        if(!Application.isBatchMode || PlayerSettings.companyName!="CodexValidation") throw new InvalidOperationException("Isolated validation project required.");
        string output=Environment.GetEnvironmentVariable("AEVARETH_AUDIT_BUILD");
        if(string.IsNullOrEmpty(output)||Path.GetFullPath(output).StartsWith(Path.GetFullPath(Application.dataPath))) throw new InvalidOperationException("External build directory required.");
        PlayerSettings.WebGL.compressionFormat=WebGLCompressionFormat.Disabled;
        PlayerSettings.WebGL.initialMemorySize=256;
        PlayerSettings.WebGL.dataCaching=false;
        PlayerSettings.runInBackground=true;
        var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes=EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path).ToArray(),locationPathName=output,target=BuildTarget.WebGL,options=BuildOptions.Development,extraScriptingDefines=new[]{"AEVARETH_UI_AUDIT"} });
        File.WriteAllText(output+"-receipt.json",JsonUtility.ToJson(new Receipt {result=report.summary.result.ToString(),errors=report.summary.totalErrors,warnings=report.summary.totalWarnings,seconds=report.summary.totalTime.TotalSeconds,bytes=report.summary.totalSize},true));
        if(report.summary.result!=BuildResult.Succeeded)throw new Exception("Browser audit build failed.");
    }
    [Serializable] private class Receipt {public string result;public int errors,warnings;public double seconds;public ulong bytes;}
}
