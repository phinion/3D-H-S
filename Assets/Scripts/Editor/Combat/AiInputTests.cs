using Attack;
using Enemies;
using Moves;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CombatAuthoring.Tests
{
    // The AI asks for things through ICharacterInput. These check what it asks for, with real colliders.
    public sealed class AiInputTests
    {
        static readonly Vector3 Origin = new Vector3(900, 0, 900);
        const float Dt = 0.02f;

        sealed class Rig : System.IDisposable
        {
            public GameObject Ai, Target;
            public AiInput Input;
            public ICharacterInput Intent => Input;
            public float Time;

            public Rig(float distance)
            {
                Target = new GameObject("Ai rig target");
                Target.transform.position = Origin + Vector3.forward * distance;
                // A solid body on the Default layer, like a real character.
                var body = Target.AddComponent<CapsuleCollider>();
                body.height = 2;
                body.center = Vector3.up;
                Ai = new GameObject("Ai rig");
                Ai.transform.position = Origin;
                Input = Ai.AddComponent<AiInput>();
                using var data = new SerializedObject(Input);
                data.FindProperty("target").objectReferenceValue = Target.transform;
                data.ApplyModifiedPropertiesWithoutUndo();
                Physics.SyncTransforms();
            }

            public void Think(int steps = 1)
            {
                for (int i = 0; i < steps; i++)
                {
                    Time += Dt;
                    Input.Think(Time, Dt);
                }
            }

            public void Dispose()
            {
                var profile = Input.Profile;
                Object.DestroyImmediate(Ai);
                Object.DestroyImmediate(Target);
                if (profile) Object.DestroyImmediate(profile);
            }
        }

        [Test]
        public void WalksTowardAVisibleTargetAndFacesIt()
        {
            using var rig = new Rig(6f);
            rig.Think(3);
            Assert.AreEqual(EnemyState.Pursue, rig.Input.State);
            Assert.AreEqual(1f, rig.Intent.Move.z, 0.01f, "Movement is a world direction, with no camera involved");
            Assert.AreEqual(rig.Target.transform, rig.Intent.Target);
            Assert.IsEmpty(rig.Intent.AttackPresses);
        }

        [Test]
        public void CoverHidesTheTarget()
        {
            using var rig = new Rig(8f);
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                wall.transform.position = Origin + new Vector3(0, 1.5f, 4f);
                wall.transform.localScale = new Vector3(8, 3, 0.5f);
                Physics.SyncTransforms();
                rig.Think(10);
                Assert.AreEqual(EnemyState.Idle, rig.Input.State);
                Assert.AreEqual(Vector3.zero, rig.Intent.Move);
                Assert.IsNull(rig.Intent.Target);
            }
            finally { Object.DestroyImmediate(wall); }
        }

        [Test]
        public void PressesAttackOnceWhenInReachThenWaits()
        {
            using var rig = new Rig(1.2f);
            rig.Think();
            Assert.AreEqual(EnemyState.Pursue, rig.Input.State);
            rig.Think();
            Assert.AreEqual(EnemyState.Attack, rig.Input.State);
            Assert.AreEqual(1, rig.Intent.AttackPresses.Count);
            Assert.AreEqual(AttackType.light, rig.Intent.AttackPresses[0].Button);
            Assert.AreEqual(Vector3.zero, rig.Intent.Move, "It stops to swing");

            rig.Intent.EndInputFrame();
            rig.Think();
            Assert.AreEqual(EnemyState.Attack, rig.Input.State, "The character gets a frame to start the move");
            rig.Think();
            Assert.AreEqual(EnemyState.Recover, rig.Input.State);
            rig.Think(10);
            Assert.IsEmpty(rig.Intent.AttackPresses, "No second press while recovering");
        }

        [Test]
        public void DefeatedTargetsAreLeftAlone()
        {
            using var rig = new Rig(4f);
            var health = rig.Target.AddComponent<CharacterHealth>();
            health.Response(new HitData { damage = 5000 });
            rig.Think(5);
            Assert.AreEqual(EnemyState.Idle, rig.Input.State);
            Assert.AreEqual(Vector3.zero, rig.Intent.Move);
        }

        [Test]
        public void OnlyOpposingTeamsAreHostile()
        {
            Assert.IsTrue(AiInput.Hostile(HurtboxType.Enemy, HurtboxType.Player));
            Assert.IsTrue(AiInput.Hostile(HurtboxType.Ally, HurtboxType.Enemy));
            Assert.IsFalse(AiInput.Hostile(HurtboxType.Player, HurtboxType.Ally));
            Assert.IsFalse(AiInput.Hostile(HurtboxType.Enemy, HurtboxType.Enemy));
        }
    }
}
