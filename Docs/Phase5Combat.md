# Phase 5 — Combat architecture

[Interactive flowcharts](CombatFlow.html) · [Feedback research](CombatFeedback.html) · [Roadmap](CombatRoadmap.md)

**The main change** is where we describe an attack. The attack asset defines what each phase does. The player state starts and ends the action. Separate systems handle movement, hit detection, enemy reactions and feedback.

Follow one combo through all seven sections.

> Back + Heavy → Light × 3 → Forward + Heavy → Land
>
> Back and forward are relative to the character.

| Phase | Question it answers |
| --- | --- |
| 5A · States | Which attack should start, and when? |
| 5B · Movement | How does the player move during each phase? |
| 5C · Reactions | What happens when the blade connects? |
| 5D · Juggling | What keeps an enemy in the air? |
| 5E · Targeting | How much help does the player get with aiming? |
| 5F · Feedback | How can the player tell a hit from a miss? |
| 5G · Verification | How do we know the systems work together? |

## 5A — Give each state a clear job

Previously, selecting a follow-up could start the new animation while the old attack was still cleaning up. That made it possible for one move to interfere with the next.

```mermaid
flowchart LR
    A[Capture press] --> B[Select move]
    B --> C[Exit old state]
    C --> D[Enter attack state]
    D --> E[Begin selected move]
```

| Owner | Responsibility |
| --- | --- |
| `InputManager` | Capture the button, character-relative direction and airborne state at press time. |
| `MovesManager` | Resolve requirements, priority and combo branches. Keep the selection separate from the active move. |
| `AttackState` | Begin the move, switch phases and clean up on exit. |
| `AttackExecution` | Remember the previous sample time, check damage windows and detect completion. |
| `AirActionTracker` | Track double jumps and aerial combo availability. |
| `CharacterLocomotion` | Apply physical movement and restore gravity. |

**Example.** Pressing Light near the top of the launcher can select an aerial opener. The launcher keeps its movement settings until it exits.

**Coding lesson.** Selecting an action and starting it are separate operations. Keep the current action valid until its cleanup finishes.

## 5B — Configure movement per phase

Adding the launcher and smash used to mean adding more decisions to `AttackState`. Now each phase chooses a movement behaviour. This is an example of the **Strategy pattern**.

| Movement | What it does |
| --- | --- |
| `RootMotion` | Follow animation displacement with an optional forward impulse. |
| `SuspendMotion` | Hold the player in the air. |
| `LaunchMotion` | Rise to a configured height over a set duration. |
| `DiveMotion` | Descend until a qualifying ground contact. |
| `StationaryMotion` | Keep recovery planted without root displacement. |

### G2 uses three movement behaviours

```mermaid
flowchart LR
    A["Windup · SuspendMotion"] --> B["Descent · DiveMotion"]
    B -->|Floor contact| C["Landing · StationaryMotion"]
```

**Why split settings from execution?** The launch height belongs to the shared `AttackMotion` settings. The starting height and elapsed time belong to a fresh `MotionDriver` created for each use. Two characters can share an asset without sharing their progress.

The state calls `Enter`, `Tick`, `Animate`, `Contact` and `Exit` as needed. A new movement type needs a driver and an editor choice. Some smash-specific Animator wiring still lives in the attack state.

## 5C — Separate damage from interruption

An attack phase can specify damage, knockback, stun duration, reaction strength, aerial response, hold duration and slam speed.

```mermaid
flowchart TD
    A[Hitbox overlap] --> B{Valid new target?}
    B -->|No| C[Skip]
    B -->|Yes| D[Apply damage]
    D --> E{Reaction strong enough?}
    E -->|No| F[Keep current behaviour]
    E -->|Yes| G[Apply stun and movement response]
```

**Example.** A light strike can deal damage while a stronger reaction is already playing. The weaker hit does not have to interrupt it. Multiple shapes hitting the same enemy during one move count once.

