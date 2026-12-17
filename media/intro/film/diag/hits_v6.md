# Contact on every hit

Gap between the striking surface and the target's body at the frame the target reacts, in cm.
It is measured on the deformed meshes: fist, foot, claw, tail or shoulder vertices, or the sword or hammer mesh, against the target's skin and clothes.
Positive is air, negative is inside the body.
Before is the staging as written. After is the render, solved by `tools/film/hits.py`, which does three things:
- moves the attack clip so it lands on the reaction frame (retime);
- adds a short lunge to the attacker, and where that is not enough, a step-in from the target;
- holds the contact for a 2-frame hit-pause and adds an impact flash, sparks or dust there.
View is whether the film camera sees the contact point: on screen, and not behind another body part.
Reaction is the target's reaction clip playing at contact and when it started, in frames from contact (-1: one frame before).
It is blended in over 1 frame, so the hit snaps the body; a block keeps the guard up early instead.
Push is the stagger step back away from the blow.

| Scene | Hit | Attacker → target | Frame | Before | After | Reaction | Push | Retime (frames) | Lunge | Target step-in | View |
|---|---|---|---|---|---|---|---|---|---|---|---|
| alley | uppercut | Speed Zinc → Metal Zinc | 50 | +58.5 | +3.5 | HitHead -1 | 12 cm | +1 | 17.9 cm |  | clear |
| alley | mz power | Metal Zinc → Speed Zinc | 76 | +11.7 | +1.5 | GuardBlock -4 | 7 cm | +0 | 19.1 cm |  | clear |
| alley | trade jab | Speed Zinc → Metal Zinc | 109 | +11.5 | +3.0 | HitHead.001 -1 | 12 cm | -2 | 31.5 cm |  | clear |
| alley | trade cross | Speed Zinc → Metal Zinc | 120 | -0.4 | +3.4 | HitHead.002 -1 | 12 cm | -3 | 0.0 cm |  | clear |
| alley | trade spinkick | Speed Zinc → Metal Zinc | 133 | never arrives | +1.1 | HitHead.003 -1 | 12 cm | +0 | 35.0 cm |  | clear |
| alley | kick front | Metal Zinc → Speed Zinc | 153 | +98.0 | +1.1 | Thrown -1 | moved by hand | +1 | 8.0 cm | 15.9 cm | clear |
| factory | saw cross | Metal Zinc → Speed Zinc | 80 | +33.7 | +1.2 | GuardBlock -4 | 7 cm | +1 | 41.6 cm |  | clear |
| factory | combo jab | Speed Zinc → Metal Zinc | 124 | +37.6 | +0.8 | HitHead -1 | 12 cm | +0 | 54.4 cm | 12.9 cm | clear |
| factory | combo cross | Speed Zinc → Metal Zinc | 136 | +15.9 | +0.3 | HitHead.001 -1 | 12 cm | +0 | 34.9 cm |  | clear |
| factory | combo bodycross | Speed Zinc → Metal Zinc | 148 | +10.6 | +1.8 | HitRib -1 | 12 cm | -2 | 51.8 cm |  | clear |
| factory | combo flipkick | Speed Zinc → Metal Zinc | 160 | +2.9 | +1.3 | HitStomach -1 | 12 cm | +1 | 53.2 cm |  | clear |
| factory | saw strike | Metal Zinc → Speed Zinc | 197 | +7.5 | -0.5 | GuardBlock.001 -5 | 7 cm | +1 | 2.5 cm | 21.1 cm | clear |
| shrine | fk slash | fireking → icequeen | 132 | +139.9 | +1.2 | GuardBlock -4 | 7 cm | -3 | 46.5 cm |  | clear |
| castle | ph chop | Phantom → Aurelius | 11 | +170.0 | +1.6 | GuardBlock -5 | 7 cm | -7 | 99.0 cm |  | clear |
| castle | ph flipslash | Phantom → Aurelius | 46 | +15.6 | +0.5 | GuardBlock.001 -2 | 7 cm | -2 | 91.7 cm |  | clear |
| castle | drive 0 | Aurelius → Phantom | 71 | +169.7 | +4.3 | GuardBlock -5 | 7 cm | -6 | 16.5 cm | 45.0 cm | clear |
| castle | drive 1 | Aurelius → Phantom | 89 | +85.4 | -0.7 | HitStomach -1 | 12 cm | -8 | 32.9 cm |  | clear |
| castle | drive 2 | Aurelius → Phantom | 115 | +63.2 | +1.1 | GuardBlock.001 -5 | 7 cm | +1 | 16.5 cm |  | behind phantom |
| castle | bash | Aurelius → Phantom | 140 | +75.9 | +0.2 | Thrown -1 | 24 cm | +0 | 26.5 cm |  | behind aurelius |
| volcano | v hammer side | Jacke → Megaton | 136 | -12.0 | +1.0 | GuardBlock -4 | 7 cm | -2 | 13.1 cm |  | clear |
| volcano | v mega power | Megaton → Jacke | 157 | +39.7 | +0.9 | HitHead -1 | 24 cm | +6 | 9.7 cm |  | behind megaton |
| volcano | v mega hook | Megaton → Jacke | 237 | -12.0 | -0.4 | HitHead.001 -1 | 24 cm | +1 | 2.3 cm | 18.3 cm | behind jacke |
| pit | p tackle | Jacke → Megaton | 92 | -8.9 | +1.6 | HitStomach -1 | moved by hand | -3 | 5.0 cm | 4.0 cm | clear |
| pit | p body | Megaton → Jacke | 129 | -12.0 | -0.0 | HitStomach -1 | 24 cm | +0 | 16.0 cm |  | behind jacke |
| pit | p upper | Megaton → Jacke | 150 | +65.7 | +1.0 | HitHead -1 | 24 cm | -4 | 59.9 cm |  | behind jacke |
| pit | p shoulder | Megaton → Jacke | 296 | +97.9 | +1.0 | Dying.001 -1 | moved by hand | -4 | 21.2 cm | 4.1 cm | behind jacke |

26 of 26 hits are within 5 cm after the fix. 26 of 26 have a reaction playing at contact.

Not counted as hits:
- Strikes that are meant to miss: the saw swings Speed Zinc ducks or sways out of (alley and factory), and Metal Zinc's punch he slips.
- Spells, projectiles and shockwaves (each still gets a reaction, keyed by hand): the Ice Queen's frost blast, Chrome Sea's water, Intaragias' tail swatting her water, Jacke's ground slam, the steam clash.
- Holds: Jacke's lift and toss and Megaton's chokeslam (the held fighter's body follows the lifter's hands frame by frame).
- The finale pile-up.
