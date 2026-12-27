using System.Collections.Generic;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// The Ice Queen, redone as a calm ice sorceress (the sample for the move redo):
    ///   J J J  Frost Palms        U  Ice Dagger         K K K  Scepter Strikes (an ice scepter forms in her hand)
    ///   F+K    Frozen Floor       I  Icicle Drop        L      Glide Strike    grab  Frostbite Throw
    ///   Q  Frost Spear (FrostBolt)   G  Polar Bear (SnowmanSlam: a bear summoned out of a snowstorm)   V  Winter's Throne (super)
    /// Her moves are set in GorillaArena.QueenMoves; this file adds the props and the specials.
    public partial class GorillaFighter
    {
        private bool IsQueen => fighterId == "icequeen";
        private GorillaIceProp queenProp;

        // ----- basic moves: what appears when a move starts -----

        /// A move of hers has just started (called from AfterBegin).
        private void QueenBegan(GorillaMove m)
        {
            if (!IsQueen || m == null || sigActive) return;
            float life = moveDuration + 0.15f;
            if (m == moves.kick1 || m == moves.kick2 || m == moves.kick3)
            {
                // One scepter for the whole string: it stays while she keeps swinging.
                if (queenProp != null && queenProp.gameObject.name == "Ice scepter") queenProp.life = GorillaClock.time - queenProp.born + life;
                else { DropQueenProp(); queenProp = GorillaIceProps.Scepter(Bone("RightHand"), scale, life); }
            }
            else if (m == moves.power)
            {
                DropQueenProp();
                queenProp = GorillaIceProps.Dagger(Bone("RightHand"), scale, life);
            }
            else if ((m == moves.flipKick || m == moves.slam) && opponent != null)
            {
                // Icicle Drop: it lands on them on the move's hit frame.
                float fall = Mathf.Max(0.15f, m.hitAt * moveDuration);
                GorillaIceProps.Icicle(opponent.transform.position, Mathf.Max(1f, opponent.scale * 0.8f), fall);
                Said?.Invoke(this, "ICICLE DROP!");
            }
            else if (m == moves.sweep)
            {
                // Frozen Floor: a slick of ice shoots out along the floor toward them.
                Vector3 dir = opponent != null ? ToOpponent : Forward;
                GorillaIceProps.Slick(transform.position + dir * Radius, dir, Mathf.Clamp(Distance + 0.6f, 1.5f, 4f), Mathf.Max(1f, scale));
            }
        }

        private void DropQueenProp()
        {
            if (queenProp != null) queenProp.EndIn(0.2f);
            queenProp = null;
        }

        /// Every frame of a move: she glides on a sheet of ice (Glide Strike, and her run).
        private void QueenTick()
        {
            if (!IsQueen || Current == null) return;
            if ((Current == moves.lunge || Current.clip == moves.runClip) && GorillaClock.frame % 4 == 0)
                GorillaSuperFx.Patch(transform.position, new Color(0.8f, 0.94f, 1f, 0.55f), 0.5f * Mathf.Max(1f, scale), 0.9f);
        }

        /// The heavy moment on the last hit of a string: a breath of slow motion, a burst of frost.
        private void QueenStrikeFrame(GorillaMove m)
        {
            if (!m.bigHit || opponent == null) return;
            SuperSlowMo?.Invoke(0.35f, 0.3f);
            Vector3 at = ChestOf(opponent);
            GorillaIce.Shatter(at, 0.9f * Mathf.Max(1f, opponent.scale), 10);
            GorillaIce.Mist(at, 0.8f * Mathf.Max(1f, opponent.scale), 3);
        }

        /// Frostbite Throw: while she holds them, frost climbs up their arm.
        private void QueenFrostbite(GorillaFighter v, float t)
        {
            if (!IsQueen || v == null || GorillaClock.frame % 3 != 0) return;
            var hand = v.Bone("LeftHand") ?? v.Bone("RightHand");
            var arm = v.Bone("LeftArm") ?? v.Bone("RightArm");
            if (hand == null || arm == null) return;
            float k = Mathf.Clamp01(t / 0.6f);
            GorillaSuperFx.Puff(Vector3.Lerp(hand.position, arm.position, k), new Color(0.85f, 0.95f, 1f, 0.6f), 0.25f * v.scale, 0.5f);
            if (t < 0.05f) Said?.Invoke(this, "FROSTBITE!");
        }

        // ----- Q: Frost Spear -----

        private void StartFrostSpear()
        {
            Begin(new GorillaMove(Clip("PowerPunch", "SpellCast", "Cross"), 0.8f));
            DropQueenProp();
            queenProp = GorillaIceProps.Spear(Bone("RightHand"), scale, moveDuration);
        }

        // ----- G: Polar Bear (the snowman, if the model is missing) -----

        private const float SnowStorm = 0.8f, SnowBuild = 0.8f, SnowRaise = 0.6f, SnowSlam = 0.25f, SnowEnd = 3.1f;
        private GorillaIceProps.SnowmanParts snowman; // only if the bear's model is missing
        private GorillaPolarBear bear;
        private int bearHits;
        private Vector3 snowAt;

        private void StartSnowman()
        {
            Begin(new GorillaMove(Clip("SpellCast2", "SpellCast", "Taunt"), 0.7f) { passThrough = true, airFrom = -1f, airTo = 2f });
            moveDuration = 30f; // ends when the snowman's done
            Said?.Invoke(this, "SNOWSTORM!");
            // As her SUPER! (a full meter) it can't be blocked or dodged: they stand frozen in the storm until she
            // blasts them off to bear country.
            bearSuper = superMove == Signature.SnowmanSlam && spentBars >= MaxBars;
            if (bearSuper && opponent != null) opponent.CaughtBySuper(SnowStorm + 0.15f);
            if (IsQueen) GorillaBearCountry.Prepare(); // the Ice Lake for the trip, built now rather than at the cut
        }

        private void RunSnowman()
        {
            float t = moveElapsed;
            TurnToward(ToOpponent);
            float s = Mathf.Max(1f, scale);
            // The storm swirls from her out over them, and slows them right down so they can't get away.
            if (t < SnowStorm + SnowBuild + SnowRaise)
            {
                Vector3 mid = Vector3.Lerp(transform.position, opponent.transform.position, 0.5f);
                GorillaIceProps.Snowstorm(mid, Mathf.Max(1.5f, Distance * 0.7f), s);
                if (!opponent.IsKO) opponent.slowUntil = Mathf.Max(opponent.slowUntil, GorillaClock.time + 0.6f);
            }
            if (wildPhase == 0 && t >= SnowStorm)
            {
                // A polar bear bursts up out of the snow right behind them, nine feet tall, facing her.
                wildPhase = 1;
                Vector3 away = opponent.transform.position - transform.position; away.y = 0f;
                away = away.sqrMagnitude > 1e-4f ? away.normalized : Forward;
                if (flat) away = Vector3.right * Mathf.Sign(away.x == 0f ? 1f : away.x);
                snowAt = opponent.transform.position + away * (opponent.Radius + 1.5f * s); // far enough back that it hits them, not through them
                // and a little toward the camera, so the fish swings out in front of them where it can be seen
                if (Camera.main != null)
                {
                    Vector3 toCam = Vector3.ProjectOnPlane(Camera.main.transform.position - snowAt, Vector3.up);
                    toCam = Vector3.ProjectOnPlane(toCam, away);
                    if (toCam.sqrMagnitude > 1e-4f) snowAt += toCam.normalized * 0.6f * s;
                }
                snowAt = ClampToArena(snowAt);
                float bh = Mathf.Max(GorillaPolarBear.Feet9 * s, opponent.height * 1.3f);
                bearHits = 0; bearSaid = 0;
                // Open (not blocking, on their feet): she blasts them clean out of the arena, off to bear country,
                // where the bear is waiting. Blocked, the bear just comes up out of the snow here.
                bool open = bearSuper ? !opponent.IsKO : !opponent.IsBlocking && !opponent.IsKO && !opponent.IsDown && !OpponentHigh && !opponent.Helpless && opponent.heldBy == null;
                tripFace = -away; tripHeight = bh; bearBorn = SnowStorm;
                if (open && Resources.Load<GameObject>("PolarBear/PolarBear") != null)
                {
                    trip = Trip.Launch;
                    tripFrom = opponent.transform.position; tripFrom.y = 0f;
                    bearBorn = SnowStorm + TripMapAt + 0.35f;
                    GorillaSuperFx.Ring(tripFrom + Vector3.up * 0.05f, new Color(0.85f, 0.95f, 1f), 2.4f * s, 0.5f);
                    GorillaIce.Shatter(ChestOf(opponent), 0.9f * s, 12);
                    GorillaIce.Mist(tripFrom + Vector3.up * 0.4f, 1.4f * s, 6);
                    float dealt = opponent.TakeHit(2f * Strength * power, false, 0.1f, transform.position, special: true, force: 0f);
                    GainForHit(opponent, dealt, 0.3f);
                    // Held only after the hit (taking a hit would let go of them again and leave them standing here).
                    opponent.GetHeld(this, true);
                    Said?.Invoke(this, "TO BEAR COUNTRY!");
                }
                else bear = GorillaPolarBear.Make(snowAt, -away, bh);
                if (bear == null && trip == Trip.None)
                {
                    float h = Mathf.Max(height * 2f, opponent.height * 1.35f);
                    snowman = GorillaIceProps.Snowman(snowAt, -away, h, SnowBuild, SnowEnd - SnowStorm + 0.6f);
                }
                if (trip == Trip.None)
                {
                    GorillaSuperFx.Ring(snowAt + Vector3.up * 0.05f, new Color(0.95f, 0.97f, 1f), 1.6f * s, 0.6f);
                    Said?.Invoke(this, bear != null ? "POLAR BEAR!" : "SNOWMAN!");
                }
            }
            if (trip != Trip.None && RunTrip(t - SnowStorm, s)) return; // flying home (or just landed and done)
            if (trip != Trip.None && bear == null && t - SnowStorm < TripMapAt + 0.35f) return; // still flying there
            if (bear != null) { RunBear(t - bearBorn, s); return; }
            if (snowman != null && snowman.root != null)
            {
                float r = Mathf.Clamp01((t - SnowStorm - SnowBuild) / SnowRaise);
                float d = Mathf.Clamp01((t - SnowStorm - SnowBuild - SnowRaise) / SnowSlam);
                // Both arms swing up over his head, then come crashing down in front of him.
                float a = d > 0f ? Mathf.Lerp(-165f, -55f, d * d) : Mathf.Lerp(0f, -165f, Mathf.SmoothStep(0f, 1f, r));
                snowman.leftArm.localRotation = snowman.rightArm.localRotation = Quaternion.Euler(a, 0f, 0f);
            }
            if (wildPhase == 1 && t >= SnowStorm + SnowBuild + SnowRaise + SnowSlam)
            {
                wildPhase = 2;
                GorillaSuperFx.Ring(snowAt + Vector3.up * 0.05f, new Color(0.95f, 0.97f, 1f), 2f * s, 0.5f);
                GorillaIce.Mist(snowAt + Vector3.up * 0.3f, 1.2f * s, 6);
                Vector3 d = opponent.transform.position - snowAt; d.y = 0f;
                bool reach = d.magnitude <= opponent.Radius + 1.6f * s;
                if (reach && !opponent.IsKO && !opponent.IsDown && !OpponentHigh)
                {
                    sigHit = true;
                    // Blockable: a block takes the weight off it, no knockdown.
                    bool blocking = opponent.IsBlocking;
                    float dealt = opponent.TakeHit((blocking ? 3f : 14f) * Strength * power, !blocking, 0.3f, snowAt, special: true, force: 14f);
                    GainForHit(opponent, dealt, 0.5f);
                    Hitstop(0.12f); opponent.Hitstop(0.12f);
                    SuperSlowMo?.Invoke(0.35f, 0.3f);
                    WildHit?.Invoke(ChestOf(opponent), 1);
                }
            }
            if (wildPhase == 2 && t >= SnowEnd)
            {
                if (snowman != null) GorillaIceProps.Crumble(snowman);
                snowman = null;
                if (!sigHit) { Missed(); return; }
                EndWild();
            }
        }

        /// The bear's part (bt: seconds since it was made): it roars, pulls out a frozen trout, slaps them left,
        /// right, left (each knocks them a little to the side, so they stay in reach), then swats them away.
        private void RunBear(float bt, float s)
        {
            // She glides back out of the way while it works, so the home run has room to land short of her.
            if (bt > GorillaPolarBear.Rise && bt < GorillaPolarBear.HitAt(GorillaPolarBear.Hits - 1) && Distance < 5.2f * s)
            {
                Vector3 back = transform.position - opponent.transform.position; back.y = 0f;
                if (back.sqrMagnitude > 1e-4f) transform.position = ClampToArena(transform.position + back.normalized * 2.2f * s * Dt);
                if (GorillaClock.frame % 4 == 0 && trip == Trip.None) GorillaSuperFx.Patch(transform.position, new Color(0.8f, 0.94f, 1f, 0.55f), 0.5f * s, 0.9f);
            }
            BearCamera(bt);
            if (bt < GorillaPolarBear.HitAt(0) && !opponent.IsKO) opponent.slowUntil = Mathf.Max(opponent.slowUntil, GorillaClock.time + 0.4f);
            if (bt < GorillaPolarBear.WindupAt) GorillaIceProps.Snowstorm(opponent.transform.position, 1.6f * s, s);
            if (bearSaid == 0 && bt >= GorillaPolarBear.Rise) { bearSaid = 1; Said?.Invoke(this, "ROAR!"); }
            if (bearSaid == 1 && bt >= GorillaPolarBear.Rise + GorillaPolarBear.Roar + GorillaPolarBear.DigPull) { bearSaid = 2; Said?.Invoke(this, "FROZEN TROUT!"); }
            if (bearHits < GorillaPolarBear.Hits && bt >= GorillaPolarBear.HitAt(bearHits))
            {
                int i = bearHits++;
                bool last = i == GorillaPolarBear.Hits - 1;
                Vector3 d = opponent.transform.position - snowAt; d.y = 0f;
                bool reach = d.magnitude <= opponent.Radius + 2.4f * s;
                GorillaIce.Shatter(bear.FishAt, (last ? 0.7f : 0.35f) * s, last ? 10 : 4);
                if (reach && !opponent.IsKO && !opponent.IsDown && !OpponentHigh)
                {
                    sigHit = true;
                    bool blocking = opponent.IsBlocking;
                    Vector3 toQueen = transform.position - snowAt; toQueen.y = 0f;
                    toQueen = toQueen.sqrMagnitude > 1e-4f ? toQueen.normalized : Forward;
                    Vector3 side = Vector3.Cross(Vector3.up, toQueen) * (i % 2 == 0 ? 1f : -1f);
                    // Each slap comes from one side; the swat sends them flying toward her side of the arena.
                    Vector3 from = last ? opponent.transform.position - Vector3.Cross(toQueen, Vector3.up) : opponent.transform.position + side;
                    float dmg = last ? (blocking ? 2f : 9f) : (blocking ? 1f : 3f);
                    // Out of bear country the home run sends them clean out of the park: part of it now, the rest when they come down.
                    bool parkOut = last && !blocking && trip == Trip.There;
                    if (parkOut) dmg = 4f;
                    float dealt = opponent.TakeHit(dmg * Strength * power, last && !blocking && !parkOut, 0.2f, from, toHead: !last, special: true, force: parkOut ? 0f : last ? 16f : 1.5f);
                    GainForHit(opponent, dealt, 0.4f);
                    // A home run: the swing sweeps from the bear's right to its left, so they fly off that way, across
                    // the arena past her (straight at her, they landed in her gown).
                    Vector3 bearLeft = Vector3.Cross(toQueen, Vector3.up);
                    // (Off to the side where there's room; never far enough along toward her to land on her.)
                    if (parkOut)
                    {
                        Vector3 away = opponent.transform.position - bear.At; away.y = 0f;
                        flyDir = (bearLeft * 0.6f + (away.sqrMagnitude > 1e-4f ? away.normalized : -toQueen) * 0.8f).normalized;
                        flyFrom = opponent.transform.position; flyFrom.y = 0f;
                        flyAt = -1f; flySparkle = false;
                        opponent.GetHeld(this, true); // (after the hit: a hit lets go)
                        trip = Trip.Fly;
                    }
                    else if (last && !blocking) opponent.Knockback((bearLeft * 0.85f + toQueen * 0.35f).normalized, Mathf.Clamp((Distance - 1.5f * s) * 3f, 4f, 12f));
                    Hitstop(last ? (parkOut ? 0.1f : 0.16f) : 0.07f); opponent.Hitstop(last ? (parkOut ? 0.1f : 0.16f) : 0.07f);
                    if (last)
                    {
                        // Lands with weight: a freeze on the contact, a crack of light and shake. Out of the park they go
                        // straight off it (a long freeze in slow motion left them standing there for a second).
                        if (!parkOut) { Hitstop(0.22f); opponent.Hitstop(0.22f); }
                        SuperImpact?.Invoke(this, ChestOf(opponent), 1.3f, new Color(0.85f, 0.95f, 1f));
                        if (!parkOut) SuperSlowMo?.Invoke(0.25f, 0.55f);
                        Said?.Invoke(this, "HOME RUN!");
                    }
                    else Said?.Invoke(this, "SLAP!");
                    WildHit?.Invoke(ChestOf(opponent), 1);
                }
            }
            if (bt >= GorillaPolarBear.Life)
            {
                bear = null; bearSaid = 0; bearCamSide = Vector3.zero; MovieDir = Vector3.zero;
                EndTrip();
                wildPhase = 2;
                if (!sigHit) { Missed(); return; }
                EndWild();
            }
        }
        private int bearSaid;
        private bool bearSuper; // the Polar Bear as her SUPER!: unblockable, always lands

        // ----- G: Chandelier Drop -----
        // She points up; a chandelier of icicles drops from high above onto where they stand. Step away or block it.

        private const float ChandPoint = 0.45f, ChandFall = 0.75f, ChandEnd = 1.9f;
        private Vector3 chandAt;

        private void StartChandelier()
        {
            Begin(new GorillaMove(Clip("Cross", "Jab", "SpellCast"), 0.6f) { passThrough = true, airFrom = -1f, airTo = 2f });
            moveDuration = 30f; // ends when the chandelier has landed
            Said?.Invoke(this, "CHANDELIER!");
        }

        private void RunChandelier()
        {
            float t = moveElapsed;
            float s = Mathf.Max(1f, opponent.scale);
            TurnToward(ToOpponent);
            if (wildPhase == 0 && t >= ChandPoint)
            {
                wildPhase = 1;
                chandAt = ClampToArena(opponent.transform.position);
                // A frost mark on the floor shows where it will come down (time to get out of the way).
                GorillaSuperFx.Patch(chandAt, new Color(0.85f, 0.95f, 1f, 0.55f), 1.1f * s, ChandFall + 0.4f);
                GorillaIceProps.Chandelier(chandAt, s, ChandFall);
            }
            if (wildPhase == 1 && t >= ChandPoint + ChandFall)
            {
                wildPhase = 2;
                Vector3 d = opponent.transform.position - chandAt; d.y = 0f;
                if (d.magnitude <= opponent.Radius + 1.1f * s && !opponent.IsKO && !OpponentHigh)
                {
                    sigHit = true;
                    // Blockable: a block takes most of it, no knockdown.
                    bool blocking = opponent.IsBlocking;
                    float dealt = opponent.TakeHit((blocking ? 3f : 13f) * Strength * power, !blocking, 0.3f, chandAt + Vector3.up * 2f, special: true, force: 10f);
                    GainForHit(opponent, dealt, 0.5f);
                    Hitstop(0.1f); opponent.Hitstop(0.1f);
                    SuperImpact?.Invoke(this, chandAt, 1.2f, Ice);
                    WildHit?.Invoke(ChestOf(opponent), 1);
                }
            }
            if (wildPhase == 2 && t >= ChandEnd)
            {
                if (!sigHit) { Missed(); return; }
                EndWild();
            }
        }
        private Vector3 bearCamSide;
        private bool BearShot => (bear != null || trip != Trip.None) && sigActive && activeSig == Signature.SnowmanSlam;

        // ----- The trip to bear country -----
        // She blasts them up out of the arena; a quick map shows them streaking north; they come down out of the sky into
        // the snow at the bear's feet. After the home run they're back in the arena, landing where it sent them.
        private enum Trip { None, Launch, Map, Fall, There, Fly, MapHome, Back, Landed }
        private Trip trip;
        public const float TripCrouch = 0.25f, TripUp = 0.85f, TripMapAt = 0.85f, TripMapFor = 1.0f, TripLandAt = 2.45f;
        private Vector3 tripFrom, tripFace;
        private float tripHeight, bearBorn;
        // The home run: up and away out of bear country, then down out of the sky back in the arena.
        public const float FlyFor = 0.9f, BackFor = 0.8f, LandedFor = 0.7f;
        private Vector3 flyDir, flyFrom, landAt;
        private float flyAt;
        private bool flySparkle;
        private readonly List<Renderer> tripHidden = new List<Renderer>();
        /// True while the fight has cut away to bear country (the arena hides and the snowfield shows).
        public bool CutAway => BearShot && (trip == Trip.Map || trip == Trip.Fall || trip == Trip.There || trip == Trip.Fly || trip == Trip.MapHome);
        public Vector3 CutAwayAt => tripFrom;
        /// 0..1 through the map, or -1 when it isn't showing.
        public float TripMap { get; private set; } = -1f;
        /// The map is showing the flight home (Alaska back to the arena).
        public bool TripMapHome { get; private set; }

        /// True while the home run has them (the bear's part is over), so the caller does nothing else this frame.
        private bool RunTrip(float tt, float s)
        {
            var v = opponent;
            float sky = 14f * s;
#if UNITY_EDITOR
            if (GorillaClock.frame % 6 == 0) Debug.Log($"Bear trip {trip} t={tt:0.00} y={(v.body != null ? v.body.localPosition.y : -1f):0.0} held={v.heldBy == this}");
#endif
            if (trip == Trip.Launch)
            {
                // Low and wide from the side, both of them in it: ice bursts up under them, then they rocket up and
                // the camera tilts after them into the sky.
                if (bearCamSide == Vector3.zero) bearCamSide = CamSide(tripFace, tripFrom);
                MovieShotId = 1;
                float up = Mathf.Clamp01((tt - TripCrouch) / (TripUp - TripCrouch));
                // (A still shot looking up: they rise up through it and out of the top, rather than the camera chasing them.)
                MovieDir = (-bearCamSide * 0.9f - tripFace * 0.3f + Vector3.up * 0.45f).normalized;
                SuperFocus = tripFrom + Vector3.up * (2.6f * s + 2.2f * s * Mathf.SmoothStep(0f, 1f, up));
                SuperDistance = 8.5f;
                if (tt < TripCrouch)
                {
                    if (GorillaClock.frame % 2 == 0) GorillaIce.Spikes(tripFrom + Flat(Random.insideUnitSphere) * 0.8f * s, 0.5f * s, 0.6f);
                }
                else
                {
                    // Straight up and out of the shot, spinning, a trail of ice behind them.
                    v.transform.position = tripFrom; HeldHeight(v, sky * Mathf.Pow(up, 1.6f));
                    if (v.body != null) v.body.Rotate(0f, 900f * Dt, 0f, Space.World);
                    if (GorillaClock.frame % 3 == 0 && v.body != null) GorillaIce.Shatter(v.body.position, 0.4f * s, 3);
                }
                if (tt >= TripMapAt) { trip = Trip.Map; HideQueen(true); }
            }
            if (trip == Trip.Map)
            {
                TripMap = Mathf.Clamp01((tt - TripMapAt) / TripMapFor);
                v.transform.position = tripFrom; HeldHeight(v, sky);
                if (bear == null && tt >= TripMapAt + 0.35f) bear = GorillaPolarBear.Make(snowAt, tripFace, tripHeight);
                if (tt >= TripMapAt + TripMapFor) { trip = Trip.Fall; TripMap = -1f; }
            }
            if (trip == Trip.Fall)
            {
                // Down out of the sky into the snow, just in front of the bear.
                float k = Mathf.Clamp01((tt - TripMapAt - TripMapFor) / (TripLandAt - TripMapAt - TripMapFor));
                v.transform.position = tripFrom; HeldHeight(v, sky * (1f - Mathf.Pow(k, 1.4f)));
                if (v.body != null)
                {
                    var f = -tripFace; f.y = 0f;
                    v.body.rotation = Quaternion.Slerp(v.body.rotation, Quaternion.LookRotation(f.sqrMagnitude > 0.01f ? -f : Vector3.forward), 8f * Dt);
                }
                if (tt >= TripLandAt)
                {
                    trip = Trip.There;
                    v.transform.position = tripFrom;
                    v.LetGo();
                    GorillaSuperFx.Ring(tripFrom + Vector3.up * 0.05f, Color.white, 2.2f * s, 0.5f);
                    GorillaIce.Mist(tripFrom + Vector3.up * 0.3f, 1.6f * s, 8);
                    GorillaIce.Shatter(tripFrom + Vector3.up * 0.2f, 0.8f * s, 10);
                    Hitstop(0.1f); v.Hitstop(0.1f);
                    WildImpact(tripFrom);
                }
            }
            if (trip == Trip.Fly || trip == Trip.MapHome || trip == Trip.Back || trip == Trip.Landed)
            {
                if (flyAt < 0f) flyAt = tt;
                float ft = tt - flyAt;
                if (trip == Trip.Fly)
                {
                    // Out of the park: a still shot from behind the bear as they sail up and away into the sky, shrinking to a twinkle.
                    float k = Mathf.Clamp01(ft / FlyFor);
                    // Like the way out: they leave the ground in shot and rocket up out of the top of it.
                    v.transform.position = flyFrom + flyDir * 10f * s * Mathf.Pow(k, 1.6f);
                    HeldHeight(v, sky * 1.5f * Mathf.Pow(k, 1.6f));
                    if (v.body != null) v.body.Rotate(flyDir.z * 700f * Dt, 900f * Dt, -flyDir.x * 700f * Dt, Space.World);
                    if (GorillaClock.frame % 2 == 0 && v.body != null) GorillaIce.Shatter(v.body.position, 0.35f * s, 2);
                    if (!flySparkle && k > 0.8f && v.body != null) { flySparkle = true; GorillaIce.Shatter(v.body.position, 1.6f * s, 14); }
                    MovieShotId = 9;
                    if (bearCamSide == Vector3.zero) bearCamSide = CamSide(tripFace, flyFrom);
                    // The same still, low shot looking up as the launch, so the trip home starts like the trip out.
                    // (Tilted up less than the launch: the Ice Lake backdrop's top edge shows if it looks up any further.)
                    MovieDir = (-bearCamSide * 0.9f + flyDir * 0.3f + Vector3.up * 0.15f).normalized;
                    SuperFocus = flyFrom + Vector3.up * (2.2f * s + 1.2f * s * Mathf.SmoothStep(0f, 1f, k));
                    SuperDistance = 8.5f;
                    if (ft >= FlyFor) { trip = Trip.MapHome; flyAt = tt; TripMapHome = true; TripMap = 0f; }
                    return true;
                }
                if (trip == Trip.MapHome)
                {
                    // The same map as on the way out, the streak running back from Alaska to the arena.
                    TripMap = Mathf.Clamp01(ft / TripMapFor);
                    HeldHeight(v, sky * 1.5f);
                    if (ft >= TripMapFor)
                    {
                        // Back in the arena: they come down out of the sky well clear of her, like they went up.
                        trip = Trip.Back; flyAt = tt; TripMap = -1f; TripMapHome = false;
                        HideQueen(false);
                        if (bear != null) bear.Vanish();
                        Vector3 off = tripFrom - transform.position; off.y = 0f;
                        landAt = ClampToArena(tripFrom + (off.sqrMagnitude > 1e-4f ? off.normalized : -tripFace) * 1.5f * s);
                        landAt.y = 0f;
                        HeldHeight(v, sky * 1.5f);
                    }
                    return true;
                }
                if (trip == Trip.Back)
                {
                    float k = Mathf.Clamp01(ft / BackFor);
                    v.transform.position = landAt; HeldHeight(v, sky * 1.5f * (1f - k * k));
                    if (v.body != null) v.body.Rotate(0f, 0f, 500f * Dt, Space.Self);
                    if (GorillaClock.frame % 3 == 0 && v.body != null) GorillaIce.Shatter(v.body.position, 0.3f * s, 2);
                    MovieShotId = 10;
                    if (bearCamSide == Vector3.zero) bearCamSide = CamSide(tripFace, landAt);
                    MovieDir = (-bearCamSide + Vector3.up * 0.25f).normalized; // low, looking up at the sky they drop out of
                    SuperFocus = landAt + Vector3.up * (1.2f * s + 3.5f * s * (1f - k));
                    SuperDistance = 8f;
                    if (ft >= BackFor)
                    {
                        trip = Trip.Landed; flyAt = tt;
                        v.transform.position = landAt;
                        v.LetGo();
                        GorillaSuperFx.Ring(landAt + Vector3.up * 0.05f, Color.white, 2.6f * s, 0.5f);
                        GorillaIce.Mist(landAt + Vector3.up * 0.3f, 1.6f * s, 8);
                        GorillaIce.Shatter(landAt + Vector3.up * 0.2f, 1f * s, 12);
                        if (!v.IsKO)
                        {
                            float dealt = v.TakeHit(5f * Strength * power, true, 0.2f, transform.position, special: true, force: 4f);
                            GainForHit(v, dealt, 0.3f);
                        }
                        Hitstop(0.12f); v.Hitstop(0.12f);
                        WildImpact(landAt);
                    }
                    return true;
                }
                // Landed: hold on them face down in the ring for a beat, then back to the fight.
                MovieShotId = 10;
                MovieDir = (-bearCamSide + Vector3.up * 0.1f).normalized;
                SuperFocus = landAt + Vector3.up * 0.9f * s;
                SuperDistance = 6.5f;
                if (ft >= LandedFor)
                {
                    if (bear != null) bear.SinkNow();
                    bear = null; bearSaid = 0; bearCamSide = Vector3.zero; MovieDir = Vector3.zero;
                    EndTrip();
                    wildPhase = 2;
                    if (!sigHit) Missed(); else EndWild();
                }
                return true;
            }
            return false;
        }

        /// How high they are off the floor: a fighter's height lives on its body (the root stays on the floor).
        private static void HeldHeight(GorillaFighter v, float y)
        {
            if (v.body != null) v.body.localPosition = Vector3.up * y;
        }

        private void WildImpact(Vector3 at) => SuperImpact?.Invoke(this, at, 1f, Color.white);

        /// She stays behind in the arena while they're away.
        private void HideQueen(bool hide)
        {
            if (hide)
            {
                tripHidden.Clear();
                foreach (var r in GetComponentsInChildren<Renderer>()) if (r.enabled) { r.enabled = false; tripHidden.Add(r); }
            }
            else
            {
                foreach (var r in tripHidden) if (r != null) r.enabled = true;
                tripHidden.Clear();
            }
        }

        private void EndTrip()
        {
            if (trip == Trip.None) return;
            if (opponent != null && opponent.heldBy == this) { opponent.transform.position = tripFrom; opponent.LetGo(); }
            HideQueen(false);
            trip = Trip.None; TripMap = -1f; TripMapHome = false;
        }

        /// The bear's part filmed like a movie, in whatever arena they're in: a low shot up at it as it rises and
        /// roars, in close on the ice hole as it pulls the trout out, side on for the slaps, then wide for the home run.
        /// Film it from the side the fight camera is on, so it never cuts across the line.
        private static Vector3 CamSide(Vector3 face, Vector3 at)
        {
            Vector3 side = Vector3.Cross(Vector3.up, face);
            var main = Camera.main;
            Vector3 camAt = main != null ? main.transform.position : at + side;
            return Vector3.Dot(camAt - at, side) >= 0f ? side : -side;
        }

        private void BearCamera(float bt)
        {
            float h = bear.Height;
            Vector3 face = bear.Face;
            if (bearCamSide == Vector3.zero) bearCamSide = CamSide(face, bear.At);
            Vector3 opp = opponent.transform.position;
            float roarEnd = GorillaPolarBear.Rise + GorillaPolarBear.Roar, drawEnd = roarEnd + GorillaPolarBear.Draw;
            if (bt < roarEnd)
            {
                // In front of it, off to the side, looking up: it towers over them.
                MovieShotId = 2;
                MovieDir = (-face * 0.75f + bearCamSide * 0.65f).normalized * -1f;
                SuperFocus = bear.At + Vector3.up * h * 0.62f;
                SuperDistance = 0.9f * h + 1.4f;
                if (trip != Trip.None)
                {
                    // A still wide shot of the bear waiting, so they're seen dropping into it out of the sky.
                    MovieShotId = 7;
                    MovieDir = (tripFace * -0.2f - bearCamSide + Vector3.up * 0.3f).normalized; // low, looking up into the sky they fall out of
                    SuperFocus = Vector3.Lerp(tripFrom, bear.At, 0.55f) + Vector3.up * h * 1.1f;
                    SuperDistance = 1.7f * h + 4f;
                }
            }
            else if (bt < drawEnd)
            {
                // Down low on the hole as the paw punches through and the fish comes up out of the water.
                MovieShotId = 3;
                // (Wide enough that the bent-over bear isn't on top of the lens.)
                MovieDir = (-bearCamSide * 0.7f - face * 0.7f + Vector3.down * 0.35f).normalized; // in front of it, looking at the hole
                SuperFocus = bear.Hole + Vector3.up * h * Mathf.Lerp(0.1f, 0.4f, Mathf.Clamp01((bt - roarEnd - GorillaPolarBear.DigPull) / 0.4f));
                SuperDistance = 0.9f * h + 2f;
            }
            else if (bt < GorillaPolarBear.WindupAt)
            {
                // Side on: the bear, the fish and their face all in the shot.
                MovieShotId = 4;
                MovieDir = -bearCamSide;
                SuperFocus = Vector3.Lerp(bear.At, opp, 0.5f) + Vector3.up * Mathf.Max(1.2f, h * 0.45f);
                SuperDistance = 0.8f * h + 2.4f;
            }
            else if (bt < GorillaPolarBear.HitAt(GorillaPolarBear.Hits - 1) + 0.12f)
            {
                // (Held through the contact, so the crack of the hit is on screen before the cut to them flying.)
                // The wind-up, close and low in front of it: it rears back over them with the fish cocked.
                MovieShotId = 8;
                MovieDir = (-bearCamSide * 0.55f - face * 0.85f + Vector3.up * 0.25f).normalized;
                SuperFocus = bear.At + Vector3.up * h * 0.6f;
                SuperDistance = 0.8f * h + 2.6f;
            }
            else
            {
                // Pulled back and following them as they fly.
                MovieShotId = trip == Trip.Back ? 6 : 5;
                MovieDir = (-bearCamSide * 0.9f - face * 0.3f).normalized;
                SuperFocus = Vector3.Lerp(bear.At, opp, 0.65f) + Vector3.up * Mathf.Max(1.2f, h * 0.4f);
                SuperDistance = 1.1f * h + 3.5f;
            }
        }

        private void QueenCleanup()
        {
            if (snowman != null) GorillaIceProps.Crumble(snowman);
            snowman = null;
            if (bear != null) bear.SinkNow();
            bear = null;
            EndTrip(); bearCamSide = Vector3.zero; MovieDir = Vector3.zero;
            if (throne != null) throne.EndIn(0.8f);
            throne = null;
            QueenStandUp();
            if (chains != null) chains.EndIn(0.2f);
            chains = null;
        }

        // ----- V: Winter's Throne -----

        private GorillaIceProp throne, chains;
        private const float ThroneRise = 1.1f, ThronePoint = 2.5f, ThroneFall = 0.6f;
        private const float ThroneDais = 0.22f, ThroneSitTime = 0.35f;
        private GorillaQueenSit sit;
        private Vector3 sitFrom;

        private void QueenStandUp()
        {
            if (sit != null) { sit.speed = 2.5f; sit.target = 0f; }
        }

        private void RunWintersThrone()
        {
            if (ShowingOff()) return;
            float t = moveElapsed - wildAt;
            float s = Mathf.Max(1f, scale);
            Vector3 under = superBase;
            // They stand frozen in chains where they were; she stays where she is, the throne at her back.
            HoldAt(under, 0f, Quaternion.LookRotation(-wildDir));
            if (wildPhase == 3)
            {
                if (Fresh())
                {
                    anim.Play(Clip("SpellCast2", "SpellCast", "Taunt"), false, 0.9f);
                    // The whole floor freezes, rolling out from her feet.
                    for (int i = 0; i < 5; i++)
                        GorillaSuperFx.Patch(Vector3.Lerp(transform.position, under, i / 4f), new Color(0.85f, 0.95f, 1f, 0.6f), 1.6f * s, 4.5f);
                    GorillaSuperFx.Ring(transform.position + Vector3.up * 0.05f, Ice, 4f * s, 0.9f);
                    // The throne rises right behind her; its seat is cut to the height her hips will sit at.
                    sitFrom = transform.position;
                    throne = GorillaIceProps.Throne(transform.position - wildDir * 0.45f * s, wildDir, s, 6f,
                        ThroneDais * s + GorillaQueenSit.SeatHeight(this) - 0.08f * s);
                    sit = GorillaQueenSit.On(this);
                    sit.speed = 1f / ThroneSitTime;
                    opponent.Freeze(4f);
                    chains = GorillaIceProps.Chains(opponent.transform, opponent.height, opponent.Radius, 4.2f);
                    Said?.Invoke(this, "WINTER'S THRONE!");
                }
                // Low and wide, slowly swinging round: the throne rising, her in front of it, them in chains.
                SuperFocus = Vector3.Lerp(transform.position, under, 0.4f) + Vector3.up * 1.6f * s;
                SuperDistance = 7.5f;
                SuperYaw = Mathf.Lerp(-25f, 10f, t / ThronePoint);
                // She steps up onto the throne's dais, backs onto the seat and sits down, facing them.
                // (Only once the throne has grown up under her: before that she'd float over the floor.)
                Lift(Mathf.SmoothStep(0f, ThroneDais * s, Mathf.Clamp01((t - 0.8f) / 0.4f)));
                float back = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - (ThroneRise - 0.2f)) / (ThroneSitTime + 0.2f)));
                transform.position = ClampToArena(sitFrom - wildDir * 0.85f * s * back);
                TurnToward(wildDir);
                // Once she's seated the camera comes round in front of her (three-quarters, past them in chains),
                // so the seat, her knees and the throne's back all show.
                if (t > ThroneRise)
                {
                    float frontYaw = Vector3.SignedAngle(Vector3.forward, -wildDir, Vector3.up) * 0.6f;
                    float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - ThroneRise) / 0.8f));
                    SuperYaw = Mathf.Lerp(SuperYaw, frontYaw, k);
                    SuperFocus = Vector3.Lerp(SuperFocus, transform.position + Vector3.up * 1.1f * s, k);
                    SuperDistance = Mathf.Lerp(7.5f, 5.5f, k);
                }
                if (t >= ThroneRise && sit != null && sit.target < 1f)
                {
                    anim.Play(Clip("Idle", "FightIdle"), true, 0.6f);
                    if (sit != null) sit.target = 1f;
                }
                if (t < ThronePoint) return;
                wildPhase = 4;
                wildAt = moveElapsed;
                anim.Play(Clip("Cross", "Jab", "SpellCast"), false, 0.6f);
                // Seated, she points, and a chandelier of icicles drops from high above onto them.
                GorillaIceProps.Chandelier(under, Mathf.Max(1f, opponent.scale), ThroneFall);
                Said?.Invoke(this, "KNEEL.");
                return;
            }
            if (wildPhase == 4)
            {
                SuperFocus = under + Vector3.up * 2.4f * s;
                SuperDistance = 6.5f;
                if (t < ThroneFall) return;
                if (chains != null) chains.EndIn(0.05f);
                chains = null;
                if (opponent.iceBlock != null) Destroy(opponent.iceBlock);
                Lift(0f);
                Impact(under, 1.8f);
                QueenStandUp();
                if (throne != null) throne.EndIn(0.7f);
                throne = null;
                Finish(18f);
            }
        }
    }
}
