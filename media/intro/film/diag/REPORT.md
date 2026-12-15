# Fighter model check (film), 15 Dec 2026

Run with: `blender -b -P tools/film/diag_fighters.py -- media/intro/film/diag [fighter keys]`. The stills here are opaque Workbench renders with backface culling ON on a blue background, so any blue showing through a body is a hole, a one-sided/flipped face, or a tear. The numbers are in diag_fighters.json.

## What is causing the see-through look

- **No material is transparent.** Every material on all ten fighters has Alpha 1.0, Transmission 0, no alpha texture plugged in, and backface culling off. So it isn't a material or texture setting.
- **The real cause is the meshes and their skinning.** These are generated, auto-rigged models:
  - The clothing is a single thin shell with open edges (holes) at shoulders, waists and collars.
  - Arm weights bleed onto the torso and jacket, so when an arm moves it drags chest and sleeve vertices with it. The skin stretches 7-90x and tears open, and you see through the gap to the inside of the shell or the background.
  - Every fighter tears in big poses (worst: Speed Zinc, Jacke, Phantom, Megaton). The ones with holes as well are worse: Phantom, Metal Zinc, Jacke, Fire King, Megaton, Aurelius, Ice Queen.
- **The game has the same problem.** The game uses these same FBX files, so the same tears show in Unity. There it is slightly milder because Unity limits skinning to 4 bones per vertex.

## Proposed fix (one Blender script, applied to every fighter, used by the film and exportable back to the game)

1. **Weights:** limit to 4 bones, normalize, then smooth 3-5 passes around shoulders, elbows, hips and knees. Rigid parts (armour plates, metal saws, crowns) get 100% weight to one bone.
2. **Holes:** fill open edge loops (Fill Holes, up to 64 sides) and recalculate normals outward.
3. **Thin cloth** (jackets, cloaks, capes, shirt): Solidify 5-8 mm with rim fill, so nothing behind it shows through even where it folds.
4. **Check again:** run this check again and look for no blue in the stills and torn edges down by about 90%.
5. **Phantom's cloak** may still need a cloth-simulated copy for the film if the weight fix isn't enough.

Estimated time: about 3-4 hours to write the fix script and check all ten. Re-exporting the fixed FBX files to the game would be a separate step for the fighter thread to decide on.

## jacke (JackeNelson2)

**Problems:** Open jacket shell (1,330 open edges, 24 loose pieces, 66 flipped edges). Posed, the jacket and sleeves stretch up to 23-31x and tear (about 750-870 torn edges): the upper sleeve pulls away from the forearm, and holes open at both shoulders (see jacke_GroundPunch_front, jacke_JumpAttack_front). This is the broken-off sleeve in 06_bosses at about 5 s.

**Fix:** Clean the skin weights (limit 4 bones, normalize, smooth 3-5 passes around shoulders and elbows so torso and sleeve move together), recalculate normals outward, give the jacket a Solidify (6 mm, rim fill) so the inside never shows through, and fill the shoulder holes.

- mesh `jacke_model`: 24379 verts, 1330 open edges, 24 pieces, 66 flipped edges, 0 unweighted, 4266 verts on >4 bones
- mesh `jacke_WarHammer`: 3731 verts, 3732 open edges, 906 pieces, 0 flipped edges, 0 unweighted, 0 verts on >4 bones
- pose JumpAttack: jacke_model worst stretch 23.46x, 872 torn edges, jacke_WarHammer worst stretch 1.0x, 0 torn edges
- pose GroundPunch: jacke_model worst stretch 22.73x, 734 torn edges, jacke_WarHammer worst stretch 1.0x, 0 torn edges
- pose HammerSmash: jacke_model worst stretch 30.8x, 750 torn edges, jacke_WarHammer worst stretch 1.0x, 0 torn edges

