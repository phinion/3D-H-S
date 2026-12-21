using System;
using UnityEngine;

namespace Attack
{
    [Serializable]
    public sealed class CounterSettings
    {
        [Min(0), Tooltip("How long the opening lasts after a perfect dodge or a parry.")]
        public float seconds = 1.5f;
        [Min(1), Tooltip("Damage multiplier on the next attack that starts inside the opening.")]
        public float damageScale = 1.5f;
    }

    // The reward for defending well: a short opening in which the next attack hits harder.
    // Time is passed in, so the rule is testable without a running game.
    public sealed class CounterWindow
    {
        readonly CounterSettings settings;
        float until = float.NegativeInfinity;

        public CounterWindow(CounterSettings settings) => this.settings = settings;

        public bool IsOpen(float now) => now < until;
        public float Remaining(float now) => Mathf.Max(0, until - now);

        public void Open(float now) => until = now + settings.seconds;

        // The next attack uses the opening up, whether or not it connects.
        public float Take(float now)
        {
            if (!IsOpen(now)) return 1f;
            until = float.NegativeInfinity;
            return settings.damageScale;
        }

        public static bool Rewards(HitOutcome outcome) =>
            outcome == HitOutcome.PerfectEvade || outcome == HitOutcome.Parried;
    }
}
