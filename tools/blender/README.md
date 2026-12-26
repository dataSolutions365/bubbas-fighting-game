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

## The Rodin fighters (Fire King, Chrome Sea, Megaton, Phantom Mask, and the new Jacke Nelson / Speed Zinc / Intaragias)

They come from Rodin at ~500k triangles, without bones, standing on the floor facing -Y.

0. `0_slim_rodin.py <in.glb> <Name_slim.blend> <Name> <triangles> [texture px] [texture folder]`: merges doubled
   vertices, decimates (25k for most, 35k for Megaton, Jacke and Intaragias, 3k for swords at 1024 px) and writes
   `<Name>_Color.png`, `_Normal.png` (and `_MetalRough.png`), each under 6 MB.
1. `1_humanoid_rig.py <Name_slim.blend> <Name1.blend> [sword=1.1] [shoulder=0.10] [reach=0.065] [hips= knee= neck= head= shz= hand= hipx=]`:
   finds the joints and builds the Warrior's skeleton (also writes `Name1.fbx`). `sword=` adds SwordTip and SwordGrip.
   Settings used: Megaton `shoulder=0.115`; Phantom Mask `sword=1.1 reach=0.055`; Fire King `sword=1.1`; the others are in each folder's CREDITS.txt.
   `1_sword_prop.py <Sword_slim.blend> <Fighter>Sword.fbx 1.1`: the separate sword (grip at the origin).
   `1_gun_prop.py <TommyGun_slim.blend> TommyGun.fbx [muzzle=0.72]`: Jacke's tommy gun for his finisher (slimmed to 8k
   triangles at 1024 px). Rear pistol grip at the origin, barrel +Z, top +Y, scaled so the muzzle is at z = 0.72 where
   `GorillaFinisherShow.MakeGun` puts the flash. Goes in `Resources/JackeNelson2/`.
   `1_javelin_prop.py <Javelin_slim.blend> <out folder> <Fighter> [length=2.0] [grip=0.4]`: Sir Aurelius's javelin as
   two models, both 2 m. `<Fighter>Sword.fbx` is held like a sword (grip 0.4 of the way up from the butt at the origin,
   point toward Unity -Z and the flat along Y, the same as `FireKingSword.fbx`). `Javelin.fbx` is the thrown one (point
   +Z, middle of the shaft at the origin).
   `1_horse_prop.py <Horse_slim.blend> Horse.fbx [head=2.4]`: Sir Aurelius's horse, a static prop (18k triangles, 1024 px):
   faces +Z, hooves on y = 0, centred, 2.4 m to the top of the head. The legs below the barding (0.66 m up) are child
   objects FrontLeft, FrontRight, BackLeft and BackRight, each pivoting at its top where it meets the body, so the game
   can swing them for a walk or a rear. The tail stays on the body.
   Ice Queen: `1_humanoid_rig.py ... gown=1 reach=0.055`. Her ball gown reaches the floor, so the skirt (and the legs
   hidden in it) follows the hips with a little of each leg, instead of tearing between the legs. Then steps 3-5,
   `6_get_up.py` and `9_fists.py`, as for Megaton.