Clips (51, 30 fps): BodyCross 0.7s, BodyJab 0.43s, BoxIdle 1.33s, Capoeira 3.43s, ChokeLift 3.47s, Cross 0.73s, Dizzy 4.37s, DropKick 2.9s, Dying 3.47s, FightIdle 2.1s, Flex 4.4s, Fling 1.27s, FlipKick 2.03s, FlyingKnee 2.53s, FrontKick 1.2s, GorillaRun 0.87s, GorillaWalk 1.43s, Grab 0.53s, GroundPunch 3.8s, GroundRise 1.33s, GuardBlock 1.6s, HammerSide 0.8s, HammerSmash 0.87s, HighKick 1.53s, HitBody 2.57s, HitHead 1.3s, HitRib 1.6s, HitStomach 1.4s, Hook 0.9s, Idle 0.0s, Jab 0.43s, JumpAttack 3.8s, KickBack 2.03s, KickFront 1.67s, KickSide 1.6s, Knee 1.4s, KnockDown 1.77s, MegaDrop 3.7s, PowerPunch 1.47s, RoarMutant 5.4s, Roll 1.77s, RunArc 0.6s, Speedbag 6.63s, SpinKick 1.67s, Sweep 1.87s, Taunt 2.83s, ThrowA 2.07s, ThrowV 2.07s, Thrown 1.8s, Uppercut 1.33s, Victory 4.5s

## speedzinc (Hedgehog)

**Problems:** Closed, watertight mesh (no holes, no flipped faces). FlyingKnee pinches hard at the hips and knees (worst stretch 92x), and the cape cuts through his own body.

**Fix:** Smooth the weights at the hips and knees; push the cape a little off the back (shrink/fatten on the cape area) so it doesn't pass through. No hole fixes needed.

- mesh `speedzinc_model`: 24982 verts, 0 open edges, 1 pieces, 0 flipped edges, 0 unweighted, 3805 verts on >4 bones
- pose FlyingKnee: speedzinc_model worst stretch 91.97x, 679 torn edges
- pose Uppercut: speedzinc_model worst stretch 20.51x, 350 torn edges
- pose KnockDown: speedzinc_model worst stretch 26.4x, 513 torn edges

Clips (52, 30 fps): Backflip 0.87s, BodyCross 0.7s, BodyJab 0.43s, BoxIdle 1.33s, Capoeira 3.43s, ChokeLift 3.47s, Cross 0.73s, Dizzy 4.37s, DropKick 2.9s, Dying 3.47s, FightIdle 4.03s, Flex 4.4s, Fling 1.27s, FlipKick 2.03s, FlipOver 0.67s, FlyingKnee 2.53s, FrontKick 1.2s, GorillaRun 0.87s, GorillaWalk 1.43s, Grab 0.53s, GroundPunch 3.8s, GroundRise 1.33s, GuardBlock 1.6s, HighKick 1.53s, HitBody 2.57s, HitHead 1.3s, HitRib 1.6s, HitStomach 1.4s, Hook 0.9s, Idle 0.0s, Jab 0.43s, JumpAttack 3.7s, KickBack 2.03s, KickFront 1.67s, KickSide 1.6s, Knee 1.4s, KnockDown 1.77s, Macaco 2.37s, PowerPunch 1.47s, RoarMutant 5.37s, Roll 2.03s, RunArc 0.6s, Speedbag 6.63s, SpinKick 1.67s, Sweep 1.87s, Taunt 2.83s, ThrowA 2.07s, ThrowV 2.07s, Thrown 1.8s, TwistFlip 0.93s, Uppercut 1.33s, Victory 4.5s

## dino (Dino)

**Problems:** Closed, watertight mesh, nothing see-through. Some stretch at the jaw and shoulders in RoarMutant (about 10x).

**Fix:** Light weight smoothing at the jaw and shoulders only. Lowest priority.

- mesh `dino_Dino`: 29948 verts, 0 open edges, 1 pieces, 0 flipped edges, 0 unweighted, 7726 verts on >4 bones
- pose FootStomp: dino_Dino worst stretch 10.58x, 220 torn edges
- pose RoarMutant: dino_Dino worst stretch 10.68x, 298 torn edges
- pose Uppercut: dino_Dino worst stretch 6.6x, 232 torn edges

