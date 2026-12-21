using Attack;
using UnityEngine;

namespace Enemies
{
    public enum AttackStage { None, Windup, Active, Recovery }

    // Plays an AttackSO on a clock instead of an animator. Hit windows, shapes and the per-swing
    // AttackExecution are the same code the player uses. It deliberately never calls AttackMotion.Create,
    // which needs a CharacterManager; enemy attacks use StationaryMotion and the mover controls position.
    public sealed class EnemyAttackRunner
    {
        // Forward tip of the authored shapes in metres. Profiles scale the shapes relative to this.
        public const float AuthoredReach = 1.6f;

        readonly Hitbox hitbox;
        readonly Transform owner;
        AttackExecution execution;
        AttackTiming phase;
        float elapsed, duration;

        public bool Running { get; private set; }
        public AttackSO Move => execution?.Move;
        // Set this to follow an animation (normalized time 0..1) instead of the built-in clock. Windup, damage
        // window and recovery then come from the animation while every other rule stays the same.
        public System.Func<float> ProgressSource { get; set; }
        public float Progress => Running && ProgressSource != null
            ? Mathf.Clamp01(ProgressSource())
            : duration > 0 ? Mathf.Clamp01(elapsed / duration) : 1f;
        public AttackStage Stage => Running ? StageAt(phase.damage, Progress) : AttackStage.None;

        public EnemyAttackRunner(Hitbox hitbox, Transform owner)
        {
            this.hitbox = hitbox;
            this.owner = owner;
        }

        // Windup and recovery come straight from the attack's damage window, so they cannot drift apart.
        public static AttackStage StageAt(AttackWindow damage, float progress)
        {
            if (damage.start >= damage.end || progress < damage.start) return AttackStage.Windup;
            return progress <= damage.end ? AttackStage.Active : AttackStage.Recovery;
        }

        public static HitboxShape ScaleReach(HitboxShape shape, float scale)
        {
            shape.offset.z *= scale;
            if (shape.kind == HitboxKind.Box || shape.kind == HitboxKind.WeaponCollider) shape.size.z *= scale;
            return shape;
        }

        // A private copy carries the scaled shapes; the shared asset stays untouched.
        static AttackTiming Scaled(AttackTiming source, float scale)
        {
            var shapes = source.hitboxes ?? System.Array.Empty<HitboxShape>();
            var copy = new AttackTiming
            {
                reaction = source.reaction,
                motion = source.motion,
                damage = source.damage,
                hitboxes = new HitboxShape[shapes.Length]
            };
            for (int i = 0; i < shapes.Length; i++) copy.hitboxes[i] = ScaleReach(shapes[i], scale);
            return copy;
        }

        public void Begin(AttackSO move, int baseDamage, float seconds, float reachScale)
        {
            Cancel();
            execution = new AttackExecution(move, owner, baseDamage);
            phase = Scaled(move.timing, reachScale);
            hitbox.Phase = phase;
            hitbox.HitResponder = execution;
            duration = Mathf.Max(0.01f, seconds);
            elapsed = 0;
            Running = true;
        }

        public void Tick(float dt)
        {
            if (!Running) return;
            elapsed += dt;
            float progress = Progress;
            execution.Sample(phase, progress, hitbox);
            if (progress >= 1f) Cancel();
        }

        // Mirrors AttackState.Exit: nothing may stay armed after an interruption.
        public void Cancel()
        {
            if (hitbox)
            {
                hitbox.Phase = null;
                hitbox.HitResponder = null;
            }
            execution = null;
            phase = null;
            elapsed = 0;
            Running = false;
        }
    }
}
