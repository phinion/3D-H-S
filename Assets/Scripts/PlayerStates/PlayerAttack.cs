using UnityEngine;

public class PlayerAttack : PlayerState
{

    private Attack.AttackExecution execution;
    private Attack.AttackSO attack => execution.Move;
    private Attack.MotionDriver motion;
    private AnimatorStateInfo ActiveAnimation => anim.IsInTransition(0)
        ? anim.GetNextAnimatorStateInfo(0)
        : anim.GetCurrentAnimatorStateInfo(0);


    private bool ControlsGravity => attack.isLauncher || attack.suspendGravity || attack.IsSmash;
    private Attack.AttackTiming phase;

    public PlayerAttack(PlayerManager _player, PlayerStateMachine _stateMachine, string _animBoolName) : base(_player, _stateMachine, _animBoolName)
    {
    }

    public override void Enter()
    {
        player.objectsHit.Clear();
        execution = new Attack.AttackExecution(player.movesManager.BeginSelected());
        anim.SetInteger("comboCount", player.movesManager.ComboIndex);
        if (!string.IsNullOrEmpty(attack.Anim)) anim.CrossFade(attack.Anim, 0.1f, 0, 0f);
        base.Enter();
        anim.SetBool("jump", false);
        anim.SetBool("fall", false);

        if (attack.IsSmash)
        {
            anim.SetBool("smashLanded", false);
        }

        phase = attack.timing;
        motion = attack.isLauncher ? new Attack.LaunchMotion
            { height = attack.launchHeight, start = attack.launchStart, duration = attack.launchDuration }.Create(player)
            : ControlsGravity ? new Attack.SuspendedDriver(player) : new Attack.RootMotion
            { forwardImpulse = attack.forwardImpulse, useRootY = attack.useRootY }.Create(player);
        motion?.Enter();
    }

    public override void Exit()
    {
        base.Exit();
        motion?.Exit();
        if (attack.IsSmash)
        {
            anim.SetBool("smashLanded", false);
        }

        player.anim.ResetTrigger(animBoolName);
    }

    public override bool AcceptsAnimationEvent(AnimatorStateInfo source) =>
        attack && attack.TimingFor(source) == attack.FinalTiming;

    public override void AnimationFinishTrigger()
    {
        isAnimationFinished = true;

        if (!player.playerLocamotion.isGrounded)
        {
            player.movesManager.ResetAvailableMoves();
            stateMachine.ChangeState(player.fallState);
            return;
        }
        stateMachine.ChangeState(player.idleState);
    }

    // Attack chaining uses authored timing windows rather than clip events.
    public override void AnimationComboTrigger() { }

    public override void AnimationTrigger()
    {
        if (!attack.IsSmash)
        {
            player.anim.SetTrigger(animBoolName);
        }
    }


    public override void PhysicsUpdate()
    {
        base.PhysicsUpdate();
        var state = ActiveAnimation;
        var next = attack.TimingFor(state);
        if (next == null) return;
        if (next != phase && next == attack.DiveTiming)
        {
            motion.Exit();
            phase = next;
            motion = new Attack.DiveMotion { speed = attack.smashSpeed }.Create(player);
            motion.Enter();
        }
        motion.Tick(Mathf.Clamp01(state.normalizedTime), Time.fixedDeltaTime);
    }

    public override void OnCollision(Collision contact) => motion.Contact(contact, phase);

    public override void OnAnimatorMove()
    {
        motion.Animate();

        var state = ActiveAnimation;
        var timing = attack.TimingFor(state);
        if (timing == null)
        {
            return;
        }

        float progress = Mathf.Clamp01(state.normalizedTime);
        execution.Sample(timing, progress, player.hitbox, player.transform);
    }

    public override void LogicUpdate()
    {
        base.LogicUpdate();

        var moves = player.movesManager;
        var state = ActiveAnimation;
        var timing = attack.TimingFor(state);
        float progress = Mathf.Clamp01(state.normalizedTime);
        // Clips without a finish event can reach the end or already be blending out.
        if (execution.Finished(timing, progress, ControlsGravity))
        {
            AnimationFinishTrigger();
            return;
        }
        if (timing == null)
        {
            return;
        }

        bool grounded = player.playerLocamotion.isGrounded;
        bool inStartup = timing == attack.timing && progress < attack.commitTime;
        if (motion.CanStartAirChain &&
            !grounded && timing.combo.Contains(progress) && moves.TryStartAttack())
        {
            stateMachine.ChangeState(this);
        }
        else if (grounded && timing.dodgeCancel.Contains(progress) && input.ConsumeDodge())
        {
            stateMachine.ChangeState(player.dodgeState);
        }
        else if (moves.TrySelectAttack(timing, progress, inStartup))
        {
            stateMachine.ChangeState(this);
        }
        else if (grounded && timing.movementCancel.Contains(progress) && input.MovementInput != Vector2.zero)
        {
            anim.CrossFade("Movement", 0.2f);
            stateMachine.ChangeState(player.moveState);
        }
    }
}
