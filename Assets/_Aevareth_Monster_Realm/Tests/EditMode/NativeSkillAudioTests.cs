using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;

namespace Aevareth.Tests.EditMode
{
    public sealed class NativeSkillAudioTests
    {
        [Test] public void EverySkillHasItsOwnChargeReleaseImpactBlockAndRecoveryTexture()
        {
            var prefabs=BattleSkills.All.Select(skill=>AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(ElementalSkillAssetBuilder.PrefabRoot+"/"+skill.Id+".prefab")).ToArray();
            for(int phase=0;phase<5;phase++)
            {
                var cues=prefabs.Select(p=>phase==4?p.RecoveryCue:p.Cue(phase)).ToArray();
                Assert.That(cues.All(c=>c!=null),Is.True);
                Assert.That(cues.Distinct().Count(),Is.EqualTo(BattleSkills.All.Count),"Each skill needs its own baked phase texture, phase "+phase);
            }
        }
    }
}
