using System.Collections.Generic;
using Attack;
using UnityEngine;

public class MovesManager : MonoBehaviour
{
    [SerializeField] private List<AttackCombo> moves = new List<AttackCombo>();
    [SerializeField] private List<AttackCombo> availableMoves = new List<AttackCombo>();

    private readonly List<AttackCombo> previousMoves = new List<AttackCombo>();
    private PlayerManager player;
    private int comboCount = -1;
    private AttackSO buffered;
    public AttackSO CurrentAttack { get; private set; }
    private AttackSO selected;
    public int ComboIndex => comboCount;

    public AttackSO BeginSelected()
    {
        CurrentAttack = selected;
        selected = null;
        return CurrentAttack;
    }

    public void Initialize(PlayerManager owner) => player = owner;

    private AttackSO opening;
    private bool openingInAir;
    private float openingUntil;

    public void DiscardBuffer()
    {
        buffered = opening = null;
    }

    // Landing recovery and the last part of a rise can accept the next opener.
    // Resolve at press time so turning does not reinterpret the input.
    public void BufferOpening(float seconds)
    {
        bool airborne = !player.playerLocamotion.isGrounded;
        var candidate = ResolveOpening(airborne);
        if (!candidate) return;
        opening = candidate;
        openingInAir = airborne;
        openingUntil = Time.time + seconds;
    }

    public void ResetAvailableMoves()
    {
        CurrentAttack = selected = null;
        ResetBranches();
        player.anim.SetInteger("comboCount", comboCount);
    }

    private void ResetBranches()
    {
        DiscardBuffer();
        previousMoves.Clear();
        availableMoves.Clear();
        availableMoves.AddRange(moves);
        comboCount = -1;
    }

    private static AttackSO Resolve(List<AttackCombo> branches, int step, AttackPress press)
    {
        AttackSO best = null;
        foreach (var branch in branches)
        {
            var candidate = branch?.CurrentComboInput(step);
            if (candidate != null && (best == null || candidate.priority > best.priority)
                && candidate.ExistsIn(press))
                best = candidate;
        }
        return best;
    }

    private AttackSO ResolveOpening(bool airborne)
    {
        AttackSO first = null;
        var presses = player.inputManager.AttackPresses;
        for (int i = 0; i < presses.Count; i++)
        {
            if (presses[i].Airborne != airborne) continue;
            var candidate = Resolve(moves, 0, presses[i]);
            if (candidate != null && (first == null || candidate.priority >= first.priority))
                first = candidate;
        }
        return first;
    }

    public bool TryStartAttack()
    {
        bool airborne = !player.playerLocamotion.isGrounded;
        if (player.playerLocamotion.JumpPending || (airborne && !player.AirActions.CanAirCombo)) return false;
        var first = ResolveOpening(airborne);
        if (!first && openingInAir == airborne && Time.time <= openingUntil) first = opening;
        if (!first) return false;

        if (airborne) player.AirActions.StartAirCombo();
        if (CurrentAttack != null) ResetBranches();
        return Select(first, false);
    }

    public bool TrySelectAttack(AttackTiming timing, float progress, bool inStartup)
    {
        AttackSO replacement = null;
        bool accepting = timing.buffer.Contains(progress);

        var presses = player.inputManager.AttackPresses;
        for (int i = 0; i < presses.Count; ++i)
        {
            if (inStartup)
            {
                var alternative = Resolve(previousMoves, comboCount, presses[i]);
                if (alternative != null && alternative.priority > CurrentAttack.priority)
                {
                    if (replacement == null || alternative.priority >= replacement.priority)
                    {
                        replacement = alternative;
                    }
                    
                    continue;
                }
            }

            if (!accepting)
            {
                continue;
            }
            
            var next = Resolve(availableMoves, comboCount + 1, presses[i]);
            if (next != null && (buffered == null || next.priority >= buffered.priority))
            {
                buffered = next;
            }
        }

        if (replacement != null)
        {
            return Select(replacement, true);
        }
        
        return buffered != null && timing.combo.Contains(progress) && Select(buffered, false);
    }

    private bool Select(AttackSO attack, bool replace)
    {
        if (!replace)
        {
            previousMoves.Clear();
            previousMoves.AddRange(availableMoves);
            comboCount++;
        }

        availableMoves.Clear();
        foreach (var branch in previousMoves)
        {
            if (branch?.CurrentComboInput(comboCount) == attack)
            {
                availableMoves.Add(branch);
            }
        }

        selected = attack;
        DiscardBuffer();
        return true;
    }
}
