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
        anim.CrossFadeInFixedTime(anim.HasState(0, DieHash) ? "Base Layer.Death.Die" : "Base Layer.Idle", 0.08f);
        settled = false;
    }

    static readonly int DieHash = Animator.StringToHash("Base Layer.Death.Die");
    bool settled;

    // The fall plays once, then the body stays down on the last pose of the loop.
    public override void LogicUpdate()
    {
        base.LogicUpdate();
        if (settled || !anim.HasState(0, DieHash)) return;
        var state = anim.GetCurrentAnimatorStateInfo(0);
        if (!state.IsName("Die") || state.normalizedTime < 0.97f) return;
        settled = true;
        anim.CrossFadeInFixedTime("Base Layer.Death.Die Loop", 0.1f);
    }

    public override void PhysicsUpdate()
    {
        base.PhysicsUpdate();
        var body = character.locomotion.rb;
        body.linearVelocity = Vector3.up * body.linearVelocity.y;
    }

    // Animation events from the interrupted clip must not move a defeated character.
    public override bool AcceptsAnimationEvent(AnimatorStateInfo source) => false;
}
