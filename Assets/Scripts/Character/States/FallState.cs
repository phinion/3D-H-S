using UnityEngine;

public class FallState : CharacterState
{
    private static readonly int Land = Animator.StringToHash("Land");
    private static readonly int JumpEnd = Animator.StringToHash("Jump End");
    private static readonly int DoubleEnd = Animator.StringToHash("Double Jump End");
    private const float Recovery = 0.08f;
    private bool landing;
    private float landingStart;

    public static bool IsLanding(int source) => source == Land || source == JumpEnd || source == DoubleEnd;

    public FallState(CharacterManager _character, CharacterStateMachine _stateMachine, string _animBoolName) : base(_character, _stateMachine, _animBoolName)
    {
    }

    public override bool AcceptsAnimationEvent(AnimatorStateInfo source) =>
        IsLanding(source.shortNameHash);

    public override void AnimationFinishTrigger()
    {
        if (!landing || !character.locomotion.isGrounded) return;
        base.AnimationFinishTrigger();
    }

    // Start the next animation in Update, outside the landing clip's event callback.
    private void FinishLanding()
    {
        if (input.ConsumeDodge()) stateMachine.ChangeState(character.dodgeState);
        else if (character.movesManager.TryStartAttack()) stateMachine.ChangeState(character.attackState);
        else if (input.Jump) stateMachine.ChangeState(character.jumpState);
        else if (input.Move != Vector3.zero)
        {
            anim.CrossFadeInFixedTime("Base Layer.Move.Movement", 0.08f, 0, 0);
            stateMachine.ChangeState(character.moveState);
        }
        else
        {
            anim.CrossFadeInFixedTime("Base Layer.Idle", 0.08f, 0, 0);
            stateMachine.ChangeState(character.idleState);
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

        if (character.locomotion.isGrounded)
        {
            character.movesManager.BufferOpening(0.35f);
            if (!landing)
            {
                landing = true;
                landingStart = Time.time;
                character.AirActions.Land();
                anim.SetBool("jump", false);
                anim.SetBool(animBoolName, false);
                return;
            }

            if (isAnimationFinished || Time.time - landingStart >= Recovery) FinishLanding();
            return;
        }

        if (landing)
        {
            character.movesManager.DiscardBuffer();
            isAnimationFinished = false;
            landing = false;
            anim.SetBool(animBoolName, true);
        }

        if (input.Jump && character.AirActions.TryDoubleJump())
        {
            stateMachine.ChangeState(character.jumpState);
        }
        else if (character.movesManager.TryStartAttack())
        {
            stateMachine.ChangeState(character.attackState);
        }
    }

}
