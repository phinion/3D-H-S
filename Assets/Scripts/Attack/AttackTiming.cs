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
    }

    [Serializable]
    public class AttackTiming
    {
        [Tooltip("Normalized clip time. Equal endpoints disable a window.")]
        public AttackWindow damage = new AttackWindow(0.15f, 0.5f);
        [Tooltip("When the next input can be stored.")]
        public AttackWindow buffer = new AttackWindow(0.2f, 1f);
        [Tooltip("When a stored attack can play.")]
        public AttackWindow combo = new AttackWindow(0.5f, 1f);
        public AttackWindow dodgeCancel = new AttackWindow(0.5f, 1f);
        public AttackWindow movementCancel;
        [Tooltip("Check the current hitbox once on ground impact, even outside the damage window.")]
        public bool damageOnImpact;
    }

    [Serializable]
    public class AttackPhaseTiming : AttackTiming
    {
        [Tooltip("Animator tag of a follow-up clip. Times restart at zero in this clip.")]
        public string animatorTag;
    }
}
