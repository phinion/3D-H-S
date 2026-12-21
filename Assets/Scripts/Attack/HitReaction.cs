using System;
using UnityEngine;

namespace Attack
{
    [Serializable]
    public sealed class HitReaction
    {
        [Tooltip("Zero uses the player's base damage.")]
        [Min(0)] public int damage;
        [Min(0)] public float knockback = 1.4f;
        [Min(0)] public float stun = 0.16f;
        [Min(0)] public int strength = 1;
    }
}
