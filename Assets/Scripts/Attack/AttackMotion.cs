using System;
using UnityEngine;

namespace Attack
{
    // Serialized settings create a separate driver each time a phase is entered.
    [Serializable]
    public abstract class AttackMotion
    {
        public abstract MotionDriver Create(PlayerManager player);
    }

    // No root displacement or gravity override during planted recovery.
    [Serializable]
    public sealed class StationaryMotion : AttackMotion
    {
        public override MotionDriver Create(PlayerManager player) => new Driver(player);
        sealed class Driver : MotionDriver
        {
            public Driver(PlayerManager player) : base(player) { }
        }
    }

    public abstract class MotionDriver
    {
        protected readonly PlayerManager Player;
        protected PlayerLocamotion Body => Player.playerLocamotion;
        protected MotionDriver(PlayerManager player) => Player = player;
        public virtual bool AllowCorrection => false;
        public virtual bool CanBufferAirChain => false;
        public virtual bool CanStartAirChain => false;
        public virtual bool ControlsGravity => false;
        public virtual void Enter() { }
        public virtual void Animate() { }
        public virtual void Tick(float progress, float dt) { }
        public virtual void Contact(Collision contact, AttackTiming phase) { }
        public virtual void Exit() { }
    }
}
