using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PlayerDodge : PlayerState
{
    Vector3 direction;
    float duration, speed, elapsed;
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
        duration = side ? body.spinDuration : body.rollDuration;
        speed = body.dodgeForce * (side ? body.spinSpeedMultiplier : 1);
        elapsed = 0;
    }

    public override void PhysicsUpdate()
    {
        base.PhysicsUpdate();
        var body = player.playerLocamotion;
        float remaining = 1 - Mathf.Clamp01(elapsed / duration);
        body.SetVelocity(direction * (speed * remaining * remaining) + Vector3.up * body.rb.linearVelocity.y);
        elapsed += Time.fixedDeltaTime;
    }

    public override void LogicUpdate()
    {
        if (elapsed < duration && !isAnimationFinished) return;
        bool moving = input.MovementInput != Vector2.zero;
        anim.CrossFadeInFixedTime(moving ? "Base Layer.Movement" : "Base Layer.Idle", 0.07f);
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
