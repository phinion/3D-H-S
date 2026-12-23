using Attack;
using Enemies;
using Moves;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CombatAuthoring.Tests
{
    // What an enemy decides to do next, and that the character really has a move for it.
    public sealed class EnemyActionTests
    {
        static readonly EnemyAction Light = new EnemyAction { name = "Light", weight = 3 };
        static readonly EnemyAction Heavy = new EnemyAction { name = "Heavy", weight = 1, cooldown = 5 };
        static readonly EnemyAction Dash = new EnemyAction { name = "Dash", weight = 4, minRange = 2, maxRange = 4 };

        [Test]
        public void WeightDecidesHowOftenAnActionIsPicked()
        {
            var planner = new ActionPlanner(new[] { Light, Heavy });
            int heavies = 0;
            for (int i = 0; i < 100; i++)
                if (planner.Pick(1, 0, i / 100f) == Heavy) heavies++;
            Assert.AreEqual(25, heavies);
            Assert.AreSame(Heavy, planner.Pick(1, 0, 1f), "The top of the roll still picks something");
        }

        [Test]
        public void CooldownsAndMinimumRangeRuleActionsOut()
        {
            var planner = new ActionPlanner(new[] { Heavy, Dash });
            Assert.AreSame(Heavy, planner.Pick(1, 0, 0.9f), "Too close to dash");
            Assert.AreSame(Dash, planner.Pick(3, 0, 0.9f));
            planner.Used(Heavy, 0);
            Assert.IsNull(planner.Pick(1, 4.9f, 0.5f));
            Assert.AreSame(Heavy, planner.Pick(1, 5f, 0.5f));
        }

        [Test]
        public void AWindupComesBeforeTheAttackAndAHitCancelsIt()
        {
            var brain = new EnemyBrain(2f, 1f) { WindupSeconds = 0.5f };
            var close = new EnemyContext(true, 1, false, false);
            brain.Tick(0.1f, close);
            brain.Tick(0.1f, close);
            Assert.AreEqual(EnemyState.Windup, brain.State);
            brain.Tick(0.3f, new EnemyContext(true, 9, false, false));
            Assert.AreEqual(EnemyState.Windup, brain.State, "Stepping away does not call it off");
            brain.Tick(0.3f, close);
            Assert.AreEqual(EnemyState.Attack, brain.State);

            brain.Reset();
            brain.Tick(0.1f, close);
            brain.Tick(0.1f, close);
            brain.Interrupt();
            Assert.AreEqual(EnemyState.Hurt, brain.State);
        }

        [Test]
        public void CirclingKeepsItsDistance()
        {
            Assert.AreEqual(0f, AiInput.Circle(Vector3.forward * 3, 3, 1).z, 0.001f, "Purely sideways at the right distance");
            Assert.Greater(AiInput.Circle(Vector3.forward * 6, 3, 1).z, 0, "Drifts in when far");
            Assert.Less(AiInput.Circle(Vector3.forward, 3, 1).z, 0, "Backs off when close");
            Assert.Less(AiInput.Circle(Vector3.forward * 3, 3, 1).x * AiInput.Circle(Vector3.forward * 3, 3, -1).x, 0);
        }

        [TestCase("Grunt")]
        [TestCase("Brute")]
        public void EveryAuthoredActionPressesARealMove(string profileName)
        {
            var profile = AssetDatabase.LoadAssetAtPath<EnemyProfile>("Assets/Scripts/Enemy/Data/" + profileName + ".asset");
            Assert.IsNotEmpty(profile.actions);
            foreach (var action in profile.actions)
            {
                Assert.Greater(action.maxRange, action.minRange, action.name);
                Assert.GreaterOrEqual(action.maxHits, action.minHits, action.name);
                var press = new AttackPress(action.button, action.Direction, action.running, false, false);
                bool found = false;
                foreach (var guid in AssetDatabase.FindAssets("t:AttackSO", new[] { "Assets/Scripts/Moves/Attacks" }))
                    found |= AssetDatabase.LoadAssetAtPath<AttackSO>(AssetDatabase.GUIDToAssetPath(guid)).ExistsIn(press);
                Assert.IsTrue(found, action.name + " presses buttons no move answers to");
            }
        }
    }
}
