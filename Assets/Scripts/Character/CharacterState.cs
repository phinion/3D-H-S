using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CharacterState
{
    protected CharacterManager character;
    protected CharacterStateMachine stateMachine;
    protected ICharacterInput input => character.Input;
    protected Animator anim;

    protected bool isAnimationFinished;
    protected bool canCombo;
    protected bool isExitingState;

    protected float startTime;

    protected string animBoolName;

    public CharacterState(CharacterManager _character, CharacterStateMachine _stateMachine, string _animBoolName)
    {
        this.character = _character;
        this.stateMachine = _stateMachine;
        this.animBoolName = _animBoolName;
        anim = this.character.anim;
    }

    public virtual void Enter()
    {
        DoChecks();
        AnimationTrigger();
        startTime = Time.time;

       // Debug.Log(this.ToString());

        isAnimationFinished = false;
        isExitingState = false;
        canCombo = false;
    }

    public virtual void Exit()
    {
        //character.anim.SetBool(animBoolName, false);
        isExitingState = true;
        canCombo = false;
    }

    public virtual void LogicUpdate()
    {
        /*if (!character.locomotion.isGrounded)
        {
            stateMachine.ChangeState(character.fallState);
        }*/
    }

    public virtual void OnCollision(Collision contact) { }

    public virtual void PhysicsUpdate()
    {
        DoChecks();
    }

    public virtual void DoChecks()
    {
        character.locomotion.DoPhysicsChecks();
    }

    public virtual void AnimationTrigger()
    {
        if(!string.IsNullOrEmpty(animBoolName))
        {
            character.anim.SetBool(animBoolName, true);
        }
    }

    public virtual void OnAnimatorMove()
    {
        //override without the base so that values are not added;
        //character.locomotion.RootAnimMove(character.anim.deltaPosition);
    }

    public virtual bool AcceptsAnimationEvent(AnimatorStateInfo source) =>
        !JumpState.IsJumpStart(source.shortNameHash) && !FallState.IsLanding(source.shortNameHash);

    public virtual void AnimationFinishTrigger() 
    {
        isAnimationFinished = true;
        if (!string.IsNullOrEmpty(animBoolName)) character.anim.SetBool(animBoolName, false);
    }

    public virtual void AnimationComboTrigger()
    {
        //character.anim.SetBool("combo", true);
        canCombo = true;
    }

    public bool ExitingState
    {
        get => isExitingState;
    }
}
