using System;
using UnityEngine;

namespace Attack
{
    [Serializable]
    public sealed class DashMotion : AttackMotion
    {
        [Min(0)] public float distance = 2.26f;
        [Min(0.01f)] public float initialSpeed = 34f;

        public override MotionDriver Create(CharacterManager player) => new Driver(player, this);

        public static float TravelLimit(float maximum, float gap, float standOff) =>
            Mathf.Clamp(gap - standOff, 0, maximum);

        sealed class Driver : MotionDriver
        {
            readonly DashMotion settings;
            Vector3 heading;
            Transform target;
            float remaining;

            public Driver(CharacterManager player, DashMotion settings) : base(player) => this.settings = settings;

            public override void Enter()
            {
                target = Player.movesManager.CurrentAttack.trackTarget ? Body.AttackTarget : null;
                heading = Body.GetNormalizedMoveDirection();
                if (heading == Vector3.zero) heading = Player.transform.forward;
                remaining = settings.distance;
                Aim();
                StopDrift();
            }

            void StopDrift() => Body.SetVelocity(Vector3.up * Body.rb.linearVelocity.y);

            void Aim()
            {
                if (!target) return;
                var delta = Vector3.ProjectOnPlane(target.position - Body.rb.position, Vector3.up);
                remaining = TravelLimit(remaining, delta.magnitude, Body.strikeDistance);
                if (delta.sqrMagnitude > 0.001f) heading = delta.normalized;
            }

            public override void Tick(float progress, float dt)
            {
                if (remaining <= 0) return;
                if (!ReferenceEquals(target, null) && (!target || Body.AttackTarget != target))
                {
                    remaining = 0;
                    return;
                }
                Aim();
                float speed = settings.initialSpeed * Mathf.Sqrt(remaining / settings.distance);
                float step = Mathf.Min(remaining, speed * dt);
                if (step <= 0) return;
                if (Body.rb.SweepTest(heading, out var hit, step, QueryTriggerInteraction.Ignore))
                {
                    step = Mathf.Max(0, hit.distance - 0.02f);
                    remaining = step;
                }
                Body.rb.MovePosition(Body.rb.position + heading * step);
                remaining -= step;
            }
        }
    }
}
