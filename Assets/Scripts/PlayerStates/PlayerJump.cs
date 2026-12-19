using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PlayerJump : PlayerState
{
    public bool canDoubleJump = true;

    public void RefreshOnLanding()
    {
        canDoubleJump = true;
        player.movesManager.RefreshAirCombo();
    }

    public PlayerJump(PlayerManager _player, PlayerStateMachine _stateMachine, string _animBoolName) : base(_player, _stateMachine, _animBoolName)
    {
    }

    public override void AnimationComboTrigger()
    {
        base.AnimationComboTrigger();

        player.playerLocamotion.Jump();
    }

    public override void AnimationFinishTrigger()
    {
        isAnimationFinished = true;

        stateMachine.ChangeState(player.fallState);
    }

    public override void DoChecks()
    {
        base.DoChecks();
    }

    public override void Enter()
    {
        base.Enter();
        input.jump = false;
        player.movesManager.RefreshAirCombo();

        if (canDoubleJump)
        {
            player.playerLocamotion.CaptureTakeoffMomentum();
        }
        else
        {
            player.anim.SetInteger("comboCount", 1);
        }
    }

    public override void Exit()
    {
        base.Exit();
    }

    public override void LogicUpdate()
    {
        base.LogicUpdate();
        if (canCombo && !player.playerLocamotion.isGrounded && player.movesManager.TryStartAttack())
        {
            stateMachine.ChangeState(player.attackState);
        }
    }

    public override void PhysicsUpdate()
    {
        base.PhysicsUpdate();
    }
}