**Coding lesson.** Keep damage and interruption independent so future enemies can resist one while still receiving the other.

## 5D — Lift, hold and release the enemy

```mermaid
flowchart TD
    A[Upper launcher] --> B{Blade connects?}
    B -->|No| C[Player rises alone]
    B -->|Yes| D[Lift enemy]
    D --> E[Aerial light connects]
    E --> F[Refresh hold]
    F -->|Next light connects| E
    F -->|G2 connects| G[Slam down]
    D -->|Timeout| H[Release]
    F -->|Timeout| H
    G --> I[Ground recovery]
    H --> I
```

The attack supplies a response through `HitData`. The enemy's `EnemyAirMotion` owns its velocity, gravity and release timer. The hold ends if the attacker disappears or moves too far away.

The player gets one air chain per takeoff. A double jump grants another. Landing refreshes both.

**Coding lesson.** Give the enemy enough information to manage its own body. That keeps the player's attack code independent of the enemy's physics.

## 5E — Help the player aim

**Q or right-stick click** toggles lock-on. **Tab or D-pad left/right** cycles visible targets.

```mermaid
flowchart LR
    A[Select visible target] --> B[Turn during startup]
    B --> C[Correct a small gap]
    C --> D[Commit to the swing]
```

Target selection decides **who** to follow. Attack tracking decides **how far** the character can turn or move. Corrections are bounded, account for obstacles and stop at commitment. A lost lock ends assistance while the swing continues.

**Playtest question.** Can you deliberately miss by aiming poorly, while still connecting reliably after a well-placed launcher?

## 5F — Make contact readable

| Moment | What the player sees and hears |
| --- | --- |
| Damage window opens | A tapered weapon trail and a swish, even on a miss. |
| A hit is confirmed | Sparks, contact sound, a camera kick and a brief pause on the two actors. |
| G2 touches the floor | A ground ring, landing sound and camera kick, even without a target. |

Hitstop leaves input and unrelated actors running. The generated sounds are placeholders that can be replaced with authored clips. The effects still need a hands-on feel and readability pass.

**Coding lesson.** Trigger contact feedback from a confirmed hit. If a sword passes through empty space, the player should hear the swing without getting a false impact cue.

[See the illustrated feedback study and references](CombatFeedback.html)

## 5G — Verify the whole chain

The Phase 5 checks covered 24 Unity Edit Mode tests, 80 editor workflow checks and scripted Play Mode runs in a copy of the sample scene.

### Reproduce the Play Mode check

On open ground, place a practice target about 1.15 m ahead. Start with Back + Heavy, press Light near the apex, chain two more Lights, then use Forward + Heavy.

| Move | Cumulative damage | Expected result |
| --- | ---: | --- |
| Upper launcher | 15 | Player rises 4.5 m and the target follows. |
| Aerial Light 1 | 25 | Hold refreshes. |
| Aerial Light 2 | 35 | Target stays in reach. |
| Aerial Light 3 | 45 | G2 can follow. |
| G2 | 65 | Both actors land and recover gravity. |

Repeat facing away from the target. The player should reach the same height without dealing damage or triggering hitstop.

Two input gaps surfaced in testing. Grounded presses can wait up to **350 ms** during landing recovery. An aerial opener can wait up to **150 ms** during the launcher's buffer window. A fresh valid press takes priority.

**Still open.** Scripted inputs confirm behaviour. Controller responsiveness, camera comfort and the weight of each hit need human playtesting.

---

## Where to make your next change

| If you want to change… | Start here |
| --- | --- |
| Which input wins | Attack requirements, priority and `MovesManager` |
| When an attack can chain | Buffer and combo windows in the [combat editor](CombatEditor.html) |
| How high the launcher goes | UpperAttack → movement → `LaunchMotion` |
| How long an enemy stays up | Phase → hit reaction → hold duration |
| How strong an impact feels | Attack → feedback |
| How to evaluate the result | [Phase 6 playtest plan](CombatRoadmap.md) |
