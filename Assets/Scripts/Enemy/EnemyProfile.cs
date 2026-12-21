using Attack;
using UnityEngine;

namespace Enemies
{
    // Everything that makes one enemy type differ from another. Shared assets are never written at runtime.
    [CreateAssetMenu(fileName = "EnemyProfile", menuName = "Moves/Enemy Profile")]
    public sealed class EnemyProfile : ScriptableObject
    {
        [Header("Body")]
        [Min(1), Tooltip("Zero would make the enemy immortal. Use the practice dummy for that.")] public int maxHealth = 60;
        [Min(0), Tooltip("Hits weaker than this still hurt but do not interrupt the enemy.")] public int resistance;
        [Range(0, 1)] public float knockbackResistance;
        [Min(0)] public float moveSpeed = 3.5f;

        [Header("Awareness")]
        [Min(1)] public float sightRange = 12f;
        [Range(10, 180)] public float sightHalfAngle = 70f;
        [Min(0)] public float awarenessRadius = 3f;
        [Min(0), Tooltip("How long the last seen position stays valid once the player is hidden.")] public float loseSeconds = 3f;

        [Header("Attack")]
        public AttackSO attack;
        [Min(0)] public int damage = 10;
        [Min(0.5f), Tooltip("Distance at which the swing starts. Hit shapes scale to match the authored reach.")] public float reach = 1.6f;
        [Min(0.2f), Tooltip("Whole swing in seconds. Windup, damage and recovery follow the attack's timing windows.")] public float attackSeconds = 1.4f;
        [Min(0)] public float recoverSeconds = 0.8f;

        public float ReachScale => reach / EnemyAttackRunner.AuthoredReach;
    }
}
