using System;
using UnityEngine;

namespace Attack
{
    [Serializable]
    public struct AttackWindow
    {
        [Range(0f, 1f)] public float start;
        [Range(0f, 1f)] public float end;

        public AttackWindow(float start, float end)
        {
            this.start = start;
            this.end = end;
        }

        // Equal endpoints disable the window. A held final pose can remain active at 1.
        public bool Contains(float time) => start < end && time >= start && time <= end;

        public bool Crossed(float previous, float current) =>
            start < end && previous < start && current > end;

        public bool ShouldSample(float previous, float current) =>
            Contains(current) || Crossed(previous, current);
    }

    [Serializable]
    public class AttackTiming
    {
        public HitReaction reaction = new HitReaction();
        [SerializeReference] public AttackMotion motion = new RootMotion();
        [Tooltip("Normalized clip time. Equal endpoints disable a window.")]
        public AttackWindow damage = new AttackWindow(0.15f, 0.5f);
        [Tooltip("When the next input can be stored.")]
        public AttackWindow buffer = new AttackWindow(0.2f, 1f);
        [Tooltip("When a stored attack can play.")]
        public AttackWindow combo = new AttackWindow(0.5f, 1f);
        public AttackWindow dodgeCancel = new AttackWindow(0.5f, 1f);
        [Tooltip("When the attacker cannot be hurt. Independent of every other window.")]
        public AttackWindow invulnerable;
        public AttackWindow movementCancel;
        [Tooltip("Shapes inherit the phase damage window unless overridden. Empty uses the weapon collider.")]
        public HitboxShape[] hitboxes = Array.Empty<HitboxShape>();
        [Tooltip("Check once on ground impact, even outside the damage window.")]
        public bool damageOnImpact;
        [Tooltip("Optional replacement shapes for impact. Empty uses this phase's regular shapes.")]
        public HitboxShape[] impactHitboxes = Array.Empty<HitboxShape>();

        public HitboxShape[] ImpactShapes => impactHitboxes != null && impactHitboxes.Length > 0
            ? impactHitboxes : hitboxes;
    }

    [Serializable]
    public class AttackPhaseTiming : AttackTiming
    {
        [Tooltip("Animator tag of a follow-up clip. Times restart at zero in this clip.")]
        public string animatorTag;
    }
}
