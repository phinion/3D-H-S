using Attack;
using NUnit.Framework;

namespace CombatAuthoring.Tests
{
    // 8D: what a perfect dodge or parry earns, and how long it lasts.
    public sealed class CounterWindowTests
    {
        static CounterWindow Window() => new CounterWindow(new CounterSettings { seconds = 1.5f, damageScale = 2f });

        [Test]
        public void OnlyPreciseDefenceOpensACounter()
        {
            Assert.IsTrue(CounterWindow.Rewards(HitOutcome.PerfectEvade));
            Assert.IsTrue(CounterWindow.Rewards(HitOutcome.Parried));
            foreach (var plain in new[] { HitOutcome.Hit, HitOutcome.Evaded, HitOutcome.Blocked, HitOutcome.GuardBroken })
                Assert.IsFalse(CounterWindow.Rewards(plain), plain + " earns nothing");
        }

        [Test]
        public void ClosedWindowGivesNoBonus() => Assert.AreEqual(1f, Window().Take(10f));

        [Test]
        public void OpenWindowBoostsTheNextAttackOnceThenCloses()
        {
            var window = Window();
            window.Open(10f);
            Assert.AreEqual(2f, window.Take(10.5f));
            Assert.AreEqual(1f, window.Take(10.6f), "One counter per opening");
        }

        [Test]
        public void WindowExpires()
        {
            var window = Window();
            window.Open(10f);
            Assert.IsTrue(window.IsOpen(11.4f));
            Assert.IsFalse(window.IsOpen(11.6f));
            Assert.AreEqual(1f, window.Take(11.6f));
        }

        [Test]
        public void ReopeningRestartsTheClock()
        {
            var window = Window();
            window.Open(10f);
            window.Open(11f);
            Assert.AreEqual(1.5f, window.Remaining(11f), 0.001f);
        }

        [Test]
        public void CounterScalesTheDamageOfEveryHitInTheSwing()
        {
            var execution = new AttackExecution(null, null, 10) { DamageScale = 2f };
            var owner = new UnityEngine.GameObject("Victim");
            try
            {
                var hit = new HitData { damage = 10, hurtbox = new Box { Owner = owner } };
                execution.Response(hit);
                Assert.AreEqual(20, hit.damage);
            }
            finally { UnityEngine.Object.DestroyImmediate(owner); }
        }

        sealed class Box : IHurtbox
        {
            public bool Active => true;
            public HurtboxType Type => HurtboxType.Enemy;
            public UnityEngine.GameObject Owner { get; set; }
            public UnityEngine.Transform Transform => Owner.transform;
            public IHurtResponder HurtResponder { get; set; }
            public bool CheckHit(HitData data) => true;
        }
    }
}
