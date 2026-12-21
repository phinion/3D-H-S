using Enemies;
using UnityEngine;

// Staggered, held in the air or slamming. Entering it exits the previous state, which cancels any attack,
// dodge or air hold the character owned. Input is ignored until the hit reaction lets go of the body.
public class HurtState : CharacterState
{
    int variant;
    bool knockedDown, gettingUp;
    float getUpStart;
    static readonly int StandUpHash = Animator.StringToHash("Base Layer.Hurt.Stand Up");
    const float GetUpTimeout = 3f;

    // Once a knockdown has hit the ground the character must stand all the way up. Nothing interrupts that.
    public bool GettingUp => gettingUp;

    public HurtState(CharacterManager _character, CharacterStateMachine _stateMachine, string _animBoolName) : base(_character, _stateMachine, _animBoolName)
    {
    }

    public override void Enter()
    {
        base.Enter();
        knockedDown = character.LastHit?.reaction?.air == Attack.AirResponse.Slam;
        SetGettingUp(false);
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
        if (gettingUp)
        {
            var info = anim.GetCurrentAnimatorStateInfo(0);
            bool stood = info.IsName("Stand Up") && !anim.IsInTransition(0) && info.normalizedTime >= 0.95f;
            if (stood || Time.time - getUpStart > GetUpTimeout) Leave(HurtRecovery.Decide(false, 1f, character.IsGrounded, input.Move != Vector3.zero));
            return;
        }
        bool disabled = character.Health && character.Health.Disabled;
        var exit = HurtRecovery.Decide(disabled, Time.time - startTime, character.IsGrounded, input.Move != Vector3.zero);
        if (exit != HurtExit.Stay && exit != HurtExit.Fall && !knockedDown && !ClipReadyToLeave(exit == HurtExit.Move)) return;
        if (knockedDown && exit != HurtExit.Stay && exit != HurtExit.Fall && anim.HasState(0, StandUpHash))
        {
            SetGettingUp(true);
            getUpStart = Time.time;
            // The knockdown clip normally hands over to Stand Up by itself. Only step in when it has not.
            var now = anim.GetCurrentAnimatorStateInfo(0);
            var next = anim.GetNextAnimatorStateInfo(0);
            if (!now.IsName("Stand Up") && !(anim.IsInTransition(0) && next.IsName("Stand Up")))
                anim.CrossFadeInFixedTime("Base Layer.Hurt.Stand Up", 0.1f, 0, 0f);
            return;
        }
        Leave(exit);
    }

    // Leaving while the clip is still mid-flinch blends a leaning, lifted pose into idle and the body looks like it hovers
    // over the floor. Let the clip come back near neutral first. A held direction may cut in earlier.
    bool ClipReadyToLeave(bool moveHeld)
    {
        if (!playedClip) return true;
        var info = anim.GetCurrentAnimatorStateInfo(0);
        // The controller fades out of the clip by itself at 80%, so being past it counts as done.
        if (!info.IsName(clipName) || anim.IsInTransition(0)) return Time.time - startTime > 0.3f;
        float progress = info.normalizedTime;
        return progress >= 0.8f || (moveHeld && progress >= 0.5f) || Time.time - startTime > MaxClipHold;
    }

    bool playedClip;
    string clipName;
    const float MaxClipHold = 1.2f;

    // Armor keeps further hits from interrupting the stand-up. They still cost health.
    void SetGettingUp(bool value)
    {
        gettingUp = value;
        if (character.Health) character.Health.Armored = value;
    }

    public override void Exit()
    {
        base.Exit();
        SetGettingUp(false);
    }

    void Leave(HurtExit exit)
    {
        switch (exit)
        {
            case HurtExit.Fall: stateMachine.ChangeState(character.fallState); break;
            case HurtExit.Move:
                anim.CrossFadeInFixedTime("Base Layer.Move.Movement", 0.1f, 0, 0);
                stateMachine.ChangeState(character.moveState);
                break;
            case HurtExit.Idle:
                // The hurt clips have no way out in the controller, so leaving has to play idle itself.
                anim.CrossFadeInFixedTime("Base Layer.Idle", 0.2f, 0, 0);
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
        var plan = HurtAnimations.Pick(side, hit?.reaction, variant++);
        var path = "Base Layer.Hurt." + plan.State;
        // A rig without the clip settles into idle, so the stagger still reads as a loss of control.
        playedClip = anim.HasState(0, Animator.StringToHash(path));
        clipName = plan.State;
        if (!playedClip) path = "Base Layer.Idle";
        else
        {
            anim.SetFloat("hurtX", plan.X);
            anim.SetFloat("hurtY", plan.Y);
            anim.SetFloat("hurtBig", plan.Big);
            anim.SetFloat("hurtVariant", plan.Variant);
        }
        anim.CrossFadeInFixedTime(path, 0.05f, 0, 0f);
    }

    // Animation events from the interrupted clip must not move a staggered character.
    public override bool AcceptsAnimationEvent(AnimatorStateInfo source) => false;
}
