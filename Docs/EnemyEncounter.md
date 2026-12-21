# Enemy encounter (Phase 7B–7G)

[Roadmap](CombatRoadmap.md)

One enemy finds the player, walks around cover, telegraphs a swing, recovers, takes damage and dies. The unlimited practice dummy still works.

## How it fits together

```mermaid
flowchart TD
    S[EnemySenses<br/>view cone, line of sight, memory] --> B[EnemyBrain<br/>picks the state]
    D[EnemyDummy<br/>hit response, Vitals] -->|Hurt / Defeated| B
    B --> C[EnemyController<br/>runs the state each fixed step]
    C -->|Pursue| M[EnemyMover<br/>navmesh corners, rigidbody velocity]
    C -->|Attack| R[EnemyAttackRunner<br/>clock drives AttackSO timing]
    R --> X[AttackExecution + Hitbox<br/>shared with the player]
    X --> P[PlayerHealth<br/>Vitals, no invulnerability]
    P -->|Defeated| PM[PlayerManager.Defeat<br/>state change cancels attack, holds, buffers]
    R --> T[EnemyTelegraph<br/>colour from damage window]
    P2[EnemyProfile<br/>reach, speed, resistance, health] --> C
```

```mermaid
stateDiagram-v2
    [*] --> Idle
    Idle --> Pursue: target known
    Pursue --> Idle: target lost
    Pursue --> Attack: within reach and seen
    Attack --> Recover: swing finished
    Recover --> Pursue: time elapsed
    Idle --> Hurt: accepted hit
    Pursue --> Hurt: accepted hit
    Attack --> Hurt: accepted hit, swing cancelled
    Recover --> Hurt: accepted hit
    Hurt --> Pursue: stun, hold and slam over
    Hurt --> Idle: target lost
    Hurt --> Defeat: health gone
    Attack --> Defeat: health gone
    Defeat --> Idle: reset
```

## Responsibilities

| Part | Owns | Does not touch |
| --- | --- | --- |
| `Vitals` | Health arithmetic. Max 0 means unlimited. | Scenes, physics |
| `EnemyDummy` | Hit response, knockback, stun, juggle, defeat event, reset | AI decisions |
| `EnemyBrain` | State transitions and interruption rules | Physics, animation |
| `EnemySenses` | Cone, line of sight, memory of last seen position | Movement |
| `EnemyMover` | Velocity and facing along NavMesh corners (straight line without a baked NavMesh) | Hits, states |
| `EnemyAttackRunner` | Plays an `AttackSO` on a clock through `AttackExecution` and `Hitbox` | `PlayerManager`, motion drivers |
| `PlayerHealth` | Player damage and defeat event | Dodge state, so dodges give no invulnerability |
| `EncounterController` | Reset of player and every target (R key, optional auto reset) | Combat rules |

Rules worth remembering:

- Enemy attacks reuse `AttackSO` damage windows, shapes and the per-swing `AttackExecution` (one hit per target per swing). They do not call `AttackMotion.Create`, which needs a `PlayerManager`. Enemy attack assets use `StationaryMotion`.
- Reach scaling copies the shapes into a private `AttackTiming`. Shared assets are never written at runtime.
- The AI stays passive while the body is stunned, held, slamming or in hit pause, so the launcher, aerial Lights and G2 keep full control.
- Player defeat is a state change, so `PlayerAttack.Exit` and the other exits run the same cleanup as any interruption.
- Windup and recovery colours come from the attack's own damage window: amber before it, red during it, blue after it.
- The player has no hit reaction yet. Getting hit only costs health until Phase 8.

## Setup

1. Open the project in Unity 6000.7.1f1 and let it import.
2. Run **Tools > Combat > Build Enemy Arena**. This:
   - creates `Assets/Scripts/Enemy/Data/Enemy_Swipe`, `Grunt` and `Brute`,
   - adds `PlayerHealth` and a `Player Hurtbox` to `Assets/Prefabs/Player.prefab`,
   - copies `SampleScene` to `Assets/Scenes/EnemyArena.unity` (replacing a previous copy), adds cover, bakes a NavMesh, a Grunt, a Brute, a reset controller and a health readout.
3. Open `EnemyArena`, press Play. **R** resets the fight; the fight also resets 3 seconds after the player is defeated.

`SampleScene` is not edited except through the player prefab. The `Grunt` is the baseline; the `Brute` has longer reach, is slower, hits harder, has more health and ignores weak hits.

## Test evidence

| Area | Tests (Edit Mode) |
| --- | --- |
| 7B | `HealthTests`: vitals, unlimited dummy, defeat and reset, player defeat |
| 7C | `EnemyBrainTests`: transitions, interruption from every state, hold while disabled, defeat |
| 7D | `EnemyPerceptionTests`: cone, range, awareness, wall, memory, corners, straight steering |
| 7E | `EnemyCombatTests`: windup has no damage, one hit per swing, next swing hits again, interrupt cancels, resisted hit, dead player, no `PlayerManager` |
| 7F | `EnemyTelegraphTests`: stage boundaries, distinct colours, live stage sequence |
| 7G | `EnemyVariantTests`: reach, speed, resistance, shared asset unchanged, authored data, player prefab and enemy wiring |

**Status: not run.** The Unity project was open in the editor and this session could not launch Unity or `dotnet`, so none of the code has been compiled or tested. The 38 existing tests also have not been re-run after these changes. Run them first: **Window > General > Test Runner > EditMode > Run All**.

## Manual checks

- [ ] Compile is clean and all Edit Mode tests pass (38 existing plus the new ones).
- [ ] Run the arena. The Grunt notices you, walks around the wall, swings, and the colour changes amber, red, blue.
- [ ] Dodge through a swing: you still take the hit (no invulnerability).
- [ ] Hit the Grunt during windup: the swing stops and no damage lands.
- [ ] Brute: light hits do not flinch it but still reduce health; it swings from farther away.
- [ ] Launcher, three aerial Lights and G2 on the Grunt, with and without lock-on. It stays held, slams, and only then pursues.
- [ ] Defeat an enemy while locked on: the lock releases. Let the player die mid-swing and mid-air: no lingering trail, normal gravity, attacks work after R.
- [ ] The practice `Enemy` still takes unlimited damage and resets with R.
- [ ] Break line of sight and hide for 3 seconds: the enemy gives up and idles.

## Limitations

- No enemy or player animation clips: the enemy is a capsule coloured by phase, and a defeated player simply stops.
- The enemy swing has no lunge and no hit pause or camera kick on the player.
- Enemy attacks do not use the motion drivers.
- No player hit reaction, dodge window or invulnerability (Phase 8).
- New files have no `.meta` yet; Unity will generate them on first import and they should be committed then.
