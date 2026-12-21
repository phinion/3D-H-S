using Attack;
using Moves;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CombatAuthoring.Tests
{
    public sealed class CombatRuntimeTests
    {
        static AttackSO Move(string file) =>
            AssetDatabase.LoadAssetAtPath<AttackSO>("Assets/Scripts/Moves/Attacks/" + file + ".asset");

        [TestCase("UpperAttack", -1, false, true)]
        [TestCase("UpperAttack", 1, false, false)]
        [TestCase("G2Smash", 1, true, true)]
        [TestCase("G2Smash", 1, false, false)]
        [TestCase("G2Smash", -1, true, false)]
        public void Requirements(string file, int direction, bool airborne, bool expected)
        {
            var press = new AttackPress(AttackType.heavy, Vector2.up * direction, false, false, airborne);
            Assert.AreEqual(expected, Move(file).ExistsIn(press));
        }

        [Test]
        public void CrossingAWholeWindowStillSamplesOnce()
        {
            var window = new AttackWindow(0.3f, 0.4f);
            Assert.IsTrue(window.ShouldSample(0.2f, 0.5f));
            Assert.IsFalse(window.ShouldSample(0.5f, 0.6f));
            Assert.IsFalse(default(AttackWindow).ShouldSample(-1, 1));
        }

        [Test]
        public void BufferOpensBeforeCombo()
        {
            var timing = Move("Attack_Combo3_1").timing;
            Assert.IsTrue(timing.buffer.Contains(0.35f));
            Assert.IsFalse(timing.combo.Contains(0.35f));
            Assert.IsTrue(timing.combo.Contains(0.6f));
        }

        [Test]
        public void DoubleJumpRefreshesOneAirChain()
        {
            var air = new AirActionTracker();
            air.StartAirCombo();
            Assert.IsFalse(air.CanAirCombo);
            Assert.IsTrue(air.TryDoubleJump());
            air.TakeOff();
            Assert.IsTrue(air.CanAirCombo);
            Assert.IsFalse(air.TryDoubleJump());
            air.Land();
            Assert.IsTrue(air.CanDoubleJump);
        }

        [Test]
        public void SmashImpactBelongsToDive()
        {
            var move = Move("G2Smash");
            Assert.IsTrue(move.DiveTiming.damageOnImpact);
            Assert.AreEqual(HitboxKind.Sphere, move.DiveTiming.ImpactShapes[0].kind);
            Assert.AreNotSame(move.FinalTiming, move.DiveTiming);
        }
    }
}