2. Steps 3, 4, 5 as above (the job list is the Warrior's: every `art/moves` clip). Sword fighters: step 4 with the
   extra keep list, `6_sword_moves.py`, `6_flip_moves.py`. Chrome Sea and Speed Zinc: `6_flip_moves.py`. Everyone
   without the sword step: `6_get_up.py` (adds Roll).
Intaragias isn't shaped like a person: `DINO_FIT=intaragias_fit.json DINO_TALL={} 2_dino_rig_moves.py <slim.blend> <out.fbx>`.
3. Megaton only, on the game FBX: `8_shoulder_weights.py Megaton.fbx Megaton.fbx metal=Megaton_MetalRough.png`. Heat weights split
   his steel shoulder plates between the chest and the arm, so from the T-pose they flared out and tore when his arms came
   down or across. This gives the steel near each shoulder to the arm bone whole and smooths the weights round the joint.
4. Last, on the game FBX: `9_fists.py <Name>.fbx <Name>.fbx` (Fire King, Megaton, Phantom Warrior; Ice Queen needs `thumbmin=15` for her right thumb).
   Ice Queen then: `8_head_weights.py IceQueen.fbx IceQueen.fbx z0=1.40 z1=1.525 width=0.12 back=0 front=0.2` (her face was split
   between Head and Neck, so it twisted when she turned her head). Sir Aurelius (helmet down to z 1.44):
   `z0=1.41 z1=1.47 width=0.14 back=0.16 front=0.17`. Rodin hands have no finger
   bones, so punches were open palms. This adds two finger bones and a thumb per hand, splits the hand weights onto them and
   keys a fist into the punch, strike and guard clips, a grip into the sword clips and a relaxed curl elsewhere (grabs,
   throws and falls stay nearly open). Options: `fist=78 thumb=40`. Chrome Sea is left open: her Rodin fingers came out as
   a claw. Regenerate hands in Rodin with "hands in tight closed fists" for her.
5. Jacke Nelson's suit (JackeNelson2) only, after step 4: `2b_rodin_hammer.py ArmoredGorilla.fbx JackeNelson2.fbx JackeNelson2.fbx`.
   Takes the war hammer from the old gorilla, puts it across his right fist (head on the thumb side, using the finger
   bones from `9_fists.py`) and makes HammerSmash and HammerSide for his arm length. Options: `grip=0.18 back=0.05`.
6. Jacke Nelson's suit, last: his mouth, with the old gorilla's jaw scripts fitted to the Rodin head:
   `8_gorilla_mouth_colors.py JackeNelson2_Color.png JackeNelson2_Normal.png uv=1,12`, then
   `8_gorilla_jaw.py JackeNelson2.fbx JackeNelson2.fbx [preview dir] [JackeNelson2_Color.png] mouth_z=1.458 lip_front=-0.212
   corner_y=-0.175 half=0.048 hinge=-0.085,1.49 chin=-0.20,1.42 size=0.45 fade=0.14 cut=plane uv=1,12 simplify=0.3`.
   Same Jaw bone name, so `GorillaJaw.cs` opens it on RoarMutant and the Canopy Crash victory roar. To check it in Unity:
   `Unity -batchmode -projectPath game -executeMethod StageShots.JawFromCommandLine -jawOut <folder>` (close-ups, shut and open).
   Last, his open sleeves and arm holes get an inside lining (Preston saw through the back of his arms):
   `8_inner_faces.py JackeNelson2.fbx JackeNelson2.fbx radius=0.18 below=1.4 simplify=0.3`.
   Then his shoulders and the coat front for the tommy gun finisher (Preston saw his arms come away from his body):
   `8_shoulder_weights.py JackeNelson2.fbx JackeNelson2.fbx radius=0.16` (the skin round his arm holes was 100% on the
   collarbone bones, so it stuck out in T-pose "wings" whenever his arms came down), then
   `9e_jacke_coat_bones.py JackeNelson2.fbx JackeNelson2.fbx JackeNelson2_Color.png`: LeftCoat/RightCoat bones and a
   swing-open copy of each jacket front, folded away (scale 0.001) in every clip; `GorillaFinisherShow` opens the left one.
   Intaragias: `intaragias_fit.json` has `tail_floor` (tail kept above this height in every clip) and `tail_lift`.

To check a fix: `preview_poses.py <in.fbx> <out.png> <Color.png> "BoxIdle@0.3,Hook@0.45,..." frame=upper views=front,q,back`
(a picture sheet, one column per pose; `frame=hand` follows the right hand).

## Adding a clip to a finished fighter

Run `3_retarget_mixamo.py <game FBX> <out FBX> <jobs.json>` on the game FBX itself (its clips are kept), then
`9b_copy_fingers.py <out FBX> <game FBX> NewClip=FromClip` so the new clip's finger bones from `9_fists.py` hold the same
curl as another clip (they would be open otherwise). Done this way: Megaton `MegaDrop` (Creature Pack "mutant jump attack",
fingers from JumpAttack), Fire King and Ice Queen `SpellCast` ("Spell Cast") and `SpellCast2` ("Sword And Shield Casting"),
fingers from Dying (open hands).

## Something rigid in the hands

`8_rigid_hands.py <game FBX> <out FBX> [radius=0.2] [back=0.35] [reach=0.09] [hub=0]` makes what a fighter holds (Metal
Zinc's saw blades) move wholly with the hand bone, and strips the forearm and hand weights that heat weighting leaks onto
nearby body parts. Run it last, on the finished FBX. Metal Zinc used the defaults.

## Fire King's dragon (Preston's Hyper3D fire dragon, for the Dragon Form finisher)

`10_fire_dragon.py <base_basic_pbr.fbx> <texture folder> <out folder> [triangles=30000] [px=1024] [preview=folder]`
takes `base_basic_pbr.fbx` and the `texture_*.png` files from the Hyper3D zip (GitHub release `Dragon`). It slims the
model from 1M to 30k triangles, gives it a skeleton (`Root`, `Hips`, `Spine1-2`, `Neck1-3`, `Head`, `Jaw`, `Tail1-6`,
each wing `Wing{L,R}Shoulder/Arm/Forearm/Finger1a/1b/2a/2b/3`, and four legs `Arm/Hand/Leg/Foot{L,R}`), weights it by
hand (nearest bones; the wings only to their own bones, the lower jaw only to `Jaw`) and writes `FireDragon.fbx`,
`FireDragon_Color.png`, `_Normal.png` and `_Emission.png` (the orange-red parts glow, as if lit by fire from inside).
Copy the FBX and the three textures to `game/Assets/Resources/Finishers/`; `FireDragon.mat` there uses them. The FBX has
no animation: `GorillaFinisherDragonRig.cs` moves its bones (wingbeat, tail, neck, jaw). With `preview=` it also
saves pictures of the rest pose and a test pose to check the skinning.

## Preston's T-Rex (Intaragias's Big Daddy finisher)

`11_trex.py <base.fbx> <texture folder> <out folder> [triangles=30000] [px=1024] [preview=folder]`

The Hyper3D T-Rex (1M triangles, mid-lunge, mouth open, facing -Y) slimmed to about 30k triangles and given a
skeleton by hand: Root, Hips, Spine1-2, Neck, Head, Jaw, Tail1-6, and on each side Thigh, Shin, Foot, Toe (the knee,
ankle and toe are found from the mesh) and Arm, Hand. Weights go to the nearest few bones, each region kept to its own
bones (each leg to its own side, the lower jaw to Jaw only). Writes `TRex.fbx`, `TRex_Color.png`, `TRex_Normal.png`
and `TRex_Emission.png` (only the yellow eyes glow). `preview=` saves pictures of the rest pose and a test pose to
check the skinning. Nothing is animated in the file: `GorillaFinisherTRex.cs` walks it with its feet planted (two-bone
IK per leg), sways the tail, bobs the head and works the jaw. Its material `TRex.mat` (Standard, tint 0.52 for a
darker look, smoothness 0.38, amber eye emission) sits beside it in `Resources/Finishers`.

## Preston's finisher props (chrome wave, golden crest, crate, barrel, tire)

`12_finisher_props.py <folder with the unzipped downloads> <out folder> [only=Name,Name]`

Each Hyper3D download (`base.fbx` and its textures, one folder each) slimmed, turned and scaled so its longest side
is one metre, written as `<Name>.fbx` with `<Name>_Color.png` and `<Name>_Normal.png`:

| Out | From | Triangles | Maps | Used by |
|---|---|---|---|---|
| ChromeWave | LiquidWave | 10k | 1024 | Chrome Sea's Mind Tide (`GorillaFinisherWave.cs`): stretched into a long wall that curls toward +Z; `ChromeWave.mat` metallic 1, smoothness 0.9, with a realtime reflection probe |
| RoyalCrest | GoldenCrest | 8k | 1024 | Sir Aurelius's Royal Decree (`GorillaFinisherCrest.cs`): laid flat under them, glowing gold |
| Junk_Crate | WoodenCrate | 3k | 512 | Speed Zinc's F5 (`GorillaFinisherJunk.cs`) |
| Junk_Barrel | OilBarrel | 4k | 512 | " |
| Junk_Tire | Tire | 6k | 512 | " |

Only the outputs are kept in the game (`game/Assets/Resources/Finishers`), never the downloads. Load a finisher's
material with `FinisherMat(name)`: `Resources.Load<Material>` by name alone can return the plain white material Unity
makes inside the .fbx of the same name. On the web the maps in that folder are crunched at 1024
(`GorillaImportSettings.cs`).
