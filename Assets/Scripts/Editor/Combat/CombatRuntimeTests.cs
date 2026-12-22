using Attack;
using Moves;
using Enemies;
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

        [TestCase(0.85f, 0f)]
        [TestCase(2f, 0.8f)]
        [TestCase(10f, 2.26f)]
        public void LightDashStopsAtReachOrMaximumDistance(float gap, float expected)
        {
            var dash = (DashMotion)Move("DashAttack_Light").timing.motion;
            Assert.AreEqual(expected, DashMotion.TravelLimit(dash.distance, gap, 1.2f), 0.001f);
        }

        [TestCase(0f, 0.9f, true)]
        [TestCase(-0.85f, 1.2f, true)]
        [TestCase(0.85f, 1.2f, true)]
        [TestCase(0f, 2.8f, false)]
        [TestCase(0f, -1f, false)]
        public void LauncherCoverageOnNarrowTargets(float lateral, float forward, bool expected)
        {
            var source = new GameObject("Launcher");
            var target = new GameObject("Narrow target");
            try
            {
                source.transform.SetPositionAndRotation(new Vector3(500, 0, 500), Quaternion.Euler(0, 60, 0));
                var blade = source.AddComponent<Hitbox>();
                using var settings = new SerializedObject(blade);
                settings.FindProperty("layerMask").intValue = 1 << 7;
                settings.ApplyModifiedPropertiesWithoutUndo();
                blade.Phase = Move("UpperAttack").timing;
                target.layer = 7;
                target.transform.position = source.transform.TransformPoint(lateral, 1, forward);
                var capsule = target.AddComponent<CapsuleCollider>();
                capsule.radius = 0.25f;
                capsule.height = 2;
                capsule.isTrigger = true;
                var enemy = target.AddComponent<EnemyBody>();
                target.AddComponent<Hurtbox>().HurtResponder = enemy;
                Physics.SyncTransforms();

                blade.CheckHit(blade.Phase.hitboxes, source.transform);
                Assert.AreEqual(expected ? 15 : 0, enemy.DamageTaken);
            }
            finally
            {
                Object.DestroyImmediate(source);
                Object.DestroyImmediate(target);
            }
        }

        [Test]
        public void ThirdLightWaitsForTheForwardSwing()
        {
            var window = Move("Attack_Combo3_3").timing.damage;
            Assert.IsFalse(window.Contains(0.30f));
            Assert.IsTrue(window.Contains(0.33f));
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
        public void PhaseSettingsSurviveAssetReload()
        {
            foreach (var attack in AttackLibrary.Load())
            {
                using var data = new SerializedObject(attack);
                var phases = new AttackPhases(data);
                for (int i = 0; i < phases.Count; i++)
                    Assert.IsNotNull(phases[i].FindPropertyRelative("motion").managedReferenceValue, attack.name);
            }
            var upper = (LaunchMotion)Move("UpperAttack").timing.motion;
            Assert.AreEqual(4.5f, upper.height);
            Assert.AreNotSame(upper.Create(null), upper.Create(null));
            Assert.AreEqual(150f, ((RootMotion)Move("DashAttack_Heavy").timing.motion).forwardImpulse);
            Assert.IsInstanceOf<SuspendMotion>(Move("Jump_Attack_Combo_1").timing.motion);
            Assert.AreEqual(24f, ((DiveMotion)Move("G2Smash").DiveTiming.motion).speed);
            Assert.IsInstanceOf<StationaryMotion>(Move("G2Smash").FinalTiming.motion);
        }

        [Test]
        public void DamageAndHitStunAreIndependent()
        {
            var actor = new GameObject("Target");
            try
            {
                var dummy = actor.AddComponent<EnemyBody>();
                var hit = new HitData { damage = 5, reaction = new HitReaction { strength = 2, stun = 1 } };
                ((IHurtResponder)dummy).Response(hit);
                hit.reaction.strength = 1;
                hit.reaction.stun = 0;
                ((IHurtResponder)dummy).Response(hit);
                Assert.AreEqual(10, dummy.DamageTaken);
                Assert.IsTrue(dummy.Stunned);
                hit.hitNormal = new Vector3(1, 1, 0);
                Assert.AreEqual(Vector3.left, hit.DirectionFrom(Vector3.zero));
            }
            finally { Object.DestroyImmediate(actor); }
        }

        [Test]
        public void ANewReactionDuringPauseKeepsTheNewImpulse()
        {
            var actor = new GameObject("Hit target");
            try
            {
                var body = actor.AddComponent<Rigidbody>();
                var dummy = actor.AddComponent<EnemyBody>();
                using var data = new SerializedObject(dummy);
                data.FindProperty("rb").objectReferenceValue = body;
                data.ApplyModifiedPropertiesWithoutUndo();
                dummy.Pause(1);
                Assert.IsFalse(dummy.Stunned);
                var reaction = new HitReaction { knockback = 4, stun = 0 };
                ((IHurtResponder)dummy).Response(new HitData { hitNormal = Vector3.left, reaction = reaction });
                dummy.Pause(0.1f);
                actor.GetComponent<HitPause>().Resume();
                Assert.AreEqual(4, body.linearVelocity.x);
                Assert.IsFalse(dummy.Stunned);
            }
            finally { Object.DestroyImmediate(actor); }
        }

        [Test]
        public void AerialChainReleasesOnTimeoutAndSlam()
        {
            var target = new GameObject("Juggle");
            var attacker = new GameObject("Launcher");
            try
            {
                var body = target.AddComponent<Rigidbody>();
                var air = new EnemyAirMotion(body);
                air.Begin(attacker.transform, Move("UpperAttack").timing.reaction);
                Assert.IsTrue(air.Holding && !body.useGravity);
                air.Tick(2);
                Assert.IsTrue(body.useGravity && !air.Holding);
                air.Begin(attacker.transform, Move("Jump_Attack_Combo_1").timing.reaction);
                air.Begin(attacker.transform, Move("G2Smash").DiveTiming.reaction);
                Assert.IsTrue(air.Slamming && body.useGravity);
                Assert.Less(body.linearVelocity.y, 0);
                air.Release();
                Assert.IsFalse(air.Slamming);
            }
            finally
            {
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(attacker);
            }
        }

        [Test]
        public void LockSkipsOccludedTargetsAndCyclesVisibleEnemies()
        {
            var player = new GameObject("Player");
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var near = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var other = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                player.transform.position = new Vector3(500, 0, 500);
                near.transform.position = player.transform.position + Vector3.forward * 6;
                other.transform.position = near.transform.position + Vector3.right * 3;
                // Tall enough to cut every sight line. A target only partly hidden can still be locked.
                wall.transform.position = player.transform.position + Vector3.forward * 3;
                wall.transform.localScale = new Vector3(1, 6, 1);
                near.layer = other.layer = 9;
                var targeting = player.AddComponent<EnemyLockOn>();
                using var data = new SerializedObject(targeting);
                data.FindProperty("targetLayers").intValue = 1 << 9;
                data.ApplyModifiedPropertiesWithoutUndo();
                typeof(EnemyLockOn).GetField("cam", System.Reflection.BindingFlags.NonPublic |
                    System.Reflection.BindingFlags.Instance).SetValue(targeting, player.transform);
                Physics.SyncTransforms();
                targeting.TryTargetLock();
                // AreEqual compares transforms by their children, so any two childless ones would pass.
                Assert.AreSame(other.transform, targeting.currentTarget);
                wall.SetActive(false);
                targeting.Cycle(1);
                Assert.AreSame(near.transform, targeting.currentTarget);
                near.SetActive(false);
                Assert.IsFalse(targeting.enemyLocked);
            }
            finally
            {
                Object.DestroyImmediate(player);
                Object.DestroyImmediate(near);
                Object.DestroyImmediate(other);
                Object.DestroyImmediate(wall);
            }
        }

        [Test]
        public void OverlappingPausesRestoreTheOriginalBodyOnce()
        {
            var actor = new GameObject("Pause");
            try
            {
                var body = actor.AddComponent<Rigidbody>();
                body.constraints = RigidbodyConstraints.FreezeRotation;
                body.linearVelocity = Vector3.forward * 3;
                var pause = actor.AddComponent<HitPause>();
                pause.Begin(null, body, 0.03f);
                pause.Begin(null, body, 0.05f);
                Assert.AreEqual(RigidbodyConstraints.FreezeAll, body.constraints);
                pause.Resume();
                pause.Resume();
                Assert.AreEqual(RigidbodyConstraints.FreezeRotation, body.constraints);
                Assert.AreEqual(Vector3.forward * 3, body.linearVelocity);
            }
            finally { Object.DestroyImmediate(actor); }
        }

        [Test]
        public void ASecondColliderCannotDamageTheSameOwnerTwice()
        {
            var player = new GameObject("Player");
            var first = new GameObject("First");
            var second = new GameObject("Second");
            try
            {
                var move = Move("UpperAttack");
                var source = new AttackExecution(move, player.transform, 10);
                var hit = new HitData();
                foreach (var target in new[] { first, second })
                {
                    var box = target.AddComponent<Hurtbox>();
                    using var data = new SerializedObject(box);
                    data.FindProperty("owner").objectReferenceValue = target;
                    data.ApplyModifiedPropertiesWithoutUndo();
                    hit.hurtbox = box;
                    Assert.IsTrue(source.CheckHit(hit));
                    source.Response(hit);
                    Assert.IsFalse(source.CheckHit(hit));
                    Assert.IsTrue(new AttackExecution(move, player.transform, 10).CheckHit(hit));
                    Assert.IsFalse(new AttackExecution(move, target.transform, 10).CheckHit(hit));
                }
            }
            finally
            {
                Object.DestroyImmediate(player);
                Object.DestroyImmediate(first);
                Object.DestroyImmediate(second);
            }
        }

        [TestCase(HurtboxType.Player)]
        [TestCase(HurtboxType.Enemy)]
        public void AnAttackCanHitEitherTeamWithoutAPlayerController(HurtboxType team)
        {
            var actor = new GameObject("Attacker");
            var victim = new GameObject("Receiver");
            try
            {
                actor.transform.position = new Vector3(500, 100, 500);
                victim.transform.position = actor.transform.position + Vector3.forward;
                victim.layer = 7;
                victim.AddComponent<BoxCollider>().isTrigger = true;
                var receiver = victim.AddComponent<EnemyBody>();
                var hurt = victim.AddComponent<Hurtbox>();
                hurt.HurtResponder = receiver;
                using var target = new SerializedObject(hurt);
                target.FindProperty("owner").objectReferenceValue = victim;
                target.FindProperty("hurtboxType").intValue = (int)team;
                target.ApplyModifiedPropertiesWithoutUndo();

                var blade = actor.AddComponent<Hitbox>();
                using var data = new SerializedObject(blade);
                data.FindProperty("layerMask").intValue = 1 << 7;
                data.FindProperty("hurtboxMask").intValue = (int)team;
                data.ApplyModifiedPropertiesWithoutUndo();
                Physics.SyncTransforms();

                var move = Move("UpperAttack");
                var execution = new AttackExecution(move, actor.transform, 7);
                blade.HitResponder = execution;
                blade.Phase = move.timing;
                HitData contact = null;
                blade.Confirmed += hit => contact = hit;
                execution.Sample(move.timing, 0.2f, blade);
                execution.Sample(move.timing, 0.3f, blade);
                Assert.AreEqual(15, receiver.DamageTaken);
                Assert.AreSame(actor.transform, contact.attacker);
                Assert.AreSame(move.timing.reaction, contact.reaction);
            }
            finally
            {
                Object.DestroyImmediate(actor);
                Object.DestroyImmediate(victim);
            }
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
