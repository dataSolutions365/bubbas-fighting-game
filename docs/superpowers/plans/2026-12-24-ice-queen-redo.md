# Ice Queen Redo Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Ice Queen becomes the Injustice-style sample fighter: new basic moves with heavier hits, three specials (Frost Spear, Snowstorm Snowman, Winter's Throne SUPER!) and a ~10 s movie LIGHTS OUT.

**Architecture:** Everything stays inside the existing fight systems: her basic moves in `GorillaArena.QueenMoves`, specials as `GorillaFighter.Signature` values run from the newcomer dispatch, LIGHTS OUT in `GorillaFinisher` using the existing camera-shot override (`HasShot/ShotPos/ShotLook`) and the LIGHTS OUT movie bars. Props (scepter, dagger, spear, icicles, snowman, throne, chains) are procedural, in a new `GorillaIceProps.cs`, next to `GorillaIce.cs`.

**Tech Stack:** Unity (WebGL), C#. Checks: `dotnet build ci/UnityCompileCheck.csproj` (cloud), `ci/check-clock.sh` (cloud), play-mode check `StageShots.QueenCheckFromCommandLine` (laptop Unity, not batchmode).

**Spec:** `docs/superpowers/specs/2026-12-24-ice-queen-redo-design.md`

## Global Constraints

