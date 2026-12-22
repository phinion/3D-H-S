using Attack;
using NUnit.Framework;
using UnityEngine;

namespace CombatAuthoring.Tests
{
    // 8C: guard direction, cost, breaking and the attacks that bypass it.
    public sealed class GuardTests
    {
        static readonly Vector3 InFront = new Vector3(0, 0, 2);
        static readonly Vector3 Behind = new Vector3(0, 0, -2);

        static GuardSettings Settings() => new GuardSettings
        {
            arc = 140, parryWindow = 0.2f, capacity = 20, costPerDamage = 1, chipDamage = 0.1f, regenDelay = 1, regenPerSecond = 10
        };

        static GuardState Raised(GuardSettings settings, GuardMeter meter, float heldFor = 1f) =>
            new GuardState(true, heldFor, Vector3.zero, Vector3.forward, settings, meter);

        [Test]
        public void GuardDownMeansEveryHitLands()
        {
            var settings = Settings();
            Assert.AreEqual(HitOutcome.Hit,
                GuardResolver.Resolve(GuardState.None, DefenseBypass.None, InFront, 10));
        }

        [Test]
        public void HitsFromInFrontAreBlockedAndHitsFromBehindLand()
        {
            var settings = Settings();
            var guard = Raised(settings, new GuardMeter(settings));
            Assert.AreEqual(HitOutcome.Blocked, GuardResolver.Resolve(guard, DefenseBypass.None, InFront, 5));
            Assert.AreEqual(HitOutcome.Hit, GuardResolver.Resolve(guard, DefenseBypass.None, Behind, 5));
        }

        [Test]
        public void TheArcEdgeIsInclusiveAndHeightIsIgnored()
        {
            var settings = Settings();
            var guard = Raised(settings, new GuardMeter(settings));
            var edge = Quaternion.Euler(0, 70, 0) * Vector3.forward * 2;
            var past = Quaternion.Euler(0, 75, 0) * Vector3.forward * 2;
            Assert.IsTrue(GuardResolver.Covers(guard, edge));
            Assert.IsFalse(GuardResolver.Covers(guard, past));
            Assert.IsTrue(GuardResolver.Covers(guard, InFront + Vector3.up * 5), "A jumping attacker is still in front");
        }

        [Test]
        public void BlockingSpendsMeterInProportionToDamage()
        {
            var settings = Settings();
            var meter = new GuardMeter(settings);
            var guard = Raised(settings, meter);
            GuardResolver.Resolve(guard, DefenseBypass.None, InFront, 6);
            Assert.AreEqual(14f, meter.Current, 0.001f);
        }

        [Test]
        public void EmptyingTheMeterBreaksTheGuardAndRefillsIt()
        {
            var settings = Settings();
            var meter = new GuardMeter(settings);
            var guard = Raised(settings, meter);
            Assert.AreEqual(HitOutcome.Blocked, GuardResolver.Resolve(guard, DefenseBypass.None, InFront, 15));
            Assert.AreEqual(HitOutcome.GuardBroken, GuardResolver.Resolve(guard, DefenseBypass.None, InFront, 15));
            Assert.AreEqual(settings.capacity, meter.Current, "A broken guard starts over rather than staying broken");
        }

        [Test]
        public void MeterRefillsOnlyAfterTheDelay()
        {
            var settings = Settings();
            var meter = new GuardMeter(settings);
            meter.Absorb(10);
            meter.Tick(0.9f);
            Assert.AreEqual(10f, meter.Current, 0.001f, "Still inside the delay");
            meter.Tick(0.3f);
            Assert.Greater(meter.Current, 10f);
            meter.Tick(10f);
            Assert.AreEqual(settings.capacity, meter.Current, "Never over capacity");
        }

        [Test]
        public void RaisingGuardJustInTimeParriesWithoutSpendingMeter()
        {
            var settings = Settings();
            var meter = new GuardMeter(settings);
            Assert.AreEqual(HitOutcome.Parried,
                GuardResolver.Resolve(Raised(settings, meter, 0.05f), DefenseBypass.None, InFront, 10));
            Assert.AreEqual(settings.capacity, meter.Current);
            Assert.AreEqual(HitOutcome.Blocked,
                GuardResolver.Resolve(Raised(settings, meter, 0.25f), DefenseBypass.None, InFront, 10), "Too late to parry");
        }

        [Test]
        public void BypassFlagsChooseWhichDefencesAnAttackIgnores()
        {
            // Two blocks of 10 have to fit without emptying the meter, which would break the guard.
            var settings = Settings();
            settings.capacity = 40;
            var meter = new GuardMeter(settings);
            Assert.AreEqual(HitOutcome.Hit,
                GuardResolver.Resolve(Raised(settings, meter, 0.05f), DefenseBypass.Guard, InFront, 10), "Unblockable");
            Assert.AreEqual(HitOutcome.Blocked,
                GuardResolver.Resolve(Raised(settings, meter, 0.05f), DefenseBypass.Parry, InFront, 10), "Unparryable but blockable");
            Assert.AreEqual(HitOutcome.Blocked,
                GuardResolver.Resolve(Raised(settings, meter, 1f), DefenseBypass.Invulnerability, InFront, 10),
                "Ignoring dodge invulnerability says nothing about guard");
        }

