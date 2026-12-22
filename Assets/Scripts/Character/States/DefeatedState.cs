using UnityEngine;

// Entering this state exits the previous one, which cancels any attack, dodge or air hold it owned.
public class DefeatedState : CharacterState
{
    public DefeatedState(CharacterManager _character, CharacterStateMachine _stateMachine, string _animBoolName) : base(_character, _stateMachine, _animBoolName)
    {
    }

    public override void Enter()
    {
        base.Enter();
        var body = character.locomotion;
        character.HitPause?.Resume();
        character.movesManager.ResetAvailableMoves();
        input.ClearBuffered();
        body.RestoreGravity();
        body.SetVelocity(Vector3.zero);
        anim.SetBool("jump", false);
        anim.SetBool("fall", false);
        // Finished off on the floor: stay down instead of standing up to die.
        if (character.hurtState.LeftLying) return;
        anim.CrossFadeInFixedTime(anim.HasState(0, DieHash) ? "Base Layer.Death.Die" : "Base Layer.Idle", 0.08f);
    }

    static readonly int DieHash = Animator.StringToHash("Base Layer.Death.Die");

    public override void PhysicsUpdate()
    {
        base.PhysicsUpdate();
        var body = character.locomotion.rb;
        body.linearVelocity = Vector3.up * body.linearVelocity.y;
    }

    // Animation events from the interrupted clip must not move a defeated character.
    public override bool AcceptsAnimationEvent(AnimatorStateInfo source) => false;
}
