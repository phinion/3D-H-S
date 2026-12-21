using UnityEngine;

namespace Attack
{
    // Sampling history belongs to this run, never to the shared asset.
    public sealed class AttackExecution
    {
        public AttackSO Move { get; }
        private AttackTiming sampled;
        private float lastTime;

        public AttackExecution(AttackSO move) => Move = move;

        public bool Finished(AttackTiming phase, float time, bool controlsGravity) =>
            (phase == Move.FinalTiming && time >= 1f) ||
            (phase == null && (controlsGravity || sampled == Move.FinalTiming));

        public bool Sample(AttackTiming phase, float progress, Hitbox blade, Transform root)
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
                    blade.CheckShape(shape, root);
                    active = true;
                }
            return active;
        }
    }
}