        [Test]
        public void ChipDamageIsAShareOfTheHit() =>
            Assert.AreEqual(2, GuardResolver.Chip(Raised(Settings(), null), 20));

        // --- the character that owns the guard ---

        sealed class Guarding : MonoBehaviour, IDefender
        {
            public GuardState State;
            public DefenseState Defense => DefenseState.None;
            public GuardState Guard => State;
        }

        static HitData Swing(Transform attacker, int damage, int strength = 5) => new HitData
        {
            damage = damage, attacker = attacker, hitNormal = Vector3.back,
            reaction = new HitReaction { strength = strength, stun = 0.5f, knockback = 3 }
        };

        static (GameObject, CharacterHealth, Guarding) Defender(GuardState state)
        {
            var actor = new GameObject("Defender");
            actor.AddComponent<Rigidbody>().useGravity = false;
            var guarding = actor.AddComponent<Guarding>();
            guarding.State = state;
            return (actor, actor.AddComponent<CharacterHealth>(), guarding);
        }

        [Test]
        public void ABlockCostsChipDamageAndNeverStaggers()
        {
            // More than the hit costs, or the guard breaks instead of blocking.
            var settings = Settings();
            settings.capacity = 40;
            var meter = new GuardMeter(settings);
            var (actor, health, _) = Defender(Raised(settings, meter));
            var enemy = new GameObject("Attacker");
            try
            {
                enemy.transform.position = InFront;
                int hurts = 0;
                HitOutcome? seen = null;
                health.Hurt += _ => hurts++;
                health.Resolved += (outcome, _) => seen = outcome;
                health.Response(Swing(enemy.transform, 20));
                Assert.AreEqual(HitOutcome.Blocked, seen);
                Assert.AreEqual(0, hurts);
                Assert.AreEqual(2, health.Vitals.Taken);
                Assert.IsFalse(health.Disabled);
            }
            finally { Object.DestroyImmediate(actor); Object.DestroyImmediate(enemy); }
        }

        [Test]
        public void ABrokenGuardStaggersEvenAHitThatWasTooWeakToStaggerBefore()
        {
            var settings = Settings();
            var meter = new GuardMeter(settings);
            var (actor, health, _) = Defender(Raised(settings, meter));
            var enemy = new GameObject("Attacker");
            try
            {
                enemy.transform.position = InFront;
                int hurts = 0;
                health.Hurt += _ => hurts++;
                health.Response(Swing(enemy.transform, 30, strength: 0));
                Assert.AreEqual(1, hurts);
                Assert.IsTrue(health.Disabled);
            }
            finally { Object.DestroyImmediate(actor); Object.DestroyImmediate(enemy); }
        }

        [Test]
        public void AParryStaggersTheAttackerAndSparesTheDefender()
        {
            var settings = Settings();
            var meter = new GuardMeter(settings);
            var (actor, health, _) = Defender(Raised(settings, meter, 0.05f));
            var enemy = new GameObject("Attacker");
            try
            {
                enemy.AddComponent<Rigidbody>().useGravity = false;
                var attackerHealth = enemy.AddComponent<CharacterHealth>();
                enemy.transform.position = InFront;
                int defenderHurts = 0, attackerHurts = 0;
                health.Hurt += _ => defenderHurts++;
                attackerHealth.Hurt += _ => attackerHurts++;
                health.Response(Swing(enemy.transform, 20));
                Assert.AreEqual(0, defenderHurts);
                Assert.AreEqual(0, health.Vitals.Taken);
                Assert.AreEqual(1, attackerHurts);
                Assert.IsTrue(attackerHealth.Disabled);
                Assert.AreEqual(settings.parryDamage, attackerHealth.Vitals.Taken, "The riposte hurts like a heavy attack");
            }
            finally { Object.DestroyImmediate(actor); Object.DestroyImmediate(enemy); }
        }

        [Test]
        public void AHitFromBehindIgnoresGuardCompletely()
        {
            var settings = Settings();
            var meter = new GuardMeter(settings);
            var (actor, health, _) = Defender(Raised(settings, meter));
            var enemy = new GameObject("Attacker");
            try
            {
                enemy.transform.position = Behind;
                health.Response(Swing(enemy.transform, 20));
                Assert.AreEqual(20, health.Vitals.Taken);
                Assert.AreEqual(settings.capacity, meter.Current);
            }
            finally { Object.DestroyImmediate(actor); Object.DestroyImmediate(enemy); }
        }
    }
}
