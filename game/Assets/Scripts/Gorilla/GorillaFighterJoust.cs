using UnityEngine;

namespace Bubba.Gorilla
{
    /// Sir Aurelius's SUPER!, Royal Joust, filmed like a movie (its own shots, hard cuts): he calls, his war horse
    /// gallops up, and he charges in the saddle with a lance. The first pass throws them; the horse wheels round for
    /// a second pass that throws them higher; the horse rears, and he's back on his feet for the fight.
    public partial class GorillaFighter
    {
        // The movie's beats, in game seconds from the moment the super gets hold of them.
        // The horse gallops up from behind (he turns to watch it come), he climbs into the saddle, charges, wheels
        // round, charges back and hooks them, rears with them held high (the wind-up), and whips them down.
        private const float JoustHorseIn = 0f, JoustArrive = 1.25f, JoustClimbEnd = 2.25f, JoustMount = 2.35f,
            // In the saddle his horse rears up with a neigh, then charges (Preston, 12-27): everything after is 0.75 s later.
            JoustRearUp = 0.75f, JoustCharge = JoustMount + JoustRearUp, JoustPass1End = 3.85f + JoustRearUp,
            JoustTurnEnd = 4.75f + JoustRearUp, JoustPass2End = 6.1f + JoustRearUp, JoustRearEnd = 6.95f + JoustRearUp, JoustSlamHit = 7.2f + JoustRearUp,
            JoustOff = 8.35f + JoustRearUp, JoustRise = 4.25f + JoustRearUp;
        private const float JoustSide = 1.9f, JoustTurnRadius = 2.5f, JoustStart = 13f, JoustFar = 10f, JoustBack = 6f;

        private GorillaRide joustRide;
        private Transform joustLance, joustSaddle;
        private Vector3 joustLane, joustSideDir, joustMe;   // charge line, its side (where the first pass runs), where he stood
        private Vector3 joustFrom, joustTo;                 // the opponent's flight
        private bool joustNeighed, joustCharged;
        private float joustFlyAt = -1f, joustFlyFor, joustPeak, joustGallop;
        private int joustHits, joustShot = -1;
        private Vector3 joustCam6, joustLook6;
        private bool joustLanded, joustRisen, joustSword, joustCarry;
        private float joustCarryAt;
        private float joustLanceBack;
        private float joustHit1At;
        private float joustCarryPitch = 8f; // the lance's angle above level as it hooked them      // how far the lance has slid back in his fist (its point stopped at them)
        private bool joustCarryFirst;      // the first carried frame: where they stood against where the tip wants them
        private Vector3 joustCarryOff;     // that gap, eased away while riding with the tip (so the tip never runs ahead through them)
        private Vector3 joustSlamAt;
        private bool joustDust;

        private float JoustLen => horse != null ? horse.localScale.y : 1f;
        /// How much of the full gallop fits (1 on open ground; the raised boxing ring is small, and the horse rode off its edge).
        private float JoustRoom => RaisedRing ? Mathf.Clamp((arenaHalfWidth - 0.6f) / 11f, 0.15f, 1f) : 1f;

