using System.Collections.Generic;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class NativeSkillVfxTests
    {
        private static IEnumerable<TestCaseData> Skills()
        {foreach(var skill in BattleSkills.All)yield return new TestCaseData(skill.Id).SetName("NativeLayers_"+skill.Id);}




    }
}
