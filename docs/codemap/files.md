# Code file index

Made by `tools/map/codemap.py` from `HEAD` at commit 632c138. Don't edit by hand; run the script again.
Start with [../CODEMAP.md](../CODEMAP.md), which explains how the pieces fit together.

## Classes split across many files

C# `partial` classes: one class, many files. Search all of these when changing one.

- **GorillaArena**: 41 files
- **GorillaFighter**: 27 files
- **GorillaFinisher**: 13 files
- **GorillaCity**: 3 files
- **IntroCinematic**: 2 files

## ci/

| File | Lines | Types | What it is |
| --- | ---: | --- | --- |
| `check-clock.sh` | 17 |  | Fails when a fight script reads Unity's clock directly (run tools/online/clockify.sh to fix). |

## ci/OnlineTests/

| File | Lines | Types | What it is |
| --- | ---: | --- | --- |
| `LockstepTests.cs` | 206 | LockstepTests, Pair | Two sessions and the wire between them, which the test holds, drops, doubles and shuffles. |
| `ProtocolTests.cs` | 134 | ProtocolTests |  |
| `RenderPacerTests.cs` | 97 | RenderPacerTests | A device: a drawn frame takes `drawnMs`, an undrawn one `bareMs`. Runs the pacer on it for a while |
| `RoomCodeTests.cs` | 56 | RoomCodeTests |  |

## firebase/functions/scripts/

| File | Lines | Types | What it is |
| --- | ---: | --- | --- |
| `seed.ts` | 42 |  | Loads ../../seed/catalog.json into Firestore (fighters and abilities). |

## firebase/functions/src/

| File | Lines | Types | What it is |
| --- | ---: | --- | --- |
| `billingKillSwitch.ts` | 60 | BudgetNotification | Hard spending cap. Google Cloud budgets only send alerts; they never stop |
| `economy.ts` | 169 | EconomyError, PlayerState, AbilityDef, FighterDef | Pure game-economy rules. No Firebase imports here, so everything in this |
| `index.ts` | 271 |  | Cloud Functions: the only code allowed to change a player's points, |

## firebase/functions/test/

| File | Lines | Types | What it is |
| --- | ---: | --- | --- |
| `catalog.test.ts` | 61 |  | The shop's prices live in two places: the game (ShopCatalog.cs) shows them, |
| `economy.test.ts` | 150 |  |  |
| `rules.test.ts` | 343 |  | Firestore security rules tests, using the same save code the web game runs |

## game/Assets/Editor/

| File | Lines | Types | What it is |
| --- | ---: | --- | --- |
| `GorillaImportSettings.cs` | 99 | GorillaImportSettings | Import settings for the 3D gorillas in Resources, so they work the |
| `GrabShots.cs` | 33 | GrabShots | Films every kind of grab up close (see GorillaArenaGrabShots.cs), to game/Recordings/grabs. |
| `IntroTools.cs` | 60 | IntroTools | The intro film: |
| `RingOutShots.cs` | 32 | RingOutShots | Films the raised Boxing Ring (see GorillaArenaRingOutShots.cs), to game/Recordings/ringout. |
| `StageShots.cs` | 302 | StageShots | Bubba > Stage Screenshots: plays the game and saves a wide and a tall picture of every arena |
| `WebBuild.cs` | 117 | WebBuild | Bubba > Build Web Game: makes a version that plays in a browser, plus a zip |

## game/Assets/Scripts/AI/

| File | Lines | Types | What it is |
| --- | ---: | --- | --- |
| `SimpleAI.cs` | 95 | AiDifficulty, SimpleAI | A computer opponent. It "thinks" every reactionTime seconds and |

## game/Assets/Scripts/Abilities/

| File | Lines | Types | What it is |
| --- | ---: | --- | --- |
| `AbilityDefinition.cs` | 62 | AbilityEffect, AbilityDefinition | Dash forward and hit (Pounce, Charge, Maul). |
| `AbilityLibrary.cs` | 66 | AbilityLibrary | Every ability the game knows how to play, looked up by id. |
| `AbilityRunner.cs` | 104 | AbilityRunner | Holds the two equipped special abilities, their cooldowns, and |

## game/Assets/Scripts/Backend/

