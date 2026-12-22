using Enemies;
using UnityEngine;

// Staggered, held in the air, knocked down or getting up. Entering it exits the previous state, which cancels any
// attack, dodge or air hold the character owned. Input is ignored until the character is back on its feet.
public class HurtState : CharacterState
{
    enum Phase { None, Stagger, Airborne, Falling, Struck, Down, GettingUp }

    const float MaxClipHold = 1.2f;
    // Time on the floor before getting up, and the most that hits on the floor can stretch it to.
    const float DownSeconds = 0.45f, MaxDownSeconds = 3f;
    // Safety nets for a rig whose controller never reaches the state being waited for.
    const float FallTimeout = 3f, GetUpTimeout = 2.5f;
    const float ClipStart = 0.15f;
    // How far into the launch clip the body turns over to be driven down.
    const float SlamClipStart = 0.567f;

    static readonly int IdleHash = Animator.StringToHash("Idle");
    static readonly int FrontDownHash = Animator.StringToHash("Front Down");
    static readonly int BackDownHash = Animator.StringToHash("Back Down");
    static readonly int KnockLanded = Animator.StringToHash("knockLanded");
    static readonly int GetUpHash = Animator.StringToHash("getUp");
    static readonly int GetUpRollHash = Animator.StringToHash("getUpRoll");

    Phase phase, interrupted;
    int interruptedFrame = -1;
    int variant;
    float phaseStart, floorStart;
    bool faceDown, playedClip, stoodUp;
    string clipName;

    // On the floor and able to choose how to get up.
    public bool IsDown => phase == Phase.Down;
    // Counts every time the character has ended up on the floor.
    public int Knockdowns { get; private set; }
    // The hit that ended this state found the body on, or on its way to, the floor.
    public bool LeftLying => Interrupted == Phase.Falling || Interrupted == Phase.Struck || Interrupted == Phase.Down;

    // What the hit that is being handled right now interrupted.
    Phase Interrupted => interruptedFrame == Time.frameCount ? interrupted : Phase.None;

    public HurtState(CharacterManager _character, CharacterStateMachine _stateMachine, string _animBoolName) : base(_character, _stateMachine, _animBoolName)
    {
    }

    public override void Enter()
    {
        base.Enter();
        var previous = Interrupted;
        input.ClearBuffered();
        character.movesManager.ResetAvailableMoves();
        character.locomotion.RestoreGravity();
        // Belt and braces with DefendState.Exit: nothing may leave a flag up that pulls the controller back into guard.
        anim.SetBool("defend", false);
        anim.SetBool("jump", false);
        anim.SetBool("fall", false);
        anim.SetBool(KnockLanded, false);
        anim.SetBool(GetUpHash, false);
        React(previous);
        if (character.Health) character.Health.CarriedByClip = phase == Phase.Falling || phase == Phase.Struck;
    }

    public override void Exit()
    {
        base.Exit();
        interrupted = phase;
        interruptedFrame = Time.frameCount;
        SetPhase(Phase.None);
        if (character.Health) character.Health.CarriedByClip = false;
    }

    // Armor keeps further hits from interrupting the stand-up. They still cost health.
    void SetPhase(Phase next)
    {
        phase = next;
        phaseStart = Time.time;
        if (character.Health) character.Health.Armored = next == Phase.GettingUp;
    }

    void React(Phase previous)
    {
        var hit = character.LastHit;
        var toAttacker = hit?.attacker ? hit.attacker.position - character.transform.position : Vector3.zero;
        var side = HurtAnimations.SideOf(character.transform.forward, toAttacker);
        var plan = HurtAnimations.Pick(side, hit?.reaction, variant++);

        if (plan.Motion != HurtMotion.Airborne)
        {
            // Already going down: the fall plays on. Only a launcher or a slam can take it over.
            if (previous == Phase.Falling)
            {
                SetPhase(Phase.Falling);
                return;
            }
            // Hit on the floor: jolt where it lies.
            if (previous == Phase.Down || previous == Phase.Struck)
            {
                Play("Knockdown", faceDown ? "Back Damage" : "Front Damage");
                SetPhase(Phase.Struck);
                return;
            }
            // Knocked about in the air: keep tumbling until it lands.
            if (previous == Phase.Airborne || (plan.Motion == HurtMotion.Knockdown && !character.IsGrounded))
                plan = new HurtPlan("Air", HurtMotion.Airborne);
        }

        anim.SetFloat("hurtX", plan.X);
        anim.SetFloat("hurtY", plan.Y);
        anim.SetFloat("hurtBig", plan.Big);
        anim.SetFloat("hurtVariant", plan.Variant);
        anim.SetFloat("knockInPlace", plan.InPlace ? 1f : 0f);
        bool inHurt = plan.Motion == HurtMotion.Stagger || plan.State == "Air";
        Play(inHurt ? "Hurt" : "Knockdown", plan.State, plan.State == "Slam Fall" ? SlamClipStart : 0f);
        if (!playedClip || plan.Motion == HurtMotion.Stagger)
        {
            // The clip shows the side the hit came from, so the body is not turned.
            SetPhase(Phase.Stagger);
            return;
        }
        faceDown = plan.FaceDown;
        if (plan.Motion == HurtMotion.Airborne)
        {
            SetPhase(Phase.Airborne);
            return;
        }
        AlignTo(toAttacker, side == HitSide.Back);
        HitTheFloor();
    }

