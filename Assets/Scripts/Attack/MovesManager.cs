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

    public void Initialize(PlayerManager owner) => player = owner;

    public void DiscardBuffer() => buffered = null;

    public void ResetAvailableMoves()
    {
        DiscardBuffer();
        CurrentAttack = null;
        previousMoves.Clear();
        availableMoves.Clear();
        availableMoves.AddRange(moves);
        comboCount = -1;
        player.anim.SetInteger("comboCount", comboCount);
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

    public bool TryStartAttack() => TrySelectAttack(0f, false, true);

    public bool TrySelectAttack(float progress, bool inStartup, bool canAdvance)
    {
        AttackSO replacement = null;
        bool accepting = CurrentAttack == null ||
            (progress >= CurrentAttack.bufferStart && progress <= CurrentAttack.bufferEnd);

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
            return Play(replacement, true);
        }
        
        return canAdvance && buffered != null && Play(buffered, false);
    }

    private bool Play(AttackSO attack, bool replace)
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

        CurrentAttack = attack;
        DiscardBuffer();
        player.anim.SetInteger("comboCount", comboCount);
        
        if (!string.IsNullOrEmpty(attack.Anim))
        {
            player.anim.CrossFade(attack.Anim, 0.1f, 0, 0f);
        }
        
        return true;
    }
}
