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
            if (reaction != null && reaction.air == AirResponse.Slam) return new HurtPlan("Slam Fall", HurtMotion.Airborne);
            if (reaction != null && reaction.air == AirResponse.Lift) return new HurtPlan("Launch", HurtMotion.Airborne);
            if (reaction != null && reaction.air == AirResponse.Hold) return new HurtPlan("Air", HurtMotion.Airborne);
            if (reaction != null && reaction.knockdown != Knockdown.None) return PickKnockdown(side, reaction, variant);
            // The blend tree lays the sides out as a compass: x is right of the character, y is in front of it.
            Vector2 direction = side switch
            {
                HitSide.Back => new Vector2(0, -1),
                HitSide.Left => new Vector2(-1, 0),
                HitSide.Right => new Vector2(1, 0),
                _ => new Vector2(0, 1)
            };
            return new HurtPlan("Ground", HurtMotion.Stagger, direction.x, direction.y,
                reaction != null && reaction.stun >= BigStun ? 1f : 0f, Mathf.Abs(variant) % 2);
        }

        // There are only front and back knockdowns, so a hit from the side counts as a front one and the body is
        // turned to it. Falling away from a front hit ends face up, falling from behind or on a spear ends face down.
        static HurtPlan PickKnockdown(HitSide side, HitReaction reaction, int variant)
        {
            bool back = side == HitSide.Back;
            bool spear = reaction.knockdown == Knockdown.Spear && !back;
            string clip = reaction.knockdown switch
            {
                Knockdown.Big => " Big",
                Knockdown.Smash => " Smash",
                _ => " Fall"
            };
            return new HurtPlan(spear ? "Spear" : (back ? "Back" : "Front") + clip, HurtMotion.Knockdown,
                variant: Mathf.Abs(variant) % 2, faceDown: back || spear, inPlace: reaction.knockback <= 0);
        }

        // Which way to get up: 1 rolls the way the body faces, -1 rolls the other way, 0 stands up on the spot.
        public static int GetUpRoll(Vector3 forward, Vector3 move)
        {
            forward.y = 0;
            move.y = 0;
            if (move.sqrMagnitude < 0.04f) return 0;
            return Vector3.Dot(forward, move) >= 0 ? 1 : -1;
        }
    }

    // Stagger flinches on its feet, Airborne is off the ground until it lands, Knockdown is a clip that ends on the floor.
    public enum HurtMotion { Stagger, Airborne, Knockdown }

    // What the animator should play: a state, and the blend values that choose the clip inside it.
    public readonly struct HurtPlan
    {
        public readonly string State;
        public readonly HurtMotion Motion;
        public readonly float X, Y, Big, Variant;
        public readonly bool FaceDown, InPlace;

        public HurtPlan(string state, HurtMotion motion, float x = 0, float y = 1, float big = 0, float variant = 0,
            bool faceDown = false, bool inPlace = false)
        {
            State = state;
            Motion = motion;
            X = x;
            Y = y;
            Big = big;
            Variant = variant;
            FaceDown = faceDown;
            InPlace = inPlace;
        }
    }
}
