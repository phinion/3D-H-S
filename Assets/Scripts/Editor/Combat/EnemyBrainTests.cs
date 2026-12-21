using Enemies;
using NUnit.Framework;

namespace CombatAuthoring.Tests
{
    // 7C: state transitions and interruption rules.
    public sealed class EnemyBrainTests
    {
        const float Step = 0.1f;

        static EnemyContext Seen(float distance, bool finished = false, bool disabled = false) =>
            new EnemyContext(true, distance, finished, disabled);
        static readonly EnemyContext Lost = new EnemyContext(false, float.PositiveInfinity, true, false);

        [Test]
        public void IdlePursuesAttacksAndRecovers()
        {
            var brain = new EnemyBrain(2f, 0.5f);
            brain.Tick(Step, Lost);
            Assert.AreEqual(EnemyState.Idle, brain.State);
            brain.Tick(Step, Seen(8));
            Assert.AreEqual(EnemyState.Pursue, brain.State);
            brain.Tick(Step, Seen(2.5f));
            Assert.AreEqual(EnemyState.Pursue, brain.State);
            brain.Tick(Step, Seen(1.9f));
            Assert.AreEqual(EnemyState.Attack, brain.State);
            brain.Tick(Step, Seen(1.9f));
            Assert.AreEqual(EnemyState.Attack, brain.State, "Stays committed until the swing finishes");
            brain.Tick(Step, Seen(1.9f, finished: true));
            Assert.AreEqual(EnemyState.Recover, brain.State);
            for (int i = 0; i < 4; i++) brain.Tick(Step, Seen(1.9f, true));
            Assert.AreEqual(EnemyState.Recover, brain.State, "Recovery holds for its full time");
            // Out of reach so the rounding of the last tick cannot start a second swing.
            brain.Tick(Step, Seen(2.5f, true));
            brain.Tick(Step, Seen(2.5f, true));
            Assert.AreEqual(EnemyState.Pursue, brain.State);
        }

        [Test]
        public void LosingTheTargetReturnsToIdle()
        {
            var brain = new EnemyBrain(2f, 0.2f);
            brain.Tick(Step, Seen(8));
            brain.Tick(Step, Lost);
            Assert.AreEqual(EnemyState.Idle, brain.State);
        }

        [TestCase(EnemyState.Idle)]
        [TestCase(EnemyState.Pursue)]
        [TestCase(EnemyState.Attack)]
        [TestCase(EnemyState.Recover)]
        public void AcceptedHitInterruptsEveryState(EnemyState from)
        {
            var brain = new EnemyBrain(2f, 5f);
            brain.Tick(Step, Seen(8));
            if (from != EnemyState.Idle) brain.Tick(Step, Seen(1));
            if (from == EnemyState.Recover) brain.Tick(Step, Seen(1, true));
            if (from == EnemyState.Pursue) brain.Reset();
            if (from == EnemyState.Pursue) brain.Tick(Step, Seen(8));
            if (from == EnemyState.Idle) brain.Reset();
            Assert.AreEqual(from, brain.State);
            brain.Interrupt();
            Assert.AreEqual(EnemyState.Hurt, brain.State);
        }

        [Test]
        public void HurtWaitsWhileTheBodyIsDisabled()
        {
            var brain = new EnemyBrain(2f, 0.2f);
            brain.Tick(Step, Seen(8));
            brain.Interrupt();
            for (int i = 0; i < 20; i++) brain.Tick(Step, Seen(8, disabled: true));
            Assert.AreEqual(EnemyState.Hurt, brain.State, "A held or stunned enemy is never steered");
            brain.Tick(Step, Seen(8));
            Assert.AreEqual(EnemyState.Pursue, brain.State);
        }

        [Test]
        public void HitDuringAttackThenResumes()
        {
            var brain = new EnemyBrain(2f, 0.2f);
            brain.Tick(Step, Seen(1));
            brain.Tick(Step, Seen(1));
            Assert.AreEqual(EnemyState.Attack, brain.State);
            brain.Interrupt();
            brain.Tick(Step, Seen(1));
            Assert.AreEqual(EnemyState.Pursue, brain.State);
        }

        [Test]
        public void DefeatIsTerminalUntilReset()
        {
            var brain = new EnemyBrain(2f, 0.2f);
            brain.Tick(Step, Seen(8));
            brain.Defeat();
            brain.Interrupt();
            for (int i = 0; i < 10; i++) brain.Tick(Step, Seen(1, true));
            Assert.AreEqual(EnemyState.Defeat, brain.State);
            brain.Reset();
            Assert.AreEqual(EnemyState.Idle, brain.State);
        }

        [Test]
        public void ChangesAreReported()
        {
            var brain = new EnemyBrain(2f, 0.2f);
            var log = new System.Collections.Generic.List<string>();
            brain.Changed += (a, b) => log.Add(a + ">" + b);
            brain.Tick(Step, Seen(8));
            brain.Interrupt();
            Assert.AreEqual(new[] { "Idle>Pursue", "Pursue>Hurt" }, log.ToArray());
        }
    }
}
