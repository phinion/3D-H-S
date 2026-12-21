using UnityEngine;

public class DodgeState : CharacterState
{
    Vector3 direction;
    float duration, speed, elapsed;
    int fullClipHash;
    bool clipStarted;
    static readonly int Front = Animator.StringToHash("Front Dodge");
    static readonly int Left = Animator.StringToHash("Left Dodge");
    static readonly int Right = Animator.StringToHash("Right Dodge");
    public int InterruptedAttackHash { get; private set; }

    // Authored on CharacterLocomotion as shares of the dodge, so a longer roll keeps the same shape.
    public Attack.DefenseState Defense => Attack.DodgeTimeline.At(elapsed, duration,
        character.locomotion.dodgeInvulnerable, character.locomotion.dodgePerfect);


    public DodgeState(CharacterManager _character, CharacterStateMachine _stateMachine, string _animBoolName) : base(_character, _stateMachine, _animBoolName)
    {
    }

    public override bool AcceptsAnimationEvent(AnimatorStateInfo source) =>
        source.shortNameHash != InterruptedAttackHash &&
        (source.IsName("Left Dodge") || source.IsName("Right Dodge") ||
         source.IsName("Front Dodge") || source.IsName("Back Dodge"));

    public override void AnimationFinishTrigger() => isAnimationFinished = true;

    public override void AnimationTrigger()
    {
        anim.SetTrigger(animBoolName);
    }

    public override void Enter()
    {
        var interrupted = character.movesManager.CurrentAttack;
        InterruptedAttackHash = interrupted == null ? 0 : Animator.StringToHash(interrupted.Anim);
        character.movesManager.ResetAvailableMoves();
        base.Enter();

        var body = character.locomotion;
        direction = body.GetNormalizedMoveDirection();
        if (direction == Vector3.zero) direction = -character.transform.forward;
        var local = character.transform.InverseTransformDirection(direction);
        bool side = Mathf.Abs(local.x) >= Mathf.Abs(local.z);
        int clip = side ? (local.x < 0 ? 2 : 3) : (local.z > 0 ? 0 : 1);
        anim.SetInteger("comboCount", clip);
        fullClipHash = clip switch { 0 => Front, 2 => Left, 3 => Right, _ => 0 };
        clipStarted = false;
        duration = side ? body.spinDuration : body.rollDuration;
        speed = body.dodgeForce * (side ? body.spinSpeedMultiplier : 1);
        elapsed = 0;
    }

    public override void PhysicsUpdate()
    {
        base.PhysicsUpdate();
        var body = character.locomotion;
        if (!input.Run) body.FaceLock();
        float remaining = 1 - Mathf.Clamp01(elapsed / duration);
        body.SetVelocity(direction * (speed * remaining * remaining) + Vector3.up * body.rb.linearVelocity.y);
        elapsed += Time.fixedDeltaTime;
    }

    public override void LogicUpdate()
    {
        // Movement can stop before the animation. The forward roll's finish event
        // also fires just before its last frame, so wait for the clip itself.
        if (fullClipHash != 0)
        {
            var state = anim.GetCurrentAnimatorStateInfo(0);
            if (anim.IsInTransition(0) && anim.GetNextAnimatorStateInfo(0).shortNameHash == fullClipHash)
                state = anim.GetNextAnimatorStateInfo(0);

            if (state.shortNameHash == fullClipHash)
            {
                clipStarted = true;
                if (state.normalizedTime < 1f) return;
            }
            else if (!clipStarted && elapsed < duration) return;
        }
        else if (elapsed < duration && !isAnimationFinished) return;
        bool moving = input.Move != Vector3.zero;
        float blend = fullClipHash == 0 ? 0.07f : 0.1f;
        if (!moving && fullClipHash == Front) blend = 0.16f;
        anim.CrossFadeInFixedTime(moving ? "Base Layer.Move.Movement" : "Base Layer.Idle", blend);
        stateMachine.ChangeState(moving ? character.moveState : character.idleState);
    }

    public override void Exit()
    {
        base.Exit();
        anim.ResetTrigger(animBoolName);
        anim.SetInteger("comboCount", 0);
        var body = character.locomotion;
        body.SetVelocity(Vector3.up * body.rb.linearVelocity.y);
    }
}
