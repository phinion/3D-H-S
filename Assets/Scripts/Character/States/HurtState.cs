using UnityEngine;

// Staggered, held in the air or slamming. Entering it exits the previous state, which cancels any attack,
// dodge or air hold the character owned. Input is ignored until the hit reaction lets go of the body.
public class HurtState : CharacterState
{
    static readonly int HurtTrigger = Animator.StringToHash("Hurt");
    bool hasTrigger, checkedTrigger;

    public HurtState(CharacterManager _character, CharacterStateMachine _stateMachine, string _animBoolName) : base(_character, _stateMachine, _animBoolName)
    {
    }

    public override void Enter()
    {
        base.Enter();
        input.ClearBuffered();
        character.movesManager.ResetAvailableMoves();
        character.locomotion.RestoreGravity();
        anim.SetBool("jump", false);
        anim.SetBool("fall", false);
        if (!checkedTrigger)
        {
            checkedTrigger = true;
            foreach (var parameter in anim.parameters) hasTrigger |= parameter.nameHash == HurtTrigger;
        }
        // Rigs without a hurt clip settle into idle so the stagger still reads as a loss of control.
        if (hasTrigger) anim.SetTrigger(HurtTrigger);
        else anim.CrossFadeInFixedTime("Base Layer.Idle", 0.1f);
    }

    public override void LogicUpdate()
    {
        base.LogicUpdate();
        if (character.Health && character.Health.Disabled) return;
        if (Time.time <= startTime) return;
        stateMachine.ChangeState(character.IsGrounded ? character.idleState : character.fallState);
    }

    // Animation events from the interrupted clip must not move a staggered character.
    public override bool AcceptsAnimationEvent(AnimatorStateInfo source) => false;
}
