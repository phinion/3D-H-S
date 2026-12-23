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
        [Tooltip("What it can do. Empty means single light attacks at the reach below.")]
        public EnemyAction[] actions = System.Array.Empty<EnemyAction>();
        [Min(0.5f), Tooltip("Light attack distance, only used when there are no actions.")] public float reach = 1.6f;
        [Min(0), Tooltip("Stands still this long after attacking. This is the player's opening.")] public float recoverSeconds = 0.8f;

        [Header("Between attacks")]
        [Min(0.5f), Tooltip("Distance it circles at.")] public float spacing = 3f;
        [Min(0), Tooltip("Shortest time it circles before attacking again.")] public float minCircleSeconds = 0.4f;
        [Min(0), Tooltip("Longest time it circles before attacking again.")] public float maxCircleSeconds = 1.4f;
    }
}
