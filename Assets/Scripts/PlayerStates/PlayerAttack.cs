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
    private Attack.AttackSO launcher;
    private bool previousGravity;
    private bool lifting;
    private float takeoffY;
    private float riseTime;
    private Vector3 approachVelocity;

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
            useAnimY = currentAttack.useRootY;

            if (currentAttack.isLauncher)
            {
                launcher = currentAttack;
                lifting = false;
                riseTime = 0f;
                approachVelocity = Vector3.zero;
                var body = player.playerLocamotion.rb;
                previousGravity = body.useGravity;
                body.useGravity = false;
                body.linearVelocity = Vector3.zero;
            }
            else
            {
                player.playerLocamotion.DashForward(currentAttack.forwardImpulse);
            }
        }
    }

    public override void Exit()
    {
        base.Exit();

        if (launcher != null)
        {
            var body = player.playerLocamotion.rb;
            body.useGravity = previousGravity;
            body.linearVelocity = Vector3.zero;
            launcher = null;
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

    public override void PhysicsUpdate()
    {
        base.PhysicsUpdate();
        if (launcher == null)
        {
            return;
        }

        var body = player.playerLocamotion.rb;
        if (!lifting)
        {
            if (Progress < launcher.launchStart)
            {
                body.linearVelocity = approachVelocity;
                return;
            }
            lifting = true;
            takeoffY = body.position.y;
        }

        riseTime += Time.fixedDeltaTime;
        var duration = Mathf.Max(Time.fixedDeltaTime, launcher.launchDuration);
        var targetY = takeoffY + Mathf.SmoothStep(0f, launcher.launchHeight, riseTime / duration);
        var maxSpeed = 2f * launcher.launchHeight / duration;
        var speed = Mathf.Clamp((targetY - body.position.y) / Time.fixedDeltaTime, 0f, maxSpeed);
        body.linearVelocity = Vector3.up * speed;
    }

    public override void OnAnimatorMove()
    {
        if (launcher != null)
        {
            approachVelocity = player.anim.velocity;
            approachVelocity.y = 0f;
            return;
        }

        player.playerLocamotion.RootAnimMove(player.anim.deltaPosition, useAnimY);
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
