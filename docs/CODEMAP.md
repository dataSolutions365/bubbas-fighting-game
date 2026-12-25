# Code map

A guide for finding things without reading the whole project. Read this first, then
open only the files it points to. Every code file, with its size and one line on what it
does, is in [codemap/files.md](codemap/files.md) (made by `python3 tools/map/codemap.py`;
run it again after adding or moving scripts).
For who-calls-what questions, `bash tools/map/graph.sh` builds a [Graphify](https://pypi.org/project/graphifyy/)
graph of the code (about 3,150 symbols, no AI used) with `graph.html` to browse.

Written 2026-12-25 from branch `claude/project-thread-9cloip` (commit 632c138).

## Which branch has the newest game

`main` is old (December 14). The newest game code is on the work branches, mostly
`claude/project-thread-9cloip` (online play, merged with most later fixes). Some branches still
hold work that isn't in it yet. Check with:

```
git fetch --filter=tree:0 origin '+refs/heads/*:refs/remotes/origin/*'   # commits only, fast
git for-each-ref --sort=-committerdate refs/remotes/origin --format='%(committerdate:short) %(refname:short) %(subject)' | head -20
git rev-list --count origin/claude/project-thread-9cloip..origin/<branch>  # commits not in 9cloip
```

The repo is large (about 7 GB of art and sound). Don't fetch every branch with its files.
Fetch one branch with `--filter=blob:limit=200k` and use `git sparse-checkout set --cone docs tools ci`
(or `git show <branch>:<path>`) to read code without downloading the models.

## Top-level folders

| Folder | What's there |
| --- | --- |
| `game/` | The Unity project (Unity 6000.6.7). All game code is in `game/Assets/Scripts`. |
| `game/Assets/Scripts/Gorilla/` | **The real game.** About 117 files: the arena, every fighter, menus, finishers. The name is historical: it started as a gorilla test arena. |
| `game/Assets/Scripts/Online/` | Online play: lockstep core (`Core/`, no Unity needed) and the Photon Fusion relay. |
| `game/Assets/Scripts/Intro/` | The intro film, made in the engine. |
| `game/Assets/Scripts/Backend/` | Coins, shop, fighter cards, Firebase saving. |
| `game/Assets/Scripts/Combat`, `Input`, `AI`, `Abilities`, `Prototype` | The first prototype (capsule and monkey fighters). Mostly unused by the current game, except `Backend` and `Abilities/AbilityLibrary`. |
| `game/Assets/Editor/` | Unity menu tools: `WebBuild.cs` (Bubba > Build Web Game), `StageShots.cs` (screenshots, review clips and checks from the command line). |
| `game/Assets/Resources/` | Models, textures and sounds the game loads by name. One folder per fighter (see the roster below), plus `Sfx`, `Finishers`, `ArenaModels`, `Backdrops`, `Stages`, `Versus`, `Music`. |
| `game/Web/` | JavaScript for the browser build: `bubba-firebase.js` (saving in WebGL), `intro/` (film that plays while the game loads). |
| `game/SpareModels/` | Models not in the game right now. |
| `firebase/` | Firestore rules (`firestore.rules` keeps coins honest), old Cloud Functions, seed catalog. |
| `hosting/` | Firebase Hosting config and backup deploy script. |
| `ci/` | Cloud checks: compile check for all C#, `OnlineTests` (lockstep unit tests), `check-clock.sh`. |
| `tools/blender/` | Numbered Blender scripts that turn Hyper3D models into rigged fighters with moves. Run in number order. |
| `tools/audio`, `tools/intro`, `tools/online`, `tools/map` | Sound fixes, intro film encoding, `clockify.sh`, this map's generator. |
| `docs/` | Plans and notes (`superpowers/plans/2026-12-23-online-play.md`, `roster.md`, `app-check.md`). |
| `media/`, `review/` | Before/after pictures and review clips. Not used by the game. |
| `prototypes/` | Early Phaser browser tests. |

## How the game is put together

Three big C# classes are each split across many files with `partial`. When you change one,
search all of its files (`git grep -n "<name>" -- game/Assets/Scripts/Gorilla`):

- **`GorillaArena`** (41 files, `GorillaArena*.cs`): the whole game around the fight. Menus, rounds, cameras, modes.
  `GorillaArena.cs` holds the **roster** (`FighterDef[] roster`, line ~84) and the shared move numbers.
- **`GorillaFighter`** (27 files, `GorillaFighter*.cs`): one fighter's body, moves, specials, grabs and hit reactions.
  `GorillaFighter.cs` has `GorillaCommand` (buttons this frame), `GorillaMove`/`GorillaMoveSet` and the `Signature` list of special moves.
- **`GorillaFinisher`** (13 files, `GorillaFinisher*.cs`): knockout finishers played after the fight ends.

Files named `...Shots.cs`, `...Clip.cs`, `...Check.cs` or `...Probe.cs` are **editor only**: they film review clips
or run checks from `StageShots.cs`. They are not part of the game a player sees.

Time: fight scripts read time from `GorillaClock`, never `UnityEngine.Time` (online fights need it).
`ci/check-clock.sh` fails otherwise; `tools/online/clockify.sh` fixes it. Every `Update`/`LateUpdate`
in `Scripts/Gorilla` starts with `if (GorillaClock.Frozen) return;`.

## Where to change things

| I want to change... | Look in |
| --- | --- |
| A fighter's health, speed, power, bio, which specials they have | `GorillaArena.cs`, the `roster` array |
| Damage, reach or speed of ordinary punches/kicks | `GorillaArena.cs` `moves` + `GorillaFighter.cs` `GorillaMoveSet` |
| Power meter (bars, how fast it fills), supers | `GorillaFighterSuper.cs`; supers can't be stopped: `GorillaFighterSureSuper.cs` |
| Blocking, hit reactions, how hits feel | `GorillaFighterFeel.cs`, `GorillaFighterWeight.cs`, `GorillaHitFeel.cs`, `GorillaArenaFeel.cs` (camera) |
| No endless combos | `GorillaFighterComboCap.cs`, `ComboCounter.cs` |
| Grabs and throws | `GorillaFighterGrapple.cs`, `GorillaFighterPaired.cs` (two-person motion capture) |
| Jumping, the side-on line | `GorillaFighterJump.cs` |
| The computer opponent | `GorillaCpu.cs` |
| Phone joystick and buttons | `GorillaTouch.cs`; phone menu sizes: `GorillaArenaPhoneMenus.cs` |
| Home screen, SHOP button, title | `GorillaArenaHome.cs`, background group shot `GorillaArenaHomeScene.cs` |
| Choose Your Fighter screen | `GorillaArenaSelect.cs`; fighter cards/XP: `GorillaArenaCards.cs`, `Backend/FighterCards.cs` |
| VERSUS screen | `GorillaArenaVersus.cs` |
| READY... FIGHT!, rounds, best of three, QUIT | `GorillaArenaReady.cs`, `GorillaArenaRounds.cs`, `GorillaFighterRounds.cs` |
| LIGHTS OUT ending | `GorillaArenaFinishThem.cs`, then the finisher files |
| Ladder, tag team, trophies, home arenas | `GorillaArenaLadder.cs`, `GorillaArenaTag.cs`, `GorillaArenaTrophy.cs`, `GorillaArenaHomeTurf.cs` |
| LEARN MOVES screen | `GorillaArenaLearn.cs` |
| Arenas, their dangers (cliff, ring ropes) | `GorillaStage.cs` (`ArenaKind`), ring-outs `GorillaFighterRingOut.cs` |
| Arena scenery | `GorillaBackdrop.cs` (painted pictures), `GorillaCity*.cs` (3D scenery), `GorillaGlb.cs` (Hyper3D .glb models), `GorillaJunk.cs`, `GorillaProp.cs` |
| Hit sounds and fighter voices | `GorillaImpact.cs` (sounds in `Resources/Sfx/<fighter>`, `Sfx/Picked`, `Sfx/Announcer`) |
| Music | `GorillaMusic.cs` |
| Coins, shop prices, saving | `Backend/ShopCatalog.cs` **and** `firebase/firestore.rules` `price()` (keep equal), `Backend/WebFirebaseBackend.cs`, `game/Web/bubba-firebase.js` |
| Online play | `GorillaArenaOnline.cs` (driver), `GorillaArenaOnlineScreens.cs` (menus), `Online/Core/*` (lockstep, protocol, room codes, `RenderPacer`), `Online/FusionTransport.cs` (Photon) |
| Web build | `game/Assets/Editor/WebBuild.cs` |
| Intro film | `Intro/IntroCinematic.cs` (+ `IntroSets`, `IntroSound`, `IntroOverlay`) |

## Fighters

| Shown as | id | Model folder in `Resources/` | Own moves | Finishers |
| --- | --- | --- | --- | --- |
| Jacke Nelson (boss) | `gorilla` | `ArmoredGorilla`, suit `JackeNelson2` | `GorillaFighter.cs` (hammer), `GorillaFighterRagDoll.cs`, `GorillaFighterMount.cs` | `GorillaFinisherMore.cs`, `GorillaFinisherShow.cs` |
| Speed Zinc | `hedgehog` | `Hedgehog` | `GorillaFighterSpecials.cs`, `GorillaFighterBoost.cs`, `GorillaGlobe.cs` (World Run), `GorillaQuill.cs` | `GorillaFinisherMore.cs`, `GorillaFinisherJunk.cs` |
| Intaragias | `dino` | `Dino` | `GorillaFighterDino.cs`, `GorillaTailSpring.cs` | `GorillaFinisherBigDaddy.cs`, `GorillaFinisherTRex.cs` |
| Phantom Warrior | `warrior` | `Warrior`, upgrade `PhantomMask` | `GorillaFighterNinja.cs`, `GorillaFighterSword.cs`, `GorillaShuriken.cs` | `GorillaFinisherMore.cs` |
| Fire King | `fireking` | `FireKing` | `GorillaFighterFireTornado.cs`, `GorillaFireball.cs`, `GorillaFighterOwnSpecials.cs` | `GorillaFinisher.cs`, `GorillaFinisherDragon*.cs` |
| Chrome Sea | `chromesea` | `ChromeSea` | `GorillaFighterOwnSpecials.cs`, `GorillaHover.cs` | `GorillaFinisherWave.cs`, `GorillaFinisherShow.cs` |
| Megaton (top boss) | `megaton` | `Megaton` | `GorillaFighterMegaton.cs`, `GorillaMegatonArms.cs`, `GorillaArenaMotion.cs` (motion inputs) | `GorillaFinisherCriticalMass.cs`, `GorillaFinisherHydraulic.cs`, `GorillaFinisherMeteor.cs` |
| Ice Queen | `icequeen` | `IceQueen` | `GorillaFighterOwnSpecials.cs`, `GorillaIce.cs` | `GorillaFinisher.cs` |
| Metal Zinc | `metalzinc` | `MetalZinc` | `GorillaFighterZinc.cs`, `GorillaFighterRound2.cs`, `GorillaFrisbeeSaw.cs` | `GorillaFinisherShow.cs` |
| Sir Aurelius | `siraurelius` | `SirAurelius` | `GorillaFighterRound2.cs`, `GorillaFighterOwnSpecials.cs`, `GorillaThrownProp.cs` | `GorillaFinisherCrest.cs` |

`GorillaFighterNewcomers.cs` has specials for the six newer fighters (Fire King through Sir Aurelius).
Shared specials: `GorillaFighterWild.cs` (ultimates on G, being grabbed), `GorillaFighterSuper.cs` (three sizes of special).

## Checks you can run in the cloud (no Unity)

```
dotnet build ci/UnityCompileCheck.csproj   # all game C# compiles (needs dotnet-sdk-8.0)
dotnet test ci/OnlineTests                 # online lockstep tests
bash ci/check-clock.sh                     # fight scripts use GorillaClock
cd firebase/functions && npm ci && npm test && npm run test:rules
```

Anything that plays the game (screenshots, clips, web builds, online determinism) needs Unity on the laptop:
see `StageShots.cs` for the `-executeMethod StageShots.<Name>FromCommandLine` entry points.
