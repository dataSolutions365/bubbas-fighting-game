# How the fighters are built (Blender)

Run each step with `blender -b --python <script> -- <in> <out> ...`.

1. `1_gorilla_from_hyper3d.py` / `1_hedgehog_from_hyper3d.py`: slim down the Hyper3D model and fix its bones.
2. `2_gorilla_hammer_moves.py`: gorilla only. Adds the hammer and its two swings.
3. `3_retarget_mixamo.py`: puts the Mixamo moves from `art/moves` on the skeleton. It takes a JSON list of `["ClipName", "path to fbx"]`.
4. `4_fight_moves.py`: cleans the mesh, cuts long Mixamo combos into single strikes (see `CUTS`), and makes the fists-up idle.
5. `5_grapple_moves.py`: adds the grabs and throws from `art/moves/Grapple`.
6. `6_flip_moves.py`: adds the flips from `art/moves/Flipping` (hedgehog only: FlipOver, TwistFlip, Backflip, Macaco).
7. `7_hedgehog_cape.py`: hangs the hedgehog's cape from his back instead of his left shoulder (run on the game FBX).
   `6_sword_moves.py`: hooded warrior only (instead of `6_flip_moves.py`). Cuts the moves from `art/moves/Sword` and `art/moves/Flipping` into his swings, flips and sword guard.
8. `8_gorilla_mouth_colors.py` (once, on `ArmoredGorilla_Color.png` and `_Normal.png`): paints the mouth colours into an unused corner of the texture. Then `8_gorilla_jaw.py`: gives the gorilla a jaw bone, cuts his lips apart and adds teeth, a tongue-coloured floor and a dark mouth behind them (run on the game FBX: `-- in.fbx out.fbx [preview dir] [texture]`). `GorillaJaw.cs` opens it on his roars.

The hooded warrior came without bones, so his step 1 is `1_warrior_rig.py`: it builds a Mixamo skeleton, adds a `SwordTip` bone and skins the sword to his right hand. After `6_sword_moves.py` he also gets `6_flip_moves.py`, so he flips when he jumps. Give step 4 a third argument, a comma list of extra source clips to keep for step 6 (listed at the top of `6_sword_moves.py`).

Copy the result to `game/Assets/Resources/<Fighter>/<Fighter>.fbx`.

## The dino (no Mixamo: he isn't shaped like a person)

1. `1_dino_from_hyper3d.py <base_basic_pbr.fbx from the Hyper3D zip> <dino_clean.blend> <texture folder>`:
   deletes the stray floating hourglass piece, slims the mesh to about 60k triangles, and paints the red
   black-widow hourglass on his back (writes `Dino_Color.png` and `Dino_Normal.png`).
2. `2_dino_rig_moves.py <dino_clean.blend> <Dino.fbx> [preview folder] [Clip,Clip]`: builds his skeleton
   (same bone names as the other fighters, plus `Jaw`, `Tail1`-`Tail6` and `HornTip`), skins it with
   automatic weights, keyframes every move and exports the FBX. With a preview folder it also saves a
   picture strip of each move (side and front view) to check them. To change a move, edit its `clip(...)`
   lines and run it again.

Copy `Dino.fbx` and the two textures to `game/Assets/Resources/Dino/`. The move numbers (damage, timing)
for the dino are in `GorillaArena.DinoMoves`, and his specials are in `GorillaFighterDino.cs`.
