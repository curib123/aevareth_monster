using System;
using System.IO;
using Aevareth.Adventure;
using UnityEngine;

internal static class Program
{
    private static void Main(string[] args)
    {
        string repository=Array.Find(args,value=>value!="--damage-study")??Directory.GetCurrentDirectory();
        Resources.Root=Path.Combine(repository,"Assets/_Aevareth_Monster_Realm/Resources");
        Console.WriteLine("Headless checks of production gameplay source; Unity import, UI and native serialization require Editor validation.");
        Console.WriteLine("Save format: "+WorldSession.CurrentSaveVersion);
        ProgressionDomainChecks.Run();
        CollectionDomainChecks.Run();
        BattleDomainChecks.Run();
        CombatAuditChecks.Run();
        CaptureEncounterDomainChecks.Run();
        if(Array.IndexOf(args,"--damage-study")>=0)BattleDomainChecks.RunDamageSimulation();
    }
}