Clips (46, 30 fps): BodyCross 0.67s, BodyJab 0.6s, BoxIdle 2.0s, Capoeira 1.33s, ClawSwipe 0.87s, Cross 0.6s, Dizzy 2.67s, DropKick 1.6s, Dying 1.5s, FightIdle 3.0s, Flex 1.2s, FlipKick 1.6s, FootStomp 1.2s, FrontKick 1.2s, GorillaRun 0.67s, GorillaWalk 1.07s, GuardBlock 0.8s, HighKick 1.13s, HitHead 0.67s, HitRib 0.67s, HitStomach 0.67s, Hook 0.8s, HornBeam 1.33s, HornBeamHold 0.2s, HornCharge 0.67s, Idle 3.0s, Jab 0.6s, JawClampSpin 2.33s, JumpAttack 1.6s, JumpSlam 1.6s, KickFront 0.73s, Knee 1.0s, KnockDown 1.0s, PowerPunch 1.07s, RoarMutant 1.73s, Roll 1.07s, RunArc 0.67s, SpinKick 1.53s, Sweep 1.13s, TailSmack 1.53s, Taunt 1.47s, ThrowV 1.0s, Thrown 0.67s, Uppercut 1.0s, Victory 2.0s, Walk 1.07s

## phantom (PhantomMask)

**Problems:** Worst of the ten. The cloak is single-sided with 615 open edges in 4 pieces. In FlipSlash it shreds into ribbons, and torn strips and holes show through front and back.

**Fix:** Rebuild the cloak's weights by copying them from the body (Data Transfer, nearest face) plus smoothing; Solidify (8 mm) on the cloak; fill holes. If it still shreds, swap the cloak for a cloth-simulated copy in the film only.

- mesh `phantom_model`: 12459 verts, 615 open edges, 4 pieces, 0 flipped edges, 0 unweighted, 1459 verts on >4 bones
- pose FlipSlash: phantom_model worst stretch 17.37x, 278 torn edges
- pose FlyingKnee: phantom_model worst stretch 12.78x, 389 torn edges
- pose Uppercut: phantom_model worst stretch 14.01x, 259 torn edges

Clips (64, 30 fps): Backflip 0.87s, BackflipCut 2.33s, BodyCross 0.7s, BodyJab 0.43s, BoxIdle 1.33s, Capoeira 3.43s, Cartwheel 3.3s, ChokeLift 3.47s, Cross 0.73s, Dizzy 4.37s, DropKick 2.9s, Dying 2.4s, FightIdle 2.1s, Flex 4.4s, Fling 1.27s, FlipKick 2.03s, FlipOver 0.67s, FlipSlash 2.2s, FlyingKnee 2.53s, FrontKick 1.2s, GorillaRun 0.87s, GorillaWalk 1.43s, Grab 0.53s, GroundPunch 3.8s, GroundRise 1.33s, GuardBlock 1.6s, HighKick 1.53s, HitBody 2.57s, HitHead 1.3s, HitRib 1.6s, HitStomach 1.4s, Hook 0.9s, Hurricane 1.83s, Idle 0.0s, Jab 0.43s, JumpAttack 3.8s, KickBack 2.03s, KickFront 1.67s, KickSide 1.6s, Knee 1.4s, KnockDown 1.77s, Macaco 2.37s, PowerPunch 1.47s, RoarMutant 5.4s, Roll 1.77s, RunArc 0.6s, RunFlipSlash 1.1s, SlideSlash 2.13s, Speedbag 6.63s, SpinKick 1.67s, Sweep 1.87s, SwordChop 1.33s, SwordGuard 1.3s, SwordHeavy 0.93s, SwordOutward 1.07s, SwordPowerUp 2.37s, Taunt 2.83s, ThrowA 2.07s, ThrowV 2.07s, Thrown 1.8s, TwistFlip 0.93s, Uppercut 1.33s, Victory 4.5s, Whirlwind 3.07s

## fireking (FireKing)

**Problems:** 434 open edges in 3 pieces. A ragged hole opens across the chest and the front of the jacket when he raises his arms (fireking_FlyingKnee_front); the torso front looks shredded.

**Fix:** Smooth the weights across the chest and arm joint (the arm bones are dragging chest vertices), fill the chest gap, and Solidify the jacket.

- mesh `fireking_model`: 12488 verts, 434 open edges, 3 pieces, 0 flipped edges, 0 unweighted, 1099 verts on >4 bones
- pose SwordOutward: fireking_model worst stretch 7.39x, 149 torn edges
- pose FlyingKnee: fireking_model worst stretch 12.88x, 226 torn edges
- pose Uppercut: fireking_model worst stretch 8.49x, 151 torn edges

