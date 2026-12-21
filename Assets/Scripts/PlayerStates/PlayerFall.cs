using UnityEngine;

public class PlayerFall : PlayerState
{
    private static readonly int Land = Animator.StringToHash("Land");
    private static readonly int JumpEnd = Animator.StringToHash("Jump End");
    private static readonly int DoubleEnd = Animator.StringToHash("Double Jump End");
    private static readonly int Idle = Animator.StringToHash("Idle");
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
        stateMachine.ChangeState(player.movesManager.TryStartAttack() ? player.attackState : player.idleState);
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

            if (isAnimationFinished)
            {
                FinishLanding();
                return;
            }

            var clip = anim.IsInTransition(0) ? anim.GetNextAnimatorStateInfo(0) : anim.GetCurrentAnimatorStateInfo(0);
            if (IsLanding(clip.shortNameHash) && clip.normalizedTime < 1f) return;
            if (clip.shortNameHash != Idle)
            {
                if (Time.time - landingStart < 0.15f) return;
                anim.CrossFadeInFixedTime("Base Layer.Idle", 0.07f, 0, 0f);
            }
            FinishLanding();
            return;
        }

        if (landing)
        {
            player.movesManager.DiscardBuffer();
            isAnimationFinished = false;
            landing = false;
            anim.SetBool(animBoolName, true);
        }

        if (input.jump && player.AirActions.TryDoubleJump())
        {
            stateMachine.ChangeState(player.jumpState);
        }
        else if (player.movesManager.TryStartAttack())
        {
            stateMachine.ChangeState(player.attackState);
        }
    }

}
