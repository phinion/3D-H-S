using Attack;
using Enemies;
using NUnit.Framework;
using UnityEngine;

namespace CombatAuthoring.Tests
{
    // 7F: windup, damage window and recovery are distinguishable and follow the attack data.
    public sealed class EnemyTelegraphTests
    {
        [TestCase(0.0f, AttackStage.Windup)]
        [TestCase(0.39f, AttackStage.Windup)]
        [TestCase(0.4f, AttackStage.Active)]
        [TestCase(0.6f, AttackStage.Active)]
        [TestCase(0.61f, AttackStage.Recovery)]
        [TestCase(1.0f, AttackStage.Recovery)]
        public void StageFollowsTheDamageWindow(float progress, AttackStage expected)
        {
            Assert.AreEqual(expected, EnemyAttackRunner.StageAt(new AttackWindow(0.4f, 0.6f), progress));
        }

        [Test]
        public void DisabledWindowNeverShowsDamage()
        {
            Assert.AreEqual(AttackStage.Windup, EnemyAttackRunner.StageAt(default, 0.5f));
        }

        [Test]
        public void EachPhaseHasItsOwnColour()
        {
            var windup = EnemyTelegraph.ColorFor(EnemyState.Attack, AttackStage.Windup);
            var active = EnemyTelegraph.ColorFor(EnemyState.Attack, AttackStage.Active);
            var recovery = EnemyTelegraph.ColorFor(EnemyState.Attack, AttackStage.Recovery);
            var idle = EnemyTelegraph.ColorFor(EnemyState.Pursue, AttackStage.None);
            CollectionAssert.AllItemsAreUnique(new[] { windup, active, recovery, idle });
            Assert.AreEqual(recovery, EnemyTelegraph.ColorFor(EnemyState.Recover, AttackStage.None));
        }

        [Test]
        public void StageTracksTheRunningSwing()
        {
            using var rig = new EnemyCombatTests.Rig();
            var seen = new System.Collections.Generic.List<AttackStage>();
            for (int i = 0; i < 80; i++)
            {
                rig.Run(0.02f);
                var stage = rig.Controller.Stage;
                if (seen.Count == 0 || seen[^1] != stage) seen.Add(stage);
            }
            CollectionAssert.AreEqual(new[] { AttackStage.None, AttackStage.Windup, AttackStage.Active, AttackStage.Recovery, AttackStage.None }, seen);
        }
    }
}
