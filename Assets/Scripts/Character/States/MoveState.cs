using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class MoveState : CharacterState
{
    private bool UseRootAnim = false;
    bool isRun = false;
    bool isWalk = false;
    bool transitionToIdle = false;

    public MoveState(CharacterManager _character, CharacterStateMachine _stateMachine, string _animBoolName) : base(_character, _stateMachine, _animBoolName)
    {
    }
    public override void AnimationFinishTrigger()
    {
        base.AnimationFinishTrigger();

        Vector3 moveDirection = character.locomotion.GetNormalizedMoveDirection();

        // If no movement input, transition to idle
        if (moveDirection.sqrMagnitude > 0)
        {
            stateMachine.ChangeState(character.moveState);
        }
        else
        {
            Debug.Log("NO MOVEMENTE RETURNING TO IDLE");
            stateMachine.ChangeState(character.idleState);
        }
    }

    public override void AnimationComboTrigger()
    {
        base.AnimationComboTrigger();
    }

    public override void OnAnimatorMove()
    {
        if (UseRootAnim)
            character.locomotion.RootAnimMove(character.anim.deltaPosition);
    }

    public override void Enter()
    {
        base.Enter();
        UseRootAnim = false;
        transitionToIdle = false;
        character.movesManager.ResetAvailableMoves();

        input.OnRun += OnRun;
        input.OnWalk += OnWalk;

        OnRun();
        OnWalk();
    }

    void OnRun()
    {
        isRun = input.Run;
    }

    void OnWalk()
    {
        isWalk = input.Walk;
    }

    public override void Exit()
    {
        base.Exit();

        character.anim.SetBool(animBoolName, false);
        transitionToIdle = false;

        input.OnRun -= OnRun;
        input.OnWalk -= OnWalk;
    }

    public override void LogicUpdate()
    {
        base.LogicUpdate();

        if (input.ConsumeDodge())
        {
            stateMachine.ChangeState(character.dodgeState);
        }
        else if (character.movesManager.TryStartAttack())
        {
            stateMachine.ChangeState(character.attackState);
        }
        else if (input.Defend)
        {
            stateMachine.ChangeState(character.defendState);
        }
        else if (input.Move == Vector3.zero && transitionToIdle == false)
        {
            character.anim.SetBool(animBoolName, false);
            UseRootAnim = true;
            transitionToIdle = true;
        }
        else if (input.Move != Vector3.zero && UseRootAnim == true)
        {
            character.anim.SetBool(animBoolName, true);
            UseRootAnim = false;
            transitionToIdle = false;
        }
        else if (input.Jump && character.locomotion.isGrounded)
        {
            stateMachine.ChangeState(character.jumpState);
        }
    }

    public override void PhysicsUpdate()
    {
        base.PhysicsUpdate();

        /*if (transitionToIdle)
        {
            float movementMultiplier = character.anim.GetFloat("MovementMultiplier");
            var speed = character.locomotion.runningSpeed * movementMultiplier;
            character.locomotion.HandleMovement(speed, true);
            return;
        }
        */

        if (isRun)
        {
            character.locomotion.HandleMovement(character.locomotion.runningSpeed);
            character.locomotion.HandleRotation(faceLock: false);
        }
        else if (isWalk)
        {
            character.locomotion.HandleAllMovement(character.locomotion.walkingSpeed);
        }
        else
        {
            character.locomotion.HandleAllMovement(character.locomotion.movementSpeed);
        }

    }

    bool AreVectorsFacingAway(Vector3 vector1, Vector3 vector2, float angleThreshold = 135f)
    {
        vector1.Normalize();
        vector2.Normalize();

        float dotProduct = Vector3.Dot(vector1, vector2);
        float angle = Mathf.Acos(dotProduct) * Mathf.Rad2Deg;
        return angle > (180f - angleThreshold);
    }

}
