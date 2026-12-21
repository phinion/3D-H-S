using Attack;
using NUnit.Framework;
using UnityEngine;

namespace CombatAuthoring.Tests
{
    // Characters react to hits through the same HitReactor the practice target uses.
    public sealed class CharacterHitReactionTests
    {
        static HitData Hit(int damage, int strength = 1, float knockback = 4, float stun = 0.5f) => new HitData
        {
            damage = damage, hitNormal = Vector3.left,
            reaction = new HitReaction { strength = strength, knockback = knockback, stun = stun }
        };

        [Test]
        public void StrongHitStaggersAndPushesTheCharacter()
        {
            var actor = new GameObject("Character");
            try
            {
                var body = actor.AddComponent<Rigidbody>();
                var health = actor.AddComponent<CharacterHealth>();
                int hurts = 0;
                bool movedBeforeEvent = false;
                health.Hurt += _ => { hurts++; movedBeforeEvent = body.linearVelocity != Vector3.zero; };
                health.Response(Hit(10));
                Assert.AreEqual(1, hurts);
                Assert.IsFalse(movedBeforeEvent, "Listeners cancel their own motion before the reaction moves the body");
                Assert.AreEqual(4f, body.linearVelocity.x, 0.001f);
                Assert.IsTrue(health.Disabled, "Stunned characters wait for the reaction to finish");
                Assert.AreEqual(10, health.Vitals.Taken);
            }
            finally { Object.DestroyImmediate(actor); }
        }

        [Test]
        public void EveryHitReportsItsOutcome()
        {
            var actor = new GameObject("Reporting character");
            try
            {
                actor.AddComponent<Rigidbody>();
                var health = actor.AddComponent<CharacterHealth>();
                HitOutcome? seen = null;
                health.Resolved += (outcome, _) => seen = outcome;
                health.Response(Hit(5));
                Assert.AreEqual(HitOutcome.Hit, seen);
            }
            finally { Object.DestroyImmediate(actor); }
        }

        [Test]
        public void ResistedHitCostsHealthWithoutStagger()
        {
            var actor = new GameObject("Heavy character");
            try
            {
                actor.AddComponent<Rigidbody>();
                var health = actor.AddComponent<CharacterHealth>();
                health.Configure(100, 2, 0);
                int hurts = 0;
                health.Hurt += _ => hurts++;
                health.Response(Hit(10, strength: 1));
                Assert.AreEqual(0, hurts);
                Assert.IsFalse(health.Disabled);
                Assert.AreEqual(10, health.Vitals.Taken);
            }
            finally { Object.DestroyImmediate(actor); }
        }

        [Test]
        public void CharactersCanBeHeldAndSlammedLikeAnyTarget()
        {
            var actor = new GameObject("Juggled character");
            var attacker = new GameObject("Attacker");
            try
            {
                var body = actor.AddComponent<Rigidbody>();
                var health = actor.AddComponent<CharacterHealth>();
                ICombatTarget target = health;
                var hold = new HitData
                {
                    attacker = attacker.transform,
                    reaction = new HitReaction { air = AirResponse.Hold, holdSeconds = 1, stun = 0 }
                };
                health.Response(hold);
                Assert.IsTrue(target.Juggled);
                Assert.IsFalse(body.useGravity);
                health.ResetHealth();
                Assert.IsFalse(target.Juggled);
                Assert.IsTrue(body.useGravity, "Letting go returns the body to normal gravity");
            }
            finally
            {
                Object.DestroyImmediate(actor);
                Object.DestroyImmediate(attacker);
            }
        }

        [Test]
        public void DefeatingHitRaisesDefeatedNotHurt()
        {
            var actor = new GameObject("Defeated character");
            try
            {
                var health = actor.AddComponent<CharacterHealth>();
                health.Configure(20, 0, 0);
                int hurts = 0, defeats = 0;
                health.Hurt += _ => hurts++;
                health.Defeated += () => defeats++;
                health.Response(Hit(25));
                Assert.AreEqual(0, hurts);
                Assert.AreEqual(1, defeats);
            }
            finally { Object.DestroyImmediate(actor); }
        }
    }
}
