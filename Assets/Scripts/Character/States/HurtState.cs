using Enemies;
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
        FaceAttacker();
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
        bool disabled = character.Health && character.Health.Disabled;
        switch (HurtRecovery.Decide(disabled, Time.time - startTime, character.IsGrounded, input.Move != Vector3.zero))
        {
            case HurtExit.Fall: stateMachine.ChangeState(character.fallState); break;
            case HurtExit.Move:
                anim.CrossFadeInFixedTime("Base Layer.Move.Movement", 0.1f, 0, 0);
                stateMachine.ChangeState(character.moveState);
                break;
            case HurtExit.Idle: stateMachine.ChangeState(character.idleState); break;
        }
    }

    // Turn toward whoever hit us so the reaction reads as being struck from that side.
    void FaceAttacker()
    {
        var attacker = character.LastHit?.attacker;
        if (!attacker) return;
        var toward = Vector3.ProjectOnPlane(attacker.position - character.transform.position, Vector3.up);
        if (toward.sqrMagnitude < 0.0001f) return;
        character.locomotion.rb.MoveRotation(Quaternion.LookRotation(toward));
    }

    // Animation events from the interrupted clip must not move a staggered character.
    public override bool AcceptsAnimationEvent(AnimatorStateInfo source) => false;
}
