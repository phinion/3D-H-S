# Coliseum test arena

[Roadmap](CombatRoadmap.md) · [Enemies](EnemyEncounter.md) · [Defence](DefensiveCombat.md)

**Status: built, not yet opened or played in Unity.** Scene: `Assets/Scenes/Coliseum.unity`.

## Where this sits

```mermaid
flowchart LR
    A["1 · Arena<br/>(this doc)"] --> B["2 · Smarter enemies"]
    B --> C["3 · Weapon sets"]
    C --> D["4 · Great sword moves"]
    D --> E["5 · Reactions"]
    style A fill:#2e7d32,color:#fff
```

Stages 1 and 2 are the minimum playable demo.

## Layout

Top-down, north is +Z. One square is about 4 m.

```text
            . - ~ STANDS ~ - .
        .-'   ___ WALL ___    '-.
      .'   .'              '.    '.
     /    /   P4   [B]   P1   \    \
    |    |       [G]   [G]     |    |
    |    | [D]       +         |    |      +   centre (0, 0)
    |    |                     |    |      [Y] you          (0, -9)
     \    \   P3         P2   /    /       [G] grunts       (-4, 5) (4, 5)
      '.   '.      [Y]      .'   .'        [B] brute        (0, 9)
        '-.   '--________--'   .-'         [D] training dummy (-11, -2)
            ' - . ______ . - '             P1-P4 pillars, 10 m out
```

| Ring | Radius | Height |
| --- | --- | --- |
| Fighting floor | 15 m | 0 |
| Wall | 15.5 m | 3 m |
| Low stand | 17.5 m | 5 m |
| High stand | 20.5 m | 7 m |

## What is in the scene

```mermaid
flowchart TD
    S[Coliseum scene] --> F[Fighters]
    S --> A[Arena]
    S --> H[Arena HUD]
    S --> C[Camera, light, lock-on<br/>same as SampleScene]
    F --> P[Itsune_elaine · you]
    F --> G[Enemy Grunt A, B · Grunt profile]
    F --> B[Enemy Brute · Brute profile]
    F --> D[Training Dummy · passive, invincible]
    A --> FL[Floor · sand grid]
    A --> W[Wall + 2 stands · 24 blocks each]
    A --> PI[4 pillars · cover]
```

All fighters are the same `Player` prefab. Only the input, team and profile differ.

## A round

```mermaid
stateDiagram-v2
    [*] --> Fighting: Play
    Fighting --> Cleared: all enemies down
    Fighting --> Defeated: your health gone
    Cleared --> Fighting: R / Select
    Defeated --> Fighting: R / Select
    Fighting --> Fighting: R / Select
```

Restart reloads the scene. Enemies notice you inside 12 m, so walk forward to start.

## HUD

```mermaid
flowchart LR
    CH[CharacterHealth] -->|health left| HUD[ArenaHud]
    CM[CharacterManager] -->|guard meter, team| HUD
    HUD --> O[Bar over each enemy]
    HUD --> PB[Your health + guard<br/>bottom left]
    HUD --> T[Enemies left, banner<br/>restart key]
```

`ArenaHud` only reads. It skips the training dummy and hides a bar when its owner is down.

## Check in Unity

- [ ] The scene opens with no missing references.
- [ ] You land, move and lock on as in `SampleScene`.
- [ ] All three enemies notice you and fight. The Brute is tougher.
- [ ] Bars follow enemies and drop when hit. Yours and the guard bar move.
- [ ] `ARENA CLEARED` and `DEFEATED` show. R and Select restart.
- [ ] Walls and pillars stop you and the enemies.

## Not in this stage

- Enemies do not take turns, block or dodge. That is stage 2.
- No baked NavMesh, so enemies walk straight at you and can snag on a pillar.
- Lighting data is shared with `SampleScene`. Generate lighting here if it looks off.
- Art is basic shapes with two materials: `ArenaSand` and `ArenaStone`.
