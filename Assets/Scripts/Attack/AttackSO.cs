using System.Collections.Generic;
using Moves;
using UnityEngine;

namespace Attack
{
    [CreateAssetMenu(fileName = "Attack", menuName = "Moves/Attack")]
    public class AttackSO : ScriptableObject
    {
        public string Name;
        public string Anim;
        
        [Header("Attack selection")]
        public int priority;
        
        [Tooltip("Normalized time when hit checks begin and startup replacement ends.")]
        [Range(0f, 1f)] public float damageStart;
        
        [Tooltip("Normalized interval for accepting the next combo input.")]
        [Range(0f, 1f)] public float bufferStart = 0.2f;
        [Range(0f, 1f)] public float bufferEnd = 1f;

        [Header("Movement")]
        public bool MaintainMomentum;
        public float forwardImpulse = 0f;
        public bool useRootY = false;
        [Tooltip("Hold the player in place during this attack and restore gravity on exit.")]
        public bool suspendGravity;
        [Tooltip("Downward speed during a ground smash. Zero disables the dive.")]
        [Min(0f)] public float smashSpeed;
        public bool IsSmash => smashSpeed > 0f;
        public bool isLauncher = false;
        [Tooltip("Vertical distance above the takeoff point, in world units.")]
        [Min(0f)] public float launchHeight = 4.5f;
        [Tooltip("Normalized attack time when the player leaves the ground.")]
        [Range(0f, 1f)] public float launchStart = 0.234f;
        [Tooltip("Time in seconds from takeoff to the peak.")]
        [Min(0.02f)] public float launchDuration = 0.28f;
        [SerializeField] private List<BaseInputType> requiredInputs;

        public bool ExistsIn(AttackPress press)
        {
            if (requiredInputs == null || requiredInputs.Count == 0)
            {
                return false;
            }
            foreach (var requirement in requiredInputs)
            {
                if (requirement is AttackInput button)
                {
                    if (button.requiredAttackType != press.Button)
                    {
                        return false;
                    }
                }
                else if (requirement is InputType modifier)
                {
                    bool matches = modifier.RequiredValue switch
                    {
                        "backward" => press.Direction.y < -0.5f,
                        "forward" => press.Direction.y > 0.5f,
                        "run" => press.Running,
                        "dodge" => press.Dodging,
                        "airborne" => press.Airborne,
                        "grounded" => !press.Airborne,
                        _ => false
                    };
                    if (!matches)
                    {
                        return false;
                    }
                }
                else return false;
            }
            return true;
        }
    }
}
