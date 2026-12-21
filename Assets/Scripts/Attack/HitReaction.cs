using System;
using UnityEngine;

namespace Attack
{
    public enum AirResponse { None, Lift, Hold, Slam }

    [Serializable]
    public sealed class HitReaction
    {
        [Tooltip("Zero uses the player's base damage.")]
        [Min(0)] public int damage;
        [Min(0)] public float knockback = 1.4f;
        [Min(0)] public float stun = 0.16f;
        [Min(0)] public int strength = 1;
        public AirResponse air;
        [Min(0.01f)] public float holdSeconds = 0.85f;
        [Min(0.1f)] public float slamSpeed = 24f;
    }
}
