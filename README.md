# Champions of the Realm

(The repo and folders still use the old working name, Bubba's Fighting Game.)

A realistic 1v1 fighting game with animal fighters, built in Unity for phones.
You win matches to earn points, and spend the points on special abilities.
The game is free to play, and a premium tier can be switched on later.

The full plan covers the engine choice, Firebase schema, free/paid split and
prototype scope: [Animal Fighting Game: Plan](https://claude.ai/artifact/XfrVDDyW4mN8mzVf8uY1oh).

## What's in the repo

| Folder | What it is |
| --- | --- |
| `game/` | The Unity project. Game code is in `game/Assets/Scripts`. |
| `firebase/` | Firestore security rules, Cloud Functions (points, shop, matches) and the starter catalog of fighters and abilities. |
| `game/Assets/Resources/Roster/` | Portraits of the 12 fighters, cut from the hand-drawn "Choose Your Fighter" sheet. See [docs/roster.md](docs/roster.md) for names, ability ideas and what each still needs. |
| `game/Assets/Resources/Monkey/` | The hand-drawn boxing monkey, colored, plus the same drawing cut into body parts. The prototype fight loads it from here (Unity only loads files by name from `Resources` folders). |
| `prototypes/monkey-punch/` | Quick browser game tests (Phaser) using the monkey. Open any `.html` file in `games/` in a web browser. |
| `ci/` | A compile check that lets GitHub build the C# scripts without Unity. |

### Saved points, specials and weapons

Points, bought specials, bought weapons and loadouts are saved in Firebase, so
they survive a reload. This runs on Firebase's free **Spark** plan: there are no
Cloud Functions, so `firebase/firestore.rules` is what keeps points honest. The
game writes the player's own document (`players/{uid}`), and the rules only
accept four kinds of change:

| Change | What the rules check |
| --- | --- |
| New player | Starts with exactly 100 points, the starter specials, and no premium. |
| Settings | Name, fighter, up to 2 equipped specials and the equipped weapons, all of which must be owned. |
| Purchase | Exactly one new item, paid at the price in the rules, never below 0 points, premium items only for premium players. |
| Trophy | Exactly one new trophy name added to the end of the list, and nothing else changes. |
| Match | Starting stamps the server's time. Finishing pays at most 100 for a win, 50 for a draw, 25 for a loss, only if the match ran 20 seconds to 30 minutes, at most 1,000 points a day, and only once. |

Prices are listed twice: in the rules (`price()`) and in
`game/Assets/Scripts/Backend/ShopCatalog.cs`. Change both together; a test
fails if they differ. Each fighter can carry one shop weapon, which makes one
kind of strike hit harder (for example the Iron Hammer: hammer swings +25%).

**Fighters:** the gorilla and hedgehog are free; the Dino and Hooded Warrior
are unlocked in the select screen for 400 points each.

**Accounts:** players start as a guest. **SAVE / SIGN IN** on the select screen
lets them make a username and password, which keeps everything they've earned
and lets them sign in on another device. Behind the scenes Firebase stores the
account as `username@players.bubba.game` (no email is ever sent), so the password
is kept hashed by Firebase Authentication, never in the database. Usernames are
3 to 16 letters, numbers or `_`; passwords need 6 or more characters.

**Ladder:** pick **LADDER** on the select screen to fight every other fighter in
a row, with the boss last. Win to move up; lose and you can try again.

**Trophies:** beating the Ladder wins a gold trophy for that fighter (and the Tag
Team Ladder one for that pair). It pops up on the champion screen, is saved in the
player's `trophies` list (the rules only let a trophy be added, one at a time,
with nothing else changing), and shows in the **Trophy Case** on the home screen.

**Tag team:** pick **TAG TEAM** on the home screen (or press **T**). Tap two
fighters for your team: the one marked 1 starts and the one marked 2 waits
outside the ring. Press **P** (or the blue **TAG** button on a phone) to swap
them, at most once every 3 seconds and not in the middle of a move, a grab or a
special. A resting partner slowly wins back up to 30% of its health. When a
fighter is knocked out the partner jumps in, and a team loses when both are
out. The CPU team tags out too when it's hurt. **TAG LADDER** on the select
screen climbs through rival teams from the weakest to the strongest, with teams
that have the boss last. Every pair of fighters can be a team, so the ladder
grows with the roster; with a big roster it keeps 6 teams (`tagLadderRungs`)
spread from easy to hard. The code is in `GorillaArenaTag.cs`.

The web build talks to Firebase through `game/Web/bubba-firebase.js` (the
Firebase Unity SDK doesn't run in browsers). In the editor, or on the web before
Firebase is set up, points are saved on the device instead.

The Cloud Functions in `firebase/functions/src` are the older plan for the
pay-as-you-go **Blaze** plan. They aren't needed now.

### Controls

The player picks a control level in the menu:

- **Easy (tap):** tap to attack (tap quickly to combo), swipe toward the opponent for a heavy hit, swipe away to dodge, hold to block, and tap the ability buttons for specials. Walking is automatic.
- **Medium (pad):** drag on the left side of the screen to move, then use the Light, Heavy, Block, Dodge and two special buttons. Forward + Heavy is a lunge and Back + Heavy is an uppercut. Starting a block just before a hit lands parries it and stuns the attacker.
- **Hard:** planned for after the prototype. Specials will need a motion input, and the parry window will be tighter.

The opponent's difficulty (Easy, Medium or Hard) is a separate setting.

In the Unity editor you can also use the keyboard: **A/D** move, **J** light, **K** heavy, **L** block (hold), **Space** dodge, **1/2** specials.

## Gorilla Arena (3D test fight)

Open `Assets/Scenes/GorillaArena.unity` and press **Play**. You are the armored
gorilla on the left; the CPU gorilla is tinted red.

| Key | Move |
| --- | --- |
| A / D | Walk left and right |
| W or Space | Jump. Hold toward a close opponent to go right over them, then hit them from behind before they turn around. J, K or U in the air attacks |
| J | Punch. Keep tapping: jab, cross, hook |
| U | Power punch. After two punches it becomes an uppercut |
| K | Kick. Keep tapping: front kick, high kick, spinning kick. Up close the first one is a knee |
| S (hold) | Duck: high punches and kicks go over you (uppercuts and low hits still land). J or K from a duck hits low |
| F (hold) | Aim low without ducking: F+J body punch, F+K low kick, then F+K again for a leg sweep |
| H | Hammer (gorilla). H again for a side swing. It hangs on its back while boxing |
| L | Charge in and punch |
| I | Gorilla drop kick / hedgehog flip kick |
| Hold back (away from them) | Walk back; the guard comes up by itself when they attack. Down-back is a crouching guard |
| Shift or B (hold) | Block |
| E | Pick up a hammer, brick, rock or snowball. E again throws it |
| O | Grab (goes through a block). Then **O** shoulder throw, **A or D + O** fling them that way, **J** ground punches, **U** choke slam (gorilla). Grabbed? Mash J to break free |
| G | Wildest special when the meter is full: gorilla **Rag Doll Slam**, hedgehog **Around the World** |
| Q | Signature special when the meter is full (Sky Pound / Dizzy Dash) |
| 1 / 2 | Equipped specials when the meter is full |
| P | Tag team: tag your partner in |
| T, R, C, M | Taunt, restart, change fighters, fill the meter (testing) |
| Esc or the PAUSE button | Pause: Resume, Moves (your fighter's moves and specials) and Quit fight (asks first; back to the select screen, no points) |
| Mouse wheel | Zoom |

**Arenas** (pick with Q / E on the select screen): Boxing Ring, Street Fight (bricks and
trash cans to throw; hard hits near the edge smash you into dumpsters or onto parked cars), Cliff (big hits
near the edge knock you off), Ring of Fire (burns near the edge), Ice Lake (slippery, snowballs).
They are built in code in `GorillaStage.cs`.

**Specials** can't be started while the other fighter is using one. Blocking a special costs some
health and 60 guard. When the blue guard bar runs out, the guard breaks.

Combos to try: J J U, J J K, J U, F+J F+J U, K K K, F+K F+K.

**Best of three.** The first to win two rounds wins the match. After a round's knockout the
screen fades, both fighters are back on their marks (the one who was knocked out gets up off the
mat), and the announcer calls "Round two!" and then "Fight!". The gold dots by the health bars
are rounds won. Points, XP and the shop come once the match is won or lost, and the finisher only
plays on the knockout that wins the match. Set **Rounds To Win** on **Gorilla Arena** to 1 for
single-round fights. The announcer's lines are in `Resources/Sfx/Announcer` (swap in any recording
with the same name). Quitting a fight reports nothing, so it earns no points.

**Choose your fighter.** The game starts on a select screen: pick yourself (A/D or click)
and the CPU rival (W/S), then press Enter. The Armored Gorilla is a 2.5 m boss with longer
legs, 135 health and the hammer; the Hedgehog is small and quick and fights with gloves
and kicks. Press C during a fight to go back to the select screen. Fighters are listed
under **Roster** on the Gorilla Arena object.

**Flat fight.** Everyone stays on one line and the camera only glides left and right. A hit
on the back does 1.5x damage and can't be blocked. Untick **Flat** on the Gorilla Arena
object to get the old walk-anywhere 3D fight back.

Most moves come from Mixamo (in `art/moves`), moved onto the gorilla's skeleton in
Blender: the gorilla walk and idle, block, kicks, jump attack, claw attacks, hit
reactions, knockdown, roar, flex, dying and taunts. Big hits knock the other gorilla
down, and it gets back up.

**Special meter.** The gold bar under your health fills when you land hits (and a
little when you get hit). When it flashes, press G, Q, 1 or 2. Each fighter has its own specials:

| | Gorilla | Hedgehog |
| --- | --- | --- |
| G | Rag Doll Slam | Around the World |
| Q | Sky Pound | Dizzy Dash |
| 1 and 2 | Roar, Arena Smash | Punch Flurry, Speed Kick |
| In the shop | Charge, Thick Hide, Chest Beat | Spiky Ball, Quill Burst, Frenzy (premium) |

Arena Smash and Speed Kick knock the other fighter into another arena, where the fight goes on.
A rematch goes back to the arena you picked.

The hedgehog flips when he jumps: a forward flip over the gorilla, a backflip when jumping away,
and a twisting flip straight up. His taunts include a cartwheel (Macaco).

**Boss gorilla.** Small hits don't stop his attacks, and normal hits don't stop his specials.
His power punch always sends the other fighter flying. Getting hit and landing hits fill
his red RAGE bar; when it's full he hits harder for 8 seconds.

**Quick hedgehog.** 3 clean hits in a row give a speed boost, and 6 put the other fighter in
slow motion for 2 seconds. A small hit back takes two off the count, a big one all of them.
These numbers are in `GorillaFighterBoost.cs`.

**How hits feel.** When a hit lands, both fighters freeze for a moment (longer for heavier hits),
the one who got hit snaps back at the head or chest and shudders, sparks fly out the way the
hit goes, and the camera jolts that way and settles. Heavy hits push the camera in a little,
and the knockout blow plays in slow motion. Attacks whoosh, hits slap or crack, and blocked hits
clack and spark blue. Attacks start snappy, combo hits flow into each other, and moves ease back
into the stance. The numbers are on each fighter (blends, combo speed), on its **Gorilla Hit Feel**
(how far the body snaps back) and on **Gorilla Arena** (camera shake, knockout slow motion), and
the code is in `GorillaFighterFeel.cs`, `GorillaHitFeel.cs` and `GorillaArenaFeel.cs`.

**Points and the shop.** Winning earns points (100 for a win, 25 for a loss, fights
under 20 seconds earn nothing). After each fight a shop appears: buy specials with
points and pick which two to bring, then press R.

**Knocking the hammer away.** Big hits can knock the hammer out of a gorilla's hand.
It flies off and lands on the floor; stand next to it and press E to grab it. Without the hammer, attacks do 60% damage. The CPU goes after it too.

To change damage, reach, speed or health, click **Gorilla Arena** in the scene and
open **Moves** in the Inspector. Each attack has **Damage** (health taken),
**Range** (how close the other gorilla must be) and **Hit At** (when in the swing
it lands). You can change them while playing; changes made in Play mode are lost
when you stop, so write down numbers you like.

The model, its 8 moves and its textures are in `game/Assets/Resources/ArmoredGorilla`.
It carries a war hammer in its right hand, from Quaternius's free (CC0) Medieval Weapons Pack.
It came from Hyper3D and was slimmed to 50k triangles in Blender. Walk, Jump,
StepBack and Leap were made to play in place, so the game code moves the gorilla.

Hyper3D's moves don't match their usual names, so the game uses them like this:

| Clip | What it looks like | Used for |
| --- | --- | --- |
| HammerSmash | Overhead smash (made in Blender for this game) | J |
| HammerSide | Sideways swing (made in Blender for this game) | J, J combo |
| StaffSmash | Right-arm swing | Not used |
| Block | Guard pose, arms up (taken from the first frame of Punch) | S |
| Jump | Leap up and slam down | Jump slam (K) |
| Leap | Long lunge forward | Lunge (L) |
| Punch | Head snaps back | Flinch when hit |
| StepBack | Knocked back a step | Stagger after a big hit |
| Roll | Getting up off the floor | Start of a round; played backward for a knockout |

The game turns the model to face the way its toes point. If it still faces the
wrong way, select **Gorilla Arena** and set **Model Yaw** to 180.

### Play it in a browser or on a phone

In Unity, choose **Bubba > Build Web Game**. It makes `game/Builds/bubbas-fighting-game-web.zip`, ready to upload to a host such as itch.io. Phones get a joystick and buttons by themselves. The joystick works like an arcade stick: up jumps, up-left or up-right jumps that way, down ducks, and holding away from the other fighter blocks, so there are no jump or block buttons. Add `?touch` to the web address to see them on a computer.

### Backup copy on Firebase

The live game is the `gh-pages` branch, served at bubba.datasolutions365.com.
A second copy lives on Firebase Hosting at
**https://bubba-street-fight-b7f9f.web.app**, so the game stays up when GitHub
Pages is down. Publish to `gh-pages` as usual: the workflow
`.github/workflows/firebase-backup.yml` copies every new version to Firebase by
itself (it needs the `FIREBASE_SERVICE_ACCOUNT_BUBBA_STREET_FIGHT_B7F9F` secret).
To update the backup by hand, for example while GitHub Actions is down, run
`powershell -ExecutionPolicy Bypass -File hosting\deploy-backup.ps1` on a PC
signed in to the Firebase CLI (`npx firebase-tools login`). The hosting
settings are in `hosting/firebase.json`.

The free Firebase plan serves 360 MB a day, and a first visit downloads about
67 MB, so it covers roughly five new players a day before the backup stops
until the next day. Returning players load mostly from their browser's cache.

## 1. Open the game in Unity

1. Install [Unity Hub](https://unity.com/download), then install **Unity 6 LTS** with **Android Build Support** (add **iOS Build Support** if you're on a Mac).
2. Download this repo: clone it with GitHub Desktop or `git clone`, or use **Code > Download ZIP** on GitHub and extract it.
3. In Unity Hub, choose **Add > Add project from disk** and pick the `game` folder. Choose Unity 6 if asked. On first open, Unity creates the rest of the project files (`ProjectSettings/`, `Packages/`), which you should commit.
4. Create an empty scene (**File > New Scene > Basic**), add an empty GameObject, click **Add Component** and choose **Prototype Bootstrap**. Save the scene as `Assets/Scenes/Prototype.unity`.
5. Press **Play**. You'll get the "Choose Your Fighter" screen, a shop and a best-of-3 fight. Jacke the boxing monkey fights a blue CPU Jacke.

Until Firebase is connected, the game uses an offline stand-in for the server, so you can play right away. Points then only last until you stop the game.

To try the touch controls, run the game on your phone using [Unity Remote](https://docs.unity3d.com/Manual/UnityRemote5.html) or build an Android APK.

### The monkey

The prototype draws both fighters as the hand-drawn boxing monkey from `game/Assets/Resources/Monkey`. The CPU monkey is tinted blue. The monkey jabs with his front arm, switches to the punch drawing for heavy hits, puts his gloves up to block, and wobbles and falls over when hurt. To go back to capsules, untick **Use Monkey Art** on the Prototype Bootstrap component.

For crisper edges, select the images in `Resources/Monkey` in Unity and set **Texture Type** to **Sprite (2D and UI)**.

New characters work the same way. Each one needs a drawing on a full-size canvas, cut into body, head, front arm and back arm pieces that line up when stacked, plus the shoulder and neck pivot points.

### Select screen and fight screen

Both screens follow the hand-drawn sketches.

- **Choose Your Fighter:** a grid of all 12 portraits. Tap a fighter to read their notes. Only fighters with fight art can be picked. The others are marked "needs drawing".
- **Fight screen:**
  - P1 and P2 badges, with long health bars across the top.
  - A 3:00 round timer between two lightning bolts.
  - The fighters' names and the rounds each has won, under the bars.
  - COMBO meters in the bottom corners. A meter fills with each clean hit in a row and empties when the combo ends.

To shorten rounds, change `roundSeconds` in `RoundManager`.

### Swapping in real animals

1. Import an animal model, ideally rigged and with animations.
2. Drag it onto the fighter's root object and delete or hide the `Body (replace with model)` capsule.
3. Give it an Animator Controller. The fighter looks for these parameters and uses any that exist:
   - Triggers: `Light`, `Heavy`, `Lunge`, `Uppercut`, `Hit`, `Dodge`, `Parry`, `KO`, `Reset`
   - Bool: `Block`
   - Float: `Speed`

To tune a fighter, create **Assets > Create > Bubba > Fighter Stats** and assign it in the Prototype Bootstrap's roster.

## 2. Connect Firebase

1. In the [Firebase console](https://console.firebase.google.com), create a project (the free Spark plan is enough). Then:
   - Turn on **Authentication > Sign-in method > Anonymous** and **Email/Password** (used for username accounts).
   - Create a **Firestore database** (production mode).
   - Under **Project settings > General > Your apps**, add a **Web app** and copy its `firebaseConfig` values into `FIREBASE_CONFIG` at the top of `game/Web/bubba-firebase.js`. They aren't secret.
2. Publish the rules: open **Firestore Database > Rules**, paste in all of `firebase/firestore.rules`, and click **Publish**. (Or, with the Firebase CLI: copy `firebase/.firebaserc.example` to `.firebaserc`, put in your project ID, and run `firebase deploy --only firestore:rules` in `firebase/`.)
3. Under **Authentication > Settings > Authorized domains**, add the domain the game is played on, such as `bubba.datasolutions365.com`.
4. Build the web game (**Bubba > Build Web Game**). Players now get saved points.

Phone builds (Android/iOS) can use the Firebase Unity SDK later: import `FirebaseAuth` and `FirebaseFirestore` and add `FIREBASE_ENABLED` under **Scripting Define Symbols**. That path still calls the Blaze-plan Cloud Functions, so it needs updating to the rules-only save first.

## Spending cap

Only needed if you move to the Blaze plan. A Google Cloud budget only emails you. It never stops charges. To turn billing
off automatically once spend reaches the budget:

1. In the Google Cloud console, go to **Billing > Budgets & alerts**. Edit your budget and, under **Manage notifications**, connect a new Pub/Sub topic named `billing-budget`.
2. In **IAM**, give the Cloud Functions service account the **Billing Account Administrator** role on your billing account.
3. Create `firebase/functions/.env` with `KILL_SWITCH_ENABLED=true` and redeploy.

When the cap trips, Cloud Functions stop working until you re-link billing in the console. Free (Spark) features keep working.

## Development

```sh
cd firebase/functions
npm test            # economy rules unit tests
npm run test:rules  # Firestore security rules tests (needs Java for the emulator)
npm run serve       # local emulators: Auth, Firestore, Functions
```

The C# scripts can be compile-checked without Unity: `dotnet build ci/UnityCompileCheck.csproj`.
Both checks run on every pull request.
