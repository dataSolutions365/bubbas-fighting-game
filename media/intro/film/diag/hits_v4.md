# Contact on every hit

Gap between the striking surface and the target's body at the frame the target reacts, in cm.
It is measured on the deformed meshes: fist, foot, claw, tail or shoulder vertices, or the sword or hammer mesh, against the target's skin and clothes.
Positive is air, negative is inside the body.
Before is preview v2's staging. After is preview v3, solved by `tools/film/hits.py`, which does three things:
- moves the attack clip so it lands on the reaction frame (retime);
- adds a short lunge to the attacker, and where that is not enough, a step-in from the target;
- holds the contact for a 2-frame hit-pause and adds an impact flash, sparks or dust there.
View is whether the film camera sees the contact point: on screen, and not behind another body part.

| Scene | Hit | Attacker → target | Frame | Before | After | Retime (frames) | Lunge | Target step-in | View |
|---|---|---|---|---|---|---|---|---|---|
| alley | uppercut | Speed Zinc → Metal Zinc | 76 | +58.5 | +1.0 | +1 | 7.3 cm |  | clear |
| alley | mz power | Metal Zinc → Speed Zinc | 117 | never arrives | +1.0 | +0 | 5.7 cm |  | clear |
| alley | mz hook | Metal Zinc → Speed Zinc | 137 | never arrives | +1.0 | +0 | 7.5 cm |  | clear |
| alley | trade jab | Speed Zinc → Metal Zinc | 154 | +11.5 | +1.6 | +0 | 36.8 cm |  | clear |
| alley | trade cross | Speed Zinc → Metal Zinc | 162 | -0.4 | +1.2 | -2 | 21.5 cm |  | clear |
| alley | trade spinkick | Speed Zinc → Metal Zinc | 179 | never arrives | +1.3 | +0 | 43.3 cm |  | clear |
| alley | kick front | Metal Zinc → Speed Zinc | 189 | +98.0 | +0.7 | +0 | 0.0 cm |  | clear |
| factory | combo jab | Speed Zinc → Metal Zinc | 124 | +37.6 | +1.3 | +3 | 67.4 cm |  | clear |
| factory | combo cross | Speed Zinc → Metal Zinc | 136 | +15.9 | +0.9 | +0 | 19.9 cm |  | clear |
| factory | combo bodycross | Speed Zinc → Metal Zinc | 148 | +10.6 | +1.1 | +1 | 9.2 cm |  | clear |
| factory | combo flipkick | Speed Zinc → Metal Zinc | 160 | +2.9 | +1.6 | +0 | 0.0 cm |  | clear |
| factory | saw strike | Metal Zinc → Speed Zinc | 197 | +7.5 | +1.1 | +1 | 19.3 cm |  | clear |
| castle | ph chop | Phantom → Aurelius | 11 | +170.0 | +0.9 | -8 | 28.4 cm |  | clear |
| castle | ph flipslash | Phantom → Aurelius | 46 | never arrives | +1.1 | +0 | 14.6 cm |  | clear |
| castle | drive 0 | Aurelius → Phantom | 71 | +169.7 | +1.2 | -6 | 66.4 cm |  | clear |
| castle | drive 1 | Aurelius → Phantom | 89 | +85.4 | -0.4 | -8 | 16.3 cm |  | clear |
| castle | drive 2 | Aurelius → Phantom | 115 | +63.2 | +1.3 | +0 | 38.8 cm |  | clear |
| castle | bash | Aurelius → Phantom | 140 | +75.9 | +1.5 | +0 | 44.2 cm |  | clear |
| volcano | v hammer side | Jacke → Megaton | 141 | never arrives | +1.0 | -1 | 7.3 cm |  | behind megaton |
| volcano | v hammer smash | Jacke → Megaton | 180 | never arrives | +1.4 | +2 | 33.7 cm |  | clear |
| volcano | v mega power | Megaton → Jacke | 201 | never arrives | +1.0 | -1 | 12.3 cm |  | clear |
| volcano | v mega hook | Megaton → Jacke | 223 | never arrives | +1.1 | +0 | 14.1 cm |  | behind megaton |
| pit | p hammer side | Jacke → Megaton | 82 | never arrives | +0.5 | +2 | 7.6 cm |  | clear |
| pit | p hammer smash | Jacke → Megaton | 105 | never arrives | +1.0 | +0 | 33.2 cm |  | behind megaton |
| pit | p shove | Megaton → Jacke | 133 | never arrives | +1.0 | -1 | 15.3 cm |  | behind megaton |
| pit | p power1 | Megaton → Jacke | 151 | never arrives | +1.0 | +0 | 1.9 cm |  | behind jacke |
| pit | p uppercut | Megaton → Jacke | 177 | never arrives | +1.2 | +0 | 55.6 cm |  | clear |
| pit | p kick | Megaton → Jacke | 201 | never arrives | +1.1 | +0 | 8.7 cm |  | behind megaton |
| pit | p shoulder | Megaton → Jacke | 265 | never arrives | +1.0 | -3 | 4.6 cm |  | behind megaton |

29 of 29 hits are within 5 cm after the fix.

Not counted as hits:
- Strikes that are meant to miss: the factory saw swings Speed Zinc dodges, and the alley cut he slides under.
- Spells and projectiles: the Ice Queen's bolt and Chrome Sea's telekinesis.
- The finale pile-up.
