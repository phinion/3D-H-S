using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class DefendState : CharacterState
{
    public DefendState(CharacterManager _character, CharacterStateMachine _stateMachine, string _animBoolName) : base(_character, _stateMachine, _animBoolName)
    {
    }

    public float StartTime => startTime;

    public override void AnimationFinishTrigger()
    {
        base.AnimationFinishTrigger();

        stateMachine.ChangeState(character.idleState);
    }

    public override void Enter()
    {
        base.Enter();
        releasedAt = -1f;
        Parrying = false;
    }

    public bool Parrying { get; private set; }
    float parryStart;

    // The parry is an attack of its own: it plays the riposte instead of settling into the guard loop.
    public void BeginParry()
    {
        Parrying = true;
        parryStart = Time.time;
        character.anim.CrossFadeInFixedTime("Base Layer.Defend.Counter A", 0.04f, 0, 0f);
    }

    // A blocked hit flinches the guard briefly and settles back into the loop.
    public void Flinch() => character.anim.CrossFadeInFixedTime("Base Layer.Defend.Guard Accept", 0.04f, 0, 0f);

    float releasedAt = -1f;
    // The lowering clip normally ends the state through an animation event. The Grruzam clips have none,
    // so the state also ends itself once the clip has played or a second has passed.
    const float LowerTimeout = 1.5f;
    const float CancelAt = 0.5f;

    public override void Exit()
    {
        base.Exit();

        // Only the old clip's animation event used to lower this flag. Without it, any other way out of the
        // state, such as being hit, left the controller dragging the character back into Guard Start.
        character.anim.SetBool(animBoolName, false);
        character.anim.SetInteger("comboCount", 0);
    }

    public override void LogicUpdate()
    {
        base.LogicUpdate();
        if (Parrying)
        {
            var riposte = character.anim.GetCurrentAnimatorStateInfo(0);
            bool done = riposte.IsName("Counter A") && !character.anim.IsInTransition(0) && riposte.normalizedTime >= 0.9f;
            if (done || Time.time - parryStart > 1.5f)
            {
                // The riposte clip has no transition out, so leaving has to play idle itself.
                character.anim.CrossFadeInFixedTime("Base Layer.Idle", 0.15f, 0, 0);
                stateMachine.ChangeState(character.idleState);
            }
            return;
        }

        if (input.Defend) return;
        character.anim.SetInteger("comboCount", 1);
        if (releasedAt < 0)
        {
            // Lower the guard now, whichever part of it is playing. Waiting for the controller to reach the loop
            // first leaves a quick tap holding the guard, because this state can end before that happens.
            releasedAt = Time.time;
            character.anim.CrossFadeInFixedTime("Base Layer.Defend.Guard End", 0.08f, 0, 0f);
            return;
        }
        var info = character.anim.GetCurrentAnimatorStateInfo(0);
        bool ending = info.IsName("Guard End") && !character.anim.IsInTransition(0);
        // Holding a direction while the guard lowers lets the walk take over once most of the clip has shown,
        // instead of waiting out the rest of it.
        if (ending && info.normalizedTime >= CancelAt && input.Move != Vector3.zero)
        {
            character.anim.CrossFadeInFixedTime("Base Layer.Move.Movement", 0.12f, 0, 0);
            stateMachine.ChangeState(character.moveState);
            return;
        }
        bool lowered = ending && info.normalizedTime >= 0.9f;
        if (lowered || Time.time - releasedAt > LowerTimeout)
        {
            character.anim.CrossFadeInFixedTime("Base Layer.Idle", 0.12f, 0, 0);
            stateMachine.ChangeState(character.idleState);
        }
    }
    
    public override void OnAnimatorMove()
    {
        character.locomotion.RootAnimMove(character.anim.deltaPosition);
    }
}
