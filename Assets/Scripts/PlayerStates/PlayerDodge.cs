using UnityEngine;

public class PlayerDodge : PlayerState
{
    Vector3 direction;
    float duration, speed, elapsed;
    int spinHash;
    bool spinStarted;
    static readonly int Left = Animator.StringToHash("Left Dodge");
    static readonly int Right = Animator.StringToHash("Right Dodge");
    public int InterruptedAttackHash { get; private set; }


    public PlayerDodge(PlayerManager _player, PlayerStateMachine _stateMachine, string _animBoolName) : base(_player, _stateMachine, _animBoolName)
    {
    }

    public override bool AcceptsAnimationEvent(AnimatorStateInfo source) =>
        source.shortNameHash != InterruptedAttackHash &&
        (source.IsName("Left Dodge") || source.IsName("Right Dodge") ||
         source.IsName("Front Dodge") || source.IsName("Back Dodge"));

    public override void AnimationFinishTrigger() => isAnimationFinished = true;

    public override void AnimationTrigger()
    {
        anim.SetTrigger(animBoolName);
    }

    public override void Enter()
    {
        var interrupted = player.movesManager.CurrentAttack;
        InterruptedAttackHash = interrupted == null ? 0 : Animator.StringToHash(interrupted.Anim);
        player.movesManager.ResetAvailableMoves();
        base.Enter();

        var body = player.playerLocamotion;
        direction = body.GetNormalizedMoveDirection();
        if (direction == Vector3.zero) direction = -player.transform.forward;
        var local = player.transform.InverseTransformDirection(direction);
        bool side = Mathf.Abs(local.x) >= Mathf.Abs(local.z);
        int clip = side ? (local.x < 0 ? 2 : 3) : (local.z > 0 ? 0 : 1);
        anim.SetInteger("comboCount", clip);
        spinHash = side ? (local.x < 0 ? Left : Right) : 0;
        spinStarted = false;
        duration = side ? body.spinDuration : body.rollDuration;
        speed = body.dodgeForce * (side ? body.spinSpeedMultiplier : 1);
        elapsed = 0;
    }

    public override void PhysicsUpdate()
    {
        base.PhysicsUpdate();
        var body = player.playerLocamotion;
        if (!input.run) body.FaceLock();
        float remaining = 1 - Mathf.Clamp01(elapsed / duration);
        body.SetVelocity(direction * (speed * remaining * remaining) + Vector3.up * body.rb.linearVelocity.y);
        elapsed += Time.fixedDeltaTime;
    }

    public override void LogicUpdate()
    {
        // The burst ends before the spin. Keep the final poses even after speed reaches zero.
        if (spinHash != 0)
        {
            var state = anim.GetCurrentAnimatorStateInfo(0);
            if (anim.IsInTransition(0) && anim.GetNextAnimatorStateInfo(0).shortNameHash == spinHash)
                state = anim.GetNextAnimatorStateInfo(0);

            if (state.shortNameHash == spinHash)
            {
                spinStarted = true;
                if (state.normalizedTime < 1f && !isAnimationFinished) return;
            }
            else if (!spinStarted && elapsed < duration) return;
        }
        else if (elapsed < duration && !isAnimationFinished) return;
        bool moving = input.MovementInput != Vector2.zero;
        anim.CrossFadeInFixedTime(moving ? "Base Layer.Move.Movement" : "Base Layer.Idle", spinHash != 0 ? 0.1f : 0.07f);
        stateMachine.ChangeState(moving ? player.moveState : player.idleState);
    }

    public override void Exit()
    {
        base.Exit();
        anim.ResetTrigger(animBoolName);
        anim.SetInteger("comboCount", 0);
        var body = player.playerLocamotion;
        body.SetVelocity(Vector3.up * body.rb.linearVelocity.y);
    }
}
