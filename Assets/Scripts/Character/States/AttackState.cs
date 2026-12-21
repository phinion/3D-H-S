using UnityEngine;

public class AttackState : CharacterState
{

    private Attack.AttackExecution execution;
    private Attack.AttackSO attack => execution.Move;
    private Attack.MotionDriver motion;
    private AnimatorStateInfo ActiveAnimation => anim.IsInTransition(0)
        ? anim.GetNextAnimatorStateInfo(0)
        : anim.GetCurrentAnimatorStateInfo(0);

    private Attack.AttackTiming phase;
    float lastProgress;

    public bool Invulnerable => phase != null && phase.invulnerable.Contains(lastProgress);

    public AttackState(CharacterManager _character, CharacterStateMachine _stateMachine, string _animBoolName) : base(_character, _stateMachine, _animBoolName)
    {
    }

    public override void Enter()
    {
        execution = new Attack.AttackExecution(character.movesManager.BeginSelected(), character.transform, character.BaseDamage);
        execution.DamageScale = character.Counter.Take(Time.time);
        character.hitbox.HitResponder = execution;
        anim.SetInteger("comboCount", character.movesManager.ComboIndex);
        if (!string.IsNullOrEmpty(attack.Anim)) anim.CrossFade(attack.Anim, 0.1f, 0, 0f);
        base.Enter();
        anim.SetBool("jump", false);
        anim.SetBool("fall", false);

        if (attack.IsSmash)
        {
            anim.SetBool("smashLanded", false);
        }

        BeginPhase(attack.timing);
    }

    private void BeginPhase(Attack.AttackTiming next)
    {
        motion?.Exit();
        phase = next;
        character.hitbox.Phase = next;
        character.Feedback.Begin(attack.feedback);
        motion = (next.motion ?? new Attack.RootMotion()).Create(character);
        motion.Enter();
    }

    public override void Exit()
    {
        base.Exit();
        motion?.Exit();
        motion = null;
        character.movesManager.DiscardBuffer();
        character.hitbox.Phase = null;
        character.hitbox.HitResponder = null;
        character.Feedback.EndSwing();
        if (attack.IsSmash)
        {
            anim.SetBool("smashLanded", false);
        }

        character.anim.ResetTrigger(animBoolName);
    }

    public override bool AcceptsAnimationEvent(AnimatorStateInfo source) =>
        attack && attack.TimingFor(source) == attack.FinalTiming;

    public override void AnimationFinishTrigger()
    {
        isAnimationFinished = true;

        if (!character.locomotion.isGrounded)
        {
            character.movesManager.ResetAvailableMoves();
            stateMachine.ChangeState(character.fallState);
            return;
        }
        stateMachine.ChangeState(character.idleState);
    }

    // Attack chaining uses authored timing windows rather than clip events.
    public override void AnimationComboTrigger() { }

    public override void AnimationTrigger()
    {
        if (!attack.IsSmash)
        {
            character.anim.SetTrigger(animBoolName);
        }
    }

    public override void PhysicsUpdate()
    {
        base.PhysicsUpdate();
        var state = ActiveAnimation;
        var next = attack.TimingFor(state);
        if (next == null) return;
        if (next != phase) BeginPhase(next);
        float progress = Mathf.Clamp01(state.normalizedTime);
        if (attack.trackTarget)
            character.locomotion.TrackAttack(phase == attack.timing && progress < attack.commitTime &&
                motion.AllowCorrection, motion.ControlsGravity);
        motion.Tick(progress, Time.fixedDeltaTime);
    }

    public override void OnCollision(Collision contact) => motion.Contact(contact, phase);

    public override void OnAnimatorMove()
    {
        var state = ActiveAnimation;
        var timing = attack.TimingFor(state);
        if (timing == null)
        {
            return;
        }

        float progress = Mathf.Clamp01(state.normalizedTime);
        lastProgress = progress;
        if (timing != phase) BeginPhase(timing);
        motion.Animate();
        if (execution.Sample(timing, progress, character.hitbox)) character.Feedback.Swing();
        else character.Feedback.EndSwing();
    }

    public override void LogicUpdate()
    {
        base.LogicUpdate();

        var moves = character.movesManager;
        var state = ActiveAnimation;
        var timing = attack.TimingFor(state);
        float progress = Mathf.Clamp01(state.normalizedTime);
        lastProgress = progress;
        // Clips without a finish event can reach the end or already be blending out.
        if (execution.Finished(timing, progress, motion.ControlsGravity || attack.IsSmash))
        {
            AnimationFinishTrigger();
            return;
        }
        if (timing == null)
        {
            return;
        }

        if (timing != phase) BeginPhase(timing);
        bool grounded = character.locomotion.isGrounded;
        bool inStartup = timing == attack.timing && progress < attack.commitTime;
        if (!grounded && motion.CanBufferAirChain && timing.buffer.Contains(progress))
            moves.BufferOpening(0.15f);

        if (motion.CanStartAirChain &&
            !grounded && timing.combo.Contains(progress) && moves.TryStartAttack())
        {
            stateMachine.ChangeState(this);
        }
        else if (grounded && timing.dodgeCancel.Contains(progress) && input.ConsumeDodge())
        {
            stateMachine.ChangeState(character.dodgeState);
        }
        else if (moves.TrySelectAttack(timing, progress, inStartup))
        {
            stateMachine.ChangeState(this);
        }
        else if (grounded && timing.movementCancel.Contains(progress) && input.Move != Vector3.zero)
        {
            anim.CrossFade("Base Layer.Move.Movement", 0.2f);
            stateMachine.ChangeState(character.moveState);
        }
    }
}