        /// He raises his sword and calls; his war horse gallops up; he charges, wheels round, and charges again.
        private void RunRoyalJoust()
        {
            JoustTrace("showoff");
            if (ShowingOff())
            {
                if (horse != null) PoseHorse(horse.position, horse.forward, 0f, 0f);
                JoustHoldLying();
                KeepDown();
                // The first moment after the last blow is his: a close shot of him, them out of frame (the last blow
                // stands them up for a few frames before they go down).
                HasSuperShot = false;
                return;
            }
            float t = moveElapsed - wildAt;
            Vector3 under = superBase;
            if (Fresh2())
            {
                joustLane = wildDir; joustLane.y = 0f;
                if (joustLane.sqrMagnitude < 1e-4f) joustLane = Forward;
                joustLane.Normalize();
                // The first pass runs on the far side of them from the fight camera, and the shots mostly look that
                // way too: that's where each arena builds its backdrop (the castle), not empty ground and its edge.
                Vector3 side = Vector3.Cross(Vector3.up, joustLane);
                var c = Camera.main;
                if (c != null && Vector3.Dot(c.transform.forward, side) < 0f) side = -side;
                joustSideDir = side;
                joustMe = transform.position;
                joustHits = 0; joustNeighed = joustCharged = false; joustLanceBack = 0f; joustCarry = false; joustFlyAt = -1f; joustLanded = joustRisen = false; joustShot = -1; joustGallop = 0f;
                anim.Play(Clip("FightIdle", "Idle"), true, 1f, true, 0.2f); // his fight stance (his Idle read as a low kneel while he turned to the horse)
                Said?.Invoke(this, "ROYAL JOUST!");
                joustDust = false;
                // Sword away on his back from the start: held out, it swept through the horse as he turned to it.
                var sheathed = GetComponentInChildren<GorillaHeldSword>();
                if (sheathed != null) { sheathed.force = 0; sheathed.SnapAway(); sheathed.thrown = true; joustSword = true; } // hidden for the joust: even on his back it poked down through the horse's legs as he turned
                if (opponent.anim.Has("Dizzy")) opponent.anim.Play("Dizzy", true, 1f);
            }
            Vector3 lane = joustLane, s = joustSideDir;
            float S = Mathf.Max(0.8f, height / 1.95f);
            // The lance goes for the belly (by the belt), never the face. From the spine bone, so it fits small fighters
            // and ones that float above the floor (Chrome Sea), not a share of their height above their feet.
            var spineBone = opponent.Bone("Spine");
            Vector3 chest = spineBone != null ? spineBone.position : opponent.transform.position + Vector3.up * opponent.height * 0.5f;

            // ----- the horse -----
            if (t >= JoustHorseIn && horse == null) MakeJoustHorse();
            Vector3 hp, hf; float speed, rear = 0f;
            JoustHorsePath(t, under, out hp, out hf, out speed, out rear);
            if (horse != null)
            {
                joustGallop += Dt * Mathf.PI * 2f * 2.6f * Mathf.Clamp(speed / 14f, 0.45f, 1.1f);
                PoseHorse(hp, hf, Mathf.Clamp01(speed / 5f), rear);
            }

            // ----- him -----
            bool riding = t >= JoustMount && t < JoustOff;
            if (t >= JoustArrive && t < JoustOff && joustRide == null) Mount();
            if (!riding && t >= JoustArrive && t < JoustMount && joustRide != null)
            {
                // Climbing on, where you can see it: he turns to the horse, springs up and swings a leg over.
                float c = Mathf.Clamp01((t - JoustArrive) / (JoustClimbEnd - JoustArrive));
                joustRide.climb = c;
                float turn = Mathf.Clamp01((c - 0.35f) / 0.5f);
                Vector3 toHorse = hp - joustMe; toHorse.y = 0f;
                if (body != null && toHorse.sqrMagnitude > 1e-4f)
                    body.rotation = Quaternion.Slerp(Quaternion.LookRotation(toHorse.normalized), Quaternion.LookRotation(hf), turn * turn * (3f - 2f * turn));
                joustRide.lean = Mathf.Sin(Mathf.PI * Mathf.Clamp01(c / 0.8f)) * 22f; // over the saddle as he goes up
                if (c >= 0.85f && joustLance == null)
                {
                    // In the saddle: his lance, held upright.
                    joustLance = MakeLance(Mathf.Max(0.8f, height / 1.95f));
                    joustRide.lance = joustLance; joustRide.stop = LanceStop;
                }
                joustRide.lanceAim = (Vector3.up + hf * 0.2f).normalized;
            }
            if (riding)
            {
                if (joustRide != null && joustRide.climb < 1f) { joustRide.climb = 1f; Said?.Invoke(this, "CHARGE!"); }
                if (joustLance == null && joustRide != null) { joustLance = MakeLance(Mathf.Max(0.8f, height / 1.95f)); joustRide.lance = joustLance; joustRide.stop = LanceStop; }
                transform.position = new Vector3(horse.position.x, transform.position.y, horse.position.z);
                if (body != null) body.rotation = Quaternion.LookRotation(hf);
                Vector3 hand = joustRide != null && Bone("RightHand") != null ? Bone("RightHand").position : transform.position + Vector3.up * height;
                float ahead = Vector3.Dot(chest - hand, hf);
                Vector3 level = (hf - Vector3.up * 0.06f).normalized;
                Vector3 aim = level;
                if (joustHits >= 2)
                {
                    // Up goes the lance with them hooked on its tip, high over the horse, and then down it comes.
                    float a;
                    a = JoustLanceAngle(t);
                    aim = (hf * Mathf.Cos(a * Mathf.Deg2Rad) + Vector3.up * Mathf.Sin(a * Mathf.Deg2Rad)).normalized;
                }
                else if (joustHits == 1 && t < JoustTurnEnd)
                {
                    // Struck: up comes the lance, clear of them, as he rides on past.
                    float k = Mathf.Clamp01((moveElapsed - joustHit1At) / 0.25f);
                    aim = Vector3.Slerp(level, (hf * 0.45f + Vector3.up * 0.9f).normalized, k * k * (3f - 2f * k));
                }
                else if (ahead > 0f)
                {
                    Vector3 at = (chest - hand).normalized;
                    if (joustHits == 0 && at.y < -0.34f) { at.y = 0f; at = (at.normalized * 0.94f + Vector3.down * 0.34f).normalized; } // never stabbing steeply down
                    aim = Vector3.Slerp(level, at, Mathf.Clamp01((8f * S - ahead) / (3.5f * S)));
                }
                else aim = (hf + Vector3.up * 0.35f).normalized; // through them and up
                // Just in the saddle: the lance comes down from upright into the charge.
                if (t < JoustCharge + 0.45f && joustHits == 0)
                {
                    float k = Mathf.Clamp01((t - JoustCharge) / 0.45f);
                    aim = Vector3.Slerp((Vector3.up + hf * 0.2f).normalized, aim, k * k * (3f - 2f * k));
                }
                joustRide.lanceAim = aim;
                joustRide.lean = JoustLean(t);
            }
            else if (t < JoustArrive)
            {
                // He turns round to watch his horse gallop up behind him.
                Vector3 toHorse = horse != null ? horse.position - transform.position : lane;
                toHorse.y = 0f;
                if (t > 0.25f && body != null && toHorse.sqrMagnitude > 1e-4f)
                    body.rotation = Quaternion.RotateTowards(body.rotation, Quaternion.LookRotation(toHorse.normalized), 260f * Dt);
            }

            // ----- the hits -----
            // A hit lands the moment the point reaches the front of their belly (before it could go through), or, if the
            // point is off to one side, before the horse's nose gets to them (it used to run into them first).
            float reach = Mathf.Max(0.4f * S, opponent.height * 0.24f);
            bool pressing = joustLanceBack > 0.04f; // the point has met them and the lance is giving
            Vector3 nose = horse != null ? horse.position + hf * 0.95f * JoustLen : transform.position;
            if (joustHits == 0 && riding && (pressing || Vector3.Distance(LanceTip(), chest) <= reach || Vector3.Dot(opponent.transform.position - LanceTip(), lane) <= 0.3f * S || Vector3.Dot(opponent.transform.position - nose, hf) <= 0.9f * S))
            {
                joustHits = 1;
                JoustHit(5f, 1.1f, 0.4f);
                joustHit1At = moveElapsed;
                // The way back runs about 1.7 beside where they land (turn radius 2.5).
                JoustLaunch(opponent.transform.position + lane * 1.8f * S - s * 1.4f * S, 1.5f * S, 0.75f); // knocked off sideways, away from the horse (not carried along beside it)
            }
            else if (joustHits == 1 && t > JoustTurnEnd - 0.2f && (pressing || Vector3.Distance(LanceTip(), chest) <= reach || Vector3.Dot(LanceTip() - opponent.transform.position, lane) <= 0.3f * S))
            {
                joustHits = 2;
                JoustHit(6f, 1.6f, 0.5f);
                Said?.Invoke(this, "FOR THE CROWN!");
                // Hooked on the tip of the lance (by the belt: no harm done) and lifted off their feet.
                joustCarry = true;
                joustCarryAt = moveElapsed;
                joustCarryFirst = true;
                joustCarryPitch = joustRide != null && joustRide.lanceAim.sqrMagnitude > 1e-6f ? Mathf.Asin(Mathf.Clamp(joustRide.lanceAim.normalized.y, -1f, 1f)) * Mathf.Rad2Deg : 8f;
                if (joustRide != null) joustRide.carry = CarryOnLance;
                opponent.anim.Play(opponent.anim.Has("Thrown") ? "Thrown" : "HitHead", false, 0.6f); // not looping: it ends lying, and a loop wrapped to its standing first frame
            }
            if (joustCarry && t >= JoustSlamHit)
            {
                // Slammed down off the lance into the ground in front of the horse.
                joustCarry = false;
                if (joustRide != null) joustRide.carry = null;
                Vector3 at = joustSlamAt; // (not pulled into the ring yet: he dismounts on a cut, and Finish does that then)
                joustTo = at; joustFrom = at - (horse != null ? horse.position - at : lane); joustFrom.y = 0f;
                joustFlyAt = moveElapsed - 10f; joustFlyFor = 1f; joustLanded = false; // lying where they hit
                LieFlat(opponent); // flat out now: the carry's Thrown clip kept playing on the ground for a second (a cape stuck up)
                GorillaSlash.At(at + Vector3.up * 0.4f, 2.4f * scale, 5, Gold);
                JoustDust(at, 1.6f * S);
                if (horse != null) JoustDust(horse.position + hf * 0.95f * JoustLen, 0.7f * S); // the horse's front hooves stamp down too
                WildDamage(4f, at + Vector3.up * 0.4f);
            }

            // ----- them -----
            JoustVictim(t, lane);
            JoustTrace("victim");

            if (joustDebug) Debug.Log($"JOUSTGEO t={t:F3} hits={joustHits} carry={joustCarry} under={under} lane={lane} side={s} horse={(horse != null ? horse.position : Vector3.zero)} hf={hf} me={transform.position} opp={opponent.transform.position} chest={chest} tip={LanceTip()} back={joustLanceBack:F2} aim={(joustRide != null ? joustRide.lanceAim : Vector3.zero)} len={JoustLen:F2} S={S:F2} oh={opponent.height:F2}");
            // ----- the shots -----
            JoustShots(t, under, hp, lane, s, S);

            if (t < JoustOff) return;
            // Back on his feet beside his horse; the horse stands behind him while he shows off.
            Dismount();
            Finish(8f);
            JoustHoldLying();
            KeepDown();
        }

