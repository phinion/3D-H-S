using UnityEngine;

public class PlayerJump : PlayerState
{
    public bool canDoubleJump = true;
    private static readonly int JumpStart = Animator.StringToHash("Jump Start");
    private static readonly int DoubleStart = Animator.StringToHash("Double Jump Start");

    public static bool IsJumpStart(int source) => source == JumpStart || source == DoubleStart;
    public bool IsTakeoff(int source) => source == (canDoubleJump ? JumpStart : DoubleStart);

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
        if (canCombo) return;
        base.AnimationComboTrigger();

        player.playerLocamotion.Jump();
    }

    public override bool AcceptsAnimationEvent(AnimatorStateInfo source) =>
        IsTakeoff(source.shortNameHash);

    public override void AnimationFinishTrigger()
    {
        isAnimationFinished = true;

        stateMachine.ChangeState(player.fallState);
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
            anim.SetTrigger("doubleJump");
        }
    }

    public override void Exit()
    {
        anim.ResetTrigger("doubleJump");
        base.Exit();
    }

    public override void LogicUpdate()
    {
        base.LogicUpdate();
        var movement = player.playerLocamotion;
        if (movement.JumpPending)
        {
            return;
        }

        var clip = anim.IsInTransition(0) ? anim.GetNextAnimatorStateInfo(0) : anim.GetCurrentAnimatorStateInfo(0);
        bool missedFinish = IsTakeoff(clip.shortNameHash)
            ? clip.normalizedTime >= 1f
            : Time.time - startTime > 0.15f;
        if ((canCombo && movement.isGrounded) || missedFinish)
        {
            if (!IsTakeoff(clip.shortNameHash) && !canCombo)
            {
                anim.SetBool(animBoolName, false);
            }
            
            stateMachine.ChangeState(player.fallState);
        }
        else if (canCombo && !movement.isGrounded && player.movesManager.TryStartAttack())
        {
            stateMachine.ChangeState(player.attackState);
        }
    }
}
