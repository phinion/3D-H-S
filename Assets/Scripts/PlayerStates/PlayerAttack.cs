using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PlayerAttack : PlayerState
{

    private bool committed;
    private int attackHash;
    private float Progress
    {
        get
        {
            var state = anim.IsInTransition(0)
                ? anim.GetNextAnimatorStateInfo(0)
                : anim.GetCurrentAnimatorStateInfo(0);
            return state.shortNameHash == attackHash ? Mathf.Clamp01(state.normalizedTime) : 0f;
        }
    }

    bool useAnimY = false;
    bool gravityDisabled = false;

    public PlayerAttack(PlayerManager _player, PlayerStateMachine _stateMachine, string _animBoolName) : base(_player, _stateMachine, _animBoolName)
    {
    }

    public override void Enter()
    {
        player.objectsHit.Clear();
        attackHash = Animator.StringToHash(player.movesManager.CurrentAttack.Anim);
        committed = false;
        base.Enter();
        committed = player.movesManager.CurrentAttack.damageStart <= 0f;

        var currentAttack = player.movesManager.CurrentAttack;
        if (currentAttack != null)
        {
            player.playerLocamotion.DashForward(currentAttack.forwardImpulse);

            useAnimY = currentAttack.useRootY;

            if (currentAttack.isLauncher)
            {
                gravityDisabled = true;
                player.playerLocamotion.rb.useGravity = false;
                player.playerLocamotion.rb.linearVelocity = Vector3.zero;
            }
        }
    }

    public override void Exit()
    {
        base.Exit();

        if (gravityDisabled)
        {
            gravityDisabled = false;
            player.playerLocamotion.rb.useGravity = true;
        }

        player.anim.ResetTrigger(animBoolName);
    }

    public override void AnimationFinishTrigger()
    {
        isAnimationFinished = true;

        stateMachine.ChangeState(player.idleState);
    }

    public override void AnimationTrigger()
    {
        player.anim.SetTrigger(animBoolName);
    }


    public override void DoChecks()
    {
        base.DoChecks();

        if (committed && !canCombo && !isExitingState)
        {
            player.hitbox.CheckHit();
        }
    }

    public override void OnAnimatorMove()
    {
        if (player.movesManager.CurrentAttack is not null)
        {
            var currentAttack = player.movesManager.CurrentAttack;

            if (currentAttack.isLauncher && gravityDisabled && !canCombo)
            {
                Vector3 launchVelocity = new Vector3(0, currentAttack.launchForceY, 0);
                float verticalCurveValue = player.anim.GetFloat("VerticalCurve");
                player.playerLocamotion.rb.linearVelocity = launchVelocity * verticalCurveValue;
            }
        }

        Vector3 movement = player.anim.deltaPosition;
        movement.y = useAnimY ? movement.y : 0;
        player.playerLocamotion.RootAnimMove(movement, useAnimY);
    }

    public override void LogicUpdate()
    {
        base.LogicUpdate();

        var moves = player.movesManager;
        float progress = Progress;
        committed |= canCombo || progress >= moves.CurrentAttack.damageStart;

        if (canCombo && input.ConsumeDodge())
        {
            stateMachine.ChangeState(player.dodgeState);
        }
        else if (moves.TrySelectAttack(progress, !committed, canCombo))
        {
            stateMachine.ChangeState(this);
        }
        else if (canCombo && moves.CurrentAttack.MaintainMomentum && input.MovementInput != Vector2.zero)
        {
            anim.CrossFade("Movement", 0.2f);
            stateMachine.ChangeState(player.moveState);
        }
    }
}
