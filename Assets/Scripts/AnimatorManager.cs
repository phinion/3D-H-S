using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class AnimatorManager : MonoBehaviour
{
    PlayerManager playerManager;
    Animator animator;
    int horizontal;
    int vertical;
    int magnitude;

    private void Awake()
    {
        playerManager = GetComponentInParent<PlayerManager>();
        animator = GetComponentInChildren<Animator>();
        horizontal = Animator.StringToHash("Horizontal");
        vertical = Animator.StringToHash("Vertical");
        magnitude = Animator.StringToHash("moveMagnitude");
    }

    public void UpdateAnimatorValues(float horizontalMovement, float verticalMovement, float moveMagnitude = 0f)
    {
        //Animation Snapping
        float snappedHorizontal;
        float snappedVertical;

        //#region Snapped Horizontal
        //if (horizontalMovement > 0 && horizontalMovement < 0.55f)
        //{
        //    snappedHorizontal = 0.5f;
        //} 
        //else if (horizontalMovement > 0.55f)
        //{
        //    snappedHorizontal = 1f;
        //}
        //else if (horizontalMovement < 0 && horizontalMovement > -0.55f)
        //{
        //    snappedHorizontal = -0.5f;
        //}
        //else if (horizontalMovement < -0.55f)
        //{
        //    snappedHorizontal = -1f;
        //}
        //else
        //{
        //    snappedHorizontal = 0f;
        //}
        //#endregion
        //#region Snapped Vertical
        //if (verticalMovement > 0 && verticalMovement < 0.55f)
        //{
        //    snappedVertical = 0.5f;
        //}
        //else if (verticalMovement > 0.55f)
        //{
        //    snappedVertical = 1f;
        //}
        //else if (verticalMovement < 0 && verticalMovement > -0.55f)
        //{
        //    snappedVertical = -0.5f;
        //}
        //else if (verticalMovement < -0.55f)
        //{
        //    snappedVertical = -1f;
        //}
        //else
        //{
        //    snappedVertical = 0f;
        //}
        //#endregion

        //Debug.Log("snapped Horizontal " + snappedHorizontal + "snapped Vertical " + snappedVertical);

        snappedHorizontal = horizontalMovement;
        snappedVertical = verticalMovement;

        animator.SetFloat(horizontal, snappedHorizontal, 0.1f, Time.deltaTime);
        animator.SetFloat(vertical, snappedVertical, 0.1f, Time.deltaTime);
        animator.SetFloat(magnitude, moveMagnitude, 0.1f, Time.deltaTime);
    }

    private void OnAnimatorMove()
    {
        playerManager.OnAnimatorMove();
    }

    private bool IsCurrentEvent(AnimationEvent evt)
    {
        var attack = playerManager.movesManager.CurrentAttack;
        int source = evt.animatorStateInfo.shortNameHash;
        var active = playerManager.ActiveState;
        if (active is PlayerJump jump)
        {
            return jump.IsTakeoff(source);
        }
        if (active is PlayerFall)
        {
            return PlayerFall.IsLanding(source);
        }
        if (PlayerJump.IsJumpStart(source) || PlayerFall.IsLanding(source))
        {
            return false;
        }
        if (attack != null)
        {
            return attack.TimingFor(evt.animatorStateInfo) == attack.FinalTiming;
        }

        return active is not PlayerDodge || source != playerManager.dodgeState.InterruptedAttackHash;
    }

    public void SetAnimationFinishedTrigger(AnimationEvent evt)
    {
        if (IsCurrentEvent(evt)) playerManager.SetAnimationFinishedTrigger();
    }

    public void SetAnimationComboTrigger(AnimationEvent evt)
    {
        // Attacks use their own windows. Jump and dodge still use the clip event.
        if (playerManager.movesManager.CurrentAttack != null)
        {
            return;
        }
        if (IsCurrentEvent(evt))
        {
            playerManager.SetAnimationComboTrigger();
        }
    }

}
