# Mesh fix: before and after (film only)

`film_lib.fix_fighter_mesh` runs on every fighter at import (`Fighter(..., fix=True)`; set `FILM_NOFIX=1` to switch it off). The game's FBX files and Unity are untouched.
It does the following:
- smooths the skin weights along the surface (8 passes), keeps the 4 strongest bones and normalizes;
- puts small loose hard parts (spikes, saws, plates, crown points) 100% on one bone;
- gives loose cloth and armour pieces the weights of the nearest body surface;
- fills open holes up to 256 sides, with caps that take the cloth's texture at their rim, and recalculates normals outward.
Weapons and props are left alone.

The stills in this folder use the same poses and cameras as the ones in `../` (backface culling on, blue background), so any blue showing through a body is a gap.

| fighter | open edges before → after | worst pose torn edges before → after | max bones/vert after |
|---|---|---|---|
| jacke | 1330 → 78 | 872 → 1083 | 4 |
| speedzinc | 0 → 0 | 679 → 969 | 4 |
| dino | 0 → 0 | 298 → 514 | 4 |
| phantom | 615 → 86 | 389 → 456 | 4 |
| fireking | 434 → 273 | 226 → 420 | 4 |
| chromesea | 49 → 0 | 288 → 464 | 4 |
| megaton | 312 → 114 | 986 → 868 | 4 |
| icequeen | 251 → 32 | 146 → 37 | 4 |
| metalzinc | 538 → 268 | 214 → 228 | 4 |
| aurelius | 691 → 221 | 280 → 301 | 4 |

Notes:
- The 'torn edges' count (edges stretched past 2x or squashed under 0.2x) went UP for most fighters. Smoothing spreads each bend over a wider band of the mesh, so more edges cross the 2x line moderately instead of a few ripping. That count turned out not to measure the see-through problem. The stills do: the holes Preston saw are gone on every fighter.
  - Jacke's shoulders and sleeve are closed and the sleeve now follows the forearm.
  - Megaton's chest and shoulder, Aurelius's waist, and Chrome Sea's back are closed.
  - Metal Zinc's saws and hands are whole and rigid.
- Fire King and Ice Queen still show small blue patches in these stills, but those are the inside of the jacket and bodice seen from behind with culling on. With culling off, which is how Cycles renders, they are solid.
- The Phantom's cloak no longer opens holes, but in FlipSlash it still stretches into long streaks, because the cloak is weighted to his legs. I left the cloth-sim copy out for now; the film poses will show whether it's needed.
