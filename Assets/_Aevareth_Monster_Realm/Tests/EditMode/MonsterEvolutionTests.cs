using System.Reflection;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class MonsterEvolutionTests
    {
        [TestCase(1,1)] [TestCase(10,1)] [TestCase(14,1)] [TestCase(15,2)] [TestCase(20,2)]
        [TestCase(39,2)] [TestCase(40,3)] [TestCase(79,3)] [TestCase(80,3)] [TestCase(100,3)]
        public void EvolutionUsesRequestedMilestonesWithoutChangingSpeciesIdentity(int level,int expected)
        {
            var m = ScriptableObject.CreateInstance<MonsterDefinition>();
            try
            {
                m.Id = "leafkit";
                var field = typeof(MonsterDefinition).GetField("EvolutionFront");
                Assert.That(field, Is.Not.Null, "Evolution stage art must be wired into the monster definition.");
                field.SetValue(m,new Sprite[5]);
                MethodInfo method = typeof(MonsterDefinition).GetMethod("GetEvolutionStage");
                Assert.That(method, Is.Not.Null);
                Assert.That(method.Invoke(m,new object[]{level}),Is.EqualTo(expected));
                Assert.That(m.Id, Is.EqualTo("leafkit"));
            }
            finally { Object.DestroyImmediate(m); }
        }
    }
}
