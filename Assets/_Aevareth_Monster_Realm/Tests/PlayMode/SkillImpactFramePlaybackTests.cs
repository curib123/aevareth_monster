#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Aevareth.Tests.PlayMode
{
    public sealed class SkillImpactFramePlaybackTests
    {
        [UnityTest]
        public IEnumerator AuthoredImpactAnimatorAdvancesAndResetsInRealPlayMode()
        {
            ValidationSession.RequireSafeStorage();
            var parent = new GameObject("Impact playback", typeof(RectTransform), typeof(Canvas));
            ((RectTransform)parent.transform).sizeDelta = new Vector2(1080, 1920);
            string preference = AevarethUiPreferences.ReducedFlashKey;
            bool hadPreference = PlayerPrefs.HasKey(preference); int original = PlayerPrefs.GetInt(preference);
            PlayerPrefs.SetInt(preference, 0);
            try
            {
                var skillIds = BattleSkills.All.Where(skill => File.Exists(
                    "Assets/_Aevareth_Monster_Realm/Art/VFX/" + skill.Id + "-impact.png"))
                    .Select(skill => skill.Id).ToArray();
                Assert.That(skillIds.Length, Is.GreaterThanOrEqualTo(10), "The authored elemental impacts are available.");
                foreach (string id in skillIds)
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(
                        "Assets/_Aevareth_Monster_Realm/Prefabs/Skills/" + id + ".prefab");
                    Assert.That(prefab, Is.Not.Null, id);
                    var instance = Object.Instantiate(prefab, parent.transform, false);
                    var image = instance.transform.Find("Authored Impact Frames").GetComponent<Image>();
                    var animator = image.GetComponent<Animator>();
                    Assert.That(animator.runtimeAnimatorController, Is.Not.Null, id);
                    yield return null; // Allow the actual Animator to initialize.
                    var from = new Vector2(300, 1050); var to = new Vector2(800, 1350);
                    var root = (RectTransform)instance.transform;
                    Vector2 Project(Vector2 point) => root.rect.min + Vector2.Scale(point / new Vector2(1080, 1920), root.rect.size);
                    var skill = BattleSkills.Find(id);
                    instance.BeginCast(1, false);
                    instance.Sample(from, to, instance.LocalTime(.28f), false, false);
                    Assert.That(image.color.a, Is.Zero, id + " must stay hidden before release.");
                    instance.Sample(from, to, instance.LocalTime(.31f), false, false);
                    Assert.That(image.sprite.name, Is.EqualTo(id + "-impact-00"));
                    Assert.That(image.color.a, Is.GreaterThan(0));
                    instance.Sample(from, to, instance.LocalTime(.42f), false, false);
                    Assert.That(image.sprite.name, Is.EqualTo(id + "-impact-01"), id + " must advance during release.");
                    bool self = skill.Kind == SkillKind.Buff || skill.Kind == SkillKind.Shield;
                    if (self)
                        Assert.That(Vector2.Distance(image.rectTransform.anchoredPosition, Project(from)), Is.LessThan(.1f), id + " support stays at the caster.");
                    else
                    {
                        var point = image.rectTransform.anchoredPosition;
                        Assert.That(point.x, Is.GreaterThan(Project(from).x + 1f), id + " leaves the caster.");
                        Assert.That(point.x, Is.LessThan(Project(to).x - 1f), id + " approaches the target.");
                    }
                    instance.Sample(from, to, instance.LocalTime(.529f), false, false);
                    Assert.That(image.sprite.name, Is.EqualTo(id + "-impact-01"), id + " must not show the impact before contact.");
                    Assert.That(animator.enabled, Is.False, id + " automatic Animator playback cannot overwrite sampled frames.");
                    yield return null;
                    Assert.That(image.sprite.name, Is.EqualTo(id + "-impact-01"), id + " retains its frame after the next render update.");
                    instance.Sample(from, to, instance.LocalTime(.53f), false, false);
                    Assert.That(image.sprite.name, Is.EqualTo(id + "-impact-02"), id + " impacts on the contact cue.");
                    Assert.That(Vector2.Distance(image.rectTransform.anchoredPosition, Project(self ? from : to)), Is.LessThan(.1f), id + " finishes at its intended target.");
                    instance.Sample(from, to, instance.LocalTime(.85f), false, false);
                    Assert.That(image.sprite.name, Is.EqualTo(id + "-impact-05"));
                    instance.Sample(from, to, instance.LocalTime(.42f), true, false);
                    Assert.That(image.color.a, Is.Zero, id + " reduced motion skips the traveling effect.");
                    instance.Sample(from, to, instance.LocalTime(.55f), true, false);
                    Assert.That(image.sprite.name, Is.EqualTo(id + "-impact-02"), id + " reduced motion holds a frame.");
                    instance.Sample(from, to, instance.LocalTime(.83f), true, false);
                    Assert.That(image.sprite.name, Is.EqualTo(id + "-impact-02"));
                    instance.ResetEffect();
                    Assert.That(image.color.a, Is.Zero, id + " reset hides pooled artwork.");
                    Object.DestroyImmediate(instance.gameObject);
                }
            }
            finally
            {
                Object.DestroyImmediate(parent);
                if (hadPreference) PlayerPrefs.SetInt(preference, original); else PlayerPrefs.DeleteKey(preference);
            }
        }
    }
}
#endif
