using NUnit.Framework;
using SevenDays.Core;
using SevenDays.Presentation.CameraSystem;
using SevenDays.Presentation.World;
using UnityEngine;

namespace SevenDays.Tests.EditMode
{
    public class WorldCollisionTests
    {
        readonly Vector3 origin = new Vector3(1000f, 0f, 1000f);
        GameObject ground, obstacle;
        int Mask => LayerMask.GetMask(GameLayers.WorldGeometry, "Default");

        GameObject Box(Vector3 position, Vector3 size)
        {
            var obj = new GameObject("CollisionTest");
            obj.layer = LayerMask.NameToLayer(GameLayers.WorldGeometry);
            obj.transform.position = position;
            obj.AddComponent<BoxCollider>().size = size;
            return obj;
        }

        [TearDown]
        public void Cleanup()
        {
            if (ground != null) Object.DestroyImmediate(ground);
            if (obstacle != null) Object.DestroyImmediate(obstacle);
        }

        [Test]
        public void Camera_CloseWallNeverForcesMinimumDistanceThroughWall()
        {
            Vector3 pivot = origin + Vector3.up * 10f;
            obstacle = Box(pivot + Vector3.back * 0.65f, new Vector3(2f, 2f, 0.5f));
            Physics.SyncTransforms();
            Vector3 actual = CameraDirector.ResolveCameraPosition(pivot, pivot + Vector3.back * 4f, 0.25f, Mask);
            Assert.Less(Vector3.Distance(pivot, actual), 0.15f);
            Assert.IsFalse(Physics.CheckSphere(actual, 0.25f, Mask, QueryTriggerInteraction.Ignore));
        }

        [Test]
        public void Camera_TriggerDoesNotBlockExplorationCamera()
        {
            Vector3 pivot = origin + Vector3.up * 10f;
            obstacle = Box(pivot + Vector3.back, Vector3.one);
            obstacle.GetComponent<BoxCollider>().isTrigger = true;
            Physics.SyncTransforms();
            Vector3 desired = pivot + Vector3.back * 4f;
            Assert.AreEqual(desired, CameraDirector.ResolveCameraPosition(pivot, desired, 0.25f, Mask));
        }

        [Test]
        public void StandingPosition_KeepsClearAnchorAndMovesBlockedAnchorToSafeGround()
        {
            ground = Box(origin + Vector3.down * 0.5f, new Vector3(10f, 1f, 10f));
            Assert.IsTrue(WorldStandingPosition.TryFind(origin + Vector3.up * 0.3f, 2f, out var clear));
            Assert.AreEqual(origin.x, clear.x, 0.01f);
            Assert.AreEqual(origin.z, clear.z, 0.01f);
            obstacle = Box(origin + Vector3.up, new Vector3(1f, 2f, 1f));
            Assert.IsTrue(WorldStandingPosition.TryFind(origin + Vector3.up * 0.3f, 2f, out var safe));
            Assert.Greater(Vector3.Distance(clear, safe), 0.5f);
            Assert.IsFalse(Physics.CheckCapsule(safe + Vector3.up * 0.25f, safe + Vector3.up * 0.75f, 0.25f, Mask, QueryTriggerInteraction.Ignore));
        }
    }
}
