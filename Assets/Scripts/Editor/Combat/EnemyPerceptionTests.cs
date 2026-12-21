using Enemies;
using NUnit.Framework;
using UnityEngine;

namespace CombatAuthoring.Tests
{
    // 7D: sight, range, obstacles, memory and movement.
    public sealed class EnemyPerceptionTests
    {
        static readonly Vector3 Origin = new Vector3(600, 0, 600);

        [TestCase(5f, 0f, true)]    // ahead, in range
        [TestCase(15f, 0f, false)]  // ahead, too far
        [TestCase(5f, 90f, false)]  // beside, outside the cone
        [TestCase(1.5f, 180f, true)] // behind but inside close awareness
        [TestCase(5f, 180f, false)] // behind, outside awareness
        public void ViewConeRangeAndAwareness(float distance, float angle, bool expected)
        {
            var point = Origin + Quaternion.Euler(0, angle, 0) * Vector3.forward * distance;
            Assert.AreEqual(expected, EnemySenses.InView(Origin, Vector3.forward, point, 12f, 60f, 2f));
        }

        [Test]
        public void HeightDoesNotAffectView()
        {
            Assert.IsTrue(EnemySenses.InView(Origin, Vector3.forward, Origin + new Vector3(0, 6, 5), 12f, 60f, 2f));
        }

        [Test]
        public void WallBlocksTheLine()
        {
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                wall.transform.position = Origin + new Vector3(0, 1, 4);
                wall.transform.localScale = new Vector3(4, 4, 0.5f);
                wall.layer = 0;
                Physics.SyncTransforms();
                var eye = Origin + Vector3.up;
                Assert.IsFalse(EnemySenses.ClearLine(eye, eye + new Vector3(0, 0, 8), 1));
                Assert.IsTrue(EnemySenses.ClearLine(eye, eye + new Vector3(8, 0, 0), 1));
                Assert.IsTrue(EnemySenses.ClearLine(eye, eye + new Vector3(0, 0, 3), 1));
            }
            finally { Object.DestroyImmediate(wall); }
        }

        [Test]
        public void TheLastKnownPositionIsRememberedThenLost()
        {
            var senses = new EnemySenses(3f);
            Assert.IsFalse(senses.Known(0));
            senses.Observe(1f, true, Origin);
            senses.Observe(2f, false, Origin + Vector3.right * 9);
            Assert.IsTrue(senses.Known(3.9f));
            Assert.AreEqual(Origin, senses.LastKnown, "Unseen updates do not move the memory");
            Assert.IsFalse(senses.Known(4.1f));
            senses.Observe(5f, true, Origin + Vector3.left);
            Assert.IsTrue(senses.Known(5.5f));
            senses.Reset();
            Assert.IsFalse(senses.Known(5.5f));
        }

        [Test]
        public void PathCornersAreFollowedInOrder()
        {
            var corners = new[] { Origin, Origin + new Vector3(0, 0, 0.2f), Origin + new Vector3(4, 0, 0), Origin + new Vector3(4, 0, 6) };
            var goal = Origin + new Vector3(4, 0, 6);
            Assert.AreEqual(corners[2], EnemyMover.PickCorner(corners, Origin, goal), "Skips corners already reached");
            // The mover re-plans from its own position, so a path always starts where the body is.
            var replanned = new[] { corners[2], corners[3] };
            Assert.AreEqual(corners[3], EnemyMover.PickCorner(replanned, corners[2], goal));
            Assert.AreEqual(goal, EnemyMover.PickCorner(new Vector3[0], Origin, goal), "No path falls back to the goal");
        }

        [Test]
        public void MoverSteersStraightWithoutNavigationData()
        {
            var actor = new GameObject("Mover");
            try
            {
                actor.transform.position = Origin + new Vector3(0, 50, 0);
                var body = actor.AddComponent<Rigidbody>();
                var mover = new EnemyMover(body, 720f);
                mover.MoveToward(body.position + new Vector3(10, 0, 0), 4f, 0f, 0.02f);
                Assert.AreEqual(4f, body.linearVelocity.x, 0.01f);
                Assert.AreEqual(0f, body.linearVelocity.z, 0.01f);
                mover.Stop();
                Assert.AreEqual(0f, body.linearVelocity.x, 0.001f);
            }
            finally { Object.DestroyImmediate(actor); }
        }
    }
}
