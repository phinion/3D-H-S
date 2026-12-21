using Attack;
using UnityEngine;

namespace Enemies
{
    public enum HitSide { Front, Back, Left, Right }

    // Chooses which hurt clip a hit plays. Pure, so the choice can be tested without an Animator.
    public static class HurtAnimations
    {
        // A hit this long in stun is a heavy one and gets the big stagger from the front.
        public const float BigStun = 0.45f;

        // Which side of the character the attacker is on, on the ground plane.
        public static HitSide SideOf(Vector3 forward, Vector3 toAttacker)
        {
            forward.y = 0;
            toAttacker.y = 0;
            if (forward.sqrMagnitude < 0.0001f || toAttacker.sqrMagnitude < 0.0001f) return HitSide.Front;
            float angle = Vector3.SignedAngle(forward, toAttacker, Vector3.up);
            if (Mathf.Abs(angle) <= 45f) return HitSide.Front;
            if (Mathf.Abs(angle) >= 135f) return HitSide.Back;
            return angle > 0 ? HitSide.Right : HitSide.Left;
        }

        // Variant alternates between the two takes of each clip so repeated hits do not look identical.
        public static HurtPlan Pick(HitSide side, HitReaction reaction, int variant)
        {
            if (reaction != null && reaction.air == AirResponse.Slam) return new HurtPlan("Slam");
            if (reaction != null && reaction.air != AirResponse.None) return new HurtPlan("Air");
            // The blend tree lays the sides out as a compass: x is right of the character, y is in front of it.
            Vector2 direction = side switch
            {
                HitSide.Back => new Vector2(0, -1),
                HitSide.Left => new Vector2(-1, 0),
                HitSide.Right => new Vector2(1, 0),
                _ => new Vector2(0, 1)
            };
            return new HurtPlan("Ground", direction.x, direction.y,
                reaction != null && reaction.stun >= BigStun ? 1f : 0f, Mathf.Abs(variant) % 2);
        }
    }

    // What the hurt sub-state machine should play: a state, and the blend values that choose the clip inside it.
    public readonly struct HurtPlan
    {
        public readonly string State;
        public readonly float X, Y, Big, Variant;

        public HurtPlan(string state, float x = 0, float y = 1, float big = 0, float variant = 0)
        {
            State = state;
            X = x;
            Y = y;
            Big = big;
            Variant = variant;
        }
    }
}
