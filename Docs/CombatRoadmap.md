# Combat roadmap — After Phase 5

[Phase 5 recap](Phase5Combat.md) · [Notion checklist](CombatTodo.md)

> **Target experience**
>
> One character, one weapon, one intelligent enemy and one arena that stays fun for ten minutes.

This is a proposed sequence. Phase 6 is the next decision. Later phases can change as playtesting shows what works.

```mermaid
flowchart TD
    A["5 · Combat runtime ✓"] --> B["6 · Refine the feel"]
    B --> C["7 · Fight one enemy"]
    C --> D["8 · Defend and counter"]
    D --> E["9 · Expand player choices"]
    E --> F["10 · Build a playable encounter"]
```

**Still deferred** — Editor portability and plugin distribution from Phases 3 and 4. Keep project-specific dependencies easy to isolate. Revisit packaging when a second project needs the editor.

## First playtest

Try the [Phase 5 combo](Phase5Combat.md) with a controller on open ground. Repeat beside a wall and with lock-on disabled. Record the first moment where the result surprises you.

| Observation | Investigate first |
| --- | --- |
| Light does nothing near the apex | Input capture, the buffer window and launch readiness |
| The sword reaches the enemy but misses | Animated hitbox position and damage timing |
| The target slips away after a hit | Hold duration, spacing and tracking |
| A hit connects but feels weak | Contact sound, hitstop and camera kick |
| A swing pulls the character too far | Startup correction, root motion and commitment |

## Phase 6 — Combat refinement and game feel

Make one character and one weapon feel good against a practice dummy. Start with the current build and record what happens before tuning values.

| Step | Focus | What to try |
| --- | --- | --- |
| 6A | Baseline playtest | Record a hit, a miss and an interrupted combo. Note the input, expected result and actual result. |
| 6B | Movement and commitment | Compare close and maximum-range swings. Check sliding, rotation and when the player commits. |
| 6C | Inputs and cancels | Test early, on-time and late presses during landing, launcher ascent, combo windows and dodge cancels. |
| 6D | Aerial combat | Compare one Light, all three Lights, a dropped chain and G2. Check enemy spacing and gravity recovery. |
| 6E | Camera and lock-on | Cycle targets near walls, move behind cover and lose a target mid-swing. Check camera comfort. |
| 6F | Impact feedback | Compare light, heavy and slam attacks. Tune hitstop, kick, trails and sound one setting at a time. |
| 6G | Regression pass | Replay the baseline clips, run the Edit Mode suite and add coverage for any repeatable bugs. |

**Ready to move on when** — The launcher connects reliably from a sensible distance, deliberate misses remain possible, and the player can explain why a chain ended.

## Phase 7 — Enemy combat framework

Build one opponent that can find, approach and attack the player. Use that enemy to identify which combat code deserves to be shared.

### Proposed ownership

```mermaid
flowchart TD
    A[Player input] --> C[Choose a move]
    B[Enemy AI] --> C
    C --> D[Run the attack]
    E[Attack asset] --> D
    D --> F[Movement]
    D --> G[Hit detection]
    G --> H[Target response]
    G --> I[Feedback]
```

Share the parts that behave the same in both characters. Keep decisions about when to attack in the player input or enemy AI code.

| Step | Focus | What to try |
| --- | --- | --- |
| 7A | Shared combat responsibilities | Map what the player and first enemy actually share. Keep input and AI decisions separate. |
| 7B | Health and death | Define health, damage, defeat and reset behaviour for a fight. Preserve an unlimited practice target. |
| 7C | Enemy states | Connect idle, pursue, attack, recover, hurt and defeat with clear interruption rules. |
| 7D | Detection and navigation | Test sight, range, obstacles and loss of the player in a small arena. |
| 7E | Enemy attacks | Give the enemy one authored attack. Reuse compatible timing, motion and hit detection code. |
| 7F | Telegraphing | Make the windup, damage window and recovery readable enough to dodge on reaction. |
| 7G | Enemy variation | Change reach, speed or resistance through data and check whether the same behaviour still works. |

**Ready to move on when** — One enemy can spot the player, approach, telegraph an attack, miss, recover, take damage and die.

## Phase 8 — Defensive combat

Give the player a reason to read enemy attacks. Begin with getting hit and dodging, then decide how much defensive depth the game needs.

A **dodge cancel** determines when an attack can transition into a dodge. **Invulnerability** determines when an incoming hit can hurt the player. Keep these windows independent in the editor.

| Step | Focus | What to try |
| --- | --- | --- |
| 8A | Taking a hit | Implement player hurt, interruption and recovery. Test a hit during startup, suspension and landing. |
| 8B | Dodge timing | Author invulnerability windows and test presses just before, inside and after each window. |
| 8C | Guard | Define block direction, cost and guard break. Decide which attacks can bypass guard. |
| 8D | Precision defence | Prototype a perfect dodge or parry with distinct feedback and a counterattack opportunity. |
| 8E | Recovery | Test knockdown and get-up timing against repeated attacks. Check for unavoidable stun loops. |

**Ready to move on when** — The same enemy swing can hit, miss or be avoided deliberately. Players can tell why each outcome happened.

## Phase 9 — Combat depth

Choose mechanics that create a meaningful decision. Prototype one at a time against the same opponent.

Treat the options below as experiments. Rejecting a mechanic after a playtest is a valid outcome.

| Step | Focus | What to try |
| --- | --- | --- |
| 9A | Combo expression | Prototype one charged, delayed or directional branch and compare its risk and reward with the base combo. |
| 9B | Aerial options | Try one aerial dash, bounce or launcher follow-up. Check for infinite loops and camera problems. |
| 9C | Build choices | Evaluate whether a weapon switch or special ability adds a distinct playstyle. |
| 9D | Rewards | Test whether a ranking or resource mechanic encourages varied play. Keep only features that improve the fight. |

**Ready to move on when** — A new option changes how the player approaches a fight, has a clear trade-off and leaves the original combo useful.

## Phase 10 — Encounters and vertical slice

Build a short, replayable encounter sequence that demonstrates the strongest parts of the combat system.

| Step | Focus | What to try |
| --- | --- | --- |
| 10A | Arena and spawning | Create a small arena with a clear start, safe spawn points and room for aerial attacks. |
| 10B | Group combat | Coordinate enemy attack timing. Test target switching, crowding and threats outside the camera view. |
| 10C | Combat UI | Show health, the locked target and essential combat information without hiding attack cues. |
| 10D | Mini-boss | Build a final opponent that rewards skills taught in earlier encounters. |
| 10E | Complete loop | Connect victory, defeat and restart. Run a fresh-player playtest and fix the biggest points of confusion. |

**Ready to move on when** — A new player can complete a polished 5–10 minute session, understand the result and restart without opening Unity.

---

## How to decide what to build next

1. Capture a concrete problem or a missing player choice.
2. Try the smallest change that could address it.
3. Replay the same encounter and compare results.
4. Keep the change if it helps. Update the checklist and regression tests.
