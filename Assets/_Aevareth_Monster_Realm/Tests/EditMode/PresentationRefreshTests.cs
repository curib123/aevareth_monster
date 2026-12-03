using System;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class PresentationRefreshTests
    {
        [Test]
        public void HeaderAvatarRefreshPreservesInspectorTypography()
        {
            var root = new GameObject("Header presentation refresh", typeof(RectTransform));
            try
            {
                var header = root.AddComponent<CelestialHeader>();
                var plate = Child<Image>(root, "Authored balance plate");
                var balance = Child<Text>(plate.gameObject, "Authored balance");
                balance.fontSize = 27;
                balance.resizeTextMinSize = 11;
                balance.resizeTextMaxSize = 43;
                Set(header, "_coinBalance", balance);
                Set(header, "_avatar", Child<RawImage>(root, "Authored avatar"));
                Set(header, "_avatarButton", Child<Button>(root, "Authored avatar action"));
                header.RefreshAvatar();
                Assert.That(balance.fontSize, Is.EqualTo(27));
                Assert.That(balance.resizeTextMinSize, Is.EqualTo(11));
                Assert.That(balance.resizeTextMaxSize, Is.EqualTo(43));
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void UnchangedRestRefreshKeepsTheHealthHierarchyEnabled()
        {
            var root = new GameObject("Rest presentation refresh", typeof(RectTransform), typeof(Canvas));
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            try
            {
                monster.Id = "rest-refresh";
                monster.DisplayName = "Resting companion";
                var builder = Type.GetType("Aevareth.Editor.MonsterRestSceneBuilder, Aevareth.Editor");
                Assert.That(builder, Is.Not.Null);
                var factory = builder.GetMethod("BuildCard", BindingFlags.Static | BindingFlags.NonPublic);
                Assert.That(factory, Is.Not.Null);
                var card = (MonsterRestCard)factory.Invoke(null, new object[] { root.transform, new[] { monster } });
                card.gameObject.SetActive(true);
                card.Bind(new WorldSession(), monster);
                var panel = card.GetComponent<MonsterCardPanel>();
                var health = Get<GameObject>(panel, "_healthRoot");
                var lifecycle = health.AddComponent<HealthLifecycleCounter>();
                Assert.That(lifecycle.EnableCount, Is.EqualTo(1), "The observer must receive real Unity lifecycle callbacks.");
                lifecycle.EnableCount = lifecycle.DisableCount = 0;

                for (int refresh = 0; refresh < 8; refresh++) card.Refresh();

                Assert.That(health.activeInHierarchy, Is.True);
                Assert.That(lifecycle.DisableCount, Is.Zero, "An unchanged HP refresh must not deactivate the health subtree.");
                Assert.That(lifecycle.EnableCount, Is.Zero, "An unchanged HP refresh must not reactivate the health subtree.");
                panel.Show(monster, 1, true, false);
                Assert.That(health.activeSelf, Is.False, "Shared details and starter cards still use Show without a health context.");
            }
            finally { Object.DestroyImmediate(root); Object.DestroyImmediate(monster); }
        }

        [Test]
        public void BattleRefreshPreservesSavedTypographyAndKeepsLegacyFeedbackHidden()
        {
            var root = new GameObject("Battle presentation refresh", typeof(RectTransform));
            try
            {
                var content = (RectTransform)root.transform;
                content.sizeDelta = new Vector2(1080, 1920);
                var view = root.AddComponent<GildedBattleView>();
                var message = Child<Text>(root, "Authored message");
                message.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                message.text = "An accepted action";
                message.fontSize = 31;
                message.fontStyle = FontStyle.Italic;
                message.color = Color.magenta;
                var result = Child<Image>(root, "Authored result surface");
                result.color = Color.cyan;
                var action = Child<Image>(root, "Authored action surface");
                action.color = Color.red;
                var button = action.gameObject.AddComponent<Button>();
                var label = Child<Text>(action.gameObject, "Authored action label");
                label.font = message.font;
                label.fontSize = 29;
                label.color = Color.green;
                var feedback = Child<Image>(root, "Feedback visibility");
                Set(view, "_content", content);
                Set(view, "_message", message);
                Set(view, "_resultFace", result);
                Set(view, "_capture", button);
                Set(view, "_feedbackPlate", feedback);

                for (int refresh = 0; refresh < 4; refresh++) view.Apply();

                Assert.That(message.fontSize, Is.EqualTo(31));
                Assert.That(message.fontStyle, Is.EqualTo(FontStyle.Italic));
                Assert.That(message.color, Is.EqualTo(Color.magenta));
                Assert.That(result.color, Is.EqualTo(Color.cyan));
                Assert.That(action.color, Is.EqualTo(Color.red));
                Assert.That(label.fontSize, Is.EqualTo(29));
                Assert.That(label.color, Is.EqualTo(Color.green));
                message.text = string.Empty;
                view.Apply();
                Assert.That(message.gameObject.activeSelf, Is.False);
                Assert.That(feedback.gameObject.activeSelf, Is.False);
                message.text = "The next accepted action";
                message.gameObject.SetActive(true);
                feedback.gameObject.SetActive(true);
                view.Apply();
                Assert.That(message.gameObject.activeSelf, Is.False);
                Assert.That(feedback.gameObject.activeSelf, Is.False);
            }
            finally { Object.DestroyImmediate(root); }
        }

        private static T Child<T>(GameObject parent, string name) where T : Component
        {
            var child = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
            child.transform.SetParent(parent.transform, false);
            return child.AddComponent<T>();
        }

        private static T Get<T>(object target, string name) => (T)target.GetType()
            .GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);

        private static void Set(object target, string name, object value) => target.GetType()
            .GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);

        [ExecuteAlways]
        public sealed class HealthLifecycleCounter : MonoBehaviour
        {
            public int EnableCount, DisableCount;
            private void OnEnable() => EnableCount++;
            private void OnDisable() => DisableCount++;
        }
    }
}
