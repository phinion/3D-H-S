using System;

namespace Attack
{
    [Serializable]
    public sealed class SuspendMotion : AttackMotion
    {
        public override MotionDriver Create(CharacterManager player) => new SuspendedDriver(player);
    }

    public class SuspendedDriver : MotionDriver
    {
        public SuspendedDriver(CharacterManager player) : base(player) { }
        public override bool AllowCorrection => true;
        public override bool ControlsGravity => true;
        public override void Enter() => Body.Suspend();
        public override void Exit() => Body.RestoreGravity();
    }
}
