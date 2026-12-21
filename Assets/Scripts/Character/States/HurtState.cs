using Enemies;
using UnityEngine;

// Staggered, held in the air or slamming. Entering it exits the previous state, which cancels any attack,
// dodge or air hold the character owned. Input is ignored until the hit reaction lets go of the body.
public class HurtState : CharacterState
{
    int variant;

    public HurtState(CharacterManager _character, CharacterStateMachine _stateMachine, string _animBoolName) : base(_character, _stateMachine, _animBoolName)
    {
    }

    public override void Enter()
    {
        base.Enter();
        input.ClearBuffered();
        character.movesManager.ResetAvailableMoves();
        character.locomotion.RestoreGravity();
        // Belt and braces with DefendState.Exit: nothing may leave a flag up that pulls the controller back into guard.
        anim.SetBool("defend", false);
        anim.SetBool("jump", false);
        anim.SetBool("fall", false);
        PlayReaction();
    }

    public override void LogicUpdate()
    {
        base.LogicUpdate();
        bool disabled = character.Health && character.Health.Disabled;
        switch (HurtRecovery.Decide(disabled, Time.time - startTime, character.IsGrounded, input.Move != Vector3.zero))
        {
            case HurtExit.Fall: stateMachine.ChangeState(character.fallState); break;
            case HurtExit.Move:
                anim.CrossFadeInFixedTime("Base Layer.Move.Movement", 0.1f, 0, 0);
                stateMachine.ChangeState(character.moveState);
                break;
            case HurtExit.Idle:
                // The hurt clips have no way out in the controller, so leaving has to play idle itself.
                anim.CrossFadeInFixedTime("Base Layer.Idle", 0.15f, 0, 0);
                stateMachine.ChangeState(character.idleState);
                break;
        }
    }

    // The clip shows the hit coming from the side it came from, so the body is not turned to face the attacker.
    void PlayReaction()
    {
        var hit = character.LastHit;
        var side = hit?.attacker
            ? HurtAnimations.SideOf(character.transform.forward, hit.attacker.position - character.transform.position)
            : HitSide.Front;
        var path = "Base Layer." + HurtAnimations.Pick(side, hit?.reaction, variant++);
        // A rig without the clip settles into idle, so the stagger still reads as a loss of control.
        if (!anim.HasState(0, Animator.StringToHash(path))) path = "Base Layer.Idle";
        anim.CrossFadeInFixedTime(path, 0.05f, 0, 0f);
    }

    // Animation events from the interrupted clip must not move a staggered character.
    public override bool AcceptsAnimationEvent(AnimatorStateInfo source) => false;
}
