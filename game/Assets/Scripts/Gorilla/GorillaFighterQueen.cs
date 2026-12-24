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
                bear = GorillaPolarBear.Make(snowAt, -away, bh);
                bearHits = 0; bearSaid = 0;
                if (bear == null)
                {
                    float h = Mathf.Max(height * 2f, opponent.height * 1.35f);
                    snowman = GorillaIceProps.Snowman(snowAt, -away, h, SnowBuild, SnowEnd - SnowStorm + 0.6f);
                }
                GorillaSuperFx.Ring(snowAt + Vector3.up * 0.05f, new Color(0.95f, 0.97f, 1f), 1.6f * s, 0.6f);
                Said?.Invoke(this, bear != null ? "POLAR BEAR!" : "SNOWMAN!");
            }
            if (bear != null) { RunBear(t - SnowStorm, s); return; }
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
                if (GorillaClock.frame % 4 == 0) GorillaSuperFx.Patch(transform.position, new Color(0.8f, 0.94f, 1f, 0.55f), 0.5f * s, 0.9f);
            }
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
                    float dealt = opponent.TakeHit(dmg * Strength * power, last && !blocking, 0.2f, from, toHead: !last, special: true, force: last ? 16f : 1.5f);
                    GainForHit(opponent, dealt, 0.4f);
                    // A home run: the swing sweeps from the bear's right to its left, so they fly off that way, across
                    // the arena past her (straight at her, they landed in her gown).
                    Vector3 bearLeft = Vector3.Cross(toQueen, Vector3.up);
                    // (Off to the side where there's room; never far enough along toward her to land on her.)
                    if (last && !blocking) opponent.Knockback((bearLeft * 0.85f + toQueen * 0.35f).normalized, Mathf.Clamp((Distance - 1.5f * s) * 3f, 4f, 12f));
                    Hitstop(last ? 0.16f : 0.07f); opponent.Hitstop(last ? 0.16f : 0.07f);
                    if (last) { SuperSlowMo?.Invoke(0.35f, 0.3f); Said?.Invoke(this, "HOME RUN!"); }
                    else Said?.Invoke(this, "SLAP!");
                    WildHit?.Invoke(ChestOf(opponent), 1);
                }
            }
            if (bt >= GorillaPolarBear.Life)
            {
                bear = null; bearSaid = 0;
                wildPhase = 2;
                if (!sigHit) { Missed(); return; }
                EndWild();
            }
        }
        private int bearSaid;

        private void QueenCleanup()
        {
            if (snowman != null) GorillaIceProps.Crumble(snowman);
            snowman = null;
            if (bear != null) bear.SinkNow();
            bear = null;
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