        private static readonly bool joustDebug = !string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("BUBBA_JOUST_DEBUG"));

        /// (Debug, BUBBA_JOUST_DEBUG=1: the victim's state every frame from the slam on.)
        private void JoustTrace(string where)
        {
            if (!joustDebug || opponent == null || joustHits < 2) return;
            var head = opponent.Bone("Head");
            Debug.Log($"JOUSTDBG f{GorillaClock.frame} {where} t={moveElapsed - wildAt:F3} ph={wildPhase} clip={opponent.anim.CurrentClip} prog={opponent.anim.Progress:F2} spd={opponent.anim.Speed:F2} paused={opponent.anim.Paused} cur={(opponent.Current != null ? opponent.Current.clip : "-")} held={(opponent.heldBy != null)} ko={opponent.IsKO} carry={joustCarry} landed={joustLanded} flyAt={joustFlyAt:F2} hasKD={opponent.anim.Has("KnockDown")} headY={(head != null ? head.position.y : -1f):F2} pos={opponent.transform.position} bodyRot={(opponent.body != null ? opponent.body.eulerAngles : Vector3.zero)} bodyLocal={(opponent.body != null ? opponent.body.localPosition : Vector3.zero)} shot={joustShot} me={transform.position}");
        }

        private void JoustHeroShot()
        {
            Vector3 to = opponent.transform.position - transform.position; to.y = 0f;
            to = to.sqrMagnitude > 1e-4f ? to.normalized : joustLane;
            Shot(10, transform.position + to * 1.9f + Vector3.up * height * 0.72f - joustSideDir * 0.5f, transform.position + Vector3.up * height * 0.66f, 40f);
        }

        /// The lance's angle above level (degrees) once it has them: up high as the horse rears, on past upright for
        /// the wind-up (a held beat at the top), then whipped down hard, driving through the ground and kicking back.
        private float JoustLanceAngle(float t)
        {
            if (t < JoustPass2End)
            {
                float up = Mathf.Clamp01((moveElapsed - joustCarryAt) / Mathf.Max(0.3f, JoustPass2End - joustCarryAt));
                return Mathf.Lerp(joustCarryPitch, 62f, up * up * (3f - 2f * up)); // from wherever the lance was when it met them (it used to jump up, and they rose through the shaft after it)
            }
            if (t < JoustRearEnd)
            {
                // The wind-up: on back past upright and held there, trembling, at the top.
                float k = Mathf.Clamp01((t - JoustPass2End) / (JoustRearEnd - JoustPass2End - 0.2f));
                float e = 1f - (1f - k) * (1f - k) * (1f - k);
                return Mathf.Lerp(62f, 102f, e) + (k >= 1f ? Mathf.Sin(GorillaClock.time * 40f) * 1.2f : 0f);
            }
            if (t < JoustSlamHit)
            {
                // Whipped down: slow off the top, fastest at the end.
                float k = Mathf.Clamp01((t - JoustRearEnd) / (JoustSlamHit - JoustRearEnd));
                return Mathf.Lerp(102f, -26f, k * k * k);
            }
            // Driven into the ground, then it kicks back up and settles.
            float r = t - JoustSlamHit;
            return -14f - 12f * Mathf.Exp(-r * 7f) * Mathf.Cos(r * 22f) + Mathf.Clamp01((r - 0.45f) / 0.5f) * 40f;
        }

        /// Flat on their back (the knock-down clip's lying frame, the part before it gets up), held there.
        private static void LieFlat(GorillaFighter who)
        {
            if (who == null) return; // (no Has() check: some rigs get KnockDown under another name, and Has() said no)
            who.anim.Play("KnockDown", false, 0.02f, true, 0.06f);
            who.anim.Skip(0.9f); // the end of the fall, flat out (at 0.6 the legs were still up in the air)
        }

        /// After the last blow they stay lying (the knock-down from its lying part on), never standing up first.
        private void KeepDown()
        {
            var v = opponent;
            if (v == null || v.IsKO) return;
            float since = moveElapsed - wildAt;
            if (since > 0.6f) return;
            if (v.anim.CurrentClip == "KnockDown")
            {
                if (v.anim.Progress < 0.88f) v.anim.Skip(0.9f);
                if (v.Current == v.moves.knockdown) v.moveElapsed = Mathf.Max(v.moveElapsed, v.moveDuration * 0.9f);
            }
            else if (since < 0.3f) LieFlat(v); // whatever the last blow started (it stood them up for 3 frames): still lying
        }

