using System;
using System.Reflection;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class CodexSkillTemplateAuthoringTests
    {
        [TestCase(true, 448f, 150f)]
        [TestCase(false, 920f, 220f)]
        public void CodexAuthoringUsesDedicatedSkillPrefab(bool compact, float width, float height)
        {
            const string path = "Assets/_Aevareth_Monster_Realm/Prefabs/UI/Skills/AevarethElementalSkillCard.prefab";
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.That(asset, Is.Not.Null);
            var type = Type.GetType("Aevareth.Editor.MonsterCodexBuilder, Aevareth.Editor");
            Assert.That(type, Is.Not.Null);
            var method = type.GetMethod("InstantiateSkillCard", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            var parent = new GameObject("Skill test parent", typeof(RectTransform));
            try
            {
                var card = (SkillCardPanel)method.Invoke(null, new object[] { asset.GetComponent<SkillCardPanel>(), parent.transform, "Test Skill", compact });
                Assert.That(card.name, Is.EqualTo("Test Skill"));
                Assert.That(card.transform.parent, Is.SameAs(parent.transform));
                Assert.That(((RectTransform)card.transform).sizeDelta, Is.EqualTo(new Vector2(width, height)));
                Assert.That(PrefabUtility.GetCorrespondingObjectFromSource(card.gameObject), Is.SameAs(asset));
            }
            finally { UnityEngine.Object.DestroyImmediate(parent); }
        }
    }
}
