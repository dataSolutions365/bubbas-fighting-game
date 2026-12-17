# Flow check, preview v5 → v6

Frame-by-frame check of every fight scene (`tools/film/flowcheck.py`, run per scene by `flowcheck_run.py`, after the hits solver, on the scene exactly as it renders). Counts are flagged frames. Target: zero.

| Scene | v5 flags | v6 flags |
|---|---:|---:|
| alley | 168 | 0 |
| factory | 171 | 0 |
| shrine | 149 | 0 |
| castle | 210 | 0 |
| temple | 123 | 0 |
| volcano | 149 | 0 |
| pit | 136 | 0 |
| **all** | **1106** | **0** |

Both columns come from the same checker, so the counts compare like for like. The v5 column re-runs the v5 code (commit 2aa4243) with the final checker. A first draft of the checker counted 1,394 flags on v5; it was then tightened so that a boxer's bounce, a fast run and a landing frame are not counted as faults, and the run-off check was added.

## v5 flags by kind

| Scene | side swap | run-off | facing away | backs off mid-attack | foot slide | float | dead gap | teleport | pop (blend < 4) |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| alley | 1 | 5 | 7 | 25 | 116 | 0 | 0 | 0 | 14 |
| factory | 0 | 10 | 0 | 47 | 101 | 0 | 0 | 0 | 13 |
| shrine | 1 | 42 | 0 | 13 | 86 | 0 | 0 | 0 | 7 |
| castle | 2 | 18 | 0 | 22 | 163 | 0 | 0 | 0 | 5 |
| temple | 0 | 0 | 0 | 0 | 112 | 0 | 0 | 2 | 9 |
| volcano | 0 | 20 | 0 | 5 | 111 | 0 | 0 | 1 | 12 |
| pit | 1 | 14 | 0 | 20 | 85 | 5 | 0 | 0 | 11 |

## What each check means

1. **Side swap**: the two fighters change sides on screen (a run-by, or the camera crossing the line), except during a scripted throw, flight or flip. **Run-off**: a clip carries the body more than 0.7 m (scaled to size) off the fighter's spot.
2. **Facing away**: within 3 m, a fighter faces more than 35° away from the other. **Backs off mid-attack**: he moves away from the other while one of his own attacks plays.
3. **Foot slide**: a planted foot (ankle within 4 cm of its standing height above the floor, found by a ray down onto the floor mesh) moves more than 2 cm in a frame. **Float**: both feet more than 4 cm up for 4+ frames outside a jump, flip, throw, knockdown or hold.
4. **Dead gap**: more than 12 frames where neither fighter attacks, blocks, reacts or closes in (not after the fight is over and one leaves).
5. **Teleport**: the root's speed changes by more than 15 cm, or it turns more than 20°, in one frame. **Pop**: a clip cuts in over less than 4 frames (hit reactions snap in over 2 on purpose).

## What changed

- **Blends**: every clip change blends over at least 4 frames. In v5, setting a strip's auto-blend off reset its blend to 0, so every clip change popped (the 75 pop flags).
- **Foot locks** (`tools/film/footlock.py`): a two-bone IK on each leg, baked per frame. A planted foot stays where it landed. In a guard stance both feet stay on the ground. When the body moves too far over a planted foot, the foot takes a real step (lifted, 4 frames), never both feet at once. Legs are left alone in flights, throws and flips.
- **Walks matched to the stride**: walk and run speed comes from each clip's own stride (the planted foot's speed), so feet don't skate. The T-rex's charge eases in and out.
- **Facing**: each fighter turns to face his opponent, at most 9° a frame, except in flights, holds and scripted turns.
- **No backing off mid-swing**: a step-in is held to the end of the attack, or to the end of a run of attacks. In a combo the attacker keeps coming and the target is driven back (staggers add up and hold). A blow that is in too deep moves the target back, not the attacker. Step-ins stay within 15 cm of the line between the two fighters, so nobody steps round the other.
- **Landings**: after a flip or a dive the fighter carries on from where his body came down. Jacke and Megaton now drop in short of their marks, so the dive carries them onto the mark.
- **Reactions**: HitBody is no longer used on these rigs (it carried bodies 1-2 m forward, into the attacker). HitStomach is used instead, and scripted pushes give the knockback.
- **Scenes**:
  - Alley: Speed Zinc sprints in down his own side of the alley; no run-by.
  - Volcano: Megaton is now hurled forward, the way Jacke's arms throw, so he stays on the right of the screen.
  - Castle: the drive starts from where the Phantom's flip slash lands.
- **Intaragias exit**: no leap. He takes a heavy, stride-matched walk out in the sun, with dust and a camera shake on every footfall. He smashes straight through a broken pillar (stone shards, dust, shake) and walks on toward the volcano smoke. The shot runs 32 frames longer.

Per-flag lists (frame, fighter, what) are in `diag/flowcheck_v5_flags/` and `diag/flowcheck_v6_flags/`.
