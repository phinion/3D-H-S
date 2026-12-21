using UnityEngine;

public class PlayerFall : PlayerState
{
    private static readonly int Land = Animator.StringToHash("Land");
    private static readonly int JumpEnd = Animator.StringToHash("Jump End");
    private static readonly int DoubleEnd = Animator.StringToHash("Double Jump End");
    private const float Recovery = 0.08f;
    private bool landing;
    private float landingStart;

    public static bool IsLanding(int source) => source == Land || source == JumpEnd || source == DoubleEnd;

    public PlayerFall(PlayerManager _player, PlayerStateMachine _stateMachine, string _animBoolName) : base(_player, _stateMachine, _animBoolName)
    {
    }

    public override bool AcceptsAnimationEvent(AnimatorStateInfo source) =>
        IsLanding(source.shortNameHash);

    public override void AnimationFinishTrigger()
    {
        if (!landing || !player.playerLocamotion.isGrounded) return;
        base.AnimationFinishTrigger();
    }

    // Start the next animation in Update, outside the landing clip's event callback.
    private void FinishLanding()
    {
        if (input.ConsumeDodge()) stateMachine.ChangeState(player.dodgeState);
        else if (player.movesManager.TryStartAttack()) stateMachine.ChangeState(player.attackState);
        else if (input.Jump) stateMachine.ChangeState(player.jumpState);
        else if (input.MovementInput != Vector2.zero)
        {
            anim.CrossFadeInFixedTime("Base Layer.Move.Movement", 0.08f, 0, 0);
            stateMachine.ChangeState(player.moveState);
        }
        else
        {
            anim.CrossFadeInFixedTime("Base Layer.Idle", 0.08f, 0, 0);
            stateMachine.ChangeState(player.idleState);
        }
    }

    public override void Enter()
    {
        landing = false;
        base.Enter();
    }

    public override void LogicUpdate()
    {
        base.LogicUpdate();

        if (player.playerLocamotion.isGrounded)
        {
            player.movesManager.BufferOpening(0.35f);
            if (!landing)
            {
                landing = true;
                landingStart = Time.time;
                player.AirActions.Land();
                anim.SetBool("jump", false);
                anim.SetBool(animBoolName, false);
                return;
            }

            if (isAnimationFinished || Time.time - landingStart >= Recovery) FinishLanding();
            return;
        }

        if (landing)
        {
            player.movesManager.DiscardBuffer();
            isAnimationFinished = false;
            landing = false;
            anim.SetBool(animBoolName, true);
        }

        if (input.Jump && player.AirActions.TryDoubleJump())
        {
            stateMachine.ChangeState(player.jumpState);
        }
        else if (player.movesManager.TryStartAttack())
        {
            stateMachine.ChangeState(player.attackState);
        }
    }

}
