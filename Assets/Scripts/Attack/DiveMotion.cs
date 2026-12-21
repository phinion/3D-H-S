using System;
using UnityEngine;

namespace Attack
{
    [Serializable]
    public sealed class DiveMotion : AttackMotion
    {
        [Min(0.1f)] public float speed = 24;
        public override MotionDriver Create(CharacterManager player) => new Driver(player, speed);

        sealed class Driver : SuspendedDriver
        {
            readonly float speed;
            bool landed;
            public Driver(CharacterManager player, float speed) : base(player) => this.speed = speed;

            public override bool AllowCorrection => false;
            public override void Tick(float progress, float dt)
            {
                if (!landed) Body.SetVelocity(Vector3.down * speed);
            }

            public override void Contact(Collision contact, AttackTiming phase)
            {
                if (landed) return;
                for (int i = 0; i < contact.contactCount; i++)
                {
                    if (contact.GetContact(i).normal.y < 0.5f) continue;
                    landed = true;
                    Body.RestoreGravity();
                    Player.Feedback.Impact(contact.GetContact(i).point);
                    if (phase.damageOnImpact)
                        Player.hitbox.CheckHit(phase.ImpactShapes, Player.transform);
                    Player.AirActions.Land();
                    Player.anim.SetBool("smashLanded", true);
                    return;
                }
            }
        }
    }
}