| File | Lines | Types | What it is |
| --- | ---: | --- | --- |
| `FighterCards.cs` | 69 | FighterCards | Fighter cards: every fighter has a level (from XP earned in fights) and |
| `FirebaseBackend.cs` | 198 | FirebaseBackend | Compiled only after the Firebase Unity SDK is imported and FIREBASE_ENABLED |
| `GameSession.cs` | 227 | GameSession | Signs in, keeps the player's profile and the ability catalog, and |
| `IGameBackend.cs` | 36 | IGameBackend | Everything the game asks of the server. Points and ownership only |
| `Models.cs` | 70 | PlayerProfile, CatalogAbility, MatchReport, MatchResult, BackendException | At most one weapon per fighter. |
| `OfflineBackend.cs` | 216 | OfflineBackend, Save | Used in the editor, and on the web until Firebase is set up. It follows |
| `ShopCatalog.cs` | 81 | ShopCatalog | Everything the shop sells. Prices must match price() in |
| `WebFirebaseBackend.cs` | 304 | can, WebFirebaseBackend, Profile, Card, Finish, WebFirebaseBridge | The reply classes below are filled in by JsonUtility, which the compiler can't see. |

## game/Assets/Scripts/Combat/

| File | Lines | Types | What it is |
| --- | ---: | --- | --- |
| `FighterController.cs` | 380 | AttackSpec, FighterController, State | One attack's numbers, after the move (light, heavy, lunge...) is chosen. |
| `FighterStats.cs` | 47 | FighterStats | Tuning numbers for one animal. Create one per fighter with |
| `Health.cs` | 36 | Health | Multiplier on incoming damage, used by armour abilities (1 = normal). |
| `RoundManager.cs` | 161 | RoundManager, Phase | Runs a best-of-three match: countdown, 3-minute rounds, KO or |

## game/Assets/Scripts/Gorilla/

