# How the fighters are built (Blender)

Run each step with `blender -b --python <script> -- <in> <out> ...`.

1. `1_gorilla_from_hyper3d.py` / `1_hedgehog_from_hyper3d.py`: slim down the Hyper3D model and fix its bones.
2. `2_gorilla_hammer_moves.py`: gorilla only. Adds the hammer and its two swings.
3. `3_retarget_mixamo.py`: puts the Mixamo moves from `art/moves` on the skeleton. It takes a JSON list of `["ClipName", "path to fbx"]`.
4. `4_fight_moves.py`: cleans the mesh, cuts long Mixamo combos into single strikes (see `CUTS`), and makes the fists-up idle.
5. `5_grapple_moves.py`: adds the grabs and throws from `art/moves/Grapple`.
6. `6_flip_moves.py`: adds the flips from `art/moves/Flipping` (hedgehog only: FlipOver, TwistFlip, Backflip, Macaco).

Copy the result to `game/Assets/Resources/<Fighter>/<Fighter>.fbx`.
