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

        // Variant rotates through the clips for that hit so repeated hits do not look identical.
        public static string Pick(HitSide side, HitReaction reaction, int variant)
        {
            if (reaction != null && reaction.air == AirResponse.Slam) return "Hurt Slam";
            if (reaction != null && reaction.air != AirResponse.None) return "Hurt Air";
            bool big = reaction != null && reaction.stun >= BigStun;
            switch (side)
            {
                case HitSide.Back: return "Hurt Back Small " + Letter(variant, 2);
                case HitSide.Left: return "Hurt Left Small " + Letter(variant, 2);
                case HitSide.Right: return "Hurt Right Small " + Letter(variant, 2);
                default: return big ? "Hurt Front Big " + Letter(variant, 2) : "Hurt Front Small " + Letter(variant, 3);
            }
        }

        static char Letter(int variant, int count) => (char)('A' + Mathf.Abs(variant) % count);
    }
}
