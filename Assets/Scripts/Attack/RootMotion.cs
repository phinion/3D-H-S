using System;

namespace Attack
{
    [Serializable]
    public sealed class RootMotion : AttackMotion
    {
        public float forwardImpulse;
        public bool useRootY;

        public override MotionDriver Create(CharacterManager player) => new Driver(player, this);

        private sealed class Driver : MotionDriver
        {
            readonly RootMotion settings;
            public Driver(CharacterManager player, RootMotion settings) : base(player) => this.settings = settings;
            public override bool AllowCorrection => settings.forwardImpulse == 0;
            public override void Enter() => Body.DashForward(settings.forwardImpulse);
            public override void Animate() => Body.RootAnimMove(Player.anim.deltaPosition, settings.useRootY);
        }
    }
}