- Fight code reads time only through `GorillaClock` (`ci/check-clock.sh` must pass); every new `Update/LateUpdate` starts with `if (GorillaClock.Frozen) return;`. Online play runs lockstep on both devices.
- `UnityEngine.Random` may be used only for looks (positions of shards/snow), never for damage, hits or timing.
- SUPER! (Winter's Throne) and LIGHTS OUT can't be blocked and always land. Frost Spear and Snowstorm Snowman can be blocked.
- LIGHTS OUT `GorillaFinisher.Length(Kind.Shatter)` <= 10 s.
- Public code only: nothing private in anything committed here.
- Her keys 1/2 use only equipped shop specials; `frost-nova` and `blizzard` stay in the shop and `SignatureFor`, but are no longer her defaults.
- Power bar settings (MeterPerHealthDealt 1.0 / Taken 0.45, per-hit cap) are not changed.
- Laptop Unity is shared with other work: check before running Unity there.

## Review Focus

1. Against a giant (Intaragias, Megaton) and a floater (Chrome Sea): Icicle Drop, Frost Spear and the snowman's fists must still hit (aim at their chest/height, not a fixed y).
2. Opponent blocking: Frost Spear and Snowman are blocked (chip damage, no freeze); Winter's Throne still lands.
3. Opponent against the arena wall or a Boxing Ring rope: Glide Strike / Frostbite Throw / snowman knockback don't push them through or out of bounds.
4. Rematch / next round straight after LIGHTS OUT or Winter's Throne: every prop is destroyed, the victim's materials and pose are restored, camera control returns (`HasShot` false).
5. Online: the same fight replayed on two devices stays in sync (no `Time.*`, no gameplay randomness) — `ci/check-clock.sh` plus the online check `StageShots.OnlineCheckFromCommandLine` with icequeen.

Each line has its check in Task 1's `queen.txt` and is filled in by the task that owns the code.

---

### Task 1: The Queen check (the test harness every other task fills in)

**Files:** Create `game/Assets/Scripts/Gorilla/GorillaArenaQueenCheck.cs` (editor-only, `#if UNITY_EDITOR`, pattern of `GorillaArenaLearnClip.cs`); Modify `game/Assets/Editor/StageShots.cs` (add `QueenCheckFromCommandLine`, args `-queenOut <dir>`).

**Interfaces — Produces:**
- Env var `BUBBA_QUEEN_CHECK=<folder>`; writes `<folder>/queen.txt`, `frames/fNNNNN.jpg` (one in three, 960x540) and `captions.txt`.
- `queen.txt` lines: `<move>|<opponent>|LANDED|NO HIT|BLOCKED|<seconds>|hitstop=<0/1>` and `LIGHTSOUT|<opponent>|<seconds>`, `CLEANUP|ok|<leftover object names>`, last line `ERRORS|<count>`.
- Moves played, by display name: Frost Palms (J J J), Ice Dagger (U), Scepter Strikes (K K K), Frozen Floor (F+K), Icicle Drop (I), Glide Strike (L), Frostbite Throw (grab), Frost Spear (Q), Snowstorm Snowman (G), Winter's Throne (V), plus Frost Spear and Snowman again with the opponent holding block, Winter's Throne with opponent blocking, Glide Strike with the opponent against the right wall, then LIGHTS OUT.
- Opponents: megaton, hedgehog (Speed Zinc), dino (Intaragias), chromesea. Use the LEARN MOVES demo driver (`StartDemo`) so the opponent is a real fighter.

- [ ] Write the check; it must print one line per move per opponent even if the move doesn't exist yet (`NO HIT`).
- [ ] Run on laptop: `Unity -projectPath game -executeMethod StageShots.QueenCheckFromCommandLine -queenOut Recordings/queen` → expect today: most new moves `NO HIT`/missing (the failing baseline). Save that queen.txt as `baseline.txt`.
- [ ] `dotnet build ci/UnityCompileCheck.csproj` passes; commit.

### Task 2: Her stance, glide and basic moves

**Files:** Modify `game/Assets/Scripts/Gorilla/GorillaArena.cs` (`QueenMoves`, her `FighterDef` blurb/abilities); Create `game/Assets/Scripts/Gorilla/GorillaIceProps.cs`.

**Interfaces — Produces:**
- `static class GorillaIceProps`: `Transform Scepter(Transform hand, float scale)`, `Transform Dagger(Transform hand, float scale)` (both melt away via `Melt(Transform t, float seconds)`), `void Slick(Vector3 from, Vector3 dir, float length, float scale)` (floor ice streak), `Transform Icicle(Vector3 above, float scale)`, `void Sheet(Vector3 at, float scale)` (ice under her feet while moving).
- Move-set values (clip, speed, damage, hitAt): Frost Palms `Jab 1.0 5 0.42` / `Cross 1.0 6 0.33` / `SpellCast 0.9 10 0.45 bigHit`; Ice Dagger `PowerPunch 0.9 11 0.47 bigHit`; Scepter Strikes `SwordOutward 1.1 6 0.31` / `Cross 1.1 7 0.3` / `SwordHeavy 0.95 13 0.5 bigHit` with limb `RightHand`, prop Scepter; Frozen Floor = `sweep` `BodyCross 1.0 8 0.42 bigHit` + Slick, opponent knocked down; Icicle Drop = `flipKick` `SpellCast 0.9 14 0.6 cooldown 1.5 bigHit`, no travel, icicle lands on `ChestOf(opponent)` x/z; Glide Strike = `lunge` `SpellCast 1.0 13 0.45 bigHit travel 2.2 stepIn 1.2`.
- Idle `idleClip` stays her model's idle; `runSpeed` 1.9 kept, but run uses `walkClip` + Sheet (she glides; no run cycle).

- [ ] queen.txt: all seven basic moves `LANDED` vs all four opponents (dino and megaton included).
- [ ] Implement; Icicle Drop and Frozen Floor are the special-case moves: spawn props on the move's hit frame (`ElementStrikeFrame` path or a `Current.clip` check in her strike frame).
- [ ] Re-run Unity check, compile check, `ci/check-clock.sh`; commit.

### Task 3: Heavy hit feel

**Files:** Modify `game/Assets/Scripts/Gorilla/GorillaFighterNewcomers.cs` (`ElementStrikeFrame`, icequeen branch).

**Interfaces — Produces:** on every landed basic hit: `Hitstop(0.07f)`, `opponent.Hitstop(0.09f)`, frost puff at `ChestOf(opponent)`; on a `bigHit` that ends a string (third J, third K, U, I, L): `SuperSlowMo?.Invoke(0.35f, 0.3f)` and knockback across the ice (`opponent.Slide(dir * 2.5f, true)` over 0.3 s, stopped at `arenaHalfWidth - 0.2f`). Chill/freeze-on-4 kept.

- [ ] queen.txt: `hitstop=1` on every basic LANDED line; Glide Strike at the wall: opponent x stays within `arenaHalfWidth`.
- [ ] Implement, re-run, commit.

### Task 4: Frostbite Throw

**Files:** Modify `game/Assets/Scripts/Gorilla/GorillaFighterGrapple.cs` (icequeen: always the Fling path).

**Interfaces — Produces:** when `fighterId == "icequeen"` grabs, `nextGrab = Grab.Fling`; during the hold, frost climbs the victim's arm (`GorillaSuperFx.Puff` along `LeftForeArm`→`LeftArm` bones, 0.6 s) and `Said("FROSTBITE!")`; the fling slides them along the floor (no air) and stops at the wall with an ice burst (`GorillaIce.Shatter`).

- [ ] queen.txt: `Frostbite Throw` LANDED vs megaton, hedgehog, chromesea; vs dino it uses the existing small-on-giant path and must not error.
- [ ] Implement, re-run, commit.

### Task 5: Frost Spear (Q)

**Files:** Modify `GorillaFighterNewcomers.cs` (`RunFrostBolt` becomes the spear; display name `Signature.FrostBolt => "Frost Spear"`), `GorillaIceProps.cs` (`Transform Spear(Transform hand, float scale)`), `GorillaArenaLearn.cs` tip.

**Interfaces — Produces:** wind-up 0.5 s with the spear forming in her right hand (clip `SpellCast2` if present else `PowerPunch`, speed 0.85), thrown on the release frame; flies at 14 m/s toward `ChestOf(opponent)` (aim height = their chest, fixes the Chrome Sea miss); 9 damage, `Freeze(1.4f)` unless blocked. Signature id `FrostBolt` kept (saved data and online messages use it).

- [ ] queen.txt: Frost Spear LANDED vs all four; BLOCKED when blocking (no freeze).
- [ ] Implement, re-run, commit.

### Task 6: Snowstorm Snowman (G)

**Files:** Modify `GorillaFighter.cs` (add `Signature.SnowmanSlam` at the END of the enum), `GorillaFighterNewcomers.cs` (dispatch + `RunSnowmanSlam`, display name "Snowstorm Snowman", ice colour, `IceSig`), `GorillaArena.cs` (her `ultimate = Signature.SnowmanSlam`), `GorillaIceProps.cs` (`Transform Snowman(Vector3 at, Vector3 facing, float height)`: three packed-snow spheres, coal eyes, icicle arms with two-bone joints; `void Snowstorm(Vector3 at, float radius, float seconds)`), `GorillaArenaLearn.cs` tip.

**Interfaces — Produces:** timeline 0–0.8 s storm around her (snow streaks, `GorillaIce.Mist`), 0.8–1.6 s snow packs into a snowman 2x her height behind her, 1.6–2.2 s it raises both arms, 2.2 s fists come down on `opponent.transform.position` → 14 damage, knocked down, ice burst; snowman crumbles to snow by 3.0 s; move ends 3.0 s. Blockable: blocked = 3 damage, no knockdown. If the opponent is out of reach (> 4 m) at 2.2 s, `Missed()`.

- [ ] queen.txt: Snowstorm Snowman LANDED vs all four (dino is ~2.4x her height: the fists aim at his chest); BLOCKED when blocking; CLEANUP lists no "Snowman" objects after the round.
- [ ] Implement, re-run, commit.

### Task 7: Winter's Throne (SUPER!)

**Files:** Modify `GorillaFighter.cs` (`Signature.WintersThrone` at the end), `GorillaFighterNewcomers.cs` (replace `RunAbsoluteZero` usage; `IsNewcomerSuper` includes it), `GorillaFighterSuper.cs` (the two `AbsoluteZero` checks also cover `WintersThrone`), `GorillaFighterSureSuper.cs` if it lists supers, `GorillaArena.cs` (`superMove = Signature.WintersThrone`), `GorillaIceProps.cs` (`Throne(Vector3 at, Vector3 facing, float scale)`, `Chains(GorillaFighter victim)`, `Chandelier(Vector3 above, float scale)`), `GorillaArenaLearn.cs` tip.

**Interfaces — Produces:** ~5 s, uses `SuperFocus/SuperDistance/SuperYaw` like the other supers: 0–1 s floor freezes outward from her (frost disc grows to the arena edge); 1–2 s throne rises behind her, ice chains pin the opponent where they stand (`Freeze`); 2–3 s she sits (clip `Taunt`), camera low and wide; 3–3.6 s she points (`Cross`), chandelier drops from 6 m; 3.6 s impact: 18 damage, shatter, knocked down; 3.6–5 s pieces fall, throne melts. Unblockable (goes through the sure-super path).

- [ ] queen.txt: Winter's Throne LANDED vs all four and LANDED while the opponent blocks; CLEANUP no Throne/Chandelier/Chains objects.
- [ ] Implement, re-run, commit.

### Task 8: LIGHTS OUT movie (Shatter)

**Files:** Modify `game/Assets/Scripts/Gorilla/GorillaFinisher.cs` (`Shatter`, `Length`), `GorillaFinisherShow.cs` (static `HasShot/ShotPos/ShotLook` setters already there: add a `ShatterShot(float t)` called from `LateUpdate`), `GorillaArenaFeel.cs` only if the music/banner wait needs the new length.

**Interfaces — Produces:** `Length(Kind.Shatter) = 9.5f`. Shots (camera via `HasShot`): 0–2 s close-up on her face (`winner.Bone("Head")`, 1.1 m in front), cold-blue finisher lamp up; 2–4 s low wide shot from the floor, frost creeps over the victim (`IceOver` over 2 s); 4–6 s orbit 120° round the statue at 2.5 m; 6–8 s over her shoulder while she walks to the statue (`FinisherMove` walk then `Jab` tap at 7.8 s); 8–9.5 s slow-motion shatter (`SuperSlowMo 0.25` for 0.8 s), shards toward the camera, she turns her back. `HasShot = false` after 9.35 s. Announcements: "FROZEN SOLID!" at 2 s, "SHATTERED!" at 8 s.

- [ ] queen.txt: `LIGHTSOUT|<opp>|<=10.0` for all four; CLEANUP ok; next round starts with the victim's materials restored.
- [ ] Implement, re-run (also run `StageShots.LearnClipFromCommandLine -learnOnly icequeen` so LEARN MOVES shows it), commit.

### Task 9: Names, defaults, LEARN MOVES

**Files:** Modify `GorillaArena.cs` (her `abilities = { "thick-hide", "frenzy", "frost-nova", "blizzard" }` so 1/2 have no default of hers — confirm in `GorillaFighterSpecials`/equip code that passives in slots 0/1 don't fire on 1/2; if they do, use an empty default list instead; blurb rewritten), `GorillaArenaLearn.cs` (`MoveTips` for all new names; drop Glacier Spikes/Absolute Zero lines only if no other fighter uses them), `GorillaArenaOwnSpecialsClip.cs` (her entries → frost-spear/snowman), the phone buttons for 1/2 hide when the slot is empty.

- [ ] LEARN MOVES check `-learnOnly icequeen` lists exactly: LIGHTS OUT, SUPER! Winter's Throne, Frost Spear, Snowstorm Snowman, then the basics; all LANDED.
- [ ] Implement, compile check, commit.

### Task 10: Whole-branch checks and the clip for Preston

- [ ] Full queen.txt: every line LANDED / BLOCKED as expected, LIGHTSOUT <= 10 s, CLEANUP ok, ERRORS 0. Compare against baseline.txt.
- [ ] `StageShots.OnlineCheckFromCommandLine` with an Ice Queen fight passes (same checksums).
- [ ] `StageShots.ComboCheckFromCommandLine` still passes for icequeen (combo cap).
- [ ] Review clip (not batchmode, HUD on): every move vs Megaton with captions, then LIGHTS OUT; ffmpeg to mp4 in `/mnt/project-files/ice-queen-redo/`.
- [ ] Push branch, open PR, send clip to Preston. Nothing deployed without his yes.
