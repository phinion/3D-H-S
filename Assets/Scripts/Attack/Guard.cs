using System;
using UnityEngine;

namespace Attack
{
    // Tuning for blocking. One asset-free block of numbers per character, so a heavy enemy can guard differently.
    [Serializable]
    public sealed class GuardSettings
    {
        [Range(30, 360), Tooltip("Total width of the arc in front of the character that blocks. Hits from behind land.")]
        public float arc = 140f;
        [Min(0), Tooltip("Seconds after raising guard in which a hit is a parry instead of a block.")]
        public float parryWindow = 0.18f;
        [Min(1), Tooltip("Guard meter size. A block spends it. Empty means the guard breaks.")]
        public float capacity = 40f;
        [Min(0), Tooltip("Guard meter spent per point of damage blocked.")]
        public float costPerDamage = 1f;
        [Range(0, 1), Tooltip("Share of the damage that still gets through a block.")]
        public float chipDamage = 0.1f;
        [Min(0), Tooltip("Seconds without being hit before the meter starts refilling.")]
        public float regenDelay = 1.2f;
        [Min(0)] public float regenPerSecond = 15f;
        [Min(0), Tooltip("How long a broken guard leaves the character open.")]
        public float breakStun = 1f;
        [Min(0), Tooltip("How long a parry leaves the attacker staggered.")]
        public float parryStun = 0.9f;
        [Min(0), Tooltip("Damage the parry riposte deals. It lands like a heavy attack.")]
        public int parryDamage = 12;
        [Min(0), Tooltip("How far the riposte throws the attacker back.")]
        public float parryKnockback = 3.5f;
    }

    // Blocking resource. Pure data and arithmetic, so the rules can be tested without a scene.
    public sealed class GuardMeter
    {
        readonly GuardSettings settings;
        float sinceHit;

        public GuardMeter(GuardSettings settings)
        {
            this.settings = settings;
            Current = settings.capacity;
        }

        public float Current { get; private set; }
        public float Fraction => settings.capacity <= 0 ? 0 : Current / settings.capacity;

        // Spends the cost. True when it was not enough, which breaks the guard and refills the meter.
        public bool Absorb(float cost)
        {
            sinceHit = 0;
            Current -= cost;
            if (Current > 0) return false;
            Current = settings.capacity;
            return true;
        }

        public void Tick(float dt)
        {
            sinceHit += dt;
            if (sinceHit < settings.regenDelay) return;
            Current = Mathf.Min(settings.capacity, Current + settings.regenPerSecond * dt);
        }

        public void Refill()
        {
            Current = settings.capacity;
            sinceHit = 0;
        }
    }

    // What guard looks like at the moment a hit arrives.
    public readonly struct GuardState
    {
        public readonly bool Raised;
        public readonly float HeldFor;
        public readonly Vector3 Position;
        public readonly Vector3 Forward;
        public readonly GuardSettings Settings;
        public readonly GuardMeter Meter;

        public GuardState(bool raised, float heldFor, Vector3 position, Vector3 forward, GuardSettings settings, GuardMeter meter)
        {
            Raised = raised;
            HeldFor = heldFor;
            Position = position;
            Forward = forward;
            Settings = settings;
            Meter = meter;
        }

        public static GuardState None => default;
    }

    public static class GuardResolver
    {
        // Spends guard when it blocks, so call it once per hit.
        public static HitOutcome Resolve(GuardState guard, DefenseBypass bypass, Vector3 attackerPosition, float damage)
        {
            if (!guard.Raised || guard.Settings == null || guard.Meter == null) return HitOutcome.Hit;
            if ((bypass & DefenseBypass.Guard) != 0) return HitOutcome.Hit;
            if (!Covers(guard, attackerPosition)) return HitOutcome.Hit;
            if (guard.HeldFor <= guard.Settings.parryWindow && (bypass & DefenseBypass.Parry) == 0)
                return HitOutcome.Parried;
            return guard.Meter.Absorb(damage * guard.Settings.costPerDamage)
                ? HitOutcome.GuardBroken
                : HitOutcome.Blocked;
        }

        // Guard faces one way. Compared on the ground plane, so a jump or a slope never opens it.
        public static bool Covers(GuardState guard, Vector3 attackerPosition)
        {
            var to = Vector3.ProjectOnPlane(attackerPosition - guard.Position, Vector3.up);
            var facing = Vector3.ProjectOnPlane(guard.Forward, Vector3.up);
            if (to.sqrMagnitude < 0.0001f || facing.sqrMagnitude < 0.0001f) return true;
            return Vector3.Angle(facing, to) <= guard.Settings.arc * 0.5f;
        }

        // The share of a blocked hit's damage that gets through.
        public static int Chip(GuardState guard, int damage) =>
            Mathf.Max(0, Mathf.RoundToInt(damage * guard.Settings.chipDamage));
    }
}
