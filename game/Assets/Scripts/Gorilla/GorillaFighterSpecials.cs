using System;
using System.Collections.Generic;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// Specials that belong to one fighter: the hedgehog's punch flurry and
    /// spiky ball, and the hits that send somebody into another arena (the
    /// gorilla's Arena Smash and the hedgehog's Speed Kick).
    public partial class GorillaFighter
    {
        /// attacker, 0 = the hit lands and they fly off, 1 = change the arena now, 2 = they hit the floor there
        public event Action<GorillaFighter, int> Travelled;
        /// Hitting somebody into another arena.
        public bool IsTravelling => sigActive && IsArenaHit(activeSig) && wildPhase > 1;

        private static readonly string[] Punches = { "Jab", "Cross", "BodyJab", "Hook", "BodyCross" };
        private GameObject ball;
        private readonly List<Renderer> hidden = new List<Renderer>();
        private int ballPasses;

        private static bool IsArenaHit(Signature s) => s == Signature.ArenaSmash || s == Signature.SpeedKick;
        private static bool IsWild(Signature s) => s != Signature.None && s != Signature.SkyPound && s != Signature.DizzyDash;

        public static Signature SignatureFor(string abilityId) => abilityId switch
        {
            "arena-smash" => Signature.ArenaSmash,
            "speed-kick" => Signature.SpeedKick,
            "punch-flurry" => Signature.Flurry,
            "spiky-ball" => Signature.SpikyBall,
            "quake-slam" => Signature.QuakeSlam,
            "tail-whirl" => Signature.TailWhirl,
            "whirlwind" => Signature.Whirlwind,
            "sky-cutter" => Signature.SkyCutter,
            "shuriken" => Signature.Shuriken,
            "hurricane-kick" => Signature.HurricaneKick,
            "fire-tornado" => Signature.FireTornado,
            "saw-frenzy" => Signature.SawFrenzy,
            "frisbee-saws" => Signature.FrisbeeSaws,
            "gatling-arms" => Signature.GatlingArms,
            "magnet-pull" => Signature.MagnetPull,
            "rocket-stomp" => Signature.RocketStomp,
            "magma-lunge" => Signature.MagmaLunge,
            "flame-wave" => Signature.FlameWave,
            "chrome-whip" => Signature.ChromeWhip,
            "mercury-geyser" => Signature.MercuryGeyser,
            "frost-nova" => Signature.FrostNova,
            "blizzard" => Signature.Blizzard,
            "knights-riposte" => Signature.KnightsRiposte,
            "javelin-rain" => Signature.JavelinRain,
            "piston-punch" => Signature.PistonPunch,
            "megaton-drop" => Signature.MegatonDrop,
            _ => Signature.None,
        };

        /// The special being used has already done its thing.
        private bool SpecialLanded => !sigActive ? !roarPending && hitDone
            : sigHit || wildPhase > 0 || (activeSig == Signature.DizzyDash && dizzyTried) || (activeSig == Signature.SpikyBall && ballPasses > 0);

        /// A special that never reached anybody gives back half the meter.
        private void Missed()
        {
            Refund();
            EndWild();
        }

        /// Runs at the other fighter. True once close enough to hit. Ends the special if they block or get away.
        private bool RushIn(float speed, float close, float seconds)
        {
            TurnToward(ToOpponent);
            Slide(ToOpponent * Mathf.Min(speed * Dt, Mathf.Max(0f, Distance - Gap)));
            if (moveElapsed > seconds) { Missed(); return false; }
            if (Distance > Gap + close || opponent.Helpless || !opponent.Seizable || opponent.IsDown || (opponent.IsAirborne && !opponent.LowJump)) return false;
            return !Guarded();
        }

        private bool Guarded()
        {
            if (!opponent.IsBlocking || opponent.Current != null) return false;
            opponent.TakeHit(20f * power, false, 0f, transform.position, special: true);
            EndWild();
            return true;
        }

        // ----- Hedgehog: a blur of punches -----

        private void RunFlurry()
        {
            const int hits = 12;
            const float gapTime = 0.085f;
            float t = moveElapsed;
            if (wildPhase == 0)
            {
                if (!RushIn(11f, 0.2f, 1.2f)) return;
                opponent.GetHeld(this, lifted: false);
                transform.position = ClampToArena(opponent.transform.position - ToOpponent * (Gap + 0.3f)); // room for the fists
                wildPhase = 1;
                wildAt = t;
            }
            if (wildPhase == 1)
            {
                TurnToward(ToOpponent);
                if (t < wildAt + wildCount * gapTime) return;
                if (wildCount >= hits)
                {
                    wildPhase = 2;
                    wildAt = t;
                    anim.Play("Uppercut", false, 1.7f);
                    return;
                }
                anim.Play(Punches[wildCount % Punches.Length], false, 3.6f);
                anim.Skip(0.12f, keepBlend: true);
                opponent.anim.Play(wildCount % 3 == 0 ? "HitHead" : wildCount % 3 == 1 ? "HitStomach" : "HitRib", false, 2f);
                var chest = opponent.Bone(wildCount % 2 == 0 ? "Spine2" : "Spine1");
                WildDamage(1.2f, (chest != null ? chest.position : opponent.transform.position + Vector3.up) - ToOpponent * opponent.Radius * 0.7f);
                return;
            }
            float p = (t - wildAt) / Mathf.Max(0.05f, anim.Duration("Uppercut", 1.7f));
            if (p >= 0.3f && opponent.heldBy == this)
            {
                opponent.LetGo();
                opponent.TakeHit(7f * Strength * power, true, 0.3f, transform.position, special: true);
                opponent.Knockback(ToOpponent, 6f);
                Hitstop(0.12f);
                opponent.Hitstop(0.12f);
            }
            if (p >= 0.9f) EndWild();
        }

        // ----- Hedgehog: curl up and roll right through them, three times -----

        private void RunBall()
        {
            const float curl = 0.22f, speed = 13f;
            if (moveElapsed < curl) { TurnToward(ToOpponent); return; }
            if (ball == null)
            {
                ball = SpikyBall(height * 0.27f);
                ball.transform.SetParent(transform, false);
                ball.transform.localPosition = Vector3.up * height * 0.33f;
                foreach (var r in GetComponentsInChildren<Renderer>())
                    if (r is SkinnedMeshRenderer && r.enabled) { r.enabled = false; hidden.Add(r); }
                wildDir = ToOpponent;
                if (flat) wildDir = Vector3.right * (wildDir.x < 0f ? -1f : 1f);
                ballPasses = 0;
                sigHit = false;
            }
            transform.position = ClampToArena(transform.position + wildDir * speed * Dt);
            ball.transform.Rotate(Vector3.Cross(Vector3.up, wildDir), speed / (height * 0.27f) * Mathf.Rad2Deg * Dt * 0.6f, Space.World);
            Vector3 d = opponent.transform.position - transform.position; d.y = 0f;
            if (!sigHit && d.magnitude < Gap + 0.1f && !opponent.Helpless && !(opponent.IsAirborne && !opponent.LowJump))
            {
                sigHit = true;
                if (Guarded()) return;
                bool last = ballPasses == 2;
                opponent.TakeHit((last ? 8f : 6f) * Strength * power, last, 0.2f, transform.position, special: true);
                Hitstop(0.05f);
            }
            // Past them, or at the end of the arena: turn around and roll back.
            bool wall = Mathf.Abs(transform.position.x) >= arenaHalfWidth - 0.05f && transform.position.x * wildDir.x > 0f;
            if (!(Vector3.Dot(d, wildDir) < -(Gap + 0.9f) || wall) && moveElapsed < 3.5f) return;
            wildDir = -wildDir;
            sigHit = false;
            if (++ballPasses >= 3 || moveElapsed >= 3.5f) EndWild();
        }

        private void Uncurl()
        {
            DinoCleanup();
            SuperCleanup();
            NewcomerCleanup();
            if (ball != null) Destroy(ball);
            ball = null;
            foreach (var r in hidden) if (r != null) r.enabled = true;
            hidden.Clear();
        }

        /// A dark ball with spikes sticking out all over.
        private static GameObject SpikyBall(float radius)
        {
            const int spikes = 90;
            var v = new List<Vector3>(); var t = new List<int>(); var c = new List<int>();
            for (int i = 0; i < spikes; i++)
            {
                // Spread evenly over the ball.
                float y = 1f - 2f * (i + 0.5f) / spikes, r = Mathf.Sqrt(1f - y * y), a = i * 2.399963f;
                var up = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                var side = Vector3.Cross(up, Mathf.Abs(up.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                var other = Vector3.Cross(up, side);
                for (int k = 0; k < 4; k++)
                {
                    float b0 = k * Mathf.PI / 2f, b1 = b0 + Mathf.PI / 2f;
                    c.Add(v.Count); c.Add(v.Count + 1); c.Add(v.Count + 2);
                    v.Add(up * radius * 0.9f + (side * Mathf.Cos(b0) + other * Mathf.Sin(b0)) * radius * 0.17f);
                    v.Add(up * radius * 1.5f);
                    v.Add(up * radius * 0.9f + (side * Mathf.Cos(b1) + other * Mathf.Sin(b1)) * radius * 0.17f);
                }
            }
            // Both sides of every triangle, so it can't come out inside out.
            for (int i = 0; i < c.Count; i += 3) { t.Add(c[i]); t.Add(c[i + 1]); t.Add(c[i + 2]); }
            int n = v.Count;
            v.AddRange(v.ToArray());
            for (int i = 0; i < c.Count; i += 3) { t.Add(n + c[i + 2]); t.Add(n + c[i + 1]); t.Add(n + c[i]); }
            var mesh = new Mesh();
            mesh.SetVertices(v); mesh.SetTriangles(t, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            var root = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            root.name = "Spiky ball";
            Destroy(root.GetComponent<Collider>());
            root.transform.localScale = Vector3.one * radius * 2f;
            root.GetComponent<Renderer>().material.color = new Color(0.16f, 0.12f, 0.09f);
            var quills = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(quills.GetComponent<Collider>());
            quills.GetComponent<MeshFilter>().mesh = mesh;
            quills.GetComponent<Renderer>().material.color = new Color(0.5f, 0.4f, 0.28f);
            quills.transform.SetParent(root.transform, false);
            quills.transform.localScale = Vector3.one / (radius * 2f);
            return root;
        }

        // ----- A punch or kick so hard it sends them into another arena -----

        private void RunArenaHit()
        {
            bool kick = activeSig == Signature.SpeedKick;
            string clip = kick ? (anim.Has("FlyingKick") ? "FlyingKick" : anim.Has("SpinKick") ? "SpinKick" : "FrontKick") : "PowerPunch";
            float speed = kick ? 2f : 1.35f, lands = kick ? 0.6f : 0.5f;
            float t = moveElapsed;
            if (wildPhase == 0)
            {
                if (!RushIn(kick ? 16f : 8f, kick ? 0.5f : 0.35f, kick ? 1.4f : 2f)) return;
                wildPhase = 1;
                wildAt = t;
                opponent.GetHeld(this, lifted: false);
                opponent.anim.Play("HitHead", false, 0.5f);
                anim.Play(clip, false, speed);
                if (kick) anim.Skip(0.3f, keepBlend: true);
                return;
            }
            if (wildPhase == 1)
            {
                TurnToward(ToOpponent);
                if (anim.Progress < lands) return;
                wildPhase = 2;
                wildAt = t;
                wildDir = flat ? Vector3.right * (opponent.transform.position.x < transform.position.x ? -1f : 1f) : ToOpponent;
                opponent.DropWeapon();
                var chest = opponent.Bone("Spine2");
                WildDamage(10f, chest != null ? chest.position : opponent.transform.position + Vector3.up);
                if (opponent.pose != null) opponent.pose.free = true;
                opponent.anim.Play(opponent.anim.Has("KnockDown") ? "KnockDown" : "HitHead", false, 0.8f);
                Hitstop(0.16f);
                opponent.Hitstop(0.16f);
                Travelled?.Invoke(this, 0);
                return;
            }
            if (wildPhase == 2)
            {
                // Off they go.
                opponent.transform.position += (wildDir * 19f + Vector3.up * 3.5f) * Dt;
                if (opponent.body != null) opponent.body.Rotate(-200f * Dt, 0f, 0f, Space.Self);
                if (t < wildAt + 0.75f) return;
                wildPhase = 3;
                wildAt = t;
                wildSpot = wildDir * 1.6f;
                // Out of sight for a moment, then a big leap in from outside, high over the edge of the
                // arena (over the flames in the volcano), landing well inside it.
                transform.position = -wildDir * 30f;
                Travelled?.Invoke(this, 1);
                FaceAlong(wildDir);
                opponent.FaceAlong(-wildDir);
                anim.Play(anim.Has(moves.runClip) ? moves.runClip : moves.walkClip, true, 2f);
            }
            const float fall = 0.6f, runIn = 0.75f;
            float k = (t - wildAt) / fall;
            if (wildPhase == 3)
            {
                // Through the air into the new place.
                opponent.transform.position = Vector3.Lerp(wildSpot - wildDir * 6f + Vector3.up * 2.2f, wildSpot, k) + Vector3.up * 0.7f * 4f * Mathf.Clamp01(k) * Mathf.Clamp01(1f - k);
                // A backward somersault. The animation is already lying down, so it ends level with the floor.
                if (opponent.body != null) opponent.body.rotation = Quaternion.LookRotation(-wildDir) * Quaternion.Euler(Mathf.Lerp(330f, 0f, k * 1.15f), 0f, 0f);
                // The one who did it leaps in after them: from outside the arena, high over the edge, down
                // onto their feet inside (never on the edge or in the fire round it).
                float jk = Mathf.Clamp01((k - 0.35f) / 0.65f);
                if (jk > 0f)
                {
                    if (!leaping)
                    {
                        leaping = true;
                        if (anim.Has("JumpAttack")) anim.Play("JumpAttack", false, anim.Length("JumpAttack") / (fall * 0.65f * 1.2f));
                    }
                    Vector3 from = -wildDir * (arenaHalfWidth + 1.5f), to = ArrivalSpot();
                    transform.position = Vector3.Lerp(from, to, jk);
                    if (body != null) body.localPosition = Vector3.up * (2.6f * scale * (1f - jk) + 1.4f * scale * 4f * jk * (1f - jk));
                    FaceAlong(wildDir);
                }
                if (k < 1f) return;
                leaping = false;
                opponent.transform.position = wildSpot;
                opponent.LetGo();
                wildPhase = 4;
                wildAt = t;
                transform.position = ArrivalSpot();
                if (body != null) body.localPosition = Vector3.zero;
                Travelled?.Invoke(this, 2);
                opponent.TakeHit(6f * Strength * power, true, 0f, transform.position, special: true);
                return;
            }
            // Landed: a moment to stand up straight, then back to the fight.
            transform.position = ArrivalSpot();
            if (t > wildAt + runIn * 0.5f) EndWild();
        }

        private bool leaping;

        /// Where the one who did it lands after leaping in: a few steps from them, always well inside the arena.
        private Vector3 ArrivalSpot()
        {
            Vector3 p = wildSpot - wildDir * 3.4f;
            float m = Mathf.Max(0.5f, arenaHalfWidth - 1.2f);
            return new Vector3(Mathf.Clamp(p.x, -m, m), 0f, Mathf.Clamp(p.z, -m, m));
        }

        private void FaceAlong(Vector3 dir)
        {
            if (body != null) body.rotation = Quaternion.LookRotation(dir);
        }

        /// Told by the arena when everybody is somewhere else all of a sudden.
        public void NewPlace()
        {
            held = null;
            iceVel = knockVel = Vector3.zero;
            if (weapon != null && !HasWeapon) SetHammer(true, false); // a dropped hammer comes along
        }
    }
}
