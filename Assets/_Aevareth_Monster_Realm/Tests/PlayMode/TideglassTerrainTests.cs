#if UNITY_EDITOR
using System.Collections;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Aevareth.Tests.PlayMode
{
    public sealed class TideglassTerrainTests
    {
        [UnityTest]
        public IEnumerator AuthoredCoastTilesSupportWalkingAndJumpingAcrossTheirJoin()
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/TideglassPlatform.prefab");
            var playerPrefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/PlatformerPlayer.prefab");
            Assert.That(prefab,Is.Not.Null);Assert.That(playerPrefab,Is.Not.Null);
            var left=Object.Instantiate(prefab);var right=Object.Instantiate(prefab,new Vector3(9.5f,0,0),Quaternion.identity);
            Physics2D.SyncTransforms();
            float surface=left.GetComponent<BoxCollider2D>().bounds.max.y;
            var player=Object.Instantiate(playerPrefab,new Vector3(0,surface+1,0),Quaternion.identity);
            var body=player.GetComponent<Rigidbody2D>();var motor=player.GetComponent<PlatformerMotor>();
            try
            {
                for(int i=0;i<45;i++)yield return new WaitForFixedUpdate();
                Assert.That(body.position.y,Is.EqualTo(surface).Within(.08f));
                motor.SetMove(1f);
                const float finish = 7f;
                int steps = Mathf.CeilToInt(3f / Time.fixedDeltaTime);
                for (int i = 0; i < steps && body.position.x <= finish; i++)
                {
                    yield return new WaitForFixedUpdate();
                    Assert.That(body.position.y, Is.EqualTo(surface).Within(.08f));
                }
                Assert.That(body.position.x, Is.GreaterThan(finish));
                motor.SetMove(0);motor.RequestJump();
                yield return new WaitForFixedUpdate();yield return new WaitForFixedUpdate();
                Assert.That(body.linearVelocity.y,Is.GreaterThan(0));
            }
            finally { Object.Destroy(player);Object.Destroy(left);Object.Destroy(right); }
        }
    }
}
#endif
