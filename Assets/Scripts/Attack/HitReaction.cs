using System;
using UnityEngine;

namespace Attack
{
    public enum AirResponse { None, Lift, Hold, Slam }

    // How a grounded hit puts the body on the floor. Launchers and slams knock down by themselves.
    // Append only: assets store the number.
    public enum Knockdown
    {
        None,
        // Loses its footing and drops where it stood.
        Fall,
        // Thrown several metres.
        Big,
        // Beaten straight into the ground.
        Smash,
        // Run through: folds over and falls on its face.
        Spear
    }

    // Which defences a hit ignores. Use sparingly: every bypass needs a clear tell in the attack.
    [Flags]
    public enum DefenseBypass
    {
        None = 0,
        // Lands through dodge invulnerability, for example a wide ground slam.
        Invulnerability = 1,
        // Cannot be blocked. Guard does nothing against it.
        Guard = 2,
        // Cannot be parried, but can still be blocked.
        Parry = 4
    }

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
        public DefenseBypass bypass;
        [Tooltip("Knocks a grounded target off its feet. With zero knockback, Smash and Spear drop it on the spot.")]
        public Knockdown knockdown;
    }
}
