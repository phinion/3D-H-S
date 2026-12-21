using UnityEngine;

public class JumpState : CharacterState
{
    private bool doubleJump;
    private static readonly int JumpStart = Animator.StringToHash("Jump Start");
    private static readonly int DoubleStart = Animator.StringToHash("Double Jump Start");

    public static bool IsJumpStart(int source) => source == JumpStart || source == DoubleStart;
    public bool IsTakeoff(int source) => source == (doubleJump ? DoubleStart : JumpStart);

    public JumpState(CharacterManager _character, CharacterStateMachine _stateMachine, string _animBoolName) : base(_character, _stateMachine, _animBoolName)
    {
    }

    public override void AnimationComboTrigger()
    {
        if (canCombo) return;
        base.AnimationComboTrigger();

        character.locomotion.Jump();
    }

    public override bool AcceptsAnimationEvent(AnimatorStateInfo source) =>
        IsTakeoff(source.shortNameHash);

    public override void AnimationFinishTrigger()
    {
        isAnimationFinished = true;

        stateMachine.ChangeState(character.fallState);
    }

    public override void Enter()
    {
        base.Enter();
        input.ConsumeJump();
        doubleJump = !character.AirActions.CanDoubleJump;
        character.AirActions.TakeOff();

        if (!doubleJump)
        {
            character.locomotion.CaptureTakeoffMomentum();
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
        var movement = character.locomotion;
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
            
            stateMachine.ChangeState(character.fallState);
        }
        else if (canCombo && !movement.isGrounded && character.movesManager.TryStartAttack())
        {
            stateMachine.ChangeState(character.attackState);
        }
    }
}