Clips (66, 30 fps): Backflip 0.87s, BackflipCut 2.33s, BodyCross 0.7s, BodyJab 0.43s, BoxIdle 1.33s, Capoeira 3.43s, Cartwheel 3.3s, ChokeLift 3.47s, Cross 0.73s, Dizzy 4.37s, DropKick 2.9s, Dying 2.4s, FightIdle 2.1s, Flex 4.4s, Fling 1.27s, FlipKick 2.03s, FlipOver 0.67s, FlipSlash 2.2s, FlyingKnee 2.53s, FrontKick 1.2s, GorillaRun 0.87s, GorillaWalk 1.43s, Grab 0.53s, GroundPunch 3.8s, GroundRise 1.33s, GuardBlock 1.6s, HighKick 1.53s, HitBody 2.57s, HitHead 1.3s, HitRib 1.6s, HitStomach 1.4s, Hook 0.9s, Hurricane 1.83s, Idle 0.0s, Jab 0.43s, JumpAttack 3.8s, KickBack 2.03s, KickFront 1.67s, KickSide 1.6s, Knee 1.4s, KnockDown 1.77s, Macaco 2.37s, PowerPunch 1.47s, RoarMutant 5.4s, Roll 1.77s, RunArc 0.6s, RunFlipSlash 1.1s, SlideSlash 2.13s, Speedbag 6.63s, SpellCast 1.13s, SpellCast2 2.97s, SpinKick 1.67s, Sweep 1.87s, SwordChop 1.33s, SwordGuard 1.3s, SwordHeavy 0.93s, SwordOutward 1.07s, SwordPowerUp 2.37s, Taunt 2.83s, ThrowA 2.07s, ThrowV 2.07s, Thrown 1.8s, TwistFlip 0.93s, Uppercut 1.33s, Victory 4.5s, Whirlwind 3.07s

## chromesea (ChromeSea)

**Problems:** Nearly closed (49 open edges). Gap at the lower back and hip in big poses (chromesea_FlyingKnee_back) and slight sleeve breaks at the elbows.

**Fix:** Fill the small holes; smooth the weights at hips and elbows. Quick fix.

- mesh `chromesea_model`: 12493 verts, 49 open edges, 1 pieces, 0 flipped edges, 0 unweighted, 837 verts on >4 bones
- pose FlyingKnee: chromesea_model worst stretch 13.51x, 243 torn edges
- pose Uppercut: chromesea_model worst stretch 8.19x, 150 torn edges
- pose KnockDown: chromesea_model worst stretch 19.25x, 288 torn edges

Clips (52, 30 fps): Backflip 0.87s, BodyCross 0.7s, BodyJab 0.43s, BoxIdle 1.33s, Capoeira 3.43s, ChokeLift 3.47s, Cross 0.73s, Dizzy 4.37s, DropKick 2.9s, Dying 3.47s, FightIdle 2.1s, Flex 4.4s, Fling 1.27s, FlipKick 2.03s, FlipOver 0.67s, FlyingKnee 2.53s, FrontKick 1.2s, GorillaRun 0.87s, GorillaWalk 1.43s, Grab 0.53s, GroundPunch 3.8s, GroundRise 1.33s, GuardBlock 1.6s, HighKick 1.53s, HitBody 2.57s, HitHead 1.3s, HitRib 1.6s, HitStomach 1.4s, Hook 0.9s, Idle 0.0s, Jab 0.43s, JumpAttack 3.8s, KickBack 2.03s, KickFront 1.67s, KickSide 1.6s, Knee 1.4s, KnockDown 1.77s, Macaco 2.37s, PowerPunch 1.47s, RoarMutant 5.4s, Roll 1.77s, RunArc 0.6s, Speedbag 6.63s, SpinKick 1.67s, Sweep 1.87s, Taunt 2.83s, ThrowA 2.07s, ThrowV 2.07s, Thrown 1.8s, TwistFlip 0.93s, Uppercut 1.33s, Victory 4.5s

## megaton (Megaton)

**Problems:** 312 open edges in one piece. A hole opens at the chest and left shoulder when the arm comes up (megaton_FlyingKnee_front), plus a gap at the back of the head. Very high stretch everywhere (up to 14x, about 700-990 torn edges), so the shirt tears.

**Fix:** Fill the chest/shoulder and head holes; smooth the weights over the chest and shoulders; Solidify the shirt. (His mesh has no over-4-bone vertices, so the tearing is from bleeding weights, not bone count.)

