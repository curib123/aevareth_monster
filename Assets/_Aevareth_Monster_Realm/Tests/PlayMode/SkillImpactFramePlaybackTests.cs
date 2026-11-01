#if UNITY_EDITOR
using System.Collections;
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
                foreach (string id in new[] { "fire-ember-shot", "grass-leaf-dart", "water-bubble-shot", "electric-spark-bolt", "air-gale-dart", "ice-frost-shard", "light-radiant-ray", "dark-dark-sphere", "poison-venom-dart", "psychic-mind-bolt" })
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
                    instance.BeginCast(1, false);
                    instance.Sample(from, to, instance.LocalTime(.529f), false, false);
                    Assert.That(image.color.a, Is.Zero, id + " must stay hidden before contact.");
                    instance.Sample(from, to, instance.LocalTime(.53f), false, false);
                    Assert.That(image.sprite.name, Is.EqualTo(id + "-impact-00"));
                    Assert.That(image.color.a, Is.GreaterThan(0));
                    instance.Sample(from, to, instance.LocalTime(.65f), false, false);
                    Assert.That(image.sprite.name, Is.EqualTo(id + "-impact-01"), id + " must advance its real Animator.");
                    instance.Sample(from, to, instance.LocalTime(.85f), false, false);
                    Assert.That(image.sprite.name, Is.EqualTo(id + "-impact-05"));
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
