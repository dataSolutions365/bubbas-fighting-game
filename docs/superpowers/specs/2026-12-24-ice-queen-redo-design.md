# Ice Queen redo (sample fighter for the Injustice-style move redo)

Approved by Preston 2026-12-23 11:36 PM CT (thread "Redo every fighter's moves, Injustice style").

## Why
Her moves all look the same (ice spikes out of the floor) and her specials look like "bad effects".
Preston wants Injustice-style fighting: slower, heavier hits, each a small movie moment. Megaton's
moves are the quality bar. She is the sample: built fully, Preston plays her, then the other
fighters get the same treatment.

## Rules Preston set (apply to every fighter later)
- Each fighter: basic moves, **three special moves (SUPER! is one of them)**, and **one LIGHTS OUT**.
- LIGHTS OUT is a real movie-like scene, **10 seconds or less**.
- SUPER! and LIGHTS OUT can't be blocked; other specials can.
- Ice Queen is in every version of the game; nothing private goes in this code.
- Nothing goes live without his yes; a clip first.

## Style
A cold, calm ice sorceress who never hurries. Upright, chin up, one hand behind her back, frost curling
off the other. She glides on ice that forms under her, never runs. Three looks: palms (frost blasts), an
ice scepter she forms for heavy swings, and the cold around her. No ice spikes out of the floor anymore;
the only floor move is the Frozen Floor slick. No kicks (gown). Passive kept:
every hit chills, four in a row freeze.

## Hit feel
Wind-up a little slower than now; on contact a short freeze-frame (like Megaton's 0.07 s / 0.09 s), frost
puff, small camera shake; last hit of each string = short slow-motion, camera push, knocked back across
the ice. Power bar stays at ~15 punches per bar until every fighter hits slower, then retune toward 8-10.

## Moves
| Button | Move | What you see |
|---|---|---|
| J J J | Frost Palms | left palm, right palm, both palms push: frost burst blows them back |
| U | Ice Dagger | dagger forms in her hand, one heavy stab, shatters on them |
| K K K | Scepter Strikes | ice scepter appears: swing, backhand, overhead smash that cracks the ice |
| Down+K | Frozen Floor | low hand sweep, a slick of ice shoots along the floor, their feet go |
| I | Icicle Drop | she points up, a huge icicle falls on them |
| L | Glide Strike | skates fast in a straight line, both palms into them |
| Grab | Frostbite Throw | wrist grab, frost climbs their arm, spin and fling sliding into the wall |
| Q (special 1) | Frost Spear | forms a spear, throws it like a javelin, freezes them |
| G (special 2) | Snowstorm Snowman | snowstorm, snow packs into a giant snowman (~2x her height), both fists down |
| V (SUPER!) | Winter's Throne | arena freezes, throne rises behind her, they're pinned in ice chains, she sits and points, icicle chandelier crashes down; ~5 s movie shots |
| LIGHTS OUT | Shatter | ~10 s movie scene (below) |

LIGHTS OUT shots: 0-2 s close-up of her face, eyes glow, breath frosts, lights go cold blue; 2-4 s low
wide shot, frost races across the floor and climbs their legs; 4-6 s slow orbit as they become an ice
statue; 6-8 s over her shoulder, she walks up and taps it; 8-10 s slow-motion shatter, shards past the
camera, she turns her back, LIGHTS OUT title.

## Approaches considered
1. **Rework her inside the existing systems (chosen).** QueenMoves move set, Signature specials,
   GorillaFinisher with the existing camera-shot override (HasShot/ShotPos/ShotLook) and movie bars.
   Snowman, scepter, dagger, icicles, throne built from primitives/procedural meshes like GorillaIce.
   Cheapest, online-safe (GorillaClock), works on phones.
2. Hyper3D models for snowman/throne. Better looking, but needs Preston's time and rigging; can swap in later.
3. Pre-rendered video LIGHTS OUT. Looks most like a movie but can't show the real opponent and is heavy
   on the web build. Rejected.

## Builder's calls
- Keys 1/2 (shop slots) keep working for equipped shop specials; her own defaults (frost-nova,
  blizzard) stop being defaults. What the shop sells long-term is Preston's open question.
- Scepter swings reuse sword clips (SwordOutward, SwordChop, SwordHeavy) with an ice-scepter prop.