| File | Lines | Types | What it is |
| --- | ---: | --- | --- |
| `ComboCounter.cs` | 28 | ComboCounter | Counts clean hits one fighter takes in a row without answering back. Hits more than |
| `GorillaAnimator.cs` | 174 | GorillaAnimator | Plays the gorilla's animation clips straight from the model file, with |
| `GorillaArena.cs` | 1683 | GorillaArena (partial), FighterDef | Builds a 3D test arena with two armored gorillas: you against the CPU. |
| `GorillaArenaAlleyShots.cs` | 91 | GorillaArena (partial) | Editor only: the Street Fight arena up close, for checking its trash cans, dumpsters and painted |
| `GorillaArenaCards.cs` | 298 | GorillaArena (partial), CardReward | Fighter cards: each fighter has a card with its level, XP, damage and health. |
| `GorillaArenaComboCheck.cs` | 90 | GorillaArena (partial) | Editor only: no endless combos (BUBBA_COMBO_CHECK=<folder>, StageShots.ComboCheckFromCommandLine). |
| `GorillaArenaDizzyProbe.cs` | 100 | GorillaArena (partial) | Editor only: why does a Dizzy Dash sometimes not make them dizzy? (BUBBA_DIZZY_PROBE=<folder>) |
| `GorillaArenaFeel.cs` | 163 | GorillaArena (partial) | The camera side of a hit landing: a shake that kicks the way the hit goes and settles |
| `GorillaArenaFeelCheck.cs` | 299 | GorillaArena (partial), CamProbe | Editor only: a feel check (StageShots.FeelFromCommandLine). |
| `GorillaArenaFinishThem.cs` | 174 | GorillaArena (partial) | LIGHTS OUT: when the player lands the last knockout of the fight, the loser is left standing, dazed, for a |
| `GorillaArenaGrabShots.cs` | 229 | GorillaArena (partial) | Editor only: films every kind of grab up close, for checking that hands and jaws really land |
| `GorillaArenaHome.cs` | 389 | GorillaArena (partial) | The home screen the game opens on: a group shot of every fighter standing together in |
| `GorillaArenaHomeScene.cs` | 192 | GorillaArena (partial) | The group shot behind the home screen: every fighter standing together in the street, |
| `GorillaArenaHomeTurf.cs` | 116 | GorillaArena (partial) | Home arenas: each fighter owns an arena. Fighting there gives it a level up: |
| `GorillaArenaIntro.cs` | 66 | GorillaArena (partial) | What the intro film (Bubba.Intro.IntroCinematic) borrows from the arena: the stage, the fighters |
| `GorillaArenaJawShots.cs` | 166 | GorillaArena (partial), JawShotCam | Editor only: close-ups of Jacke Nelson's mouth (BUBBA_JAWSHOTS=<folder>, or StageShots.JawFromCommandLine). |
| `GorillaArenaLadder.cs` | 414 | GorillaArena (partial) | Ladder mode (fight every other fighter in a row, the boss last), locked |
| `GorillaArenaLearn.cs` | 518 | GorillaArena (partial), LearnMove, GorillaFighter (partial) | LEARN MOVES (home screen): tap a fighter to see every move they have, with its button and what it does, |
| `GorillaArenaLearnClip.cs` | 116 | GorillaArena (partial) | Editor only: plays every LEARN MOVES demo through the real screen's code (StartDemo, REPLAY, BACK) |
| `GorillaArenaMegatonClip.cs` | 178 | GorillaArena (partial) | Editor only: a review clip of Megaton's rework (StageShots.MegatonClipFromCommandLine, or BUBBA_MEGATON_CLIP=<folder>). |
| `GorillaArenaMeterClip.cs` | 196 | GorillaArena (partial) | Editor only: a review clip for the special meter fixes (StageShots.MeterClipFromCommandLine, or |
| `GorillaArenaMotion.cs` | 73 | GorillaArena (partial) | Fighting-game motion inputs for Megaton's specials, on the joystick or the keys (the special buttons still |
| `GorillaArenaOnline.cs` | 697 | GorillaArena (partial), OnlineStage, GorillaOnlineDriver | PLAY ONLINE: two people fight, each on their own device, in a private room found by a 4-letter code. |
| `GorillaArenaOnlineCheck.cs` | 146 | GorillaArena (partial) | Editor only: is an online fight the same every time (BUBBA_ONLINE_CHECK=<folder>, StageShots.OnlineCheckFromCommandLine)? |
| `GorillaArenaOnlineScreens.cs` | 222 | GorillaArena (partial) | The screens of PLAY ONLINE: start or join, the code, picking fighters, and the few |
| `GorillaArenaOwnSpecialsClip.cs` | 138 | GorillaArena (partial) | Editor only: a review clip of every fighter's own two specials (keys 1 and 2) for the five fighters who |
| `GorillaArenaPhoneMenus.cs` | 228 | GorillaArena (partial) | Menus on a phone (or any short screen): the desktop layouts shrink everything to fit a |
| `GorillaArenaReady.cs` | 32 | GorillaArena (partial) | READY... FIGHT! (ROUND 2... FIGHT! in best of three) at the start of every fight and round: for a moment nobody can move while READY... shows, |
| `GorillaArenaRingOutShots.cs` | 139 | GorillaArena (partial) | Editor only: films the raised Boxing Ring (BUBBA_RING_SHOTS=folder). A power punch and a throw |
| `GorillaArenaRooftopShots.cs` | 123 | GorillaArena (partial) | Editor only: the Rooftop arena, painted picture (before) against the real 3D city (after) |
| `GorillaArenaRounds.cs` | 395 | GorillaArena (partial) | Best of three: the first to win two rounds wins the match. After a round's knockout the |
| `GorillaArenaRoundsClip.cs` | 180 | GorillaArena (partial) | Editor only: a review clip of best of three, the announcer and the QUIT button |
| `GorillaArenaSelect.cs` | 413 | GorillaArena (partial) | The Choose Your Fighter screen: a picture card for every fighter, and a bio with |
| `GorillaArenaShots.cs` | 67 | GorillaArena (partial) | Editor only: pictures of the home screen and every arena with a computer-vs-computer fight in it, |
| `GorillaArenaSpecialsCheck.cs` | 277 | GorillaArena (partial) | Editor only: the specials check (StageShots.SpecialsFromCommandLine, or BUBBA_SPECIALS=<folder>). |
| `GorillaArenaSuper.cs` | 185 | GorillaArena (partial) | Filming the supers: the camera leaves the side view, moves in on whoever is pulling one off, |
| `GorillaArenaSureSuperClip.cs` | 178 | GorillaArena (partial) | Editor only: every fighter's super (V) against someone trying hard to stop it |
| `GorillaArenaTag.cs` | 291 | GorillaArena (partial) | Tag team: each side picks two fighters. One fights while the partner rests outside the |
| `GorillaArenaTrophy.cs` | 400 | GorillaArena (partial) | Trophies: beat the Ladder with a fighter (or the Tag Team Ladder with a pair) to win one. |
| `GorillaArenaVersus.cs` | 430 | GorillaArena (partial) | The VERSUS screen at the start of every match: both picked fighters big on a stadium-lights |
| `GorillaArenaVersusShots.cs` | 121 | GorillaArena (partial) | Editor only: pictures of the VERSUS screen for every fighter (StageShots.VersusShotsFromCommandLine, |
| `GorillaArenaZincClip.cs` | 222 | GorillaArena (partial) | Editor only: a review clip for jump attacks and Metal Zinc's robot specials |
| `GorillaBackdrop.cs` | 268 | GorillaBackdrop, Ground | One of the creator's painted stage pictures behind the fight, in layers: |
| `GorillaBody.cs` | 470 | GorillaBody, Anchor, Point | Touches up the animated pose every frame so fights look solid: |
| `GorillaCity.cs` | 1397 | GorillaCity (partial), Pack, Facade, Layout | The Rooftop arena as a real 3D city instead of a painted picture: the roof you fight on with its |
| `GorillaCityOutdoor.cs` | 775 | GorillaCity (partial) | The outdoor arenas as real 3D scenery, built the same cheap way as the city (merged packs, one-pass |
| `GorillaCityWild.cs` | 180 | GorillaCity (partial) | The other painted arenas as 3D scenery: Ring of Fire, Cliff, Ice Lake, Frozen Palace, Dino Valley and the Boxing Ring. |
| `GorillaClock.cs` | 110 | GorillaClock | The fight's clock. Fight scripts read time here, not from UnityEngine.Time. |
| `GorillaContactShadow.cs` | 71 | GorillaContactShadow | A soft dark patch on the floor right under a fighter's feet. The sun's shadow starts a little away from the |
| `GorillaCpu.cs` | 242 | GorillaCpu | The computer opponent. It mixes things up: hammer and kick combos, |
| `GorillaFighter.cs` | 1328 | GorillaCommand, GorillaMove, GorillaMoveSet, GorillaFighter (partial), Signature | What a gorilla wants to do this frame. The keyboard fills it for the |
| `GorillaFighterBoost.cs` | 149 | GorillaFighter (partial) | What makes the two fighters feel different. |
| `GorillaFighterComboCap.cs` | 74 | GorillaFighter (partial) | No endless combos. After maxComboHits clean normal hits in a row (no hit back, no block), |
| `GorillaFighterDino.cs` | 485 | GorillaFighter (partial) | The dino's own moves: the Jaw Clamp Spin (his main attack: bite, hold on, |
| `GorillaFighterFeel.cs` | 102 | GorillaFighter (partial) | How fights feel: snappy starts, soft recoveries, hit reactions that snap in on the |
| `GorillaFighterFireTornado.cs` | 239 | GorillaFighter (partial) | Fire King's Fire Tornado: he spins with his burning sword and a column of fire twists up in front of him, |
| `GorillaFighterGrapple.cs` | 1289 | GorillaFighter (partial), Grab | Grappling (O). Grab the other fighter, then: |
| `GorillaFighterGround.cs` | 125 | GorillaFighter (partial) | Hitting a fighter who is on the floor. Press punch or kick next to a |
| `GorillaFighterJump.cs` | 239 | GorillaFighter (partial) | The flat, side-on fight: everyone stays on one line, left and right, and |
| `GorillaFighterMegaton.cs` | 381 | GorillaFighter (partial) | Megaton, the top boss, reworked to the creator's design (Spark Plug, Rocket Fist, Overclock Barrage, and the |
| `GorillaFighterMount.cs` | 124 | GorillaFighter (partial) | The recorded ground-and-pound and chest slam end with the attacker kneeling astride the one on the floor. The |
| `GorillaFighterNewcomers.cs` | 1089 | GorillaFighter (partial) | The new fighters' own specials. |
| `GorillaFighterNinja.cs` | 112 | GorillaFighter (partial) | The hooded warrior's ninja specials, on 1 and 2: |
| `GorillaFighterOwnSpecials.cs` | 555 | GorillaFighter (partial), FallingJavelin | Shop specials (keys 1 and 2) that belong to one fighter, for the fighters who used to share the |
| `GorillaFighterPaired.cs` | 281 | GorillaFighter (partial), PairedMove | Paired grabs: both fighters play the two halves of one motion-captured move (an attacker clip and the |
| `GorillaFighterRagDoll.cs` | 281 | GorillaFighter (partial) | Jacke's Rag Doll Slam: he snatches them by one ankle, yanks their feet out so they drop on his right, then |
| `GorillaFighterRingOut.cs` | 385 | GorillaFighter (partial), RingStep | The raised boxing ring: a knockdown, knockout or throw at the ropes sends a fighter through |
| `GorillaFighterRound2.cs` | 302 | GorillaFighter (partial) | Metal Zinc and Sir Aurelius: |
| `GorillaFighterRounds.cs` | 12 | GorillaFighter (partial) | Best of three: the fighter who was knocked out last round gets up off the mat into the stance. |
| `GorillaFighterSpecials.cs` | 336 | GorillaFighter (partial) | Specials that belong to one fighter: the hedgehog's punch flurry and |
| `GorillaFighterSuper.cs` | 675 | GorillaFighter (partial) | The special meter has three bars, and specials come in three sizes: |
| `GorillaFighterSureSuper.cs` | 59 | GorillaFighter (partial) | A super (V, a full meter) can't be blocked, dodged or stopped once it's pressed: whatever the other |
| `GorillaFighterSword.cs` | 201 | GorillaFighter (partial) | The hooded warrior's sword specials: Shadow Step (Q), Blade Storm (G), |
| `GorillaFighterWeight.cs` | 155 | GorillaFighter (partial), StrikeInfo | Weight in every strike, the way hand-animated fighting games do it. Motion-capture moves play at |
| `GorillaFighterWild.cs` | 455 | GorillaFighter (partial) | The wild stuff: ultimate specials (G), being grabbed, falling off |
| `GorillaFighterZinc.cs` | 494 | GorillaFighter (partial) | Metal Zinc's robot specials from the shop: |
| `GorillaFinisher.cs` | 429 | GorillaFinisher (partial), Kind, GorillaFinisherUndo | The knockout finishers. Played on the fighter who was just knocked out, when the fight is over. |
| `GorillaFinisherBigDaddy.cs` | 222 | GorillaFinisher (partial) | Big Daddy (Intaragias): he roars for his dad, and a T. rex three and a half times his size stomps in from |
| `GorillaFinisherCrest.cs` | 133 | GorillaFinisher (partial) | Royal Decree with the creator's golden crest (Resources/Finishers/RoyalCrest, made by |
| `GorillaFinisherCriticalMass.cs` | 579 | GorillaFinisher (partial) | Critical Mass (Megaton, the top boss): the creator's two designs put together. |
| `GorillaFinisherDragon.cs` | 334 | GorillaFinisher (partial) | Dragon Form (Fire King): he bursts into flame and a fire dragon rises out of it, spiralling up to hang |
| `GorillaFinisherDragonRig.cs` | 176 | GorillaFinisher (partial) | Dragon Form with the creator's fire dragon model (Resources/Finishers/FireDragon, made by |
| `GorillaFinisherHydraulic.cs` | 165 | GorillaFinisher (partial) | Hydraulic Slam (Megaton, the boss): steam blasts out of his metal arms and they glow hot. He grabs the |
| `GorillaFinisherJunk.cs` | 60 | GorillaFinisher (partial) | F5's flying junk with the creator's models (Resources/Finishers/Junk_Crate, Junk_Barrel and Junk_Tire, made by |
| `GorillaFinisherMeteor.cs` | 199 | GorillaFinisher (partial) | Meteor Drop (Megaton): he crouches and leaps straight up out of the picture. A red glow grows in the |
| `GorillaFinisherMore.cs` | 472 | GorillaFinisher (partial) | Everyone else's knockout finishers (Fire King's and Ice Queen's are in GorillaFinisher): |
| `GorillaFinisherShow.cs` | 972 | GorillaFinisher (partial), Frame | The big-show finishers (the creator's ideas): |
| `GorillaFinisherTRex.cs` | 309 | GorillaFinisher (partial) | Big Daddy with the creator's T-Rex (Resources/Finishers/TRex, made by tools/blender/11_trex.py). Its bones are |
| `GorillaFinisherWave.cs` | 118 | GorillaFinisher (partial) | Mind Tide with the creator's chrome wave (Resources/Finishers/ChromeWave, made by tools/blender/12_finisher_props.py). |
| `GorillaFireball.cs` | 107 | GorillaFireball | The Fire King's fireball: a glowing ball of flame that flies straight at chest height, |
| `GorillaFrisbeeSaw.cs` | 87 | GorillaFrisbeeSaw | One of Metal Zinc's Frisbee Saws: it leaves his hand, curves out wide (one on each side), cuts |
| `GorillaGlb.cs` | 430 | GorillaGlb, Doc, Json | Loads the arena models the creator makes in Hyper3D (.glb, saved in Resources/ArenaModels as name.glb.bytes) |
| `GorillaGlobe.cs` | 43 | GorillaGlobe | A little planet Earth, far above the arena, for the hedgehog to run around. |
| `GorillaHeldSword.cs` | 214 | GorillaHeldSword | A sword that is its own model, not part of the fighter's skin (Fire King, Phantom Mask). |
| `GorillaHitFeel.cs` | 145 | GorillaHitFeel, GorillaSpring | Makes hits look like they land. On top of the hit reaction animation: |
| `GorillaHover.cs` | 78 | GorillaHover | Chrome Sea never touches the floor: she floats a little above it with a slow bob, |
| `GorillaIce.cs` | 245 | GorillaIce | Real-looking ice for the Ice Queen: lit, glossy crystal shards (six-sided and pointed, catching the |
| `GorillaImpact.cs` | 682 | GorillaImpact, Blow, Voice, Mouth | Hit sounds, fighters' voices, whooshes and a puff of dust or sweat when hits land. Recorded |
| `GorillaJaw.cs` | 83 | GorillaJaw | Opens the armored gorilla's mouth when he roars. His model has a Jaw bone (tools/blender/8_gorilla_jaw.py) |
| `GorillaJunk.cs` | 327 | GorillaJunk, MeshBuilder | Street junk modelled in code so it matches the painted alley behind it: galvanized trash cans |
| `GorillaMegatonArms.cs` | 459 | GorillaMegatonArms, ArmGlow | Megaton's two steel arms: they glow, crackle, vent steam, and the right forearm can fire off its elbow on a chain. |
| `GorillaMusic.cs` | 114 | GorillaArena (partial), GorillaMusic | True on the home screen, in the shop and on the Choose Your Fighter screen (not in a fight). |
| `GorillaProp.cs` | 86 | GorillaProp | A car or dumpster at the edge of the street. Fighters get smashed into |
| `GorillaQuill.cs` | 43 | GorillaQuill | One spike flying off the hedgehog in a Quill Burst. |
| `GorillaShuriken.cs` | 78 | GorillaShuriken | A spinning throwing star from the hooded warrior's Shuriken special. |
| `GorillaSlash.cs` | 96 | GorillaSlash | Quick flashes for the sword: bright cut marks across a body, and puffs of |
| `GorillaSpeedTrail.cs` | 87 | GorillaSpeedTrail, Ghost | Speed lines and ghostly afterimages behind a fighter that moves very fast. |
| `GorillaSpinner.cs` | 12 | GorillaSpinner | Spins an object around the up axis (the dizzy stars). |
| `GorillaStage.cs` | 900 | ArenaKind, GorillaStage | Builds the arena you picked and runs its dangers: a cliff to be knocked |
| `GorillaSuperFx.cs` | 297 | GorillaSuperFx, GorillaSuperRubble | Big, bright, short-lived shapes for the super moves: energy rings, flashes, |
| `GorillaSwordTrail.cs` | 40 | GorillaSwordTrail | A bright streak that follows the point of the sword while it swings. |
| `GorillaTailSpring.cs` | 104 | GorillaTailSpring | The dino's tail trails behind when the game turns or moves his whole body (the Jaw Clamp spin, |
| `GorillaThrowable.cs` | 133 | GorillaThrowable | A snowball, rock or brick: lies on the floor, gets picked up, gets thrown. |
| `GorillaThrownProp.cs` | 141 | GorillaThrownProp, Kind | Something thrown at the other fighter: Metal Zinc's spinning saw blade or Sir Aurelius's javelin. |
| `GorillaTouch.cs` | 219 | GorillaTouch, Pointer, Button | The joystick and buttons for playing on a phone or tablet. They show up |
| `GorillaWeaponPickup.cs` | 55 | GorillaWeaponPickup | A hammer knocked out of a gorilla's hand: it flies, spins, lands flat |
| `GorillaWeight.cs` | 200 | GorillaWeight | The body behind every strike, laid over the animation: |

## game/Assets/Scripts/Input/

| File | Lines | Types | What it is |
| --- | ---: | --- | --- |
| `FighterCommand.cs` | 40 | FighterCommand, ControlScheme, IFighterInput | What a fighter wants to do this frame, whoever is controlling it |
| `KeyboardReader.cs` | 53 | KeyboardReader | Keyboard controls for testing in the Unity editor: |
| `PlayerInputRouter.cs` | 44 | PlayerInputRouter | Put this on the player's fighter. It reads the control scheme the |
| `PointerSource.cs` | 58 | PointerSource, Pointer | Reads touches (or the mouse in the editor) through whichever input |
| `TouchGestureInput.cs` | 98 | TouchGestureInput | Easy controls, Injustice style: |
| `TouchLayout.cs` | 38 | TouchLayout | Where the on-screen buttons sit, in screen pixels with the origin at |
| `VirtualPadInput.cs` | 79 | VirtualPadInput | Medium controls: a floating joystick on the left of the screen and |

## game/Assets/Scripts/Intro/

| File | Lines | Types | What it is |
| --- | ---: | --- | --- |
| `IntroCinematic.cs` | 1741 | IntroCinematic (partial), KataStep | The game's action-movie intro, made in the engine with the real fighters, moves and effects: |
| `IntroLate.cs` | 42 | IntroLate, BoneFix | Runs after the fighters' own pose touch-ups (GorillaBody runs at 100), so the intro can bend |
| `IntroNewcomers.cs` | 421 | IntroCinematic (partial) | The four newest fighters' close-ups, after Phantom Warrior's and before the boss: each a short |
| `IntroOverlay.cs` | 321 | IntroOverlay, Card | Everything drawn on top of the film: black letterbox bars, a dark vignette, flashes, fades, |
| `IntroPost.cs` | 103 | IntroPost | The intro film's camera look, made without any post-processing package (shader: |
| `IntroSets.cs` | 633 | IntroSets, Kind, Look | The intro's sets: each is one of the creator's painted stage backdrops (Resources/Backdrops) far behind |
| `IntroSound.cs` | 718 | IntroSound, Cue, Event, Sfx, Biquad | The intro's soundtrack: the trailer track the creator picked (cut into pieces so its big hits land on |
| `IntroSpray.cs` | 48 | IntroSpray | Water thrown up from a wet street: a ring of drops that fly out low and fall back. |

## game/Assets/Scripts/Online/

| File | Lines | Types | What it is |
| --- | ---: | --- | --- |
| `FusionTransport.cs` | 366 | FusionTransport, Phase, Callbacks | The real relay: Photon Fusion in Shared mode, used only as a pipe for our own small messages. |
| `IOnlineTransport.cs` | 47 | IOnlineTransport, OnlineTransports | Carries small messages between the two players of one room. Nothing else: |
| `LoopbackTransport.cs` | 61 | LoopbackTransport | Two ends joined inside one program, for checks without a network: what one sends, the other |

## game/Assets/Scripts/Online/Core/

| File | Lines | Types | What it is |
| --- | ---: | --- | --- |
| `LockstepSession.cs` | 139 | LockstepSession | Keeps two devices playing the same fight. Each device runs the whole fight itself; all that |
| `NetInput.cs` | 38 | NetInput | One player's buttons for one tick of an online fight, small enough to send 60 times a second. |
| `OnlineProtocol.cs` | 222 | MsgType, StartInfo, OnlineProtocol, Writer, Reader | Everything both devices must agree on before the first tick of a fight. |
| `RenderPacer.cs` | 104 | RenderPacer | An online fight plays one tick per frame, so a device that can't draw a frame in a tick's time |
| `RoomCode.cs` | 42 | RoomCode | The private code two players share to find each other's fight. |

## game/Assets/Scripts/Prototype/

| File | Lines | Types | What it is |
| --- | ---: | --- | --- |
| `CombatText.cs` | 35 | CombatText, Entry | Floating words and numbers over the fighters ("-42", "Blocked", |
| `ComboTracker.cs` | 55 | ComboTracker | Counts a fighter's run of clean hits for the HUD's COMBO meter. |
| `FighterVisuals.cs` | 208 | FighterVisuals | Makes the stand-in capsule fighters readable: an arm that shoots out |
| `MonkeySpriteRig.cs` | 232 | MonkeySpriteRig | Draws a fighter as the hand-drawn boxing monkey, built from the |
| `PrototypeBootstrap.cs` | 130 | PrototypeBootstrap | Builds a playable test arena from nothing: add this one component to |
| `PrototypeHud.cs` | 513 | PrototypeHud | Bare-bones menus, shop and fight HUD drawn with Unity's immediate-mode |
| `RosterCatalog.cs` | 52 | RosterCatalog, Entry | The 12 characters from the hand-drawn "Choose Your Fighter" sheet. |

## game/Web/

| File | Lines | Types | What it is |
| --- | ---: | --- | --- |
| `bubba-firebase.js` | 517 |  | Saved coins, specials and weapons for the web build (Unity WebGL can't use |

## game/Web/intro/

| File | Lines | Types | What it is |
| --- | ---: | --- | --- |
| `bubba-intro.js` | 114 |  | Action-movie intro that plays over the page while the Unity game loads. |

## tools/audio/

| File | Lines | Types | What it is |
| --- | ---: | --- | --- |
| `crisp_hits.py` | 83 |  | Makes crisp punch/kick hits from the creator's hit cuts (Sfx/Picked/hit_*.wav), which were mostly bass |
| `tight_whoosh.py` | 19 |  |  |

## tools/blender/

| File | Lines | Types | What it is |
| --- | ---: | --- | --- |
| `0_slim_rodin.py` | 96 | import | Step 0 for the Rodin (Hyper3D) models: they come at ~500k triangles with 2k textures. |
| `10_fire_dragon.py` | 187 |  | the creator's Hyper3D fire dragon, for Fire King's Dragon Form finisher. |
| `11_trex.py` | 189 |  | the creator's Hyper3D T-Rex, for Intaragias's Big Daddy finisher. |
| `12_finisher_props.py` | 91 |  | the creator's Hyper3D finisher props: the chrome wave (Chrome Sea's Mind Tide), the golden royal crest (Sir Aurelius's |
| `1_dino_from_hyper3d.py` | 148 |  | Step 1 for the dino: clean up the Hyper3D (Rodin) download. |
| `1_gorilla_from_hyper3d.py` | 45 |  | 1. lighter mesh for a phone game (~250k -> ~25k verts) |
| `1_gun_prop.py` | 41 |  | Turns Jacke's slim Rodin tommy gun (0_slim_rodin.py, 8k triangles) into the game's gun model. |
| `1_hedgehog_from_hyper3d.py` | 34 |  | Hyper3D rigged it like a four-legged animal; rename to the human bone names the game and retargeting use. |
| `1_horse_prop.py` | 79 |  | Turns a slim Rodin horse (0_slim_rodin.py) into the game's static horse prop, with the four legs as child objects. |
| `1_humanoid_rig.py` | 203 |  | Step 1 for any person-shaped model that came without bones (the Rodin fighters, after |
| `1_javelin_prop.py` | 58 |  | Turns a slim Rodin javelin or spear (0_slim_rodin.py) into the game's two javelin models. |
| `1_sword_prop.py` | 46 |  | Turns a slim Rodin sword (0_slim_rodin.py) into the game's separate sword model. |
| `1_warrior_rig.py` | 114 |  | The hooded warrior came from Hyper3D without a skeleton. This builds one with the |
| `2_dino_rig_moves.py` | 732 |  | Step 2 for the dino: skeleton, skin weights, every move, and the game FBX. |
| `2_gorilla_hammer_moves.py` | 96 |  | ---- IK rig for the right arm ---- |
| `2b_rodin_hammer.py` | 176 |  | Gives a Rodin fighter the gorilla's war hammer and its two swings, HammerSmash and HammerSide. |
| `3_retarget_mixamo.py` | 105 |  | face the same way as the gorilla |
| `4_fight_moves.py` | 98 |  | Last step for every fighter: cleans the mesh, cuts the long Mixamo combos into |
| `5_grapple_moves.py` | 87 |  | Adds the grapple moves to a finished fighter (run after step 4). |
| `6_flip_moves.py` | 68 |  | Adds the flips from art/moves/Flipping to a finished fighter (run after step 5). |
| `6_get_up.py` | 41 |  | Adds Roll, the get-up the game plays after a knockdown (KnockDown played backwards, kept on one spot), |
| `6_sword_moves.py` | 75 |  | Hooded warrior only (run after step 5): cuts the Mixamo sword, kick and flip moves into the warrior's ninja moves. |
| `7_hedgehog_cape.py` | 57 |  | Fixes the hedgehog's cape poking through his body. Hyper3D's auto-rig tied almost the whole |
| `8_gorilla_jaw.py` | 425 |  | Gives the armored gorilla a jaw that opens (the creator: "when the gorilla roars he never opens his mouth"). |
| `8_gorilla_mouth_colors.py` | 45 |  | Paints four small plain swatches into an unused corner of the gorilla's texture (no part of the scan |
| `8_inner_faces.py` | 75 |  | Lines the inside of open clothing on a finished fighter (run on the game FBX, last). |
| `8_rigid_hands.py` | 95 |  | Makes whatever a fighter holds in each hand (Metal Zinc's saw blades) move rigidly with the hand bone, so the |
| `8_shoulder_weights.py` | 120 |  | Smooths the skin weights round the shoulders of a finished fighter (run on the game FBX, after step 6). |
| `9_fists.py` | 160 |  | Closed fists for the Rodin fighters (their hands come without finger bones, so every punch was open-handed). |
| `9b_copy_fingers.py` | 38 |  | For a clip added to a finished game FBX after 9_fists.py (with 3_retarget_mixamo.py run on the game FBX): |
| `9c_metalzinc_arm_weights.py` | 96 |  | Metal Zinc: his forearm saw blades (and spikes) were skinned to the thigh bones, so they stayed with his legs |
| `9d_metalzinc_saw_stance.py` | 58 |  | Metal Zinc's own guard: saws held out at his sides, a little forward, waist-to-chest height, instead of up at his chin. |
| `9e_jacke_coat_bones.py` | 128 |  | Jacke Nelson's suit (JackeNelson2): a coat front that can swing open, for his tommy gun finisher. |
| `hammer_prop.py` | 13 |  |  |
| `preview_poses.py` | 82 |  | A picture sheet of a fighter in some poses, to check a fix (shoulders, fists...): one column per pose, |

## tools/intro/

| File | Lines | Types | What it is |
| --- | ---: | --- | --- |
| `encode.py` | 51 |  | Turns the recorded intro frames + soundtrack into an MP4 with Blender's video editor. |
| `faststart.py` | 49 |  | Moves an MP4's index (the moov box) in front of the video data, so a browser can start playing |

## tools/online/

| File | Lines | Types | What it is |
| --- | ---: | --- | --- |
| `clockify.sh` | 20 |  | Points the fight scripts at the fight's own clock (GorillaClock) instead of Unity's. |
