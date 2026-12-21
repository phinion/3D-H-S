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
        public FeedbackSettings feedback = new FeedbackSettings();
        [Tooltip("Rotate toward the locked enemy and close a short gap during startup.")]
        public bool trackTarget = true;
        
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

        [Tooltip("Hold the penultimate phase until ground contact. Requires a dive and landing clip.")]
        public bool groundSmash;
        public bool IsSmash => groundSmash;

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
