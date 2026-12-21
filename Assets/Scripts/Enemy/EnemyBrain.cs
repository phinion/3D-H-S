using System;

namespace Enemies
{
    public enum EnemyState { Idle, Pursue, Attack, Recover, Hurt, Defeat }

    // What the enemy knows this tick. Built by the controller from senses and its own bookkeeping.
    public readonly struct EnemyContext
    {
        public readonly bool TargetKnown;
        public readonly float Distance;
        public readonly bool AttackFinished;
        // True while the body is stunned, held in the air or slamming. The brain must stay out of the way.
        public readonly bool Disabled;

        public EnemyContext(bool targetKnown, float distance, bool attackFinished, bool disabled)
        {
            TargetKnown = targetKnown;
            Distance = distance;
            AttackFinished = attackFinished;
            Disabled = disabled;
        }
    }

    // Decides which state the enemy is in. It moves nothing and touches no physics.
    //
    // Idle    -> Pursue   target known
    // Pursue  -> Attack   within reach, Idle when the target is lost
    // Attack  -> Recover  swing finished
    // Recover -> Pursue   recovery time elapsed (Idle when the target is lost)
    // Any     -> Hurt     accepted hit; Hurt -> Pursue/Idle once nothing disables the body
    // Any     -> Defeat   terminal until Reset
    public sealed class EnemyBrain
    {
        readonly float reach;
        readonly float recoverSeconds;
        float entered;
        float clock;

        public EnemyState State { get; private set; } = EnemyState.Idle;
        public float TimeInState => clock - entered;
        public event Action<EnemyState, EnemyState> Changed;

        public EnemyBrain(float reach, float recoverSeconds)
        {
            this.reach = reach;
            this.recoverSeconds = recoverSeconds;
        }

        void Enter(EnemyState next)
        {
            var previous = State;
            State = next;
            entered = clock;
            Changed?.Invoke(previous, next);
        }

        public void Tick(float dt, in EnemyContext context)
        {
            clock += dt;
            switch (State)
            {
                case EnemyState.Idle:
                    if (context.TargetKnown) Enter(EnemyState.Pursue);
                    break;
                case EnemyState.Pursue:
                    if (!context.TargetKnown) Enter(EnemyState.Idle);
                    else if (context.Distance <= reach) Enter(EnemyState.Attack);
                    break;
                case EnemyState.Attack:
                    if (context.AttackFinished) Enter(EnemyState.Recover);
                    break;
                case EnemyState.Recover:
                    if (TimeInState >= recoverSeconds) Enter(context.TargetKnown ? EnemyState.Pursue : EnemyState.Idle);
                    break;
                case EnemyState.Hurt:
                    if (!context.Disabled && TimeInState > 0) Enter(context.TargetKnown ? EnemyState.Pursue : EnemyState.Idle);
                    break;
            }
        }

        // An accepted hit interrupts everything except defeat. Re-entering Hurt restarts it.
        public void Interrupt()
        {
            if (State != EnemyState.Defeat) Enter(EnemyState.Hurt);
        }

        public void Defeat()
        {
            if (State != EnemyState.Defeat) Enter(EnemyState.Defeat);
        }

        public void Reset()
        {
            entered = clock;
            State = EnemyState.Idle;
        }
    }
}