- mesh `megaton_model`: 17494 verts, 312 open edges, 1 pieces, 0 flipped edges, 0 unweighted, 0 verts on >4 bones
- pose FlyingKnee: megaton_model worst stretch 13.64x, 758 torn edges
- pose Uppercut: megaton_model worst stretch 12.35x, 673 torn edges
- pose KnockDown: megaton_model worst stretch 13.93x, 986 torn edges

Clips (49, 30 fps): BodyCross 0.7s, BodyJab 0.43s, BoxIdle 1.33s, Capoeira 3.43s, ChokeLift 3.47s, Cross 0.73s, Dizzy 4.37s, DropKick 2.9s, Dying 3.47s, FightIdle 2.1s, Flex 4.4s, Fling 1.27s, FlipKick 2.03s, FlyingKnee 2.53s, FrontKick 1.2s, GorillaRun 0.87s, GorillaWalk 1.43s, Grab 0.53s, GroundPunch 3.8s, GroundRise 1.33s, GuardBlock 1.6s, HighKick 1.53s, HitBody 2.57s, HitHead 1.3s, HitRib 1.6s, HitStomach 1.4s, Hook 0.9s, Idle 0.0s, Jab 0.43s, JumpAttack 3.8s, KickBack 2.03s, KickFront 1.67s, KickSide 1.6s, Knee 1.4s, KnockDown 1.77s, MegaDrop 3.7s, PowerPunch 1.47s, RoarMutant 5.4s, Roll 1.77s, RunArc 0.6s, Speedbag 6.63s, SpinKick 1.67s, Sweep 1.87s, Taunt 2.83s, ThrowA 2.07s, ThrowV 2.07s, Thrown 1.8s, Uppercut 1.33s, Victory 4.5s

## icequeen (IceQueen)

**Problems:** 251 open edges. Holes at the bodice and shoulder in raised-arm poses, front and back (icequeen_FlyingKnee_front/back). Her gown itself holds up well.

**Fix:** Fill the bodice and shoulder holes; smooth the weights from arm to bodice; Solidify on the bodice and sleeves.

- mesh `icequeen_model`: 12443 verts, 251 open edges, 1 pieces, 0 flipped edges, 0 unweighted, 85 verts on >4 bones
- pose FlyingKnee: icequeen_model worst stretch 11.42x, 99 torn edges
- pose Uppercut: icequeen_model worst stretch 6.2x, 71 torn edges
- pose KnockDown: icequeen_model worst stretch 14.82x, 146 torn edges

Clips (50, 30 fps): BodyCross 0.7s, BodyJab 0.43s, BoxIdle 1.33s, Capoeira 3.43s, ChokeLift 3.47s, Cross 0.73s, Dizzy 4.37s, DropKick 2.9s, Dying 3.47s, FightIdle 2.1s, Flex 4.4s, Fling 1.27s, FlipKick 2.03s, FlyingKnee 2.53s, FrontKick 1.2s, GorillaRun 0.87s, GorillaWalk 1.43s, Grab 0.53s, GroundPunch 3.8s, GroundRise 1.33s, GuardBlock 1.6s, HighKick 1.53s, HitBody 2.57s, HitHead 1.3s, HitRib 1.6s, HitStomach 1.4s, Hook 0.9s, Idle 0.0s, Jab 0.43s, JumpAttack 3.8s, KickBack 2.03s, KickFront 1.67s, KickSide 1.6s, Knee 1.4s, KnockDown 1.77s, PowerPunch 1.47s, RoarMutant 5.4s, Roll 1.77s, RunArc 0.6s, Speedbag 6.63s, SpellCast 1.13s, SpellCast2 2.97s, SpinKick 1.67s, Sweep 1.87s, Taunt 2.83s, ThrowA 2.07s, ThrowV 2.07s, Thrown 1.8s, Uppercut 1.33s, Victory 4.5s

## metalzinc (MetalZinc)

**Problems:** 538 open edges in 10 pieces. Big holes in the face and helmet, and his hands and arm saws break into floating fragments when posed (metalzinc_FlyingKnee_front/back).

**Fix:** The hardest after the Phantom: fill the face and helmet holes; parent the rigid metal parts (saws, spikes) to single bones with 100% weight, since metal shouldn't bend; smooth the weights on the arms.

