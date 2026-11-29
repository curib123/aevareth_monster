using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.Tests.EditMode;
using UnityEngine;
internal static class Program
{
    private static int Main(string[] args)
    {
        Resources.Root = Path.Combine(args.Length > 0 ? args[0] : Directory.GetCurrentDirectory(), "Assets/_Aevareth_Monster_Realm/Resources");
        var tests = new SaveStorageRegressionTests();
        int passed = 0, failed = 0;
        foreach (var method in tests.GetType().GetMethods().Where(value => value.GetCustomAttribute<NUnit.Framework.TestAttribute>() != null))
        {
            try { method.Invoke(tests, null); passed++; Console.WriteLine("PASS " + method.Name); }
            catch (TargetInvocationException error) { failed++; Console.Error.WriteLine("FAIL " + method.Name + ": " + error.InnerException); }
        }
        try { AppRootRecoveryChecks.Run(); passed++; Console.WriteLine("PASS AppRootRecoveryChecks (actual startup/reload/save authority; adapted Unity lifecycle)"); }
        catch (Exception error) { failed++; Console.Error.WriteLine("FAIL AppRootRecoveryChecks: " + error); }
        Console.WriteLine($"Save storage checks: {passed} passed, {failed} failed. Real temporary file I/O; Unity native serialization and Editor remain unverified.");
        return failed == 0 ? 0 : 1;
    }
}
