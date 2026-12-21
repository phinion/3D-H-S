using UnityEngine;

namespace Enemies
{
    // What makes one AI-driven character differ from another: how tough it is, what it notices and when
    // it decides to swing. Moves, speed and animation belong to the character itself.
    [CreateAssetMenu(fileName = "EnemyProfile", menuName = "Moves/Enemy Profile")]
    public sealed class EnemyProfile : ScriptableObject
    {
        [Header("Body")]
        [Min(1)] public int maxHealth = 60;
        [Min(0), Tooltip("Hits weaker than this still hurt but do not interrupt.")] public int resistance;
        [Range(0, 1)] public float knockbackResistance;

        [Header("Awareness")]
        [Min(1)] public float sightRange = 12f;
        [Range(10, 180)] public float sightHalfAngle = 70f;
        [Min(0)] public float awarenessRadius = 3f;
        [Min(0), Tooltip("How long the last seen position stays valid once the target is hidden.")] public float loseSeconds = 3f;

        [Header("Attack")]
        [Min(0.5f), Tooltip("Distance at which it presses attack.")] public float reach = 1.6f;
        [Min(0), Tooltip("Pause after a swing before it closes in again.")] public float recoverSeconds = 0.8f;
    }
}
