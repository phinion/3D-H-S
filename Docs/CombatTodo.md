# Combat development — To-do

**Next up** — Play through the [Phase 7](EnemyEncounter.md#manual-checks) and [Phase 8](DefensiveCombat.md#manual-checks) checks. 7B–7G and 8A–8E are written; a box is ticked once it has been signed off in play.

## Phase 5 — Completed

- [x] 5A · Separate attack selection, state transitions and execution.
- [x] 5B · Configure movement per attack phase.
- [x] 5C · Separate damage, knockback and interruption.
- [x] 5D · Connect enemy lift, aerial hold and slam.
- [x] 5E · Add target selection and bounded attack tracking.
- [x] 5F · Add first-pass hitstop, sound, camera kick and VFX.
- [x] 5G · Verify the full combo, missed launcher and recovery.

## Phase 6 — Combat refinement and game feel

- [x] 6A · Establish the baseline for launcher hits, misses and aerial chains.
- [x] 6B · Tune dash travel, dodge recovery and jump control.
- [x] 6C · Check combo buffering, cancellation and takeoff.
- [x] 6D · Check launcher height, aerial follow-ups and collider interactions.
- [x] 6E · Refine camera unlock and limit low angles during launchers.
- [ ] 6F · **Deferred** — Polish impact effects, sound and camera kick.
- [x] 6G · Review combat ownership and run automated regression checks across all 11 saved combo paths.

**Finish line** — The launcher connects reliably from a sensible distance, deliberate misses remain possible, and the player can explain why a chain ended.

## Phase 7 — Enemy combat framework

- [x] 7A · Share attack execution and repeat-hit prevention. Keep player input and enemy decisions separate.
- [ ] 7B · **Health and death** — Define health, damage, defeat and reset behaviour for a fight. Preserve an unlimited practice target. *(written, awaiting playtest)*
- [ ] 7C · **Enemy states** — Connect idle, pursue, windup, attack, recover, hurt and defeat with clear interruption rules. *(written, awaiting playtest)*
- [ ] 7D · **Detection and navigation** — Test sight, range, obstacles and loss of the player in a small arena. *(written, awaiting playtest)*
- [ ] 7E · **Enemy attacks** — Give the enemy authored attacks. Reuse compatible timing, motion and hit detection code. *(written, awaiting playtest)*
- [ ] 7F · **Telegraphing** — Make the windup, damage window and recovery readable enough to dodge on reaction. *(written, awaiting playtest)*
- [ ] 7G · **Enemy variation** — Change reach, speed or resistance through data and check whether the same behaviour still works. *(written, awaiting playtest)*

**Finish line** — One enemy can spot the player, approach, telegraph an attack, miss, recover, take damage and die.

## Phase 8 — Defensive combat

- [ ] 8A · **Taking a hit** — Implement player hurt, interruption and recovery. Test a hit during startup, suspension and landing. *(written, awaiting playtest)*
- [ ] 8B · **Dodge timing** — Author invulnerability windows and test presses just before, inside and after each window. *(written, awaiting playtest)*
- [ ] 8C · **Guard** — Define block direction, cost and guard break. Decide which attacks can bypass guard. *(written, awaiting playtest)*
- [ ] 8D · **Precision defence** — Prototype a perfect dodge or parry with distinct feedback and a counterattack opportunity. *(written, awaiting playtest)*
- [ ] 8E · **Recovery** — Test knockdown and get-up timing against repeated attacks. Check for unavoidable stun loops. *(written, awaiting playtest)*

**Finish line** — The same enemy swing can hit, miss or be avoided deliberately. Players can tell why each outcome happened.

## Phase 9 — Combat depth

Pick one experiment at a time. Record a keep or drop decision for each.

- [ ] 9A · **Combo expression** — Prototype one charged, delayed or directional branch and compare its risk and reward with the base combo.
- [ ] 9B · **Aerial options** — Try one aerial dash, bounce or launcher follow-up. Check for infinite loops and camera problems.
- [ ] 9C · **Build choices** — Evaluate whether a weapon switch or special ability adds a distinct playstyle.
- [ ] 9D · **Rewards** — Test whether a ranking or resource mechanic encourages varied play. Keep only features that improve the fight.

**Finish line** — A new option changes how the player approaches a fight, has a clear trade-off and leaves the original combo useful.

## Phase 10 — Encounters and vertical slice

- [ ] 10A · **Arena and spawning** — Create a small arena with a clear start, safe spawn points and room for aerial attacks.
- [ ] 10B · **Group combat** — Coordinate enemy attack timing. Test target switching, crowding and threats outside the camera view.
- [ ] 10C · **Combat UI** — Show health, the locked target and essential combat information without hiding attack cues.
- [ ] 10D · **Mini-boss** — Build a final opponent that rewards skills taught in earlier encounters.
- [ ] 10E · **Complete loop** — Connect victory, defeat and restart. Run a fresh-player playtest and fix the biggest points of confusion.

**Finish line** — A new player can complete a polished 5–10 minute session, understand the result and restart without opening Unity.

## Playtest note template

Duplicate this block for each issue.

- Phase / step —
- Move and input —
- Starting position and lock-on status —
- Expected —
- Actual —
- Clip or screenshot —
- Change to try —
- Retest result —

## Deferred

- [ ] Revisit editor portability when a second project needs it.
- [ ] Review plugin packaging and distribution after portability is proven.
