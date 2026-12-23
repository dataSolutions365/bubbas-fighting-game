# Online Play (two devices, private room codes) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Two people fight each other, each on their own device, by typing a private 4-letter room code. No strangers, no chat.

**Architecture:** Lockstep. Both devices run the whole fight themselves and only exchange button presses: each press is scheduled a few ticks ahead, and a tick is played only when both players' presses for it have arrived. Photon Fusion 2 (Shared mode) is used purely as a relay for small byte messages between the two browsers. A checksum of the fight state is compared every half second so a mismatch is noticed and reported instead of silently drifting.

**Tech Stack:** Unity 6000.6 WebGL, C#. Photon Fusion 2 SDK (laptop only, never committed: licence). Plain C# core in `game/Assets/Scripts/Online/` with xUnit tests in `ci/OnlineTests/` run by `dotnet test`.

**Spec:** this file's "Design" section (the owner's requirements came by chat; see project memory `online-play.md`).

## Design

Why lockstep and not "one device runs the fight, the other watches": the fight is ~32k lines of moves, supers, finishers and effects that draw themselves from the fight logic. Copying what they look like to a second screen would mean re-sending every effect. Running the same logic on both devices from the same button presses reuses all of it.

What must be true for both screens to agree:
1. Same build on both devices (checked in the hello message; mismatch = "refresh the page").
2. Same starting state: picks, arena, stats, specials, random seed, all in the Start message. Online fights use flat fighter-card stats (multiplier 1), so they're fair and need no profile sync.
3. Same time: online, every frame that plays is exactly one tick of `tickSeconds`; `GorillaClock.time` replaces `Time.time` in the fight scripts and counts ticks from a base both devices agree on (float rounding of `Time.time + x` differs between devices otherwise). Frames with no tick ("stalls": waiting for the other player, or the display is faster than the tick rate) freeze the fight with `Time.timeScale = 0`, and `UnityEngine.Random.state` is put back after a stalled frame.
4. Same roles: on both devices the room's creator is `player` (left) and the joiner is `rival` (right). The joiner's own screen says YOU on the right-hand fighter.
5. No wall-clock waits in fight code: `WaitForSecondsRealtime` and `Time.unscaled*` in the fight scripts go through `GorillaClock`.

Tick rate: 60 per second if both devices held ~60 fps in the lobby, else 30. Input delay: `ceil((pingMs/2 + 20) / tickMs) + 1` ticks, clamped 2..12, fixed for the fight.

The promise made to the owner: ONLINE is a separate button; playing the computer keeps working when Photon is down, full, or not in the build; nothing ships without his OK. So: no Fusion SDK or no App ID = the button isn't drawn, and every `GorillaClock` property returns the plain `Time` value when no online fight is running.

Privacy: no names, no chat. Rooms are invisible (`IsVisible = false`), 2 players max, joined only by code. The Photon App ID is not committed; the build reads it from `Resources/OnlineAppId.txt` (git-ignored, added on the laptop / by the private overlay).

## Global Constraints

