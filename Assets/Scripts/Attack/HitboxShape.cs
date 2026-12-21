using System;
using UnityEngine;

namespace Attack
{
    public enum HitboxKind { WeaponCollider, Box, Sphere, Capsule }
    // Owner is whoever swings: the player or an enemy. The numeric values are serialized, so keep the order.
    public enum HitboxAnchor { Owner, Weapon }

    [Serializable]
    public struct HitboxShape
    {
        [Tooltip("Weapon Collider uses the existing blade box and ignores custom geometry.")]
        public HitboxKind kind;
        public HitboxAnchor anchor;
        [Tooltip("Position in metres along the anchor's local axes. Positive Z is forward.")]
        public Vector3 offset;
        public Vector3 rotation;
        [Tooltip("Full box dimensions in metres.")]
        public Vector3 size;
        [Min(0f)] public float radius;
        [Tooltip("Total capsule height along local Y, including both rounded ends.")]
        [Min(0f)] public float height;

        [Tooltip("Replace the phase damage window for this shape. Ground impact ignores animation timing.")]
        public bool overrideDamageWindow;
        [Tooltip("Normalized phase time. Equal endpoints disable this shape when overriding.")]
        public AttackWindow damageWindow;

        public AttackWindow DamageWindowFor(AttackWindow phaseDamage) =>
            overrideDamageWindow ? damageWindow : phaseDamage;
    }
}
