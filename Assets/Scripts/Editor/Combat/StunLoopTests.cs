using Attack;
using NUnit.Framework;

namespace CombatAuthoring.Tests
{
    // 8E: repeated attacks must never leave a character with no way to act.
    public sealed class StunLoopTests
    {
        // A defender and an attacker that hits again the moment the last stagger would let go.
        // Returns the longest stretch the defender was free to act, over a minute of relentless attacks.
        static float LongestFreeStretch(RecoverySettings settings, float stun, float hitEvery)
        {
            var chain = new StunChain(settings);
            float stunUntil = 0, nextHit = 0, freeSince = -1, longest = 0;
            const float dt = 0.02f;
            for (float now = 0; now < 60f; now += dt)
            {
                bool disabled = now < stunUntil;
                chain.Update(now, disabled);
                if (now >= nextHit)
                {
                    nextHit += hitEvery;
                    if (chain.CanStagger(now))
                    {
                        chain.Staggered(now);
                        stunUntil = now + stun;
                        disabled = true;
                    }
                }
                if (disabled) freeSince = -1;
                else
                {
                    if (freeSince < 0) freeSince = now;
                    longest = UnityEngine.Mathf.Max(longest, now - freeSince + dt);
                }
            }
            return longest;
        }

        [Test]
        public void WithoutRulesAnAttackerCanStunForever() =>
            Assert.AreEqual(0f, LongestFreeStretch(new RecoverySettings { getUpImmunity = 0, maxChain = 0 }, 0.5f, 0.4f), 0.001f,
                "Proves the test would catch a loop");

        [Test]
        public void GetUpImmunityBreaksAChainThatNeverLetsGo()
        {
            // Each hit lands before the last stun ends, so nothing ever expires. Only the cap can break it.
            var settings = new RecoverySettings { getUpImmunity = 0.5f, maxChain = 3f };
            Assert.GreaterOrEqual(LongestFreeStretch(settings, 0.5f, 0.4f), 0.3f);
        }

        [Test]
        public void ARelentlessAttackerStillLeavesTimeToAct()
        {
            var settings = new RecoverySettings();
            Assert.GreaterOrEqual(LongestFreeStretch(settings, 0.5f, 0.2f), 0.3f);
        }

        [Test]
        public void ImmunityBlocksANewStaggerButNotForLong()
        {
            var chain = new StunChain(new RecoverySettings { getUpImmunity = 0.5f, maxChain = 4f });
            chain.Staggered(0f);
            chain.Update(0.4f, false);
            Assert.IsFalse(chain.CanStagger(0.6f), "Just got up");
            Assert.IsTrue(chain.CanStagger(0.95f), "Immunity has run out");
        }

        [Test]
        public void ChainCapAppliesToOneUnbrokenRun()
        {
            var chain = new StunChain(new RecoverySettings { getUpImmunity = 0, maxChain = 2f });
            chain.Staggered(0f);
            chain.Update(1f, true);
            Assert.IsTrue(chain.CanStagger(1.9f));
            Assert.IsFalse(chain.CanStagger(2.1f));
            chain.Update(2.2f, false);
            Assert.IsTrue(chain.CanStagger(2.3f), "A break in the run starts the count over");
        }

        [Test]
        public void ZeroSettingsTurnTheRulesOff()
        {
            var chain = new StunChain(new RecoverySettings { getUpImmunity = 0, maxChain = 0 });
            chain.Staggered(0f);
            chain.Update(100f, true);
            Assert.IsTrue(chain.CanStagger(100f));
            chain.Update(101f, false);
            Assert.IsTrue(chain.CanStagger(101f));
        }

        [Test]
        public void ResetClearsImmunity()
        {
            var chain = new StunChain(new RecoverySettings());
            chain.Staggered(0f);
            chain.Update(1f, false);
            Assert.IsTrue(chain.Immune(1.1f));
            chain.Reset();
            Assert.IsFalse(chain.Immune(1.1f));
        }
    }
}
