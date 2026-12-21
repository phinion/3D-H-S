using UnityEngine;

public class PlayerAttack : PlayerState
{

    private Attack.AttackTiming sampledTiming;
    private float lastSample;
    private Attack.AttackSO attack;
    private int attackHash;
    private AnimatorStateInfo ActiveAnimation => anim.IsInTransition(0)
        ? anim.GetNextAnimatorStateInfo(0)
        : anim.GetCurrentAnimatorStateInfo(0);

    private float ProgressOf(AnimatorStateInfo state) =>
        state.shortNameHash == attackHash ? Mathf.Clamp01(state.normalizedTime) : 0f;

    private bool ControlsGravity => attack.isLauncher || attack.suspendGravity || attack.IsSmash;
    private bool diving;
    private bool smashLanded;
    private bool previousGravity;
    private bool lifting;
    private float takeoffY;
    private float riseTime;
    private Vector3 approachVelocity;

    public PlayerAttack(PlayerManager _player, PlayerStateMachine _stateMachine, string _animBoolName) : base(_player, _stateMachine, _animBoolName)
    {
    }

    public override void Enter()
    {
        player.objectsHit.Clear();
        attack = player.movesManager.BeginSelected();
        anim.SetInteger("comboCount", player.movesManager.ComboIndex);
        if (!string.IsNullOrEmpty(attack.Anim)) anim.CrossFade(attack.Anim, 0.1f, 0, 0f);
        attackHash = Animator.StringToHash(attack.Anim);
        sampledTiming = null;
        base.Enter();
        anim.SetBool("jump", false);
        anim.SetBool("fall", false);

        if (attack.IsSmash)
        {
            diving = false;
            smashLanded = false;
            anim.SetBool("smashLanded", false);
        }

        if (attack.isLauncher)
        {
            lifting = false;
            riseTime = 0f;
            approachVelocity = Vector3.zero;
        }

        if (ControlsGravity)
        {
            var body = player.playerLocamotion.rb;
            previousGravity = body.useGravity;
            body.useGravity = false;
            body.linearVelocity = Vector3.zero;
        }
        else
        {
            player.playerLocamotion.DashForward(attack.forwardImpulse);
        }
    }

    public override void Exit()
    {
        base.Exit();
        if (attack.IsSmash)
        {
            diving = false;
            anim.SetBool("smashLanded", false);
        }

        if (ControlsGravity)
        {
            var body = player.playerLocamotion.rb;
            body.useGravity = previousGravity;
            body.linearVelocity = Vector3.zero;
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
        if (attack.IsSmash)
        {
            if (!smashLanded && attack.DiveTiming != null && attack.TimingFor(ActiveAnimation) == attack.DiveTiming)
            {
                diving = true;
                player.playerLocamotion.rb.linearVelocity = Vector3.down * attack.smashSpeed;
            }
            return;
        }
        if (!attack.isLauncher)
        {
            return;
        }

        var body = player.playerLocamotion.rb;
        if (!lifting)
        {
            if (ProgressOf(ActiveAnimation) < attack.launchStart)
            {
                body.linearVelocity = approachVelocity;
                return;
            }
            lifting = true;
            takeoffY = body.position.y;
        }

        riseTime += Time.fixedDeltaTime;
        var duration = Mathf.Max(Time.fixedDeltaTime, attack.launchDuration);
        var targetY = takeoffY + Mathf.SmoothStep(0f, attack.launchHeight, riseTime / duration);
        var maxSpeed = 2f * attack.launchHeight / duration;
        var speed = Mathf.Clamp((targetY - body.position.y) / Time.fixedDeltaTime, 0f, maxSpeed);
        body.linearVelocity = Vector3.up * speed;
    }

    public override void OnCollision(Collision contact)
    {
        if (!diving)
        {
            return;
        }
        
        for (var i = 0; i < contact.contactCount; i++)
        {
            if (contact.GetContact(i).normal.y < 0.5f)
            {
                continue;
            }
            diving = false;
            smashLanded = true;
            var timing = attack.TimingFor(ActiveAnimation);
            if (timing?.damageOnImpact == true)
            {
                player.hitbox.CheckHit(timing.ImpactShapes, player.transform);
            }
            var body = player.playerLocamotion.rb;
            body.linearVelocity = Vector3.zero;
            body.useGravity = previousGravity;
            player.AirActions.Land();
            anim.SetBool("smashLanded", true);
            return;
        }

    }

    public override void OnAnimatorMove()
    {
        if (attack.isLauncher)
        {
            approachVelocity = player.anim.velocity;
            approachVelocity.y = 0f;
        }
        else if (!attack.IsSmash && !attack.suspendGravity)
        {
            player.playerLocamotion.RootAnimMove(player.anim.deltaPosition, attack.useRootY);
        }

        var state = ActiveAnimation;
        var timing = attack.TimingFor(state);
        if (timing == null)
        {
            return;
        }

        float progress = Mathf.Clamp01(state.normalizedTime);
        float previous = sampledTiming == timing ? lastSample : -1f;
        sampledTiming = timing;
        lastSample = progress;
        
        if (timing.hitboxes == null || timing.hitboxes.Length == 0)
        {
            if (timing.damage.ShouldSample(previous, progress)) player.hitbox.CheckHit();
            return;
        }

        foreach (var shape in timing.hitboxes)
        {
            if (shape.DamageWindowFor(timing.damage).ShouldSample(previous, progress))
            {
                player.hitbox.CheckShape(shape, player.transform);
            }
        }
    }

    public override void LogicUpdate()
    {
        base.LogicUpdate();

        var moves = player.movesManager;
        var state = ActiveAnimation;
        var timing = attack.TimingFor(state);
        float progress = Mathf.Clamp01(state.normalizedTime);
        // Clips without a finish event can reach the end or already be blending out.
        if ((timing == attack.FinalTiming && progress >= 1f) ||
            (timing == null && (ControlsGravity || sampledTiming == attack.FinalTiming)))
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
        if (attack.isLauncher && lifting && riseTime >= attack.launchDuration &&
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
