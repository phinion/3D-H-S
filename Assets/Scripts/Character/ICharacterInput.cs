using System;
using System.Collections.Generic;
using UnityEngine;

// What a character is being asked to do this frame. A gamepad, an AI or a replay can supply it; the
// states and movement never know which.
public interface ICharacterInput
{
    Vector2 MovementInput { get; }
    bool Run { get; }
    bool Walk { get; }
    bool Jump { get; }
    bool Defend { get; }
    event Action OnRun;
    event Action OnWalk;

    IReadOnlyList<AttackPress> AttackPresses { get; }
    // True once per buffered dodge request.
    bool ConsumeDodge();
    // Called when a jump starts so a held button does not fire a second one.
    void ConsumeJump();

    void HandleAllInput();
    void EndInputFrame();
    // Drops stored presses and buffers so nothing queued before an interruption fires after it.
    void ClearBuffered();
}