        /// How far he leans forward over the horse's neck (degrees; back is negative).
        private float JoustLean(float t)
        {
            if (t < JoustPass2End) return 10f;
            if (t < JoustRearEnd) return Mathf.Lerp(10f, -16f, Mathf.Clamp01((t - JoustPass2End) / 0.5f)); // back, for the wind-up
            if (t < JoustSlamHit)
            {
                float k = Mathf.Clamp01((t - JoustRearEnd) / (JoustSlamHit - JoustRearEnd));
                return Mathf.Lerp(-16f, 30f, k * k); // the whole body throws into it
            }
            float r = t - JoustSlamHit;
            return Mathf.Lerp(30f, 4f, Mathf.Clamp01(r / 0.6f)); // follow-through, then up again
        }

        /// A big burst of dust where something hits the ground: a low rolling wall and a cloud thrown up.
        private static void JoustDust(Vector3 at, float size)
        {
            at.y = 0f;
            // Darker and thicker than the sand it's thrown off, so it shows against the arena floor and the sky.
            Color light = new Color(0.82f, 0.74f, 0.62f, 0.9f), mid = new Color(0.6f, 0.5f, 0.38f, 0.9f), dark = new Color(0.42f, 0.34f, 0.26f, 0.85f);
            for (int i = 0; i < 18; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, i * 20f + Random.Range(-8f, 8f), 0f) * Vector3.forward;
                Color c = i % 3 == 0 ? dark : i % 3 == 1 ? mid : light;
                GorillaSuperFx.Puff(at + dir * Random.Range(0.5f, 1.3f) * size + Vector3.up * 0.35f * size, c, Random.Range(1.2f, 1.7f) * size, Random.Range(1.4f, 2.1f));
            }
            // A cloud thrown up high over the spot.
            for (int i = 0; i < 9; i++)
                GorillaSuperFx.Puff(at + Random.insideUnitSphere * 0.5f * size + Vector3.up * (0.6f + i * 0.45f) * size, i % 2 == 0 ? mid : light, Random.Range(1.3f, 1.9f) * size, Random.Range(1.6f, 2.3f));
            GorillaSuperFx.Ring(at + Vector3.up * 0.05f, new Color(0.55f, 0.46f, 0.35f), size * 1.5f, 0.9f);
            // Low dust rolling out along the ground (soft puffs: the flung cube clods looked like blocks).
            for (int i = 0; i < 10; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, i * 36f + Random.Range(-10f, 10f), 0f) * Vector3.forward;
                GorillaSuperFx.Puff(at + dir * Random.Range(1.4f, 2.2f) * size + Vector3.up * 0.15f * size, i % 2 == 0 ? light : mid, Random.Range(0.7f, 1.1f) * size, Random.Range(1.0f, 1.6f));
            }
        }

        private void JoustHit(float damage, float flash, float slow)
        {
            Vector3 at = opponent.transform.position + Vector3.up * opponent.height * 0.6f;
            WildDamage(damage, at);
            GorillaSuperFx.Flash(at, Gold, flash, 0.3f);
            GorillaSlash.At(at, 1.6f * scale, 4, Gold);
            if (opponent.pose != null) opponent.pose.free = true;
            SuperSlowMo?.Invoke(0.3f, slow);
        }

        private void JoustLaunch(Vector3 to, float peak, float seconds)
        {
            joustFrom = opponent.transform.position; joustFrom.y = 0f;
            joustTo = ClampToArena(to);
            joustPeak = peak;
            joustFlyFor = seconds;
            joustFlyAt = moveElapsed;
            joustLanded = false;
            opponent.anim.Play(opponent.anim.Has("Thrown") ? "Thrown" : opponent.anim.Has("KnockDown") ? "KnockDown" : "HitHead", false, 1f);
        }

        /// Dazed on their feet, flying, flat on the floor, or getting up for the second pass.
        private void JoustVictim(float t, Vector3 lane)
        {
            if (joustCarry) return; // the lance has them (CarryOnLance, after his pose)
            if (joustFlyAt < 0f)
            {
                Vector3 look = horse != null && t >= JoustMount ? horse.position - opponent.transform.position : transform.position - opponent.transform.position;
                look.y = 0f;
                HoldAt(opponent.transform.position, 0f, Quaternion.LookRotation(look.sqrMagnitude > 1e-4f ? look.normalized : -lane));
                // After the slam they stay lying until he's off his horse (nothing else plays them the lying frame here).
                if (joustHits >= 2 && opponent.anim.CurrentClip != "KnockDown") LieFlat(opponent);
                return;
            }
            float k = (moveElapsed - joustFlyAt) / joustFlyFor;
            Vector3 away = joustTo - joustFrom; away.y = 0f;
            Vector3 face = away.sqrMagnitude > 1e-4f ? -away.normalized : -lane; // flying backwards, facing the lance
            if (k < 1f)
            {
                // Knocked back off their feet: they tip over backwards as they fly (onto their back by the landing),
                // not cartwheeling end over end (it looked wrong).
                Vector3 p = Vector3.Lerp(joustFrom, joustTo, k);
                float tip = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k * 1.25f)) * 80f;
                HoldAt(p, joustPeak * 4f * k * (1f - k), Quaternion.LookRotation(face) * Quaternion.Euler(-tip, 0f, 0f));
                return;
            }
            if (!joustLanded)
            {
                joustLanded = true;
                Impact(joustTo, joustHits >= 2 ? 2.8f : 1.2f);
                if (joustHits >= 2) LieFlat(opponent);
                else if (opponent.anim.Has("KnockDown")) { opponent.anim.Play("KnockDown", false, 1f); opponent.anim.Skip(0.85f); }
            }
            // Up again for the second pass, turning to face the horse coming back.
            if (joustHits == 1 && t >= JoustRise)
            {
                if (!joustRisen)
                {
                    joustRisen = true;
                    opponent.anim.Play(opponent.anim.Has("GroundRise") ? "GroundRise" : "Idle", false, 1.3f);
                }
                if (t > JoustRise + 0.6f && opponent.anim.Has("Dizzy") && opponent.anim.CurrentClip != "Dizzy") opponent.anim.Play("Dizzy", true, 1f, true, 0.15f);
                Vector3 toHorse = horse != null ? horse.position - joustTo : lane; toHorse.y = 0f;
                Quaternion want = Quaternion.LookRotation(toHorse.sqrMagnitude > 1e-4f ? toHorse.normalized : lane);
                float turn = Mathf.Clamp01((t - JoustRise - 0.5f) / 0.4f);
                HoldAt(joustTo, 0f, Quaternion.Slerp(Quaternion.LookRotation(face), want, turn));
                return;
            }
            if (joustHits >= 2)
            {
                // Slammed flat: they bounce once off the ground (more dust when they come down again) and lie there.
                opponent.transform.position = joustTo;
                if (opponent.body != null)
                {
                    opponent.body.rotation = Quaternion.LookRotation(face);
                    // Lying where they were slammed: their middle on the spot, not their feet (they ended up off to one side).
                    var hipsBone = opponent.Bone("Hips");
                    if (hipsBone != null) { Vector3 d = joustTo - hipsBone.position; d.y = 0f; opponent.transform.position = joustTo + d; }
                    float r = t - JoustSlamHit - 0.05f;
                    float b = r > 0f && r < 0.3f ? Mathf.Sin(Mathf.PI * r / 0.3f) * 0.18f * opponent.height / 1.9f : 0f; // a small jolt off the ground
                    opponent.body.localPosition = Vector3.up * b;
                    // Hold the lying frame: something in their own update restarted the knock-down a second later and
                    // stood them up for three frames before the cut.
                    if (opponent.anim.CurrentClip != "KnockDown" || opponent.anim.Progress < 0.85f || opponent.anim.Progress > 0.98f) LieFlat(opponent);
                    if (r >= 0.3f && !joustDust) { joustDust = true; JoustDust(joustTo, 0.9f); SuperImpact?.Invoke(this, joustTo, 0.7f, Gold); }
                }
            }
            else HoldAt(joustTo, 0f, Quaternion.LookRotation(face));
        }

        /// Them across the tip of the lance, face down, lying crosswise over it like a sack. Runs after his pose.
        /// Where the lance's point is now (the hits land when it reaches them, not when the horse does, so it
        /// never passes through them first). Before the lance exists: the horse's chest.
        private Vector3 LanceTip()
        {
            if (joustLance != null) return joustLance.position + joustLance.forward * 3.2f * joustLance.lossyScale.z; // (its position already slid back)
            return horse != null ? horse.position + horse.forward * JoustLen : transform.position;
        }

        /// How far the lance slides back in his fist so its point stops at the front of their body (hips to neck, as
        /// a fat line) instead of coming out of their back. While they ride on the tip it eases back out to full length.
        private float LanceStop(Vector3 grip, Vector3 dir, float length)
        {
            if (opponent == null) return joustLanceBack = 0f;
            float tt = moveElapsed - wildAt;
            if (joustHits >= 2 || joustHits == 1 && tt < JoustTurnEnd - 0.2f)
            {
                joustLanceBack = Mathf.MoveTowards(joustLanceBack, 0f, 2.5f * Dt);
                return joustLanceBack;
            }
            var hips = opponent.Bone("Hips"); var neck = opponent.Bone("Neck");
            Vector3 a = hips != null ? hips.position : opponent.transform.position + Vector3.up * opponent.height * 0.45f;
            Vector3 b = neck != null ? neck.position : opponent.transform.position + Vector3.up * opponent.height * 0.85f;
            float r = opponent.height * 0.14f;
            float enter = float.MaxValue;
            for (int i = 0; i <= 6; i++)
            {
                Vector3 p = Vector3.Lerp(a, b, i / 6f);
                float along = Vector3.Dot(p - grip, dir);
                if (along <= 0f) continue;
                float perp = (p - grip - dir * along).magnitude;
                if (perp >= r) continue;
                enter = Mathf.Min(enter, along - Mathf.Sqrt(r * r - perp * perp));
            }
            float want = enter < length ? Mathf.Min(length - Mathf.Max(0f, enter), length * 0.5f) : 0f;
            // Slides back at once, out again gently.
            joustLanceBack = want > joustLanceBack ? want : Mathf.MoveTowards(joustLanceBack, want, 2.5f * Dt);
            return joustLanceBack;
        }

        private void CarryOnLance(Vector3 tip, Vector3 dir)
        {
            if (!joustCarry || opponent == null) return;
            Vector3 flat = dir; flat.y = 0f;
            if (flat.sqrMagnitude < 1e-4f) flat = joustLane;
            Vector3 across = Vector3.Cross(Vector3.up, flat.normalized);
            // Lifted gently over the first moment, so they don't jump onto the tip.
            float k = 1f; // straight onto the point at the hit (eased in, they rose up through the shaft in the hit's slow motion)
            Vector3 from = opponent.transform.position;
            // Tipped over onto the point (folded at the belt), not snapped flat in one frame.
            if (opponent.body != null)
            {
                Quaternion lying = Quaternion.LookRotation(Vector3.down, across);
                // Up there they dangle: arms and legs swing a little with the horse's stride.
                float sway = Mathf.Sin((moveElapsed - joustCarryAt) * 7f) * 9f;
                lying = Quaternion.AngleAxis(sway, flat.normalized) * lying;
                opponent.body.rotation = k < 1f ? Quaternion.Slerp(opponent.body.rotation, lying, 0.3f) : lying;
            }
            // Belly resting ON the point, not run through by it: put them where their spine bone sits just above the
            // tip, measured on this frame's pose, so it fits every size of fighter (and ones that float, like Chrome Sea).
            Vector3 hang = tip - across * opponent.height * 0.48f + Vector3.up * opponent.height * 0.21f + flat.normalized * opponent.height * 0.06f;
            var spine = opponent.Bone("Spine");
            if (spine != null)
            {
                opponent.transform.position = hang;
                hang += tip + Vector3.up * opponent.height * 0.11f - spine.position;
            }
            // Ride along with the tip from the first frame and ease the gap shut (a lerp toward a moving tip lagged
            // behind it, so the point came out of their back and they slid back along the shaft).
            if (joustCarryFirst) { joustCarryOff = Vector3.zero; joustCarryFirst = false; }
            float e = k * k * (3f - 2f * k);
            opponent.transform.position = hang + joustCarryOff * (1f - e);
            joustSlamAt = new Vector3(tip.x, 0f, tip.z);
        }

        /// Where the horse is at t, which way it faces, how fast it goes, and how far it rears (degrees).
        private void JoustHorsePath(float t, Vector3 under, out Vector3 p, out Vector3 f, out float speed, out float rear)
        {
            JoustHorsePathOpen(t, under, out p, out f, out speed, out rear);
            if (RaisedRing)
            {
                // On the raised ring the horse keeps to the ring floor (it galloped off the edge into the dark).
                float m = Mathf.Max(0.5f, arenaHalfWidth - 0.9f * JoustLen);
                p.x = Mathf.Clamp(p.x, -m, m); p.z = Mathf.Clamp(p.z, -m, m);
            }
        }

        private void JoustHorsePathOpen(float t, Vector3 under, out Vector3 p, out Vector3 f, out float speed, out float rear)
        {
            Vector3 lane = joustLane, s = joustSideDir;
            float S = Mathf.Max(0.8f, height / 1.95f);
            rear = 0f;
            if (t < JoustMount)
            {
                // Up to him from behind, slowing to a stop at his side; it stands while he climbs on.
                Vector3 a = joustMe - lane * 11f * S * JoustRoom + s * 4f * S * JoustRoom, b = joustMe + s * 2.0f * S; // room to climb on without his knee in among its front legs
                float k = Mathf.Clamp01((t - JoustHorseIn) / (JoustArrive - JoustHorseIn));
                float e = 1f - (1f - k) * (1f - k);
                p = Vector3.Lerp(a, b, e);
                f = Vector3.Slerp((b - a).normalized, lane, Mathf.Clamp01(e * 1.3f - 0.3f));
                speed = (b - a).magnitude * 2f * (1f - k) / (JoustArrive - JoustHorseIn);
                if (k >= 1f) { f = lane; speed = 0f; }
                return;
            }
            Vector3 p0 = under - lane * JoustStart * S * JoustRoom + s * JoustSide * S, p1 = under + lane * JoustFar * S * JoustRoom + s * JoustSide * S;
            if (t < JoustCharge)
            {
                // Where he climbed on: up on its hind legs, front hooves pawing the air, and down again.
                p = joustMe + s * 2.0f * S; f = lane; speed = 0f;
                float rk = Mathf.Clamp01((t - JoustMount) / JoustRearUp);
                rear = Mathf.Sin(Mathf.PI * Mathf.Min(1f, rk * 1.15f)) * 48f;
                if (!joustNeighed) { joustNeighed = true; GorillaImpact.Current?.PlayMovie("horse_neigh", 0.9f); }
                return;
            }
            if (t < JoustPass1End)
            {
                float k = (t - JoustCharge) / (JoustPass1End - JoustCharge);
                p = Vector3.Lerp(p0, p1, k); f = lane;
                speed = (p1 - p0).magnitude / (JoustPass1End - JoustCharge);
                if (!joustCharged) { joustCharged = true; GorillaImpact.Current?.PlayMovie("horse_gallop", 0.75f); }
                return;
            }
            float r = JoustTurnRadius * S;
            Vector3 c = p1 - s * r;
            if (t < JoustTurnEnd)
            {
                // Wheels round, toward their side, for the second pass.
                float th = Mathf.PI * (t - JoustPass1End) / (JoustTurnEnd - JoustPass1End);
                p = c + s * r * Mathf.Cos(th) + lane * r * Mathf.Sin(th);
                f = (-s * Mathf.Sin(th) + lane * Mathf.Cos(th)).normalized;
                speed = Mathf.PI * r / (JoustTurnEnd - JoustPass1End);
                return;
            }
            Vector3 p2 = c - s * r, p3 = under - lane * JoustBack * S * JoustRoom + s * (JoustSide * S - 2f * r);
            if (t < JoustPass2End)
            {
                float k = (t - JoustTurnEnd) / (JoustPass2End - JoustTurnEnd);
                float e = k * k * (3f - 2f * k);
                p = Vector3.Lerp(p2, p3, e); f = -lane;
                speed = (p3 - p2).magnitude * 6f * k * (1f - k) / (JoustPass2End - JoustTurnEnd);
                speed = Mathf.Max(speed, 3f);
                return;
            }
            // Rears up on its hind legs and holds there for the wind-up; its front hooves come crashing down with the
            // slam; then one proud little rear after.
            p = p3; f = -lane; speed = 0f;
            if (t < JoustRearEnd)
            {
                float rk = Mathf.Clamp01((t - JoustPass2End) / 0.6f);
                rear = (1f - (1f - rk) * (1f - rk)) * 40f;
            }
            else if (t < JoustSlamHit)
            {
                float rk = Mathf.Clamp01((t - JoustRearEnd) / (JoustSlamHit - JoustRearEnd));
                rear = 40f * (1f - rk * rk);
            }
            else rear = Mathf.Sin(Mathf.PI * Mathf.Clamp01((t - JoustSlamHit - 0.45f) / 0.6f)) * 16f;
        }

        private void MakeJoustHorse()
        {
            MakeHorse(joustMe, joustMe + joustLane); // (MakeHorse only builds it; the joust moves it)
            if (horse == null) return;
            // The saddle: on the top of its back, a little behind the middle.
            Vector3 top = new Vector3(0f, 1.35f, -0.05f);
            Bounds all = new Bounds();
            bool any = false;
            var verts = new System.Collections.Generic.List<Vector3>();
            foreach (var mf in horse.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                bool leg = false;
                for (int i = 0; i < 4; i++) if (horseLegs[i] != null && mf.transform.IsChildOf(horseLegs[i])) leg = true;
                if (leg) continue;
                foreach (var v in mf.sharedMesh.vertices)
                {
                    Vector3 w = horse.InverseTransformPoint(mf.transform.TransformPoint(v));
                    verts.Add(w);
                    if (!any) { all = new Bounds(w, Vector3.zero); any = true; } else all.Encapsulate(w);
                }
            }
            foreach (var sm in horse.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (sm.sharedMesh == null || !sm.sharedMesh.isReadable) continue;
                foreach (var v in sm.sharedMesh.vertices)
                {
                    Vector3 w = horse.InverseTransformPoint(sm.transform.TransformPoint(v));
                    verts.Add(w);
                    if (!any) { all = new Bounds(w, Vector3.zero); any = true; } else all.Encapsulate(w);
                }
            }
            if (any)
            {
                float zc = all.center.z - all.size.z * 0.04f, best = float.MinValue;
                foreach (var w in verts)
                    if (Mathf.Abs(w.z - zc) < all.size.z * 0.06f && Mathf.Abs(w.x - all.center.x) < all.size.x * 0.2f && w.y > best) best = w.y;
                top = new Vector3(all.center.x, best > float.MinValue ? best : all.max.y * 0.62f, zc);
            }
            joustSaddle = new GameObject("Saddle").transform;
            joustSaddle.SetParent(horse, false);
            joustSaddle.localPosition = top + Vector3.up * 0.06f;
        }

        /// The horse at p facing f; gallop 0 (standing) to 1 (flat out); rear in degrees (front up, on its hind legs).
        private void PoseHorse(Vector3 p, Vector3 f, float gallop, float rear)
        {
            if (horse == null) return;
            f.y = 0f;
            if (f.sqrMagnitude < 1e-4f) f = horse.forward;
            Quaternion flat = Quaternion.LookRotation(f.normalized);
            Quaternion up = flat * Quaternion.Euler(-rear, 0f, 0f);
            // Rearing turns about its hind feet.
            Vector3 hind = Vector3.back * 0.9f * JoustLen;
            Vector3 pos = p + flat * hind - up * hind;
            pos.y = Mathf.Abs(Mathf.Sin(joustGallop)) * 0.08f * JoustLen * gallop + Mathf.Max(0f, pos.y);
            horse.position = pos;
            horse.rotation = up;
            float[] lag = { 0f, 0.18f, 0.5f, 0.68f };
            for (int i = 0; i < 4; i++)
            {
                if (horseLegs[i] == null) continue;
                float swing = Mathf.Sin(joustGallop + lag[i] * Mathf.PI * 2f) * 32f * gallop;
                if (rear > 1f && i < 2) swing = -40f * (rear / 34f) + Mathf.Sin(GorillaClock.time * 9f + i * 2f) * 18f; // front hooves paw the air
                horseLegs[i].localRotation = horseLegRest[i] * Quaternion.Euler(swing, 0f, 0f);
            }
            if (gallop > 0.5f && GorillaClock.frame % 4 == 0)
                GorillaSuperFx.Puff(new Vector3(p.x, 0.15f, p.z) - f.normalized * 0.8f * JoustLen, new Color(0.72f, 0.63f, 0.5f, 0.55f), 0.45f * JoustLen, 0.7f); // kicked-up dust (a flat streak read as a grey plank under the horse)
        }

        private void Mount()
        {
            joustRide = GorillaRide.On(this);
            joustRide.saddle = joustSaddle;
            joustRide.climb = 0f;
            joustRide.climbFrom = transform.position;
            Lift(0f);
            anim.Play(Clip("FightIdle", "BoxIdle", "Idle"), true, 1f, true, 0.15f);
            var carried = GetComponentInChildren<GorillaHeldSword>();
            if (carried != null) { carried.force = 0; carried.thrown = true; joustSword = true; } // sword on his back: the lance is his weapon now
            joustRide.lanceAim = Vector3.up;
        }

        private Vector3 joustLiePos;       // where they lie after the slam (held through his show-off)
        private Quaternion joustLieRot;

        /// On the raised ring, a spot the horse (or he) can stand on without hanging off the edge.
        private Vector3 OnRingFloor(Vector3 p, float margin)
        {
            if (!RaisedRing) return ClampToArena(p);
            float m = Mathf.Max(0.5f, arenaHalfWidth - margin);
            return new Vector3(Mathf.Clamp(p.x, -m, m), 0f, Mathf.Clamp(p.z, -m, m));
        }

        private void Dismount()
        {
            Vector3 lane = joustLane;
            opponent.transform.position = ClampToArena(opponent.transform.position); // back inside the ring, on the cut
            joustTo = opponent.transform.position; joustTo.y = 0f;
            joustLiePos = opponent.transform.position;
            joustLieRot = opponent.body != null ? opponent.body.rotation : opponent.transform.rotation;
            // Standing beside them, level with their middle, clear of the whole lying body (he used to stand past their
            // head and walk through their shoulder), his horse behind him.
            var mid = opponent.Bone("Hips");
            var top = opponent.Bone("Head");
            Vector3 centre = mid != null ? new Vector3(mid.position.x, 0f, mid.position.z) : opponent.transform.position;
            Vector3 axis = top != null && mid != null ? top.position - mid.position : lane; axis.y = 0f;
            axis = axis.sqrMagnitude > 1e-4f ? axis.normalized : lane;
            Vector3 perp = Vector3.Cross(Vector3.up, axis);
            if (Vector3.Dot(perp, -lane) < 0f) perp = -perp; // his side of them (where he rode in from)
            float clear = Gap + 0.8f + opponent.height * 0.3f;
            float horseRoom = 1.2f + 0.9f * JoustLen;
            Vector3 Want(Vector3 d) => centre + d * clear;
            float Squeeze(Vector3 d) { Vector3 w = Want(d) + d * horseRoom; return (OnRingFloor(w, 0.9f * JoustLen) - w).magnitude; }
            if (Squeeze(-perp) + 0.05f < Squeeze(perp)) perp = -perp; // the side with room for him and his horse
            Vector3 stand = OnRingFloor(Want(perp), 0.6f);
            joustCarry = false;
            if (joustRide != null) { joustRide.saddle = null; joustRide.lance = null; joustRide.carry = null; joustRide.stop = null; }
            if (joustLance != null) { Destroy(joustLance.gameObject); joustLance = null; }
            transform.position = new Vector3(stand.x, transform.position.y, stand.z);
            if (body != null) { Vector3 to = centre - stand; to.y = 0f; if (to.sqrMagnitude > 1e-4f) body.rotation = Quaternion.LookRotation(to.normalized); }
            HasSuperShot = false;
            if (horse != null)
            {
                Vector3 to = centre - stand; to.y = 0f;
                Vector3 side = Vector3.Cross(Vector3.up, to.sqrMagnitude > 1e-4f ? to.normalized : lane);
                PoseHorse(OnRingFloor(stand + perp * 1.2f + side * 0.6f * JoustLen, 0.9f * JoustLen), to.sqrMagnitude > 1e-4f ? to : lane, 0f, 0f);
            }
        }

        /// After the slam they stay exactly where and how they lie: the finishing blow's turn toward him and its
        /// knockback swung and slid the lying body into him.
        private void JoustHoldLying()
        {
            if (opponent == null) return;
            opponent.knockVel = Vector3.zero;
            opponent.transform.position = joustLiePos;
            if (opponent.body != null) opponent.body.rotation = joustLieRot;
        }

        /// A tournament lance: gold point and hand guard, white and gold shaft, gripped at its origin, pointing +Z.
        private static Transform MakeLance(float size)
        {
            var root = new GameObject("Lance").transform;
            Color white = new Color(0.92f, 0.9f, 0.86f);
            GorillaThrownProp.MakePart(root, PrimitiveType.Cylinder, white, new Vector3(0f, 0f, -0.3f), new Vector3(0.07f, 0.35f, 0.07f), new Vector3(90f, 0f, 0f));
            GorillaThrownProp.MakePart(root, PrimitiveType.Cylinder, Gold, new Vector3(0f, 0f, 0.75f), new Vector3(0.13f, 0.55f, 0.13f), new Vector3(90f, 0f, 0f), 0.6f);
            GorillaThrownProp.MakePart(root, PrimitiveType.Cylinder, white, new Vector3(0f, 0f, 1.8f), new Vector3(0.1f, 0.5f, 0.1f), new Vector3(90f, 0f, 0f));
            GorillaThrownProp.MakePart(root, PrimitiveType.Cylinder, Gold, new Vector3(0f, 0f, 2.65f), new Vector3(0.07f, 0.35f, 0.07f), new Vector3(90f, 0f, 0f), 0.6f);
            GorillaThrownProp.MakePart(root, PrimitiveType.Capsule, Gold, new Vector3(0f, 0f, 3.1f), new Vector3(0.06f, 0.16f, 0.06f), new Vector3(90f, 0f, 0f), 0.7f);
            GorillaThrownProp.MakePart(root, PrimitiveType.Sphere, Gold, new Vector3(0f, 0f, 0.22f), new Vector3(0.34f, 0.34f, 0.16f), Vector3.zero, 0.6f); // hand guard
            root.localScale = Vector3.one * size;
            return root;
        }

        /// The movie's shots. Each beat has its own; the arena cuts straight to it.
        private void JoustShots(float t, Vector3 under, Vector3 hp, Vector3 lane, Vector3 s, float S)
        {
            Vector3 up = Vector3.up, me = joustMe;
            float h = height;
            if (t < JoustArrive)
                Shot(1, me + lane * 3.4f * S - s * 2.4f * S + up * 1.25f * S, me + s * 0.9f * S - lane * 1.6f * S + up * 1.1f * S, 44f); // he turns to watch his horse gallop up
            else if (t < JoustMount)
                Shot(2, me - s * 4.9f * S + lane * 1.3f * S + up * 1.4f * S, me + s * 1.0f * S + up * 1.25f * S, 42f); // climbing on, side on
            else if (t < JoustCharge)
                Shot(11, me + s * 2.0f * S + lane * 4.0f * S + s * 0.8f * S + up * 0.5f * S, me + s * 2.0f * S + up * 1.9f * S, 48f); // low, side on and a little ahead: the horse rears up over us (from behind the foe, v13, their legs filled a third of the frame)
            else if (t < JoustCharge + 0.55f)
                Shot(3, under - lane * 2.5f * S - s * 1.2f * S + up * 0.45f * S, hp + up * 1.6f * S, 42f); // low, the charge coming at us
            else if (t < JoustPass1End)
                Shot(4, under + lane * 3f * S - s * 4f * S + up * 2f * S, under + up * 1.1f * S - lane * 0.5f * S + s * 0.5f * S, 44f); // the first hit, from in front of them
            else if (t < JoustTurnEnd)
                Shot(5, under + lane * 4f * S - s * 9f * S + up * 4f * S, under + lane * 6f * S + up * 0.6f * S, 40f); // high: it wheels round
            else if (joustHits < 2 || moveElapsed - joustCarryAt < 0.4f)
            {
                // Side on at them, still, for the second charge: the lance's point comes into frame, catches them
                // at the belt and lifts them off their feet (over his shoulder, he hid the hit).
                if (joustShot != 6)
                {
                    Vector3 o = opponent.transform.position; o.y = 0f;
                    Vector3 hpf = hp; hpf.y = 0f;
                    Vector3 d = o - hpf, perp = d - lane * Vector3.Dot(d, lane); perp.y = 0f;
                    if (perp.sqrMagnitude < 0.04f) perp = -s;
                    perp.Normalize();
                    joustCam6 = o + perp * 6.5f * S - lane * 1.2f * S + up * 1.3f * S;
                    joustLook6 = o + up * opponent.height * 0.55f - lane * 0.8f * S;
                }
                Shot(6, joustCam6, joustLook6 + up * Mathf.Clamp01((moveElapsed - joustCarryAt) / 0.4f) * (joustHits >= 2 ? 1.2f * S : 0f), 46f);
            }
            else if (t < JoustPass2End + 0.45f)
            {
                // From the side: carried up high on the lance, the horse rearing under them.
                Vector3 p3 = under - lane * JoustBack * S * JoustRoom + s * (JoustSide * S - 2f * JoustTurnRadius * S);
                Vector3 at = Vector3.Lerp(p3 + up * 2.2f * S, opponent.transform.position, 0.6f);
                Shot(7, p3 - lane * 1.5f * S - s * 9f * S + up * 1.3f * S, at, 46f);
            }
            else if (t < JoustRearEnd)
            {
                // Low, looking up: the wind-up, them held high over the rearing horse.
                Vector3 p3 = under - lane * JoustBack * S * JoustRoom + s * (JoustSide * S - 2f * JoustTurnRadius * S);
                Shot(8, p3 - lane * 5.2f * S - s * 3.2f * S + up * 0.35f * S, p3 + up * 2.7f * S - lane * 0.6f * S, 50f);
            }
            else
            {
                // Down on the ground where they'll land: the whip down, the hit, the dust.
                Vector3 p3 = under - lane * JoustBack * S * JoustRoom + s * (JoustSide * S - 2f * JoustTurnRadius * S);
                Vector3 at = p3 - lane * 3.1f * S; at.y = 0f; // about where the tip comes down
                Shot(9, at - s * 5.2f * S - lane * 2.4f * S + up * 0.55f * S, Vector3.Lerp(at, p3, 0.3f) + up * 1.2f * S, 52f);
            }
        }

        private void Shot(int id, Vector3 pos, Vector3 look, float fov)
        {
            if (id != joustShot) { joustShot = id; MovieShotId++; }
            HasSuperShot = true;
            SuperShotPos = pos; SuperShotLook = look; SuperShotFov = fov;
            SuperFocus = look;
        }

        private void JoustCleanup()
        {
            HasSuperShot = false;
            joustCarry = false;
            if (joustRide != null) Destroy(joustRide);
            joustRide = null;
            if (joustLance != null) Destroy(joustLance.gameObject);
            joustLance = null;
            joustSaddle = null;
            if (joustSword) { var carried = GetComponentInChildren<GorillaHeldSword>(); if (carried != null) { carried.force = -1; carried.thrown = false; } joustSword = false; }
        }
    }
}
