using System;
using UnityEngine;

namespace Attack
{
    [Serializable]
    public sealed class LaunchMotion : AttackMotion
    {
        [Min(0)] public float height = 4.5f;
        [Range(0, 1)] public float start = 0.234f;
        [Min(0.02f)] public float duration = 0.28f;
        public override MotionDriver Create(CharacterManager player) => new Driver(player, this);

        sealed class Driver : SuspendedDriver
        {
            readonly LaunchMotion settings;
            Vector3 approach;
            float takeoff, elapsed;
            bool lifting;

            public Driver(CharacterManager player, LaunchMotion settings) : base(player) => this.settings = settings;
            public override bool AllowCorrection => !lifting;
            public override bool CanBufferAirChain => lifting && !CanStartAirChain;
            public override bool CanStartAirChain => lifting && elapsed >= settings.duration;

            public override void Animate() => approach = Vector3.ProjectOnPlane(Player.anim.velocity, Vector3.up);

            public override void Tick(float progress, float dt)
            {
                if (!lifting)
                {
                    if (progress < settings.start)
                    {
                        Body.SetVelocity(approach);
                        return;
                    }
                    lifting = true;
                    takeoff = Body.Height;
                }
                elapsed += dt;
                float duration = Mathf.Max(dt, settings.duration);
                float target = takeoff + Mathf.SmoothStep(0, settings.height, elapsed / duration);
                float speed = Mathf.Clamp((target - Body.Height) / dt, 0, 2 * settings.height / duration);
                Body.SetVelocity(Vector3.up * speed);
            }
        }
    }
}
