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
        public void LightHitsUseSmallClipsAndHeavyFrontHitsUseBigOnes()
        {
            Assert.AreEqual("Hurt Front Small A", HurtAnimations.Pick(HitSide.Front, new HitReaction { stun = 0.16f }, 0));
            Assert.AreEqual("Hurt Front Small C", HurtAnimations.Pick(HitSide.Front, new HitReaction { stun = 0.16f }, 2));
            Assert.AreEqual("Hurt Front Big B", HurtAnimations.Pick(HitSide.Front, new HitReaction { stun = 0.8f }, 1));
            Assert.AreEqual("Hurt Back Small A", HurtAnimations.Pick(HitSide.Back, new HitReaction { stun = 0.8f }, 2), "Only the front has big clips");
        }

        [Test]
        public void VariantsRotateAndNeverGoOutOfRange()
        {
            for (int i = -5; i < 20; i++)
            {
                var name = HurtAnimations.Pick(HitSide.Left, new HitReaction(), i);
                Assert.That(name, Is.EqualTo("Hurt Left Small A").Or.EqualTo("Hurt Left Small B"));
            }
        }

        [Test]
        public void AirHitsOverrideDirection()
        {
            Assert.AreEqual("Hurt Air", HurtAnimations.Pick(HitSide.Back, new HitReaction { air = AirResponse.Hold }, 0));
            Assert.AreEqual("Hurt Slam", HurtAnimations.Pick(HitSide.Front, new HitReaction { air = AirResponse.Slam }, 0));
        }

        [Test]
        public void MissingReactionFallsBackToASmallFrontClip() =>
            Assert.AreEqual("Hurt Front Small A", HurtAnimations.Pick(HitSide.Front, null, 0));
    }
}
