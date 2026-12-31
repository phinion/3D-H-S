# Characters, input sources and the first enemy

[Roadmap](CombatRoadmap.md)

Every fighter is the same `CharacterManager`: one state machine, one move list, one health and hit reaction. What differs is where its intent comes from and whose side it is on. A gamepad makes it the player. `AiInput` makes it an enemy or a friend.

## How it fits together

```mermaid
flowchart TD
    H[InputManager<br/>gamepad, camera, lock-on] -->|ICharacterInput| C
    A[AiInput<br/>senses, brain, path] -->|ICharacterInput| C
    C[CharacterManager<br/>state machine, team] --> L[CharacterLocomotion<br/>world-space movement]
    C --> M[MovesManager + AttackState<br/>combos, motion, hitbox]
    M --> X[AttackExecution + Hitbox]
    X --> HP[CharacterHealth<br/>Vitals + HitReactor]
    HP -->|Hurt| HS[HurtState]
    HP -->|Defeated| DS[DefeatedState]
    X --> EB[EnemyBody<br/>practice target, same HitReactor]
```

`AiInput` decides with the same small brain as before:

```mermaid
stateDiagram-v2
    [*] --> Idle
    Idle --> Pursue: target known
    Pursue --> Idle: target lost
    Pursue --> Windup: within the planned action's range and seen
    Pursue --> Attack: same, for an action with no windup
    Windup --> Attack: warning over (presses the buttons)
    Attack --> Recover: the character left its attack state
    Recover --> Pursue: time elapsed
    Idle --> Hurt: character staggered
    Pursue --> Hurt: character staggered
    Windup --> Hurt: character staggered
    Attack --> Hurt: character staggered
    Recover --> Hurt: character staggered
    Hurt --> Pursue: character back in control
    Hurt --> Defeat: health gone
```

These are AI intentions, not character states. The character's own states are Idle, Move, Jump, Fall, Attack, Dodge, Defend, Hurt and Defeated, for everyone.

## Responsibilities

| Part | Owns | Does not touch |
| --- | --- | --- |
| `ICharacterInput` | The contract: world-space move, target to face, run, jump, defend, dodge, attack presses | Devices, cameras |
| `InputManager` | Gamepad and keyboard, camera-relative movement, lock-on, cursor | Character rules |
| `AiInput` | Sight, memory, pathing, picking an action and pressing its buttons. Switches off the human-only parts on its object | Movement, moves, animation |
| `CharacterManager` | State machine, team, who is driving (`Possess`) | Where intent comes from |
| `CharacterLocomotion` | Movement from a world direction, facing the input's target | Cameras, lock-on |
| `CharacterHealth` | Vitals and hit reaction. Raises `Hurt` and `Defeated` | Which state to enter. It asks the character for its defence, such as dodge invulnerability or guard |
| `HitReactor` | Stun, knockback, air hold, slam and hit pause for any body | Health, AI |
| `HurtState` | Loss of control while the reaction owns the body | Input |
| `EnemyBody` | Practice targets that are not characters. Health 0 is unlimited | AI |
| `EnemyBrain`, `EnemySenses`, `PathFollower` | Pure decisions, sight and "which way now" | Physics, animation |
| `EnemyProfile` | Toughness, awareness, actions, spacing and recovery of an AI character | Moves and speed, which belong to the character |

Rules worth remembering:

- States and movement read `character.Input`. Nothing below `InputManager` knows about a device or a camera.
- Team is data on `CharacterManager`. It sets the hurtbox type, what the hitbox may damage, and for enemies the `Enemies` layer and tag that lock-on looks for.
- A hit first raises `Hurt`, so the state machine cancels the attack or air hold, and only then moves the body.
- The player can now be staggered, held and slammed by the same rules as an enemy.
- Add `AiInput` in the editor, not at runtime. It must wake before the device components enable.

## Setup

`SampleScene` contains:

- `Itsune_elaine`: the player.
- `Enemy Character`: the same character setup on the Grruzam model, with `AiInput` (Grunt profile) and Team set to Enemy.
- `Training Dummy`: a copy of the enemy that is passive and invincible. It reacts to hits but never fights or loses health.

The old capsule targets (`Enemy`, `Dummy`) are still in the scene, switched off.

To make another AI character, duplicate the player in the Hierarchy, add `AiInput`, and set Team on `CharacterManager`. Enemy for a foe, Ally for a friend. Assign a profile from `Assets/Scripts/Enemy/Data` or leave it empty for defaults.

For pathing around obstacles, add a NavMeshSurface and bake. Without one the AI heads straight at its target.

## Enemy actions

An enemy is the player character with `AiInput` pressing the buttons. What it presses is a list of **actions** on its `EnemyProfile` (`Assets/Scripts/Enemy/Data`).

- **Buttons:** light or heavy, a stick direction, running for the dash attacks, and how many presses in a row (a random number between min and max).
- **Range:** it walks up until the target is within `maxRange`. It never picks an action from inside `minRange`, and backs off to that distance during a windup.
- **Weight:** the chance compared with the other actions. Zero turns one off.
- **Cooldown:** seconds before the same action can be picked again.
- **Windup:** seconds of warning with a red ring and a sound. Hitting the enemy cancels it.

After an attack it stands still for `recoverSeconds`, then circles at `spacing` for a random time and picks again. An empty list falls back to single light attacks at `reach`.

Distances that hit a target standing still, measured in Play mode: light and Special E about 1.7 to 2.2 m, light dash about 3 to 4 m but not every time. Heavy dash never connected, so no profile uses it. Closer than that the swing passes the target.

## Test evidence

| Area | Tests (Edit Mode) |
| --- | --- |
| Health | `HealthTests`: vitals, unlimited dummy, defeat and reset, player defeat |
| Hit reaction | `CharacterHitReactionTests`: stagger and push, resistance, air hold, defeat before hurt |
| AI decisions | `EnemyBrainTests`: transitions, interruption from every state, hold while disabled, defeat |
| Sight and paths | `EnemyPerceptionTests`: cone, range, awareness, walls, memory, path corners, straight-line fallback |
| AI as input | `AiInputTests`: walks toward a visible target, cover hides it, one press in reach, ignores the defeated, team hostility |
| Enemy actions | `EnemyActionTests`: range, weight and cooldown picks, windup, combo presses, circling |
| Data | `EnemyVariantTests`: authored profiles, hittable character prefab |

**Status: no full run recorded.** Guard and lock-on tests were corrected on 22 December 2026. The enemy action tests were added after that, and the repo records no run of them. Play mode has been used to measure attack distances, not to work through the checks below.

## Manual checks

- [ ] Edit Mode suite passes.
- [ ] The player moves, jumps, dodges, combos and locks on exactly as before.
- [ ] `Enemy Character` notices you, walks up, swings a real move, pauses and comes again.
- [ ] Its hit staggers you briefly and costs health. Dodging through it in the invulnerable window avoids it.
- [ ] A windup shows the red ring and sound, and hitting the enemy cancels it.
- [ ] Your hits stagger it. Launcher, three aerial Lights and G2 hold and slam it like the practice target.
- [ ] Lock-on can target it and releases when it is defeated. The body stays lying in the scene.
- [ ] The camera and cursor still follow only the player.
- [ ] `Training Dummy` still takes unlimited damage and never attacks.

## Limitations

- The AI character uses the player's moves and animator controller.
- The AI does not dodge, jump, block or parry yet.
- Each AI looks up its target with a scene search. A shared locator comes later.
- No baked NavMesh in `SampleScene`.
