# Defensive combat (Phase 8)

Every way a swing can end goes through one place: `CharacterHealth`. It asks the character what it is doing (`IDefender`), turns that into a `HitOutcome`, and reports it on `Resolved`. The character shows the cue. Nothing else decides.

| Outcome | Why it happens | What the player sees and hears |
| --- | --- | --- |
| Hit | Nothing stopped it | Normal hit cue, stagger |
| Evaded | Hit arrived inside the dodge's invulnerable window | Pale ring, whoosh, "EVADED" |
| Perfect dodge | Inside the early part of that window | Gold ring, bright chime, "PERFECT DODGE", counter opens |
| Blocked | Guard up, attacker inside the arc, meter not empty | Grey ring, thud, "BLOCKED", chip damage only |
| Guard broken | Block emptied the meter | Red ring, deep boom, "GUARD BROKEN", long stagger |
| Parried | Guard raised within the parry window | Gold-white ring, high ring, "PARRY", attacker staggered, counter opens |

Text only shows for the player's character.

## 8A · Taking a hit
A staggered character turns to the attacker and leaves `HurtState` by what the body is doing: held stick resumes walking, ground goes to idle, air goes to falling. Rule: `HurtRecovery.Decide`.

## 8B · Dodge timing
Invulnerability is its own window, independent of dodge cancel.
- **Attacks:** `AttackTiming.invulnerable`, shown as a track in the attack editor.
- **Dodges:** `CharacterLocomotion.dodgeInvulnerable` and `dodgePerfect`, as shares of the dodge so a longer roll keeps its shape.
- **Misses:** A swing that misses is not used up. If the window closes while it is still active, it can still connect. The miss is reported once per swing.
- **Bypass:** `HitReaction.bypass` lets a specific attack ignore invulnerability.

## 8C · Guard
Hold Defend. Settings are on `CharacterManager > Defending > Guard Settings`.
- **Direction:** `arc` is the width of the covered cone, on the ground plane. Hits from behind land in full.
- **Cost:** A block spends `costPerDamage` of the meter. Empty means guard break, then the meter refills.
- **Chip damage:** `chipDamage` is the share that gets through.
- **Regeneration:** The meter refills after `regenDelay` seconds without being hit.
- **Bypass:** `HitReaction.bypass` has `Guard` (unblockable) and `Parry` (blockable but not parryable).

## 8D · Counter
A perfect dodge or a parry opens a counter window (`Counter Settings`). The next attack that starts inside it deals `damageScale` times damage. The window closes when that attack starts, whether or not it connects.

## 8E · Recovery
`RecoverySettings` on `CharacterHealth`:
- **Get-up immunity:** after recovering, no new stagger can start for `getUpImmunity` seconds. Damage still applies.
- **Chain cap:** one unbroken run of staggers ends after `maxChain` seconds.

Set either to 0 to turn it off. Practice dummies ignore both, so combo testing is unaffected.
`StunLoopTests` simulates a relentless attacker and checks that a free stretch always appears.

## Manual checks
Compile-checked and unit-tested only. None of this has been played in Unity yet.
1. Get hit mid-attack, mid-jump and while holding a direction. Confirm you turn to the attacker and resume walking or falling.
2. Dodge into a swing at the very start, in the middle, and late. Expect hit, perfect dodge, evade, then hit again in that order. Tune the two windows on `CharacterLocomotion`.
3. Hold Defend facing the enemy and take hits until the guard breaks. Then stand with your back to the enemy and take one.
4. Tap Defend just before a swing lands. Expect a parry. Attack within 1.5 s and check the damage.
5. Let the enemy hit you repeatedly. You should always get a gap to act.

## Animations
Clips come from `M_Big_Sword/4_Damages` and `5_Revenges`, in `KatanaGruuzam.controller`. Both the player and the AI character use that controller.
- **Hurt:** `Hurt > Ground` is a blend tree. `hurtBig` picks small or big, `hurtVariant` picks one of two takes, and `hurtX` / `hurtY` pick the side the hit came from (x right, y front). Only the front has big clips, so big hits from other sides use the small side clips. `HurtAnimations.Pick` sets the values.
  - **Exits:** Ground fades into Idle at 80%. Air goes to Knockdown > Slam Land when `knockLanded` is set, or into Fall when `fall` is set.
  - **Turning:** the body is not turned to face the attacker, because the clip shows the direction.
- **Guard:** The existing Guard Start, Loop, End and Accept states now use the Revenge clips. A parry crossfades to Accept, which returns to the loop after playing through.
- **Knockdowns:** the `Knockdown` sub-state machine holds every clip in `5__KnockDown`.
  - **Choosing one:** set `knockdown` on an attack's reaction to Fall, Big, Smash or Spear. The side picks the front or back clip, and side hits count as front. The body turns to line up with the attacker because the clips travel. With zero knockback, Smash and Spear use the in-place clips.
  - **Launchers:** a lift plays Launch, then the Air loop. A slam plays Slam Fall. Both are cut from `Front_Smash_Double_Inplace`, and landing plays Slam Land. A launched target now lands on its back even when nothing follows up.
  - **On the floor:** the body lies in Front Down or Back Down for 0.45 s. Hits there play the Damage clip, and can keep it down for about 3 s at most. A hit during the fall costs health but does not restart it; a launcher can still pick the body up.
  - **Getting up:** hold towards the way the body faces to roll forward, away to roll back, or nothing to stand up in place. The AI takes turns. This part cannot be interrupted.
  - **Attacks that use it:** Combo 3 finisher = Fall, Special E = Big, Heavy Dash = Smash, Light Dash = Spear.
- **Not wired:** the Revenge counter-attack clips. The old "Counter A" state now plays the Revenge guard attack but nothing triggers it yet.

## Not done
- No on-screen guard bar.
- The AI never blocks, dodges or parries, so those are tested by the player only.
- The cues for evade, perfect dodge, block and guard break are still placeholder audio, a ring and screen text.
