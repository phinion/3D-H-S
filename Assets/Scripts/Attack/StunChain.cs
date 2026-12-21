using System;
using UnityEngine;

namespace Attack
{
    [Serializable]
    public sealed class RecoverySettings
    {
        [Min(0), Tooltip("Seconds after getting up in which another stagger cannot start. Damage still lands. Zero turns it off.")]
        public float getUpImmunity = 0.5f;
        [Min(0), Tooltip("Longest a character can stay staggered without a break before further staggers are refused. Zero turns it off.")]
        public float maxChain = 4f;
    }

    // Stops a character being hit-stunned for ever. Two rules: a cap on one unbroken run of staggers, and a short
    // window after recovering in which no new stagger can start. Time is passed in so the rules are testable.
    public sealed class StunChain
    {
        readonly RecoverySettings settings;
        bool active;
        float chainStart, immuneUntil = float.NegativeInfinity;

        public StunChain(RecoverySettings settings) => this.settings = settings;

        public bool Immune(float now) => now < immuneUntil;

        public bool CanStagger(float now)
        {
            if (settings.getUpImmunity > 0 && now < immuneUntil) return false;
            return settings.maxChain <= 0 || !active || now - chainStart < settings.maxChain;
        }

        public void Staggered(float now)
        {
            if (active) return;
            active = true;
            chainStart = now;
        }

        // Call every tick with whether the body is still stunned, held or slamming.
        public void Update(float now, bool disabled)
        {
            if (!active || disabled) return;
            active = false;
            immuneUntil = now + settings.getUpImmunity;
        }

        public void Reset()
        {
            active = false;
            immuneUntil = float.NegativeInfinity;
        }
    }
}
