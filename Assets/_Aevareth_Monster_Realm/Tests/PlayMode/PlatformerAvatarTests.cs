using System.Collections;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Aevareth.Tests.PlayMode
{
    public sealed class PlatformerAvatarTests
    {
        [UnityTest]
        public IEnumerator HorizontalMotionChangesFacingAndIdleStopsWalking()
        {
            var player = new GameObject("Player");
            player.SetActive(false);
            var body = player.AddComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            var view = player.AddComponent<ExplorationAvatarView>();
            var avatar = player.AddComponent<PlatformerAvatar>();
            Set(avatar, "_body", body);
            Set(avatar, "_view", view);
            player.SetActive(true);
            try
            {
                body.linearVelocity = Vector2.left;
                yield return null;
                Assert.That(view.Facing, Is.EqualTo(NodeFacing.Left));
                Assert.That(view.IsWalking, Is.True);
                body.linearVelocity = Vector2.right;
                yield return null;
                Assert.That(view.Facing, Is.EqualTo(NodeFacing.Right));
                body.linearVelocity = Vector2.zero;
                yield return null;
                Assert.That(view.IsWalking, Is.False);
            }
            finally { Object.Destroy(player); }
        }

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    }
}
