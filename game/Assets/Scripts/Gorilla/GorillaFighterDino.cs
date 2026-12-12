using System;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// The dino's own moves: the Jaw Clamp Spin (his main attack: bite, hold on,
    /// spin round and fling), Horn Charge (black widow venom stuns), Horn Beam
    /// (his super move), Quake Slam and Tail Whirl.
    public partial class GorillaFighter
    {
        [Header("Dino")]
        [Tooltip("Seconds the black widow venom keeps the other fighter stunned after a Horn Charge.")]
        public float venomSeconds = 3f;
        [Tooltip("How long the Horn Beam fires.")]
        public float beamSeconds = 5f;
        [Tooltip("Damage per second while the other fighter is in the beam (times power).")]
        public float beamDamagePerSecond = 5.5f;
        [Tooltip("Degrees per second the beam can follow somebody who moves.")]
        public float beamTurnSpeed = 55f;

        /// who, what to show on screen
        public event Action<GorillaFighter, string> Said;
        /// The dino's jaws snapped shut on somebody: where (for the white bite flash).
        public event Action<GorillaFighter, Vector3> Bit;
        /// A foot (or the whole dino) came down hard on the floor: where, and whether it was a big one.
        public event Action<GorillaFighter, Vector3, bool> Stomped;
        /// Firing the Horn Beam right now (the camera shakes a little).
        public bool IsBeaming => sigActive && activeSig == Signature.HornBeam && wildPhase == 1;

        private static bool IsDinoSig(Signature s) => s == Signature.HornCharge || s == Signature.HornBeam || s == Signature.QuakeSlam || s == Signature.TailWhirl;

        private bool clamping;
        private float clampAngle;
        private Vector3 clampDir;
        private LineRenderer beam, beamCore;
        private GameObject hornGlow;
        private Vector3 beamAim;
        private bool inBeam;
        private float beamHurt, beamShownAt;

        // ----- Jaw Clamp Spin (U): bite, hold on, spin them round, fling them -----

        private bool IsClampMove(GorillaMove m) => m != null && m.clip == "JawClampSpin";
        /// The power move has a cooldown for some fighters: use the uppercut meanwhile.
        private GorillaMove PowerMove => Time.time >= ReadyAt(moves.power) ? moves.power : moves.uppercut;

        /// Where the jaws close on the other fighter: between his jaw and their chest.
        private Vector3 BitePoint()
        {
            var jaw = Bone("Jaw");
            Vector3 mouth = jaw != null ? jaw.position + Forward * 0.25f * scale : transform.position + Vector3.up * height * 0.6f + Forward * Radius;
            var chest = opponent != null ? opponent.Bone("Spine2") : null;
            return chest != null ? Vector3.Lerp(mouth, chest.position, 0.35f) : mouth;
        }

        /// Called on the hit frame of every dino move, whether it landed or not (landed: it hurt them).
        /// Bites flash white where the teeth meet and freeze a few frames; stomps and slams throw up dust.
        private void DinoStrikeFrame(GorillaMove m, bool landed)
        {
            if (fighterId != "dino" || m == null) return;
            if ((m.clip == "JawClampSpin" || m.clip == "PowerPunch") && landed && !opponent.lastBlocked)
            {
                Bit?.Invoke(this, BitePoint());
                Hitstop(0.13f);
                opponent.Hitstop(0.13f);
            }
            else if (m.clip == "FootStomp" || m.clip == "KickFront" || m.clip == "JumpSlam")
            {
                bool big = m.clip != "KickFront";
                var foot = m.limb != "" ? Bone(m.limb) : null;
                Vector3 at = foot != null ? foot.position : transform.position + Forward * Radius;
                if (flat) at.z = 0f;
                Stomped?.Invoke(this, new Vector3(at.x, 0f, at.z), big);
                // The floor jolts them: a little hop off their feet when the stomp lands on them.
                if (landed && !opponent.lastBlocked && !opponent.IsKO) opponent.popSpeed = Mathf.Max(opponent.popSpeed, big ? 2.6f : 1.6f);
            }
        }

        // ----- His head goes for them: the teeth reach the spot he bites -----

        private bool IsBite(GorillaMove m) => m != null && (m.clip == "JawClampSpin" || m.clip == "PowerPunch");
        private GorillaMove aimedMove;
        private float clampTipHeight;

        /// Inside his mouth, held on his head: between the front of the upper teeth (the snout's skin furthest
        /// forward) and the lower ones (the jaw's), a quarter of the way back toward the hinge. That's where a
        /// body ends up when the jaws shut on it.
        private void FindTeeth()
        {
            var head = Bone("Head");
            var jaw = Bone("Jaw");
            if (pose == null || head == null) return;
            pose.size = scale;
            Vector3 f = Forward;
            Vector3 upper = pose.Surface(f, 0f, head).At;
            Vector3 lower = jaw != null ? pose.Surface(f, 0f, jaw).At : upper;
            Vector3 mouth = (upper + lower) * 0.5f;
            if (jaw != null) mouth = Vector3.Lerp(mouth, jaw.position, 0.25f);
            pose.aimTip = GorillaBody.Anchor.On(head, mouth);
            pose.aimNeck = Bone("Neck");
            pose.aimHead = head;
        }

        /// During a bite his neck and head swing toward them, so the jaws snap shut on their body, not on air.
        /// While they're in his jaws he lifts his head, and they hang from his teeth.
        private void BiteAim()
        {
            if (pose == null || fighterId != "dino") return;
            if (clamping) return; // RunClamp aims
            if (!IsBite(Current) || opponent == null || Helpless)
            {
                aimedMove = null;
                pose.aimWeight = Mathf.MoveTowards(pose.aimWeight, 0f, 5f * Dt);
                return;
            }
            if (aimedMove != Current || !pose.aimTip.Ok) { aimedMove = Current; FindTeeth(); }
            // The nearest part of their upper body, at about the height of his mouth.
            var chest = opponent.Bone("Spine2");
            Vector3 c = chest != null ? chest.position : opponent.transform.position + Vector3.up * opponent.height * 0.6f;
            Vector3 spot = c - ToOpponent * opponent.Radius * 0.55f;
            float p = Progress;
            pose.aimAt = spot;
            pose.aimWeight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Current.hitAt * 0.4f, Current.hitAt, p))
                             * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Current.hitAt + 0.08f, Current.hitAt + 0.25f, p)));
        }

        private void StartClamp()
        {
            if (opponent == null || opponent.IsKO || opponent.Helpless || opponent.IsGrappling || !opponent.Seizable) return;
            clamping = true;
            clampAngle = 0f;
            clampDir = Forward;
            opponent.DropWeapon();
            opponent.GetHeld(this, lifted: true);
            // Hanging from his jaws, hunched round the bite and facing him (not the rolling Thrown clip).
            string hang = opponent.anim.Has("HitStomach") ? "HitStomach" : opponent.anim.Has("Dizzy") ? "Dizzy" : "Thrown";
            opponent.anim.Play(hang, false, 0.6f);
            Clamp(opponent);
            Said?.Invoke(this, (opponent.displayName ?? "THEM").ToUpper() + " IS IN HIS JAWS!");
        }

        /// While the bite holds: spin round once and carry them along at the jaw, then let go and fling.
        private void RunClamp(float p)
        {
            if (opponent == null || opponent.heldBy != this) { clamping = false; return; }
            // The spin starts just after the jaws shut (and the hit freeze), and he lets go as his head whips round.
            float from = Current.hitAt + 0.07f, to = 0.7f;
            float k = Mathf.Clamp01(Mathf.InverseLerp(from, to, p));
            clampAngle = Mathf.SmoothStep(0f, 360f, k);
            if (body != null) body.rotation = Quaternion.LookRotation(clampDir) * Quaternion.Euler(0f, clampAngle, 0f);
            var jaw = Bone("Jaw");
            Vector3 f = Forward;
            // held at the front of his teeth (the jaw bone is the hinge, about 0.45 m behind them)
            Vector3 at = (jaw != null ? jaw.position + f * 0.45f * scale : transform.position + Vector3.up * height * 0.6f) + f * (opponent.Radius * 0.8f + 0.1f * scale);
            opponent.transform.position = new Vector3(at.x, 0f, at.z);
            if (opponent.pose != null && opponent.pose.pinMine.Ok && opponent.pose.pinTo.Ok)
            {
                // Stand them where the bitten spot meets his mouth, so the pin only has to lift them.
                Vector3 miss = opponent.pose.pinTo.At - opponent.pose.pinMine.At;
                miss.y = 0f;
                opponent.transform.position = ClampToArena(opponent.transform.position + miss);
            }
            if (opponent.body != null)
            {
                opponent.body.rotation = Quaternion.LookRotation(-f);
                // The real height comes from the pin: they hang from his teeth wherever his head goes.
                opponent.body.localPosition = Vector3.zero;
            }
            if (pose != null && pose.aimTip.Ok)
            {
                // He lifts his head as he spins, hauling them off their feet.
                Vector3 tip = pose.aimTip.At;
                tip.y = clampTipHeight + 0.35f * scale * Mathf.Sin(k * Mathf.PI);
                pose.aimAt = tip + f * 0.3f * scale;
                pose.aimWeight = 0.7f; // some of his own thrashing still shows
            }
            if (p >= to) ReleaseClamp(true);
        }

        private void ReleaseClamp(bool fling)
        {
            clamping = false;
            if (pose != null) pose.aimWeight = 0f;
            if (opponent != null) opponent.ClearHands();
            if (body != null) body.rotation = Quaternion.LookRotation(clampDir);
            var victim = opponent;
            if (victim == null || victim.heldBy != this) return;
            victim.LetGo();
            Vector3 p = ClampToArena(transform.position + clampDir * (Gap + 0.25f * scale));
            if (flat) { p.z = 0f; transform.position = new Vector3(transform.position.x, 0f, 0f); }
            victim.transform.position = p;
            if (!fling) return;
            float dealt = victim.TakeHit(7f * Strength * power, true, 0.3f, transform.position, special: true);
            AddSpecial(dealt * moves.specialPerDamageDealt * 0.5f);
            victim.Knockback(clampDir, 7f);
            Hitstop(0.12f);
            victim.Hitstop(0.12f);
        }

        /// The jaws shut on them: the spot of their body nearest his teeth stays in his mouth, and they grab
        /// at his snout and lower jaw with both hands.
        private void Clamp(GorillaFighter v)
        {
            if (pose == null || v.pose == null) return;
            if (!pose.aimTip.Ok) FindTeeth();
            if (!pose.aimTip.Ok) return;
            v.pose.size = v.scale; pose.size = scale;
            Vector3 mouth = pose.aimTip.At;
            clampTipHeight = mouth.y;
            v.pose.pinMine = v.pose.Nearest(mouth, v.Bone("Neck"), v.Bone("Spine2"), v.Bone("Spine1"), v.Bone("LeftShoulder"), v.Bone("RightShoulder"), v.Bone("LeftArm"), v.Bone("RightArm"));
            v.pose.pinTo = GorillaBody.Anchor.On(pose.aimTip.bone, mouth);
            v.pose.pinBody = pose;
            v.pose.pin = 1f; // in his jaws from the moment they shut, never pulled in afterward
            // Hands: one on top of the snout, one under the lower jaw, prying.
            Vector3 f = Forward; f.y = 0f; f.Normalize();
            float hand = 0.03f * v.scale;
            var jaw = Bone("Jaw");
            v.pose.leftAt = pose.Surface(f * 0.6f + Vector3.up, hand, Bone("Head"));
            v.pose.rightAt = pose.Surface(f * 0.6f + Vector3.down, hand, jaw != null ? jaw : Bone("Head"));
            v.pose.elbowsOut = new Vector3(0.6f, -0.4f, 0f);
            v.pose.swap = 1f;
            v.pose.holding = pose;
            v.pose.holdLeft = v.pose.holdRight = 0.85f;
        }

        // ----- Venom: stunned, with red and black orbs going round the head -----

        public void Venom(float seconds)
        {
            MakeDizzy(seconds, 0f);
            if (stars == null) return;
            int i = 0;
            foreach (var r in stars.GetComponentsInChildren<Renderer>())
                r.material.color = i++ % 2 == 0 ? new Color(0.9f, 0.05f, 0.05f) : new Color(0.05f, 0.05f, 0.05f);
        }

        // ----- The specials -----

        private void StartDino()
        {
            wildPhase = wildCount = 0;
            wildAt = 0f;
            sigHit = false;
            inBeam = false;
            beamHurt = 0f;
            switch (activeSig)
            {
                case Signature.HornCharge:
                    Begin(new GorillaMove(anim.Has("HornCharge") ? "HornCharge" : moves.runClip, 1f));
                    anim.Play(Current.clip, true, 1.5f);
                    moveDuration = 30f;
                    break;
                case Signature.HornBeam:
                    Begin(new GorillaMove(anim.Has("HornBeam") ? "HornBeam" : moves.roar.clip, 0.9f));
                    moveDuration = 30f;
                    break;
                case Signature.QuakeSlam:
                    Begin(new GorillaMove(anim.Has("JumpSlam") ? "JumpSlam" : moves.slam.clip, 0.95f) { passThrough = true, solid = true, airFrom = 0.15f, airTo = 0.6f });
                    sigTarget = opponent != null ? opponent.transform.position : transform.position + Forward * 3f;
                    break;
                default: // Tail Whirl
                    Begin(new GorillaMove(anim.Has("TailSmack") ? "TailSmack" : moves.kick3.clip, 1.15f));
                    break;
            }
        }

        private void RunDino()
        {
            switch (activeSig)
            {
                case Signature.HornCharge: RunHornCharge(); break;
                case Signature.HornBeam: RunHornBeam(); break;
                case Signature.QuakeSlam: RunQuake(); break;
                default: RunTailWhirl(); break;
            }
        }

        /// Head down, horn first, straight at them. The horn's venom stuns.
        private void RunHornCharge()
        {
            if (!RushIn(10.5f * Mathf.Max(1f, scale * 0.8f), 0.4f * scale, 1.7f)) return;
            sigHit = true;
            var chest = opponent.Bone("Spine2");
            float dealt = opponent.TakeHit(11f * Strength * power, false, 0.3f, transform.position, special: true);
            AddSpecial(dealt * 0.5f);
            Hitstop(0.14f);
            opponent.Hitstop(0.14f);
            if (!opponent.IsKO)
            {
                opponent.Venom(venomSeconds);
                opponent.Knockback(ToOpponent, 2.5f);
                Said?.Invoke(this, "BLACK WIDOW VENOM! STUNNED!");
            }
            if (chest != null) WildHit?.Invoke(chest.position, 1);
            EndWild();
        }

        /// Charge the horn, then fire a beam from its tip for a few seconds.
        private void RunHornBeam()
        {
            var tip = Bone("HornTip");
            Vector3 from = tip != null ? tip.position : transform.position + Vector3.up * height;
            TurnToward(ToOpponent);
            if (wildPhase == 0)
            {
                // Charging: the horn glows brighter and brighter. A hit now stops it.
                float charge = Mathf.Clamp01(moveElapsed / Mathf.Max(0.1f, anim.Duration(Current.clip, Current.speed)));
                Glow(from, 0.15f + 0.4f * charge);
                if (charge < 1f) return;
                wildPhase = 1;
                wildAt = moveElapsed;
                if (anim.Has("HornBeamHold")) anim.Play("HornBeamHold", true, 1f);
                beamAim = TargetPoint() - from;
                Said?.Invoke(this, "HORN BEAM!");
            }
            float t = moveElapsed - wildAt;
            Vector3 want = TargetPoint() - from;
            beamAim = Vector3.RotateTowards(beamAim, want, beamTurnSpeed * Mathf.Deg2Rad * Dt, 0f);
            Vector3 dir = beamAim.normalized;
            if (flat) { dir.z = 0f; dir.Normalize(); }
            float length = 14f * scale;
            Vector3 end = from + dir * length;

            // Is the other fighter in the beam?
            bool hit = false;
            if (!opponent.IsKO && !opponent.Helpless)
            {
                Vector3 c = TargetPoint();
                float along = Vector3.Dot(c - from, dir);
                float off = Vector3.Distance(c, from + dir * along);
                hit = along > 0f && along < length && off < opponent.Radius + 0.3f * scale;
                if (hit) end = from + dir * along;
            }
            Glow(from, 0.55f + 0.05f * Mathf.Sin(t * 40f));
            Beam(from, end, t);
            if (hit) BurnInBeam(dir);
            else inBeam = false;
            if (t >= beamSeconds || opponent.IsKO) EndWild();
        }

        private Vector3 TargetPoint()
        {
            var chest = opponent.Bone("Spine2");
            return chest != null ? chest.position : opponent.transform.position + Vector3.up * opponent.height * 0.6f;
        }

        private void BurnInBeam(Vector3 dir)
        {
            bool guard = opponent.IsBlocking && opponent.Current == null && !opponent.GuardBroken;
            float d = beamDamagePerSecond * Strength * power * Dt * (guard ? moves.blockedSpecialDamage * 0.6f : 1f) * opponent.damageTakenMul;
            if (!inBeam && !guard) opponent.Venom(0.5f); // caught: stunned, whatever they were doing
            inBeam = true;
            sigHit = true;
            if (guard)
            {
                opponent.Guard = Mathf.Max(0f, opponent.Guard - 14f * Dt);
                if (opponent.Guard <= 0f)
                {
                    opponent.GuardBroken = true;
                    opponent.IsBlocking = false;
                    opponent.GuardBroke?.Invoke(opponent);
                }
            }
            else
            {
                opponent.stunnedUntil = Mathf.Max(opponent.stunnedUntil, Time.time + 0.45f);
                opponent.Knockback(new Vector3(dir.x, 0f, dir.z), 0.9f);
            }
            if (opponent.Health - d <= 0f)
            {
                opponent.TakeHit(d + 1f, true, 0f, transform.position, special: true);
                EndWild();
                return;
            }
            opponent.Health -= d;
            beamHurt += d;
            if (Time.time - beamShownAt < 0.25f) return;
            beamShownAt = Time.time;
            opponent.GotHit?.Invoke(opponent, beamHurt, guard);
            beamHurt = 0f;
        }

        private void Glow(Vector3 at, float size)
        {
            if (hornGlow == null)
            {
                hornGlow = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                hornGlow.name = "Horn glow";
                Destroy(hornGlow.GetComponent<Collider>());
                var mat = new Material(Shader.Find("Sprites/Default")) { color = new Color(1f, 0.82f, 0.35f, 0.85f) };
                hornGlow.GetComponent<Renderer>().material = mat;
            }
            hornGlow.transform.position = at;
            hornGlow.transform.localScale = Vector3.one * size * scale * 0.5f;
            float s = Mathf.PingPong(Time.time * 3f, 1f);
            hornGlow.GetComponent<Renderer>().material.color = Color.Lerp(new Color(1f, 0.85f, 0.3f, 0.85f), new Color(1f, 0.45f, 0.75f, 0.85f), s);
        }

        private void Beam(Vector3 from, Vector3 to, float t)
        {
            if (beam == null)
            {
                beam = NewLine("Horn beam", new Color(1f, 0.8f, 0.25f, 0.85f), new Color(1f, 0.35f, 0.7f, 0.75f));
                beamCore = NewLine("Horn beam core", new Color(1f, 1f, 0.9f, 1f), new Color(1f, 0.85f, 0.95f, 0.9f));
            }
            float w = (0.32f + 0.06f * Mathf.Sin(t * 30f)) * scale;
            foreach (var (l, k) in new[] { (beam, 1f), (beamCore, 0.4f) })
            {
                l.SetPosition(0, from);
                l.SetPosition(1, to);
                l.startWidth = w * 0.6f * k;
                l.endWidth = w * k;
            }
        }

        private LineRenderer NewLine(string name, Color a, Color b)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var l = go.AddComponent<LineRenderer>();
            l.material = new Material(Shader.Find("Sprites/Default"));
            l.positionCount = 2;
            l.useWorldSpace = true;
            l.startColor = a; l.endColor = b;
            l.numCapVertices = 6;
            l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return l;
        }

        /// Jump up and come down on them: the floor shakes and knocks them over.
        private void RunQuake()
        {
            float p = Progress;
            float up = Current.airFrom, down = Current.airTo;
            if (p > up && p < down && opponent != null)
            {
                sigTarget = Vector3.Lerp(sigTarget, opponent.transform.position, Dt * 4f);
                Vector3 goal = sigTarget - ToOpponent * (Gap + 0.2f * scale);
                Slide((goal - transform.position) * Mathf.Min(1f, Dt * 6f));
            }
            if (!sigHit && p >= down)
            {
                sigHit = true;
                Pounded?.Invoke(this);
                if (!opponent.IsKO && Distance <= 2.6f * scale && !(opponent.IsAirborne && !opponent.LowJump) && !opponent.IsDown)
                {
                    float dealt = opponent.TakeHit(16f * Strength * power, true, 0.4f, transform.position, special: true);
                    AddSpecial(dealt * 0.5f);
                    Hitstop(0.15f);
                    opponent.Hitstop(0.15f);
                }
            }
            if (p >= 1f) EndWild();
        }

        /// Spin round and smack them away with the tail.
        private void RunTailWhirl()
        {
            float p = Progress;
            if (!sigHit && p >= 0.45f)
            {
                sigHit = true;
                if (!opponent.IsKO && Distance <= 2.4f * scale && !(opponent.IsAirborne && !opponent.LowJump))
                {
                    float dealt = opponent.TakeHit(14f * Strength * power, true, 0.4f, transform.position, special: true);
                    AddSpecial(dealt * 0.5f);
                    if (!opponent.lastBlocked) opponent.Knockback(ToOpponent, 9f);
                    Hitstop(0.12f);
                    opponent.Hitstop(0.12f);
                }
            }
            if (p >= 1f) EndWild();
        }

        /// Takes the beam and glow away (also when he's hit while charging).
        private void DinoCleanup()
        {
            if (beam != null) Destroy(beam.gameObject);
            if (beamCore != null) Destroy(beamCore.gameObject);
            if (hornGlow != null) Destroy(hornGlow);
            beam = beamCore = null;
            hornGlow = null;
            inBeam = false;
        }

        private void ResetDino()
        {
            clamping = false;
            DinoCleanup();
        }
    }
}
