using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class SkillPresentationAssetTests
    {
        private static IEnumerable<TestCaseData> SkillCases()
        {
            foreach (BattleSkill skill in BattleSkills.All)
                yield return new TestCaseData(skill.Id).SetName("ActualPrefabGeometry_" + skill.Id);
        }


        private static List<UIVertex> Geometry(BattleSkillGraphic graphic)
        {
            MethodInfo populate = typeof(BattleSkillGraphic).GetMethod("OnPopulateMesh", BindingFlags.Instance | BindingFlags.NonPublic,
                null, new[] { typeof(VertexHelper) }, null);
            using (var vertices = new VertexHelper())
            {
                populate.Invoke(graphic, new object[] { vertices });
                var stream = new List<UIVertex>();
                vertices.GetUIVertexStream(stream);
                return stream;
            }
        }

        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);


    }
}
