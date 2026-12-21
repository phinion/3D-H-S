using Attack;
using NUnit.Framework;

namespace CombatAuthoring.Tests
{
    // 8B: presses just before, inside and after the invulnerability window of a dodge.
    public sealed class DodgeTimingTests
    {
        // A 0.44 s roll, safe from 5% to 60% of its length, perfect over the first 5% to 30%.
        const float Duration = 0.44f;
        static readonly AttackWindow Safe = new AttackWindow(0.05f, 0.6f);
        static readonly AttackWindow Perfect = new AttackWindow(0.05f, 0.3f);

        // Time since the dodge began when the hit arrives. Pressing earlier or later only shifts this number.
        static HitOutcome HitArrivesAfter(float seconds, DefenseBypass bypass = DefenseBypass.None) =>
            DefenseResolver.Resolve(DodgeTimeline.At(seconds, Duration, Safe, Perfect), bypass);

        [Test] public void HitBeforeTheDodgeStartsLands() =>
            Assert.AreEqual(HitOutcome.Hit, HitArrivesAfter(0f), "The first frames are still vulnerable");

        [Test] public void HitJustInsideTheStartOfTheWindowIsAPerfectEvade() =>
            Assert.AreEqual(HitOutcome.PerfectEvade, HitArrivesAfter(Duration * 0.06f));

        [Test] public void HitLaterInsideTheWindowIsAnOrdinaryEvade() =>
            Assert.AreEqual(HitOutcome.Evaded, HitArrivesAfter(Duration * 0.45f));

        [Test] public void HitJustAfterTheWindowLands() =>
            Assert.AreEqual(HitOutcome.Hit, HitArrivesAfter(Duration * 0.61f));

        [Test] public void HitAfterTheDodgeEndsLands() =>
            Assert.AreEqual(HitOutcome.Hit, HitArrivesAfter(Duration + 0.01f));

        [Test] public void WindowsFollowTheDodgeLengthNotAbsoluteSeconds()
        {
            var longer = DodgeTimeline.At(0.2f * 2, Duration * 2, Safe, Perfect);
            var shorter = DodgeTimeline.At(0.2f, Duration, Safe, Perfect);
            Assert.AreEqual(shorter.Invulnerable, longer.Invulnerable);
            Assert.AreEqual(shorter.PerfectWindow, longer.PerfectWindow);
        }

        [Test] public void AttacksThatBypassInvulnerabilityStillLand() =>
            Assert.AreEqual(HitOutcome.Hit, HitArrivesAfter(Duration * 0.3f, DefenseBypass.Invulnerability));

        [Test] public void BypassingGuardDoesNotBypassADodge() =>
            Assert.AreEqual(HitOutcome.Evaded, HitArrivesAfter(Duration * 0.45f, DefenseBypass.Guard));

        [Test] public void DisabledWindowsGiveNoProtection() =>
            Assert.AreEqual(HitOutcome.Hit,
                DefenseResolver.Resolve(DodgeTimeline.At(0.2f, Duration, default, default), DefenseBypass.None));

        [Test] public void AttackInvulnerabilityIsIndependentOfTheOtherWindows()
        {
            var timing = new AttackTiming
            {
                invulnerable = new AttackWindow(0.2f, 0.4f),
                dodgeCancel = new AttackWindow(0.5f, 1f),
                damage = new AttackWindow(0.15f, 0.5f)
            };
            Assert.IsTrue(timing.invulnerable.Contains(0.3f));
            Assert.IsFalse(timing.invulnerable.Contains(0.45f), "Inside damage and combat windows, but not safe");
            Assert.IsFalse(timing.dodgeCancel.Contains(0.3f));
        }
    }
}
