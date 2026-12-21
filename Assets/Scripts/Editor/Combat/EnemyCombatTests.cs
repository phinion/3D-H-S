using System.Collections.Generic;
using Attack;
using Enemies;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CombatAuthoring.Tests
{
    // 7E: an enemy swing through the shared execution and hit pipeline, driven with explicit time.
    public sealed class EnemyCombatTests
    {
        static readonly Vector3 Origin = new Vector3(700, 0, 700);
        const float Dt = 0.02f;

        // Disposable arena: one enemy facing +Z and one player hurtbox in front of it.
        public sealed class Rig : System.IDisposable
        {
            public GameObject Enemy, Player;
            public EnemyController Controller;
            public EnemyBody Dummy;
            public CharacterHealth Health;
            public Hitbox Hitbox;
            public EnemyProfile Profile;
            public AttackSO Attack;
            public float Time;

            public static AttackSO MakeAttack()
            {
                var attack = ScriptableObject.CreateInstance<AttackSO>();
                attack.timing = new AttackTiming
                {
                    damage = new AttackWindow(0.4f, 0.6f),
                    reaction = new HitReaction { damage = 0, knockback = 2, stun = 0.2f, strength = 1 },
                    hitboxes = new[]
                    {
                        new HitboxShape
                        {
                            kind = HitboxKind.Box, anchor = HitboxAnchor.Owner,
                            offset = new Vector3(0, 1, 0.8f), size = new Vector3(1.2f, 1.6f, 1.6f)
                        }
                    }
                };
                return attack;
            }

            public static EnemyProfile MakeProfile(AttackSO attack, float reach = 1.6f, int resistance = 0, int health = 60)
            {
                var profile = ScriptableObject.CreateInstance<EnemyProfile>();
                profile.attack = attack;
                profile.reach = reach;
                profile.resistance = resistance;
                profile.maxHealth = health;
                profile.attackSeconds = 1.4f;
                profile.recoverSeconds = 0.8f;
                profile.damage = 10;
                return profile;
            }

            static void Set(Object owner, string field, System.Action<SerializedProperty> assign)
            {
                using var data = new SerializedObject(owner);
                assign(data.FindProperty(field));
                data.ApplyModifiedPropertiesWithoutUndo();
            }

            public Rig(float playerDistance = 1.2f, EnemyProfile profile = null)
            {
                Attack = MakeAttack();
                Profile = profile ? profile : MakeProfile(Attack);
                Player = new GameObject("Rig player") { layer = 7 };
                Player.transform.position = Origin + Vector3.forward * playerDistance;
                var capsule = Player.AddComponent<CapsuleCollider>();
                capsule.isTrigger = true;
                capsule.height = 2;
                capsule.center = Vector3.up;
                Health = Player.AddComponent<CharacterHealth>();
                var hurtbox = Player.AddComponent<Hurtbox>();
                Set(hurtbox, "hurtboxType", p => p.intValue = (int)HurtboxType.Player);
                Set(hurtbox, "owner", p => p.objectReferenceValue = Player);
                hurtbox.HurtResponder = Health;

                Enemy = new GameObject("Rig enemy");
                Enemy.transform.position = Origin;
                Enemy.AddComponent<Rigidbody>();
                Dummy = Enemy.AddComponent<EnemyBody>();
                var blade = new GameObject("Hitbox");
                blade.transform.SetParent(Enemy.transform, false);
                Hitbox = blade.AddComponent<Hitbox>();
                Set(Hitbox, "layerMask", p => p.intValue = 1 << 7);
                Set(Hitbox, "hurtboxMask", p => p.intValue = (int)HurtboxMask.Player);
                Controller = Enemy.AddComponent<EnemyController>();
                Set(Controller, "profile", p => p.objectReferenceValue = Profile);
                Set(Controller, "hitbox", p => p.objectReferenceValue = Hitbox);
                Set(Controller, "target", p => p.objectReferenceValue = Player.transform);
                Set(Controller, "targetHealth", p => p.objectReferenceValue = Health);
                Physics.SyncTransforms();
            }

            public void Run(float seconds, List<EnemyState> states = null)
            {
                int steps = Mathf.RoundToInt(seconds / Dt);
                for (int i = 0; i < steps; i++)
                {
                    Time += Dt;
                    Controller.Step(Time, Dt);
                    if (states != null && (states.Count == 0 || states[^1] != Controller.State)) states.Add(Controller.State);
                }
            }

            public void Dispose()
            {
                Object.DestroyImmediate(Enemy);
                Object.DestroyImmediate(Player);
                Object.DestroyImmediate(Profile);
                Object.DestroyImmediate(Attack);
            }
        }

        static HitData Light(int damage = 0) =>
            new HitData { damage = damage, reaction = new HitReaction { stun = 0, knockback = 0, strength = 1 } };

        [Test]
        public void EnemyPursuesTelegraphsHitsOnceAndRecovers()
        {
            using var rig = new Rig();
            var states = new List<EnemyState>();
            rig.Run(0.48f, states);
            Assert.AreEqual(0, rig.Health.Vitals.Taken, "No damage during windup");
            Assert.AreEqual(AttackStage.Windup, rig.Controller.Stage);
            rig.Run(1.0f, states);
            Assert.AreEqual(10, rig.Health.Vitals.Taken, "One swing hits the same target once across many samples");
            CollectionAssert.AreEqual(new[] { EnemyState.Pursue, EnemyState.Attack, EnemyState.Recover }, states);
            Assert.IsNull(rig.Hitbox.Phase, "The finished swing leaves the hitbox disarmed");
            Assert.IsNull(rig.Hitbox.HitResponder);
        }

        [Test]
        public void NextSwingCanHitAgain()
        {
            using var rig = new Rig();
            rig.Run(3.5f);
            Assert.AreEqual(20, rig.Health.Vitals.Taken);
        }

        [Test]
        public void HitDuringWindupCancelsTheSwing()
        {
            using var rig = new Rig();
            rig.Run(0.3f);
            Assert.AreEqual(EnemyState.Attack, rig.Controller.State);
            ((IHurtResponder)rig.Dummy).Response(Light());
            Assert.AreEqual(EnemyState.Hurt, rig.Controller.State);
            Assert.IsNull(rig.Hitbox.Phase);
            Assert.IsNull(rig.Hitbox.HitResponder);
            rig.Run(0.5f);
            Assert.AreEqual(0, rig.Health.Vitals.Taken, "The interrupted swing never reaches its damage window");
        }

        [Test]
        public void HitDuringDamageWindowStopsFurtherDamage()
        {
            using var rig = new Rig();
            for (int i = 0; i < 100 && rig.Health.Vitals.Taken == 0; i++) rig.Run(Dt);
            Assert.AreEqual(10, rig.Health.Vitals.Taken);
            ((IHurtResponder)rig.Dummy).Response(Light());
            rig.Run(0.5f);
            Assert.AreEqual(10, rig.Health.Vitals.Taken);
        }

        [Test]
        public void ResistedHitDoesNotInterrupt()
        {
            var attack = Rig.MakeAttack();
            using var rig = new Rig(profile: Rig.MakeProfile(attack, resistance: 2));
            rig.Run(0.3f);
            ((IHurtResponder)rig.Dummy).Response(Light(5));
            Assert.AreEqual(EnemyState.Attack, rig.Controller.State, "Strength 1 is below resistance 2");
            Assert.AreEqual(5, rig.Dummy.DamageTaken, "Damage still lands");
            Object.DestroyImmediate(attack);
        }

        [Test]
        public void OutOfReachNeverAttacks()
        {
            using var rig = new Rig(playerDistance: 5f);
            var states = new List<EnemyState>();
            rig.Run(0.2f, states);
            Assert.IsTrue(states.Contains(EnemyState.Pursue));
            Assert.IsFalse(states.Contains(EnemyState.Attack));
            Assert.Greater(rig.Enemy.GetComponent<Rigidbody>().linearVelocity.z, 0, "Moves toward the player");
        }

        [Test]
        public void DefeatedPlayerEndsTheFightWithoutDamage()
        {
            using var rig = new Rig();
            rig.Run(0.3f);
            rig.Health.Response(new HitData { damage = 500 });
            rig.Run(3f);
            Assert.AreEqual(EnemyState.Idle, rig.Controller.State);
            Assert.AreEqual(500, rig.Health.Vitals.Taken, "Dead players take nothing further");
            Assert.IsNull(rig.Hitbox.Phase);
        }

        [Test]
        public void DefeatedEnemyCancelsAndStaysDefeated()
        {
            using var rig = new Rig(profile: Rig.MakeProfile(Rig.MakeAttack(), health: 20));
            rig.Run(0.3f);
            ((IHurtResponder)rig.Dummy).Response(Light(25));
            Assert.AreEqual(EnemyState.Defeat, rig.Controller.State);
            Assert.IsNull(rig.Hitbox.Phase);
            Object.DestroyImmediate(rig.Profile.attack);
        }

        [Test]
        public void EnemyRunsWithoutAPlayerManager()
        {
            // Rig contains no CharacterManager, motion drivers or CombatFeedback. The swing still resolves.
            using var rig = new Rig();
            Assert.IsNull(rig.Enemy.GetComponentInChildren<CharacterManager>());
            rig.Run(2f);
            Assert.AreEqual(10, rig.Health.Vitals.Taken);
        }

        [Test]
        public void ReachScalesShapesWithoutChangingTheAsset()
        {
            var attack = Rig.MakeAttack();
            var original = attack.timing.hitboxes[0];
            var scaled = EnemyAttackRunner.ScaleReach(original, 1.5f);
            Assert.AreEqual(original.offset.z * 1.5f, scaled.offset.z, 0.0001f);
            Assert.AreEqual(original.size.z * 1.5f, scaled.size.z, 0.0001f);
            Assert.AreEqual(0.8f, attack.timing.hitboxes[0].offset.z, "Source shape is a copy");
            Object.DestroyImmediate(attack);
        }
    }
}