- `game/Assets/Scripts/Online/Core/*.cs` uses only `System.*` (no `UnityEngine`), so the tests run under plain .NET.
- Everything must compile with `dotnet build ci/UnityCompileCheck.csproj` (no Fusion there): Fusion code sits behind `#if FUSION2`.
- Room code alphabet: `BCDFGHJKLMNPQRSTVWXZ` (no vowels: codes can't spell words), length 4.
- Protocol version constant `OnlineProtocol.Version = 1`; bump on any wire change.
- Offline behaviour must not change: `GorillaClock.time` returns `Time.time + offset` with `offset == 0` until the first online fight.

## Review Focus

1. The other player closes the tab mid-fight: the fight must stop within 5 s with "Your opponent left" and a way home, not freeze forever.
2. A message arrives twice, late, or for a tick already played: ignored, never applied twice.
3. A wrong or empty room code, or a full room: a clear message, back to the code box.
4. Two devices on different builds: "Refresh the page" on both, no fight starts.
5. The checksums differ: both devices show "Connection hiccup", the round restarts from the top with the round score kept (host's score wins).

Tests for 1, 2 and 5's detection live in Task 2/3; 3 and 4 in Task 3 (message handling) and Task 6 (screens).

---

### Task 1: Room codes

**Files:** Create `game/Assets/Scripts/Online/Core/RoomCode.cs`; Test `ci/OnlineTests/RoomCodeTests.cs`; Create `ci/OnlineTests/OnlineTests.csproj` (net8.0, xunit, compiles `../../game/Assets/Scripts/Online/Core/**/*.cs`).

**Interfaces — Produces:**
- `static string RoomCode.New(System.Random rng)`: 4 letters from the alphabet.
- `static bool RoomCode.TryClean(string typed, out string code)`: trims, upper-cases, drops spaces and dashes; false unless exactly 4 alphabet letters.
- `static string RoomCode.SessionName(string code, int protocol, string build)`: `"bfg-{protocol}-{build}-{code}"`.

- [ ] Tests: `New` gives 4 alphabet letters for 1000 seeds; `TryClean(" bc-df ")` -> `BCDF`; `TryClean("BCAF")`, `""`, `null`, `"BCDFG"` -> false.
- [ ] Implement, `dotnet test ci/OnlineTests`, commit.

### Task 2: Wire format

**Files:** Create `Online/Core/NetInput.cs`, `Online/Core/OnlineProtocol.cs`; Test `ci/OnlineTests/ProtocolTests.cs`.

**Interfaces — Produces:**
- `struct NetInput { sbyte move; uint buttons; sbyte special; }` with `Pack(): uint`, `static Unpack(uint)`, `static NetInput None` (special = -1). Button bit order = field order of `GorillaCommand` bools: swing, heavy, hammer, low, kick, flipKick, slam, lunge, taunt, signature, ultimate, super, grab, block, duck, backBlocks, pickUp (bits 0..16); move in bits 20..21 (0, 1 = +1, 2 = -1); special+1 in bits 22..23.
- `enum MsgType : byte { Hello = 1, Pick = 2, Start = 3, Input = 4, Hash = 5, Ping = 6, Pong = 7, Rematch = 8, Leave = 9, Resync = 10 }`
- `OnlineProtocol.Write*(…): byte[]` / `TryRead*(byte[] data, out …): bool` for each message; every `TryRead` returns false on short, long or wrong-type data.
  - Hello: protocol (ushort), build (string <= 32), fps (byte).
  - Pick: fighter id (string <= 32), special ids (2 strings <= 48), ready (bool).
  - Start: seed (int), tickMicros (int), delayTicks (byte), arena (byte), hostFighter, guestFighter, 4 special ids, clockBase (int seconds).
  - Input: firstTick (int), count (byte, 1..8), packed inputs (uint each): the last few ticks every time, so one lost or late message doesn't stall.
  - Hash: tick (int), hash (uint). Ping/Pong: id (int). Rematch, Leave: empty. Resync: round (byte), hostWins (byte), guestWins (byte).

- [ ] Tests: round-trip every message; every 17-bit button pattern edge (0, all ones, each single bit) with move -1/0/1 and special -1/0/1 survives Pack/Unpack; truncated and over-long buffers and a wrong type byte return false; strings over the limit are refused by `Write*` (ArgumentException).
- [ ] Implement, test, commit.

### Task 3: Lockstep session

**Files:** Create `Online/Core/LockstepSession.cs`; Test `ci/OnlineTests/LockstepTests.cs`.

**Interfaces — Produces:**
```csharp
public sealed class LockstepSession {
    public LockstepSession(bool isHost, int delayTicks, Action<byte[]> send);
    public int Tick { get; }                 // last tick played, -1 before the first
    public bool CanAdvance { get; }          // both inputs for Tick+1 are here
    public void QueueLocal(NetInput input);  // once after each played tick: schedules for tick Tick+delay, sends it with up to 7 earlier ones
    public void Advance(out NetInput host, out NetInput guest); // plays Tick+1; throws if !CanAdvance
    public void Receive(byte[] message, double now); // Input and Hash messages; anything else ignored
    public void ReportHash(uint hash);       // our state after the tick just played; sent every 30th tick
    public bool Desynced { get; }            // a peer hash for a tick differed from ours
    public int DesyncTick { get; }
    public void Start(double now); public double SecondsSincePeer(double now); // stall watchdog
    public static int DelayFor(int pingMs, int tickMicros);
}
```
The first `delayTicks` ticks play `NetInput.None` for both sides.

- [ ] Tests (two sessions wired to each other through queues the test controls): with instant delivery both advance every step and get identical (host, guest) pairs; with messages held back the waiting side has `CanAdvance == false` and resumes when they're released; a dropped Input message is covered by the next one's history; duplicated and reordered messages change nothing; a tick is never returned twice; matching hashes leave `Desynced` false, a differing hash sets it with the right tick on both sides; hashes that arrive before we reach that tick are compared when we get there; `Advance` without inputs throws.
- [ ] Implement, test, commit.

### Task 4: GorillaClock and the mechanical swap

**Files:** Create `game/Assets/Scripts/Gorilla/GorillaClock.cs`, `tools/online/clockify.sh`, `ci/check-clock.sh`; Modify every file under `game/Assets/Scripts/Gorilla/` that uses `Time.time`, plus the `unscaled*`, `WaitForSecondsRealtime` and `Time.timeScale =` uses in `GorillaArenaRounds.cs`, `GorillaArenaSuper.cs`, `GorillaArenaFeel.cs`, `GorillaArenaFinishThem.cs`, `GorillaImpact.cs`, `GorillaHitFeel.cs`; `.github/workflows/ci.yml` runs `ci/check-clock.sh`.

**Interfaces — Produces (`Bubba.Gorilla.GorillaClock`, static):**
- `float time`, `float unscaledTime`, `float unscaledDeltaTime`, `float timeScale { get; set; }`, `IEnumerator WaitReal(float seconds)` (use as `yield return GorillaClock.WaitReal(x)`).
- `bool Online`, `bool Frozen`, `void BeginOnline(int baseSeconds, float tickSeconds)`, `void EndOnline()`, `void StepOnline(bool playTick)` (called once per frame by the online driver before anything else).
- Offline every member is the plain `Time` value (`time` = `Time.time + offset`). After `EndOnline` the offset keeps `time` from going backwards.

- [ ] `clockify.sh`: sed over `game/Assets/Scripts/Gorilla/*.cs` except `GorillaClock.cs`: `Time.time` -> `GorillaClock.time`. Idempotent. `check-clock.sh` fails if a raw `Time.time` is left there.
- [ ] Hand-edit the unscaled / realtime / timeScale uses listed above.
- [ ] `dotnet build ci/UnityCompileCheck.csproj` passes; commit.

### Task 5: Transport

**Files:** Create `game/Assets/Scripts/Online/IOnlineTransport.cs`, `Online/LoopbackTransport.cs` (two in-process ends with a settable delay, for editor checks), `Online/FusionTransport.cs` (`#if FUSION2`, whole file).

**Interfaces — Produces:**
```csharp
public interface IOnlineTransport {
    bool Available { get; }                   // SDK present and an App ID found
    void Host(string sessionName); void Join(string sessionName); void Leave();
    void Send(byte[] message);                // to the other player, reliable, in order
    void Poll();                              // once per frame
    event Action PeerJoined; event Action PeerLeft; event Action<byte[]> Received; event Action<string> Failed; // Failed: "full", "notfound", "offline"
    bool Connected { get; } bool HasPeer { get; }
}
public static class OnlineTransports { public static IOnlineTransport Create(); } // Fusion when FUSION2 + App ID, else null
```
Fusion: `NetworkRunner.StartGame` with `GameMode.Shared`, `SessionName`, `PlayerCount = 2`, `IsVisible = false`; host passes create-only, joiner join-only semantics by checking `SessionInfo`/start result; messages via `SendReliableDataToPlayer` + `OnReliableDataReceived`. The exact calls are confirmed against the installed SDK on the laptop.

- [ ] Loopback + interface compile in CI; Fusion file compiles in Unity on the laptop; commit.

### Task 6: The online fight in the arena

**Files:** Create `game/Assets/Scripts/Gorilla/GorillaArenaOnline.cs` (partial `GorillaArena`), `GorillaArenaOnlineScreens.cs` (lobby GUI); Modify `GorillaArena.cs` (Update: online gate + where the two commands come from), `GorillaArenaHome.cs` (PLAY ONLINE row, drawn only when `OnlineTransports.Create() != null`), `GorillaArenaFinishThem.cs`, `GorillaArena.cs:CheckPickup`, `GorillaStage.Tick` (the right-hand fighter is a person online: their own presses, their own LIGHTS OUT), `GorillaArenaCards.cs` (flat stats online), `GorillaArenaRounds.cs` (no pause online: QUIT leaves the room).

- [ ] Lobby flow: PLAY ONLINE -> CREATE (shows the code) / JOIN (type the code) -> both pick a fighter and press READY -> creator picks the arena and presses FIGHT -> Start message -> versus screen -> fight -> REMATCH or HOME.
- [ ] `StateHash()`: FNV-1a over both fighters' position (as raw float bits), health, meter, current move name, and the round score.
- [ ] Editor check `GorillaArenaOnlineCheck.cs`: two recorded-input runs of the same fight through `LoopbackTransport` give identical hash lists (run on the laptop with `-executeMethod`).
- [ ] Compile in CI; two-browser test on the laptop; clip for the owner.

---

## Status (2026-12-23, written in the cloud, nothing run in Unity yet)

Done and compiling (`dotnet build ci/UnityCompileCheck.csproj`, `dotnet test ci/OnlineTests`, `ci/check-clock.sh`): Tasks 1 to 4, the transport interface and loopback from Task 5, and Task 6's code: `GorillaArenaOnline.cs`, `GorillaArenaOnlineScreens.cs`, the hooks in the arena, and the editor check `GorillaArenaOnlineCheck.cs`.

Changes from the plan above:
- Hello carries the device's clock, Pick carries its frame rate (the host needs both to choose the tick rate and the shared clock's start).
- A fight starts over two frames: the first stops the clock, the second (in which no time passes on either device) builds the arena and fighters.
- When the checksums differ the fight ends and both go back to the room's picking screen (no mid-match resync yet; `Resync` is unused).
- Both players can do LIGHTS OUT (`FinishThemSide`).

Next, on the build machine:
1. Run the determinism check twice with different `-onlineStalls` and diff `ticks.txt`. Fix whatever differs first (likely suspects: coroutines that count frames with `yield return null`, anything reading `Time.deltaTime` on a frozen frame, state left over from earlier fights).
2. Import the Fusion 2 SDK, write `Online/FusionTransport.cs` (`#if FUSION2`) against it, add `Resources/OnlineAppId.txt`.
3. Two browsers on one machine, then two devices.
4. The private build's overlay is applied to fight scripts: run `tools/online/clockify.sh` after applying it, and its patch anchors that mention `Time.time` need the same swap.
