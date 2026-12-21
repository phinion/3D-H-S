using Attack;
using Enemies;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CombatAuthoring.Tests
{
    // 7G: variation comes from data only, plus validation of the authored demo assets.
    public sealed class EnemyVariantTests
    {
        static EnemyProfile Brute(AttackSO attack) =>
            EnemyCombatTests.Rig.MakeProfile(attack, reach: 2.4f, resistance: 2, health: 140);

        [Test]
        public void LongReachVariantHitsWhereTheBaselineWaits()
        {
            var attack = EnemyCombatTests.Rig.MakeAttack();
            using (var baseline = new EnemyCombatTests.Rig(playerDistance: 2.1f))
            {
                baseline.Run(1.5f);
                Assert.AreEqual(0, baseline.Health.Vitals.Taken, "Reach 1.6 never swings at 2.1 m");
                Assert.AreNotEqual(EnemyState.Attack, baseline.Controller.State);
            }
            using (var brute = new EnemyCombatTests.Rig(playerDistance: 2.1f, profile: Brute(attack)))
            {
                brute.Run(2.0f);
                Assert.AreEqual(10, brute.Health.Vitals.Taken, "Reach 2.4 swings, and its scaled shape connects");
            }
            Object.DestroyImmediate(attack);
        }

        [Test]
        public void SpeedComesFromTheProfile()
        {
            var attack = EnemyCombatTests.Rig.MakeAttack();
            var slow = Brute(attack);
            slow.moveSpeed = 2f;
            using (var fast = new EnemyCombatTests.Rig(playerDistance: 6f))
            {
                fast.Run(0.1f);
                Assert.AreEqual(fast.Profile.moveSpeed, fast.Enemy.GetComponent<Rigidbody>().linearVelocity.z, 0.01f);
            }
            using (var rig = new EnemyCombatTests.Rig(playerDistance: 6f, profile: slow))
            {
                rig.Run(0.1f);
                Assert.AreEqual(2f, rig.Enemy.GetComponent<Rigidbody>().linearVelocity.z, 0.01f);
            }
            Object.DestroyImmediate(attack);
        }

        [Test]
        public void ResistanceDecidesWhichVariantFlinches()
        {
            var attack = EnemyCombatTests.Rig.MakeAttack();
            var light = new HitData { damage = 3, reaction = new HitReaction { stun = 0, knockback = 0, strength = 1 } };
            using (var baseline = new EnemyCombatTests.Rig())
            {
                baseline.Run(0.3f);
                ((IHurtResponder)baseline.Dummy).Response(light);
                Assert.AreEqual(EnemyState.Hurt, baseline.Controller.State);
            }
            using (var brute = new EnemyCombatTests.Rig(profile: Brute(attack)))
            {
                brute.Run(0.3f);
                ((IHurtResponder)brute.Dummy).Response(light);
                Assert.AreEqual(EnemyState.Attack, brute.Controller.State);
                Assert.AreEqual(3, brute.Dummy.DamageTaken);
                Assert.AreEqual(140, brute.Dummy.Vitals.Max);
            }
            Object.DestroyImmediate(attack);
        }

        [Test]
        public void RunningAVariantLeavesTheSharedAttackUntouched()
        {
            var attack = EnemyCombatTests.Rig.MakeAttack();
            var before = attack.timing.hitboxes[0];
            using (var brute = new EnemyCombatTests.Rig(playerDistance: 2.1f, profile: Brute(attack)))
                brute.Run(2.0f);
            var after = attack.timing.hitboxes[0];
            Assert.AreEqual(before.offset, after.offset);
            Assert.AreEqual(before.size, after.size);
            Object.DestroyImmediate(attack);
        }

        [Test]
        public void AuthoredAttackAndProfilesAreValid()
        {
            var (grunt, brute) = EnemyArenaSetup.EnsureProfiles();
            var attack = grunt.attack;
            Assert.IsNotNull(attack);
            Assert.AreSame(attack, brute.attack, "Both variants share one authored attack");
            Assert.IsInstanceOf<StationaryMotion>(attack.timing.motion, "Enemy attacks never use player motion drivers");
            Assert.IsNotEmpty(attack.timing.hitboxes);
            float tip = 0;
            foreach (var shape in attack.timing.hitboxes)
            {
                Assert.AreNotEqual(HitboxKind.WeaponCollider, shape.kind, "The enemy hitbox has no blade collider");
                tip = Mathf.Max(tip, shape.offset.z + shape.size.z * 0.5f);
            }
            Assert.AreEqual(EnemyAttackRunner.AuthoredReach, tip, 0.001f);
            foreach (var profile in new[] { grunt, brute })
            {
                Assert.Greater(profile.maxHealth, 0, "Zero health would make an enemy immortal");
                Assert.GreaterOrEqual(profile.attackSeconds * attack.timing.damage.start, 0.4f,
                    "Windup must leave time to react");
            }
            Assert.AreNotEqual(grunt.reach, brute.reach);
            Assert.AreNotEqual(grunt.moveSpeed, brute.moveSpeed);
            Assert.AreNotEqual(grunt.resistance, brute.resistance);
        }

        [Test]
        public void PlayerPrefabCanBeHit()
        {
            EnemyArenaSetup.EquipPlayerPrefab();
            var root = PrefabUtility.LoadPrefabContents(EnemyArenaSetup.PlayerPrefab);
            try
            {
                Assert.IsNotNull(root.GetComponent<PlayerHealth>());
                var hurtbox = root.GetComponentInChildren<Hurtbox>(true);
                Assert.IsNotNull(hurtbox);
                Assert.AreEqual(HurtboxType.Player, hurtbox.Type);
                Assert.AreEqual(root, hurtbox.Owner, "A hurtbox without an owner silently rejects every hit");
                Assert.AreEqual(LayerMask.NameToLayer("Hurtbox"), hurtbox.gameObject.layer);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        [Test]
        public void BuiltEnemyIsWiredToHitThePlayer()
        {
            var (grunt, _) = EnemyArenaSetup.EnsureProfiles();
            var enemy = EnemyArenaSetup.BuildEnemy("Test enemy", grunt, new Vector3(800, 0, 800), null, null);
            try
            {
                Assert.IsTrue(enemy.TryGetComponent<ICombatTarget>(out _), "Hit response lives on the rigidbody root");
                Assert.IsNotNull(enemy.GetComponent<Rigidbody>());
                var hurtbox = enemy.GetComponentInChildren<Hurtbox>();
                Assert.AreEqual(enemy, hurtbox.Owner);
                Assert.AreEqual(HurtboxType.Enemy, hurtbox.Type);
                var hitbox = enemy.GetComponentInChildren<Hitbox>();
                using var data = new SerializedObject(hitbox);
                Assert.AreEqual((int)HurtboxMask.Player, data.FindProperty("hurtboxMask").intValue);
                Assert.AreNotEqual(0, data.FindProperty("layerMask").intValue & LayerMask.GetMask("Hurtbox"));
            }
            finally { Object.DestroyImmediate(enemy); }
        }
    }
}
