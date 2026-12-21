using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PlayerIdle : PlayerState
{
    public PlayerIdle(PlayerManager _player, PlayerStateMachine _stateMachine, string _animBoolName) : base(_player, _stateMachine, _animBoolName)
    {
    }

    public override void AnimationFinishTrigger()
    {
        base.AnimationFinishTrigger();
    }

    public override void AnimationTrigger()
    {
        base.AnimationTrigger();
    }

    public override void DoChecks()
    {
        base.DoChecks();
    }

    public override void Enter()
    {
        base.Enter();

        player.playerLocamotion.rb.linearVelocity = Vector3.zero;

        player.movesManager.ResetAvailableMoves();
    }

    public override void Exit()
    {
        base.Exit();
    }

    public override void LogicUpdate()
    {
        base.LogicUpdate();
        
        if (!player.IsGrounded)
        {
            stateMachine.ChangeState(player.fallState);
        }
        else if (input.ConsumeDodge())
        {
            stateMachine.ChangeState(player.dodgeState);
        }
        else if (player.movesManager.TryStartAttack())
        {
            stateMachine.ChangeState(player.attackState);
        }
        else if (input.jump)
        {
            stateMachine.ChangeState(player.jumpState);
        }
        else if (input.MovementInput != Vector2.zero)
        {
            stateMachine.ChangeState(player.moveState);
        }
        else if (input.defend)
        {
            stateMachine.ChangeState(player.defendState);
        }
    }

    public override void PhysicsUpdate()
    {
        base.PhysicsUpdate();
        player.playerLocamotion.FaceLock();
    }
}
