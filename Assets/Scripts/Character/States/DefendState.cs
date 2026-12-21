using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class DefendState : CharacterState
{
    public DefendState(CharacterManager _character, CharacterStateMachine _stateMachine, string _animBoolName) : base(_character, _stateMachine, _animBoolName)
    {
    }

    public float StartTime => startTime;

    public override void AnimationFinishTrigger()
    {
        base.AnimationFinishTrigger();

        stateMachine.ChangeState(character.idleState);
    }

    public override void Enter()
    {
        base.Enter();
    }

    public override void Exit()
    {
        base.Exit();

        character.anim.SetInteger("comboCount", 0);
    }

    public override void LogicUpdate()
    {
        base.LogicUpdate();

        if (!input.Defend)
        {
            character.anim.SetInteger("comboCount",1);
        }
    }
    
    public override void OnAnimatorMove()
    {
        character.locomotion.RootAnimMove(character.anim.deltaPosition);
    }
}
