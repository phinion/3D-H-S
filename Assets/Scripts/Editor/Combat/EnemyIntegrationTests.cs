using System.Collections.Generic;
using Attack;
using Enemies;
using NUnit.Framework;
using UnityEngine;

namespace CombatAuthoring.Tests
{
    // The controller against real colliders. The pieces are tested alone elsewhere; these guard how they meet.
    public sealed class EnemyIntegrationTests
    {
        // The playable player has a solid body on the Default layer next to its trigger hurtbox.
        static void GiveSolidBody(GameObject player)
        {
            var body = new GameObject("Solid body");
            body.transform.SetParent(player.transform, false);
            var capsule = body.AddComponent<CapsuleCollider>();
            capsule.height = 2;
            capsule.radius = 0.4f;
            capsule.center = Vector3.up;
            Physics.SyncTransforms();
        }

        [Test]
        public void PlayersOwnSolidBodyDoesNotHideThem()
        {
            using var rig = new EnemyCombatTests.Rig(playerDistance: 6f);
            GiveSolidBody(rig.Player);
            var states = new List<EnemyState>();
            rig.Run(0.3f, states);
            Assert.Contains(EnemyState.Pursue, states, "The enemy must notice a player standing in the open");
        }

        [Test]
        public void SolidCoverBlocksSight()
        {
            using var rig = new EnemyCombatTests.Rig(playerDistance: 8f);
            GiveSolidBody(rig.Player);
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                wall.transform.position = rig.Enemy.transform.position + new Vector3(0, 1.5f, 4f);
                wall.transform.localScale = new Vector3(8, 3, 0.5f);
                Physics.SyncTransforms();
                var states = new List<EnemyState>();
                rig.Run(0.5f, states);
                CollectionAssert.AreEqual(new[] { EnemyState.Idle }, states, "A wall in between means the enemy never learns of the player");
            }
            finally { Object.DestroyImmediate(wall); }
        }

        [Test]
        public void PlayersAndEnemiesShareTheDamageableContract()
        {
            using var rig = new EnemyCombatTests.Rig();
            IDamageable player = rig.Health;
            IDamageable enemy = rig.Dummy;
            Assert.IsNotNull(player.Vitals);
            Assert.IsNotNull(enemy.Vitals);
        }

        [Test]
        public void RunnerCanFollowAnAnimationInsteadOfItsClock()
        {
            using var rig = new EnemyCombatTests.Rig();
            var runner = new EnemyAttackRunner(rig.Hitbox, rig.Enemy.transform);
            float animationTime = 0.1f;
            runner.ProgressSource = () => animationTime;
            runner.Begin(rig.Attack, 10, 99f, 1f);
            runner.Tick(5f);
            Assert.AreEqual(AttackStage.Windup, runner.Stage, "The clock is ignored once an animation drives progress");
            animationTime = 0.5f;
            Assert.AreEqual(AttackStage.Active, runner.Stage);
            animationTime = 0.9f;
            Assert.AreEqual(AttackStage.Recovery, runner.Stage);
            animationTime = 1f;
            runner.Tick(0);
            Assert.IsFalse(runner.Running, "Finishing the animation finishes the swing");
        }
    }
}
