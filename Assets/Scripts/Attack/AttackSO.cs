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
        
        [Tooltip("Normalized time in the opening clip when higher-priority replacement ends.")]
        [Range(0f, 1f)] public float commitTime;
        public AttackTiming timing = new AttackTiming();
        [Tooltip("Follow-up clips in playback order. Only the last phase can finish the attack.")]
        [SerializeField] private AttackPhaseTiming[] additionalPhases = System.Array.Empty<AttackPhaseTiming>();

        public AttackTiming FinalTiming => additionalPhases.Length == 0
            ? timing
            : additionalPhases[additionalPhases.Length - 1];

        // A smash holds the phase immediately before its landing clip until ground contact.
        public AttackPhaseTiming DiveTiming => IsSmash && additionalPhases.Length >= 2
            ? additionalPhases[additionalPhases.Length - 2] : null;

        public MotionDriver CreateMotion(AttackTiming phase, PlayerManager player)
        {
            if (phase.motion != null) return phase.motion.Create(player);
            // Support unmigrated assets until their phase settings are saved.
            if (phase == DiveTiming) return new DiveMotion { speed = smashSpeed }.Create(player);
            if (IsSmash && phase == FinalTiming) return new StationaryMotion().Create(player);
            if (isLauncher) return new LaunchMotion
                { height = launchHeight, start = launchStart, duration = launchDuration }.Create(player);
            if (suspendGravity || IsSmash) return new SuspendedDriver(player);
            return new RootMotion { forwardImpulse = forwardImpulse, useRootY = useRootY }.Create(player);
        }

        public AttackTiming TimingFor(AnimatorStateInfo state)
        {
            if (state.shortNameHash == Animator.StringToHash(Anim))
            {
                return timing;
            }
            
            foreach (var phase in additionalPhases)
            {
                if (!string.IsNullOrEmpty(phase.animatorTag) && state.IsTag(phase.animatorTag))
                {
                    return phase;
                }
            }
            
            return null;
        }

        [Header("Movement")]
        public float forwardImpulse = 0f;
        public bool useRootY = false;
        [Tooltip("Hold the player in place during this attack and restore gravity on exit.")]
        public bool suspendGravity;
        [Tooltip("Downward speed during a ground smash. Zero disables the dive.")]
        [Min(0f)] public float smashSpeed;
        [Tooltip("Hold the penultimate phase until ground contact. Requires a dive and landing clip.")]
        public bool groundSmash;
        public bool IsSmash => groundSmash || smashSpeed > 0f;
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
