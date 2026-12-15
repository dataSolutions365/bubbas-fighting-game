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
| alley | uppercut | Speed Zinc → Phantom | 76 | +58.5 | +1.1 | +1 | 65.2 cm |  | clear |
| alley | flipslash | Phantom → Speed Zinc | 137 | -2.6 | +0.6 | +0 | 8.8 cm |  | clear |
| alley | trade jab | Speed Zinc → Phantom | 154 | +11.5 | +1.0 | +0 | 10.5 cm |  | clear |
| alley | trade cross | Speed Zinc → Phantom | 165 | -0.4 | +0.9 | -1 | 1.6 cm |  | clear |
| alley | trade spinkick | Speed Zinc → Phantom | 179 | never arrives | +1.5 | -2 | 61.5 cm |  | clear |
| alley | kick front | Phantom → Speed Zinc | 189 | +98.0 | +1.1 | +0 | 3.5 cm |  | clear |
| factory | combo jab | Speed Zinc → Metal Zinc | 124 | +37.6 | +1.3 | +3 | 67.4 cm |  | clear |
| factory | combo cross | Speed Zinc → Metal Zinc | 136 | +15.9 | +0.9 | +0 | 19.9 cm |  | clear |
| factory | combo bodycross | Speed Zinc → Metal Zinc | 148 | +10.6 | +1.1 | +1 | 9.2 cm |  | clear |
| factory | combo flipkick | Speed Zinc → Metal Zinc | 160 | +2.9 | +1.6 | +0 | 0.0 cm |  | clear |
| factory | saw strike | Metal Zinc → Speed Zinc | 197 | +7.5 | +1.1 | +1 | 19.3 cm |  | clear |
| castle | ph chop | Phantom → Aurelius | 11 | +170.0 | +0.9 | -8 | 28.4 cm |  | clear |
| castle | ph heavy | Phantom → Aurelius | 34 | +147.1 | +1.2 | -7 | 12.3 cm |  | clear |
| castle | sa outward | Aurelius → Phantom | 45 | +77.4 | -1.4 | +1 | 0.0 cm |  | clear |
| castle | drive 0 | Aurelius → Phantom | 71 | +169.7 | +1.2 | -6 | 66.4 cm |  | clear |
| castle | drive 1 | Aurelius → Phantom | 89 | +85.4 | -0.4 | -8 | 16.3 cm |  | clear |
| castle | drive 2 | Aurelius → Phantom | 115 | +63.2 | +1.3 | +0 | 38.8 cm |  | clear |
| castle | bash | Aurelius → Phantom | 140 | +75.9 | +1.5 | +0 | 44.2 cm |  | clear |
| volcano | jacke hammerside | Jacke → Intaragias | 183 | +116.3 | +2.2 | -5 | 8.2 cm |  | behind jacke |
| volcano | dino clawswipe | Intaragias → Jacke | 197 | -11.8 | +0.8 | +1 | 8.4 cm |  | behind jacke |
| volcano | jacke powerpunch | Jacke → Intaragias | 209 | +35.7 | +1.0 | -2 | 4.0 cm |  | clear |
| volcano | dino tailsmack | Intaragias → Jacke | 223 | +44.7 | +1.9 | +2 | 61.0 cm |  | clear |
| pit | shoulder | Megaton → Jacke | 117 | -11.6 | +1.3 | +1 | 19.4 cm |  | behind megaton |

23 of 23 hits are within 5 cm after the fix.

Not counted as hits:
- Strikes that are meant to miss: the factory saw swings Speed Zinc dodges, and the alley cut he slides under.
- Spells and projectiles: the Ice Queen's bolt and Chrome Sea's telekinesis.
- The finale pile-up.
