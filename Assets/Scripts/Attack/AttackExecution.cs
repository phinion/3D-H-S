using System.Collections.Generic;
using UnityEngine;

namespace Attack
{
    // Sampling history belongs to this run, never to the shared asset.
    public sealed class AttackExecution : IHitResponder
    {
        public AttackSO Move { get; }
        private AttackTiming sampled;
        private float lastTime;

        public Transform Attacker { get; }
        public int Damage { get; }
        // Above 1 for a counterattack. Applied to each hit this swing lands.
        public float DamageScale { get; set; } = 1f;
        readonly HashSet<GameObject> hitOwners = new();

        public AttackExecution(AttackSO move, Transform attacker, int baseDamage)
        {
            Move = move;
            Attacker = attacker;
            Damage = baseDamage;
        }

        // All shapes and phases of this swing share the same set of recipients.
        public bool CheckHit(HitData hit)
        {
            var owner = hit.hurtbox.Owner;
            return owner && owner != Attacker.gameObject && !hitOwners.Contains(owner);
        }

        public void Response(HitData hit)
        {
            hitOwners.Add(hit.hurtbox.Owner);
            if (DamageScale != 1f) hit.damage = Mathf.RoundToInt(hit.damage * DamageScale);
        }

        public bool Finished(AttackTiming phase, float time, bool controlsGravity) =>
            (phase == Move.FinalTiming && time >= 1f) ||
            (phase == null && (controlsGravity || sampled == Move.FinalTiming));

        public bool Sample(AttackTiming phase, float progress, Hitbox blade)
        {
            float previous = sampled == phase ? lastTime : -1f;
            sampled = phase;
            lastTime = progress;
            if (phase.hitboxes == null || phase.hitboxes.Length == 0)
            {
                if (!phase.damage.ShouldSample(previous, progress)) return false;
                blade.CheckHit();
                return true;
            }
            bool active = false;
            foreach (var shape in phase.hitboxes)
                if (shape.DamageWindowFor(phase.damage).ShouldSample(previous, progress))
                {
                    blade.CheckShape(shape, Attacker);
                    active = true;
                }
            return active;
        }
    }
}
