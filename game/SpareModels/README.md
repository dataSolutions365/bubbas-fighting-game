# Spare models (not in the game build)

These were in `Assets/Resources`, where Unity packs everything into the web download even when no code
loads it. Nothing loads them now, so they live here, outside `Assets`, with their `.meta` files:

- `ArmoredGorilla/` - Jacke Nelson's first body (he uses `JackeNelson2`; `HammerProp` stays in Resources)
- `Warrior/` - Phantom Warrior's first body (he uses `PhantomMask`)
- `SpeedZinc2/`, `Intaragias2/` - newer Rodin looks for Speed Zinc and Intaragias that the roster doesn't use
- `Monkey/` - the 2D cut-out monkey of the old prototype

To use one again, move its folder (and its `.meta`) back into `game/Assets/Resources/`.