- mesh `metalzinc_model`: 12467 verts, 538 open edges, 10 pieces, 0 flipped edges, 0 unweighted, 950 verts on >4 bones
- pose FlyingKnee: metalzinc_model worst stretch 11.48x, 210 torn edges
- pose Uppercut: metalzinc_model worst stretch 9.46x, 166 torn edges
- pose KnockDown: metalzinc_model worst stretch 11.47x, 214 torn edges

Clips (48, 30 fps): BodyCross 0.7s, BodyJab 0.43s, BoxIdle 1.33s, Capoeira 3.43s, ChokeLift 3.47s, Cross 0.73s, Dizzy 4.37s, DropKick 2.9s, Dying 3.47s, FightIdle 2.1s, Flex 4.4s, Fling 1.27s, FlipKick 2.03s, FlyingKnee 2.53s, FrontKick 1.2s, GorillaRun 0.87s, GorillaWalk 1.43s, Grab 0.53s, GroundPunch 3.8s, GroundRise 1.33s, GuardBlock 1.6s, HighKick 1.53s, HitBody 2.57s, HitHead 1.3s, HitRib 1.6s, HitStomach 1.4s, Hook 0.9s, Idle 0.0s, Jab 0.43s, JumpAttack 3.8s, KickBack 2.03s, KickFront 1.67s, KickSide 1.6s, Knee 1.4s, KnockDown 1.77s, PowerPunch 1.47s, RoarMutant 5.4s, Roll 1.77s, RunArc 0.6s, Speedbag 6.63s, SpinKick 1.67s, Sweep 1.87s, Taunt 2.83s, ThrowA 2.07s, ThrowV 2.07s, Thrown 1.8s, Uppercut 1.33s, Victory 4.5s

## aurelius (SirAurelius)

**Problems:** 691 open edges in 6 pieces. A hole at the hip and waist in front, and the cape tears at the shoulder (aurelius_FlyingKnee_front).

**Fix:** Fill the waist holes; rigid-weight the armour plates to single bones; smooth the cape weights and Solidify it.

- mesh `aurelius_model`: 12466 verts, 691 open edges, 6 pieces, 0 flipped edges, 0 unweighted, 551 verts on >4 bones
- pose SwordOutward: aurelius_model worst stretch 6.99x, 280 torn edges
- pose FlyingKnee: aurelius_model worst stretch 7.07x, 259 torn edges
- pose Uppercut: aurelius_model worst stretch 7.27x, 254 torn edges

Clips (64, 30 fps): Backflip 0.87s, BackflipCut 2.33s, BodyCross 0.7s, BodyJab 0.43s, BoxIdle 1.33s, Capoeira 3.43s, Cartwheel 3.3s, ChokeLift 3.47s, Cross 0.73s, Dizzy 4.37s, DropKick 2.9s, Dying 2.4s, FightIdle 2.1s, Flex 4.4s, Fling 1.27s, FlipKick 2.03s, FlipOver 0.67s, FlipSlash 2.2s, FlyingKnee 2.53s, FrontKick 1.2s, GorillaRun 0.87s, GorillaWalk 1.43s, Grab 0.53s, GroundPunch 3.8s, GroundRise 1.33s, GuardBlock 1.6s, HighKick 1.53s, HitBody 2.57s, HitHead 1.3s, HitRib 1.6s, HitStomach 1.4s, Hook 0.9s, Hurricane 1.83s, Idle 0.0s, Jab 0.43s, JumpAttack 3.8s, KickBack 2.03s, KickFront 1.67s, KickSide 1.6s, Knee 1.4s, KnockDown 1.77s, Macaco 2.37s, PowerPunch 1.47s, RoarMutant 5.4s, Roll 1.77s, RunArc 0.6s, RunFlipSlash 1.1s, SlideSlash 2.13s, Speedbag 6.63s, SpinKick 1.67s, Sweep 1.87s, SwordChop 1.33s, SwordGuard 1.3s, SwordHeavy 0.93s, SwordOutward 1.07s, SwordPowerUp 2.37s, Taunt 2.83s, ThrowA 2.07s, ThrowV 2.07s, Thrown 1.8s, TwistFlip 0.93s, Uppercut 1.33s, Victory 4.5s, Whirlwind 3.07s
