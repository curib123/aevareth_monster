#!/usr/bin/env python3
"""Compare production defence with isolated K/(K+defence) candidates; never edit the checkout."""
import argparse
import json
from pathlib import Path
import shutil
import subprocess
import tempfile


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--dotnet", default="dotnet", help="Path to a .NET 8 SDK executable")
    args = parser.parse_args()
    repo = Path(__file__).resolve().parents[3]
    runtime = repo / "Assets/_Aevareth_Monster_Realm/Runtime"
    harness = repo / "tools/tests/gameplay-domain"
    original = (runtime / "Adventure/Combat/BattleState.cs").read_text(encoding="utf-8-sig")
    formula = "long damage = Math.Max(caster.Rules.minimumDamage, (raw + 50L) / 100L - defence * caster.Rules.defencePercent / (100L * defenceDivisor));"
    if original.count(formula) != 1:
        raise SystemExit("Production damage changed; review the comparison substitution before running it.")
    with tempfile.TemporaryDirectory(prefix="aevareth-defence-") as directory:
        root = Path(directory)
        # Freeze all domain sources once so each profile differs only in the defence calculation.
        frozen = root / "frozen"
        shutil.copytree(runtime / "Adventure", frozen / "Adventure")
        for source in (runtime / "Core/JourneyFileReplacement.cs", runtime / "Core/Advertising/AdsConfiguration.cs",
                       harness / "UnityDataStubs.cs", harness / "BattleDomainChecks.cs", harness / "NuGet.Config"):
            shutil.copy2(source, frozen / source.name)
        (frozen / "DefenceStudy.csproj").write_text(
            '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType>'
            '<TargetFramework>net8.0</TargetFramework><ImplicitUsings>disable</ImplicitUsings>'
            '<Nullable>disable</Nullable><NoWarn>0649;0414</NoWarn></PropertyGroup></Project>\n')
        resources = json.dumps(str(repo / "Assets/_Aevareth_Monster_Realm/Resources"))
        (frozen / "Program.cs").write_text(
            'using UnityEngine; public static class StudyProgram { public static void Main() { '
            f'Resources.Root={resources}; BattleDomainChecks.RunDamageSimulation(); }} }}\n')
        for name, k in (("production", None), ("rational-k50", 50), ("rational-k100", 100), ("rational-k200", 200)):
            project = root / name
            shutil.copytree(frozen, project)
            if k is not None:
                replacement = (
                    "long damage = Math.Max(caster.Rules.minimumDamage, (long)Math.Round(raw / 100.0 * "
                    f"{k}.0 / ({k}.0 + defence), MidpointRounding.AwayFromZero));")
                (project / "Adventure/Combat/BattleState.cs").write_text(original.replace(formula, replacement))
            result = subprocess.run([args.dotnet, "run", "--project", str(project / "DefenceStudy.csproj"),
                                     "--configuration", "Release"], cwd=repo, text=True, capture_output=True)
            if result.returncode:
                raise SystemExit(result.stdout + result.stderr)
            rows = [line for line in result.stdout.splitlines() if line.startswith("DAMAGE_STUDY ")]
            if len(rows) != 5:
                raise SystemExit("Expected all five level bands:\n" + result.stdout)
            print(name, flush=True)
            for row in rows:
                print(row, flush=True)


if __name__ == "__main__":
    main()
