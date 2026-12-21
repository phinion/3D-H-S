using Enemies;
using NUnit.Framework;

namespace CombatAuthoring.Tests
{
    // 8A: where a staggered character goes next, in each situation a hit can find it.
    public sealed class HurtRecoveryTests
    {
        [TestCase(true, 1f, true, false, HurtExit.Stay)]   // still held, slamming or stunned
        [TestCase(false, 0f, true, false, HurtExit.Stay)]  // the frame of the hit itself
        [TestCase(false, 0.1f, true, true, HurtExit.Stay)] // the reaction clip gets a moment to show
        [TestCase(false, 0.3f, true, false, HurtExit.Idle)]
        [TestCase(false, 0.3f, true, true, HurtExit.Move)] // stick still held
        [TestCase(false, 0.3f, false, false, HurtExit.Fall)] // hit in the air, landing comes later
        [TestCase(false, 0.3f, false, true, HurtExit.Fall)]
        public void RecoveryFollowsTheBodyAndTheStick(bool disabled, float elapsed, bool grounded, bool held, HurtExit expected) =>
            Assert.AreEqual(expected, HurtRecovery.Decide(disabled, elapsed, grounded, held));
    }
}
