using System.Collections.Generic;
using System.Linq;
using Attack;
using Moves;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CombatAuthoring.Tests
{
    // Use a preview scene so the tests exercise saved branches without touching open scenes.
    public sealed class ComboRegressionTests
    {
        Scene scene;
        CharacterManager player;
        MovesManager moves;

        [OneTimeSetUp]
        public void Open()
        {
            scene = EditorSceneManager.OpenPreviewScene("Assets/Scenes/SampleScene.unity");
            player = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<CharacterManager>(true))
                .Single(actor => actor.GetComponent<EnemyLockOn>() && !actor.GetComponent<AiInput>());
            moves = player.movesManager;
            moves.Initialize(player);
        }

        [OneTimeTearDown]
        public void Close()
        {
            if (scene.IsValid()) EditorSceneManager.ClosePreviewScene(scene);
        }

        [SetUp]
        public void Reset()
        {
            player.inputManager.EndInputFrame();
            player.AirActions.Land();
            player.locomotion.isGrounded = true;
            moves.ResetAvailableMoves();
        }

        void Press(AttackPress press)
        {
            player.inputManager.EndInputFrame();
            ((List<AttackPress>)player.inputManager.AttackPresses).Add(press);
        }

        static AttackPress InputFor(AttackSO attack)
        {
            foreach (bool air in new[] { false, true })
            foreach (bool run in new[] { false, true })
            foreach (var direction in new[] { Vector2.zero, Vector2.down, Vector2.up })
            foreach (var button in new[] { AttackType.light, AttackType.heavy })
            {
                var press = new AttackPress(button, direction, run, false, air);
                if (attack.ExistsIn(press)) return press;
            }
            throw new AssertionException("No matching input for " + attack.name);
        }

        [Test]
        public void EveryRegisteredComboCanBeBufferedAndPlayed()
        {
            var paths = MoveRegistration.Paths(moves);
            Assert.That(paths.Count, Is.GreaterThanOrEqualTo(11));
            foreach (var path in paths)
            {
                Reset();
                var first = InputFor(path[0]);
                player.locomotion.isGrounded = !first.Airborne;
                Press(first);
                Assert.IsTrue(moves.TryStartAttack(), path[0].name);
                Assert.AreSame(path[0], moves.BeginSelected());
                for (int i = 1; i < path.Length; ++i)
                {
                    var timing = path[i - 1].timing;
                    Press(InputFor(path[i]));
                    Assert.IsFalse(moves.TrySelectAttack(timing, timing.buffer.start, false), path[i].name);
                    player.inputManager.EndInputFrame();
                    Assert.IsTrue(moves.TrySelectAttack(timing, timing.combo.start, false), path[i].name);
                    Assert.AreSame(path[i - 1], moves.CurrentAttack);
                    Assert.AreSame(path[i], moves.BeginSelected());
                }
            }
        }

        [Test]
        public void CancelAndEarlyPressCannotLeakIntoTheNextComboWindow()
        {
            var light = new AttackPress(AttackType.light, Vector2.zero, false, false, false);
            Press(light);
            Assert.IsTrue(moves.TryStartAttack());
            var timing = moves.BeginSelected().timing;
            Press(light);
            Assert.IsFalse(moves.TrySelectAttack(timing, timing.buffer.start - 0.01f, false));
            player.inputManager.EndInputFrame();
            Assert.IsFalse(moves.TrySelectAttack(timing, timing.combo.start, false));
            Press(light);
            Assert.IsFalse(moves.TrySelectAttack(timing, timing.buffer.start, false));
            player.inputManager.EndInputFrame();
            moves.DiscardBuffer();
            Assert.IsFalse(moves.TrySelectAttack(timing, timing.combo.start, false));
        }

        [Test]
        public void ABufferedLauncherCannotBecomeAnAirAttack()
        {
            Press(new AttackPress(AttackType.heavy, Vector2.down, false, false, false));
            moves.BufferOpening(0.35f);
            player.inputManager.EndInputFrame();
            player.locomotion.isGrounded = false;
            Assert.IsFalse(moves.TryStartAttack());
            Assert.IsTrue(player.AirActions.CanAirCombo);
        }
    }
}
