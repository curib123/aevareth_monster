#if UNITY_EDITOR
using System.Collections;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Aevareth.Tests.PlayMode
{
    public sealed class PlatformerTerrainTests
    {
        [UnityTest]
        public IEnumerator AuthoredPlayerLandsOnThePlatformAndCanJumpFromIt()
        {
            var platformPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/VerdantPlatform.prefab");
            var playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/PlatformerPlayer.prefab");
            Assert.That(platformPrefab, Is.Not.Null);
            Assert.That(playerPrefab, Is.Not.Null);
            var platform = Object.Instantiate(platformPrefab);
            Physics2D.SyncTransforms();
            float surface = platform.GetComponent<BoxCollider2D>().bounds.max.y;
            var player = Object.Instantiate(playerPrefab, new Vector3(0f, surface + 1f, 0f), Quaternion.identity);
            var body = player.GetComponent<Rigidbody2D>();
            try
            {
                for (int i = 0; i < 45; i++) yield return new WaitForFixedUpdate();
                Assert.That(player.transform.position.y, Is.EqualTo(surface).Within(.08f));
                player.GetComponent<PlatformerMotor>().RequestJump();
                yield return new WaitForFixedUpdate();
                yield return new WaitForFixedUpdate();
                Assert.That(body.linearVelocity.y, Is.GreaterThan(0f));
            }
            finally { Object.Destroy(player); Object.Destroy(platform); }
        }
    }
}
#endif
