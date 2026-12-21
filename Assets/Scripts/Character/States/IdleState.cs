using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class IdleState : CharacterState
{
    public IdleState(CharacterManager _character, CharacterStateMachine _stateMachine, string _animBoolName) : base(_character, _stateMachine, _animBoolName)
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

        character.locomotion.rb.linearVelocity = Vector3.zero;

        character.movesManager.ResetAvailableMoves();
    }

    public override void Exit()
    {
        base.Exit();
    }

    public override void LogicUpdate()
    {
        base.LogicUpdate();
        
        if (!character.IsGrounded)
        {
            stateMachine.ChangeState(character.fallState);
        }
        else if (input.ConsumeDodge())
        {
            stateMachine.ChangeState(character.dodgeState);
        }
        else if (character.movesManager.TryStartAttack())
        {
            stateMachine.ChangeState(character.attackState);
        }
        else if (input.Jump)
        {
            stateMachine.ChangeState(character.jumpState);
        }
        else if (input.Move != Vector3.zero)
        {
            stateMachine.ChangeState(character.moveState);
        }
        else if (input.Defend)
        {
            stateMachine.ChangeState(character.defendState);
        }
    }

    public override void PhysicsUpdate()
    {
        base.PhysicsUpdate();
        character.locomotion.FaceLock();
    }
}