    // Knockdown clips travel straight away from the attacker, so the body has to be lined up with it first.
    void AlignTo(Vector3 toAttacker, bool behind)
    {
        toAttacker.y = 0;
        if (toAttacker.sqrMagnitude < 0.0001f) return;
        var facing = Quaternion.LookRotation(behind ? -toAttacker : toAttacker);
        character.transform.rotation = facing;
        character.locomotion.rb.rotation = facing;
    }

    void HitTheFloor()
    {
        Knockdowns++;
        floorStart = 0;
        SetPhase(Phase.Falling);
    }

    void Play(string machine, string state, float offset = 0f)
    {
        var path = "Base Layer." + machine + "." + state;
        // A rig without the clip settles into idle, so the stagger still reads as a loss of control.
        playedClip = anim.HasState(0, Animator.StringToHash(path));
        clipName = state;
        anim.CrossFadeInFixedTime(playedClip ? path : "Base Layer.Idle", 0.05f, 0, offset);
    }

    public override void LogicUpdate()
    {
        base.LogicUpdate();
        float elapsed = Time.time - phaseStart;
        switch (phase)
        {
            case Phase.Stagger: Recover(); break;
            case Phase.Airborne: WaitForLanding(elapsed); break;
            case Phase.Falling:
            case Phase.Struck:
                // A jolt starts from the floor loop, so give its clip time to take over before looking for the loop.
                if (elapsed < ClipStart) break;
                if (!Playing(faceDown ? BackDownHash : FrontDownHash) && elapsed < FallTimeout) break;
                if (floorStart <= 0) floorStart = Time.time;
                SetPhase(Phase.Down);
                break;
            case Phase.Down:
                character.locomotion.SetVelocity(Vector3.up * character.locomotion.rb.linearVelocity.y);
                if (elapsed >= DownSeconds || Time.time - floorStart >= MaxDownSeconds) GetUp();
                break;
            case Phase.GettingUp: WaitForStanding(elapsed); break;
        }
    }

    // The attacker lets go at the end of a hold, and a slam lets go on contact. Either way the body lands on its back.
    void WaitForLanding(float elapsed)
    {
        bool controlled = character.Health && character.Health.AirControlled;
        if (controlled)
        {
            phaseStart = Time.time;
            return;
        }
        if (elapsed < 0.05f) return;
        if (character.IsGrounded)
        {
            character.locomotion.SetVelocity(Vector3.zero);
            anim.SetBool(KnockLanded, true);
            HitTheFloor();
        }
        else if (elapsed > FallTimeout) Leave(HurtExit.Fall);
    }

    // The held direction picks a roll. The controller follows getUp out of the floor loop.
    void GetUp()
    {
        anim.SetInteger(GetUpRollHash, HurtAnimations.GetUpRoll(character.transform.forward, input.Move));
        anim.SetBool(GetUpHash, true);
        stoodUp = false;
        SetPhase(Phase.GettingUp);
    }

    // Once up starts, the character stands all the way up. Nothing interrupts that.
    void WaitForStanding(float elapsed)
    {
        // The controller fades into idle by itself near the end of every stand-up clip.
        var info = anim.GetCurrentAnimatorStateInfo(0);
        if (!anim.IsInTransition(0) && info.shortNameHash == IdleHash) stoodUp = true;
        if (!stoodUp && elapsed < GetUpTimeout) return;
        anim.SetBool(GetUpHash, false);
        if (!character.IsGrounded) Leave(HurtExit.Fall);
        else Leave(input.Move != Vector3.zero ? HurtExit.Move : HurtExit.Idle);
    }

    void Recover()
    {
        bool disabled = character.Health && character.Health.Disabled;
        var exit = HurtRecovery.Decide(disabled, Time.time - startTime, character.IsGrounded, input.Move != Vector3.zero);
        if (exit == HurtExit.Stay) return;
        if (exit != HurtExit.Fall && !ClipReadyToLeave(exit == HurtExit.Move)) return;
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

    bool Playing(int state) =>
        anim.GetCurrentAnimatorStateInfo(0).shortNameHash == state ||
        (anim.IsInTransition(0) && anim.GetNextAnimatorStateInfo(0).shortNameHash == state);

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
                if (!Playing(IdleHash)) anim.CrossFadeInFixedTime("Base Layer.Idle", 0.2f, 0, 0);
                stateMachine.ChangeState(character.idleState);
                break;
        }
    }

    // Knockdowns and rolls cover ground in the clip. It goes through the rigidbody so walls still stop the body.
    public override void OnAnimatorMove()
    {
        if (phase != Phase.Falling && phase != Phase.Struck && phase != Phase.GettingUp) return;
        if (Time.deltaTime <= 0) return;
        var velocity = anim.deltaPosition / Time.deltaTime;
        if (phase == Phase.Falling && character.Health) velocity *= character.Health.KnockbackScale;
        velocity.y = character.locomotion.rb.linearVelocity.y;
        character.locomotion.SetVelocity(velocity);
    }

    // Animation events from the interrupted clip must not move a staggered character.
    public override bool AcceptsAnimationEvent(AnimatorStateInfo source) => false;
}
