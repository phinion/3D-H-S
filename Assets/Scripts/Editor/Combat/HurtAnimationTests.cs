using Attack;
using Enemies;
using NUnit.Framework;
using UnityEngine;

namespace CombatAuthoring.Tests
{
    // The hurt clip follows where the hit came from and how hard it was.
    public sealed class HurtAnimationTests
    {
        [TestCase(0f, HitSide.Front)]
        [TestCase(40f, HitSide.Front)]
        [TestCase(90f, HitSide.Right)]
        [TestCase(-90f, HitSide.Left)]
        [TestCase(180f, HitSide.Back)]
        [TestCase(-150f, HitSide.Back)]
        public void SideFollowsTheAttackersBearing(float degrees, HitSide expected) =>
            Assert.AreEqual(expected, HurtAnimations.SideOf(Vector3.forward, Quaternion.Euler(0, degrees, 0) * Vector3.forward * 2));

        [Test]
        public void HeightIsIgnoredWhenFindingTheSide() =>
            Assert.AreEqual(HitSide.Front, HurtAnimations.SideOf(Vector3.forward, new Vector3(0, 5, 2)));

        [Test]
        public void StandingOnTheAttackerCountsAsFront() =>
            Assert.AreEqual(HitSide.Front, HurtAnimations.SideOf(Vector3.forward, Vector3.zero));

        [Test]
        public void ADirectionAndWeightFeedTheBlendTree()
        {
            var light = HurtAnimations.Pick(HitSide.Left, new HitReaction { stun = 0.16f }, 0);
            Assert.AreEqual("Ground", light.State);
            Assert.AreEqual(-1f, light.X);
            Assert.AreEqual(0f, light.Y);
            Assert.AreEqual(0f, light.Big);

            var heavy = HurtAnimations.Pick(HitSide.Front, new HitReaction { stun = 0.8f }, 0);
            Assert.AreEqual(0f, heavy.X);
            Assert.AreEqual(1f, heavy.Y);
            Assert.AreEqual(1f, heavy.Big);

            Assert.AreEqual(-1f, HurtAnimations.Pick(HitSide.Back, null, 0).Y);
            Assert.AreEqual(1f, HurtAnimations.Pick(HitSide.Right, null, 0).X);
        }

        [Test]
        public void VariantAlternatesBetweenTwoTakes()
        {
            for (int i = -5; i < 20; i++)
                Assert.That(HurtAnimations.Pick(HitSide.Left, new HitReaction(), i).Variant, Is.EqualTo(0f).Or.EqualTo(1f));
            Assert.AreNotEqual(HurtAnimations.Pick(HitSide.Front, null, 0).Variant, HurtAnimations.Pick(HitSide.Front, null, 1).Variant);
        }

        [Test]
        public void AirHitsOverrideDirection()
        {
            Assert.AreEqual("Air", HurtAnimations.Pick(HitSide.Back, new HitReaction { air = AirResponse.Hold }, 0).State);
            Assert.AreEqual("Slam Fall", HurtAnimations.Pick(HitSide.Front, new HitReaction { air = AirResponse.Slam }, 0).State);
        }

        [Test]
        public void ALauncherTossesTheBodyUp()
        {
            var plan = HurtAnimations.Pick(HitSide.Front, new HitReaction { air = AirResponse.Lift, knockdown = Knockdown.Big }, 0);
            Assert.AreEqual("Launch", plan.State);
            Assert.AreEqual(HurtMotion.Airborne, plan.Motion);
        }

        [TestCase(Knockdown.Fall, HitSide.Front, "Front Fall", false)]
        [TestCase(Knockdown.Fall, HitSide.Back, "Back Fall", true)]
        [TestCase(Knockdown.Big, HitSide.Left, "Front Big", false)]
        [TestCase(Knockdown.Big, HitSide.Back, "Back Big", true)]
        [TestCase(Knockdown.Smash, HitSide.Right, "Front Smash", false)]
        [TestCase(Knockdown.Smash, HitSide.Back, "Back Smash", true)]
        [TestCase(Knockdown.Spear, HitSide.Front, "Spear", true)]
        [TestCase(Knockdown.Spear, HitSide.Back, "Back Fall", true)]
        public void KnockdownsFollowTheKindAndTheSide(Knockdown kind, HitSide side, string state, bool faceDown)
        {
            var plan = HurtAnimations.Pick(side, new HitReaction { knockdown = kind }, 0);
            Assert.AreEqual(state, plan.State);
            Assert.AreEqual(HurtMotion.Knockdown, plan.Motion);
            Assert.AreEqual(faceDown, plan.FaceDown);
            Assert.IsFalse(plan.InPlace);
            Assert.IsTrue(HurtAnimations.Pick(side, new HitReaction { knockdown = kind, knockback = 0 }, 0).InPlace);
        }

        [Test]
        public void TheHeldDirectionPicksTheGetUp()
        {
            Assert.AreEqual(0, HurtAnimations.GetUpRoll(Vector3.right, Vector3.zero));
            Assert.AreEqual(1, HurtAnimations.GetUpRoll(Vector3.right, Vector3.right));
            Assert.AreEqual(-1, HurtAnimations.GetUpRoll(Vector3.right, Vector3.left));
        }

        [Test]
        public void MissingReactionFallsBackToALightFrontHit()
        {
            var plan = HurtAnimations.Pick(HitSide.Front, null, 0);
            Assert.AreEqual("Ground", plan.State);
            Assert.AreEqual(0f, plan.Big);
        }
    }
}
