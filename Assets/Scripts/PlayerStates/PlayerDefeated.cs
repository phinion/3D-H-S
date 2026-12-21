using UnityEngine;

// Entering this state exits the previous one, which cancels any attack, dodge or air hold it owned.
public class PlayerDefeated : PlayerState
{
    public PlayerDefeated(PlayerManager _player, PlayerStateMachine _stateMachine, string _animBoolName) : base(_player, _stateMachine, _animBoolName)
    {
    }

    public override void Enter()
    {
        base.Enter();
        var body = player.playerLocamotion;
        player.HitPause?.Resume();
        player.movesManager.ResetAvailableMoves();
        input.ClearBuffered();
        body.RestoreGravity();
        body.SetVelocity(Vector3.zero);
        anim.SetBool("jump", false);
        anim.SetBool("fall", false);
        anim.CrossFadeInFixedTime("Base Layer.Idle", 0.1f);
    }

    public override void PhysicsUpdate()
    {
        base.PhysicsUpdate();
        var body = player.playerLocamotion.rb;
        body.linearVelocity = Vector3.up * body.linearVelocity.y;
    }

    // Animation events from the interrupted clip must not move a defeated player.
    public override bool AcceptsAnimationEvent(AnimatorStateInfo source) => false;
}
