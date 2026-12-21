using Attack;
using Enemies;
using NUnit.Framework;
using UnityEngine;

namespace CombatAuthoring.Tests
{
    // 7B: shared health, defeat and reset.
    public sealed class HealthTests
    {
        static HitData Hit(int damage) => new HitData { damage = damage, reaction = new HitReaction { stun = 0, knockback = 0 } };

        [Test]
        public void LimitedVitalsDefeatOnceAndReset()
        {
            var vitals = new Vitals(20);
            Assert.IsFalse(vitals.Take(10));
            Assert.AreEqual(0.5f, vitals.Fraction, 0.001f);
            Assert.IsTrue(vitals.Take(15), "The killing blow reports defeat");
            Assert.IsFalse(vitals.Take(5), "Damage after defeat is ignored");
            Assert.AreEqual(25, vitals.Taken);
            vitals.Reset();
            Assert.IsFalse(vitals.Defeated);
            Assert.AreEqual(20, vitals.Remaining);
        }

        [Test]
        public void PracticeDummyIsNeverDefeated()
        {
            var actor = new GameObject("Practice");
            try
            {
                var dummy = actor.AddComponent<EnemyBody>();
                bool defeated = false;
                dummy.Defeated += () => defeated = true;
                ((IHurtResponder)dummy).Response(Hit(100000));
                Assert.IsFalse(defeated);
                Assert.IsTrue(((IHurtResponder)dummy).CheckHit(Hit(1)));
                Assert.IsTrue(actor.activeSelf);
                Assert.AreEqual(100000, dummy.DamageTaken);
            }
            finally { Object.DestroyImmediate(actor); }
        }

        [Test]
        public void LimitedTargetDefeatsRejectsFurtherHitsAndResets()
        {
            var actor = new GameObject("Enemy");
            try
            {
                var dummy = actor.AddComponent<EnemyBody>();
                using (var data = new UnityEditor.SerializedObject(dummy))
                {
                    data.FindProperty("health").intValue = 30;
                    data.ApplyModifiedPropertiesWithoutUndo();
                }
                int defeats = 0;
                dummy.Defeated += () => defeats++;
                ((IHurtResponder)dummy).Response(Hit(20));
                Assert.IsTrue(actor.activeSelf);
                ((IHurtResponder)dummy).Response(Hit(20));
                Assert.AreEqual(1, defeats);
                Assert.IsFalse(actor.activeSelf, "Defeated targets switch off so lock-on releases them");
                Assert.IsFalse(((IHurtResponder)dummy).CheckHit(Hit(1)));

                dummy.ResetTarget();
                Assert.IsTrue(actor.activeSelf);
                Assert.IsFalse(dummy.IsDefeated);
                Assert.AreEqual(0, dummy.DamageTaken);
                Assert.IsTrue(((IHurtResponder)dummy).CheckHit(Hit(1)));
                Assert.IsFalse(dummy.Stunned);
            }
            finally { Object.DestroyImmediate(actor); }
        }

        [Test]
        public void PlayerHealthDefeatsAndIgnoresActionState()
        {
            var actor = new GameObject("Player");
            try
            {
                var health = actor.AddComponent<CharacterHealth>();
                int defeats = 0;
                health.Defeated += () => defeats++;
                // Nothing about a dodge or attack reaches the responder, so a hit always counts.
                Assert.IsTrue(health.CheckHit(Hit(1)));
                health.Response(Hit(60));
                Assert.IsTrue(health.CheckHit(Hit(1)));
                health.Response(Hit(60));
                Assert.AreEqual(1, defeats);
                Assert.IsFalse(health.CheckHit(Hit(1)));
                health.ResetHealth();
                Assert.IsTrue(health.CheckHit(Hit(1)));
                Assert.AreEqual(100, health.Vitals.Remaining);
            }
            finally { Object.DestroyImmediate(actor); }
        }
    }
}
