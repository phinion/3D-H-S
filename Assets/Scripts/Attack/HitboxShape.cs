using System;
using UnityEngine;

namespace Attack
{
    public enum HitboxKind { WeaponCollider, Box, Sphere, Capsule }
    public enum HitboxAnchor { Player, Weapon }

    [Serializable]
    public struct HitboxShape
    {
        [Tooltip("Weapon Collider uses the existing blade box and ignores the custom settings.")]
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
    }
}
