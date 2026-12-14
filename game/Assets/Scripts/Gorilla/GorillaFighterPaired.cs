using UnityEngine;

namespace Bubba.Gorilla
{
    /// Paired grabs: both fighters play the two halves of one motion-captured move (an attacker clip and the
    /// victim clip recorded with it), lined up at the distance and facing they were recorded at and kept in step,
    /// so hands, bodies and the floor meet the way they did in the recording.
    ///
    /// The clips come from a paid animation pack, retargeted onto each fighter on the build PC into
    /// Resources/&lt;fighter&gt;/Paired (kept out of this public repo, see .gitignore). They are named
    /// Paired&lt;Move&gt;_A (attacker) and Paired&lt;Move&gt;_V (victim). A pair of fighters without them uses the
    /// code-driven grabs instead.
    public partial class GorillaFighter
    {
        private sealed class PairedMove
        {
            public string name, text;
            /// Hips to hips at the start, victim straight in front, for two fighters with hips 0.95 m up (the size
            /// the clips were first fitted at); scaled by the real fighters' hip heights.
            public float apart;
            public bool faceToFace = true;
            /// Frames (30 a second) where a body hits the floor, and where a punch lands.
            public int[] thuds = new int[0], blows = new int[0];
            public float thudDamage, blowDamage;
            /// Where to stop, if the recording goes on past the useful part (0: play it to the end).
            public int endFrame;
        }

        // Frame numbers are from the recordings (first frame = 0).
        private static readonly PairedMove GroundPound = new PairedMove
        {
            name = "GroundSlaps", text = "GROUND AND POUND!", apart = 0.916f,
            thuds = new[] { 22 }, blows = new[] { 54, 65, 73, 83 }, thudDamage = 3f, blowDamage = 2f,
        };
        private static readonly PairedMove ChestSlam = new PairedMove
        {
            name = "ChestSlam", text = "CHEST SLAM!", apart = 0.817f, thuds = new[] { 27 }, thudDamage = 8f,
            blows = new[] { 71, 107 }, blowDamage = 2.5f, endFrame = 0, // a punch, then a two-fist hammer blow
        };

        /// The spear: a low charge, shoulder into the stomach, driven down onto the mat, then up (the pack's chest
        /// slam opening spliced straight onto its get-up on the build PC).
        private static readonly PairedMove Spear = new PairedMove
        {
            name = "Spear", text = "SPEAR!", apart = 0.817f, blows = new[] { 14 }, blowDamage = 4f,
            thuds = new[] { 27 }, thudDamage = 8f,
        };

        /// Jacke's Rag Doll Slam: clinch, hoist them upside down over his shoulder and drive them head-first
        /// into the mat behind him (the slam lands at frame 44).
        private static readonly PairedMove BackSlam = new PairedMove
        {
            name = "BackSlam", text = "RAG DOLL SLAM!", apart = 0.916f, thuds = new[] { 44 }, thudDamage = 24f,
        };

        /// Starts the recorded Rag Doll Slam from the special, if both fighters have it. False: use the code version.
        private bool TryPairedSlam()
        {
            var v = opponent;
            if (v == null || !HasPaired(BackSlam, v) || v.fighterId == "dino" || v.height > height * 1.2f) return false;
            sigActive = false;
            wildPhase = 0;
            Current = null;
            if (HammerDrawn) SetHammer(true, false); // hammer on his back: both hands for the lift
            v.DropWeapon();
            v.GetHeld(this, lifted: false);
            grabFrom = transform.position;
            grabDir = ToOpponent;
            grabApart = Distance;
            StartPaired(BackSlam);
            return true;
        }

        private PairedMove paired;
        private int pairedThuds, pairedBlows;
        private Vector3 pairedFrom, pairedThemAt;
        private float pairedSize = 1f;

        private bool HasPaired(PairedMove m, GorillaFighter v) =>
            m != null && anim.Has("Paired" + m.name + "_A") && v.anim.Has("Paired" + m.name + "_V");

        /// The recorded move for this follow-up, if both fighters have it.
        private PairedMove PickPaired(Grab g, GorillaFighter v)
        {
            if (fighterId == "dino" || v.fighterId == "dino") return null;
            PairedMove m = g == Grab.Takedown || g == Grab.Climb ? GroundPound
                         : g == Grab.Throw ? (HasPaired(Spear, v) ? Spear : ChestSlam)
                         : null;
            return HasPaired(m, v) ? m : null;
        }

        private void StartPaired(PairedMove m)
        {
            var v = opponent;
            paired = m;
            pairedThuds = pairedBlows = 0;
            grab = Grab.Paired;
            grabAt = Time.time;
            grabStep = 0;
            ClearHands();
            v.ClearHands();
            // Lined up as recorded: me where I stand, them straight in front (facing me, for most moves), hips
            // m.apart apart (both recordings start from the same standing pose; see PairedTick).
            if (body != null) { body.localPosition = Vector3.zero; body.rotation = Quaternion.LookRotation(grabDir); }
            if (v.body != null) { v.body.localPosition = Vector3.zero; v.body.rotation = Quaternion.LookRotation(m.faceToFace ? -grabDir : grabDir); }
            pairedSize = (HipsUp(this) + HipsUp(v)) * 0.5f / 0.95f;
            // Both recordings were made by two people of the same size, each played back at its own fighter's size, so a
            // big one on a small one would travel different distances and drift apart (Megaton on Chrome Sea ended 2 m
            // away). Each one's travel is scaled to the pair's shared size instead.
            pairedK = pairedSize * 0.95f / Mathf.Max(0.1f, HipsUp(this));
            pairedTheirK = pairedSize * 0.95f / Mathf.Max(0.1f, HipsUp(v));
            // Where both roots go over the blend into the move: hips m.apart apart along the grab line, each moving
            // half of the difference (so neither slides far), worked out once here.
            Vector3 mid = (transform.position + v.transform.position) * 0.5f;
            float half = m.apart * pairedSize * 0.5f;
            pairedMe0 = pairedFrom = transform.position;
            pairedThem0 = pairedThemAt = v.transform.position;
            pairedMeTo = new Vector3(mid.x, transform.position.y, mid.z) - grabDir * half;
            pairedThemTo = new Vector3(mid.x, v.transform.position.y, mid.z) + grabDir * half;
            pairedHips = HipsOffset(this);
            pairedTheirHips = HipsOffset(v);
            // The recording already has the feet and bodies on the floor: no lifting or crouching on top of it.
            if (pose != null) { pose.free = true; pose.weight = 0f; pose.grip = 0f; }
            if (v.pose != null) { v.pose.free = true; v.pose.weight = 0f; }
            // Recorded empty-handed: swords (held props) are hidden for it.
            HideSwords(this);
            HideSwords(v);
            IsDucking = false;
            anim.Play("Paired" + m.name + "_A", false, 1f, true, 0.16f);
            v.anim.Play("Paired" + m.name + "_V", false, 1f, true, 0.16f);
            v.anim.Paused = false;
        }

        private void PairedTick(float t)
        {
            var v = opponent;
            var m = paired;
            // Over the start, both roots ease to their recorded spots (fixed at the start, not re-aimed from the
            // moving hips); then the spots stay put and the recordings carry the bodies.
            float s = Mathf.SmoothStep(0f, 1f, t / 0.25f);
            pairedFrom = Vector3.Lerp(pairedMe0, pairedMeTo, s);
            pairedThemAt = Vector3.Lerp(pairedThem0, pairedThemTo, s);
            // Each root rides along under its body (the recordings carry the travel in the hips), so the camera,
            // the ring and the next move know where the fighters really are.
            RideAlong(this, pairedFrom, pairedHips, pairedK);
            RideAlong(v, pairedThemAt, pairedTheirHips, pairedTheirK);
            v.anim.Paused = false;
            string clip = "Paired" + m.name + "_A";
            float frame = anim.Progress * anim.Length(clip) * 30f;
            while (pairedThuds < m.thuds.Length && frame >= m.thuds[pairedThuds])
            {
                var hips = v.Bone("Hips");
                GrabHurt(v, m.thudDamage, pairedThuds == 0 ? m.text : null, hips != null ? hips.position : v.transform.position, true, freeze: false);
                pairedThuds++;
            }
            while (pairedBlows < m.blows.Length && frame >= m.blows[pairedBlows])
            {
                var head = v.Bone("Head");
                // No freeze on the blows: the recording already has the impact in it, and stopping it reads as a hitch.
                GrabHurt(v, m.blowDamage, null, head != null ? head.position : v.transform.position + Vector3.up * v.height, false);
                pairedBlows++;
            }
            if (anim.Progress < 1f && (m.endFrame <= 0 || frame < m.endFrame)) return;
            FinishPaired();
        }

        private float pairedK = 1f, pairedTheirK = 1f;
        private Vector3 pairedHips, pairedTheirHips, pairedMe0, pairedThem0, pairedMeTo, pairedThemTo;
        private readonly System.Collections.Generic.List<Renderer> pairedHidden = new System.Collections.Generic.List<Renderer>();
        /// After a paired move: where the hips were drawn when it ended, the facing it ended with, and when.
        private Vector3 settleHips;
        private Quaternion settleTurn;
        private float settleAt;
        private bool settling;
        private float slowLaneUntil;
        private const float SettleTime = 0.3f;

        private static void Settle(GorillaFighter f, Vector3 hipsWas, Quaternion turnWas)
        {
            if (f == null || f.body == null) return;
            f.settleHips = hipsWas;
            f.settleTurn = turnWas;
            f.settleAt = Time.time;
            f.settling = true;
            f.slowLaneUntil = Time.time + 0.8f;

        }

        /// Each frame after the animation has posed the body: the hips are drawn where the move left them at first
        /// and slide over to where the next pose puts them (measured from the real hips bone, so no blend maths can
        /// add a second offset). The facing holds still meanwhile, then turns toward the other fighter as usual.
        private void LateUpdate()
        {
            if (settling) SettleLate();
            MountFix();
            ZincLate();
        }

        private void SettleLate()
        {
            var hips = Bone("Hips");
            if (body == null || hips == null) { settling = false; return; }
            float e = Mathf.Clamp01((Time.time - settleAt) / SettleTime);
            e = e * e * (3f - 2f * e); // starts and ends at rest: no kick on the hand-off frame
            body.rotation = settleTurn;
            body.localPosition = Vector3.zero;
            if (pose != null) pose.Settle(); // the body's own finishing touches first, then measure the hips
            Vector3 local = hips.position - body.position;
            // Flat: from where the move left the hips toward straight over the root, with the next pose's own hips
            // offset faded in late (it swings while the poses blend). Height: from where it was to the new pose's.
            Vector3 to = settleHips - transform.position;
            Vector3 off = to * (1f - e) + local * (e * e - 1f);
            off.y = (to.y - local.y) * (1f - e);
            body.localPosition = off;
            if (e >= 1f) settling = false;
        }

        /// True while a body is still sliding onto its root after a paired move (its root jumped; it didn't).
        public bool IsSettling => settling;

        /// This frame's late fixes now (the grab recorder films before LateUpdate runs).
        public void LateFix()
        {
            if (settling) SettleLate();
            else if (pose != null) pose.Settle();
            MountFix();
        }

        /// How high the hips stand above the root.
        private static float HipsUp(GorillaFighter f)
        {
            var hips = f.Bone("Hips");
            return hips != null ? hips.position.y - f.transform.position.y - (f.body != null ? f.body.localPosition.y : 0f) : f.height * 0.55f;
        }

        /// Where the hips are drawn relative to the body (the animation's own offset).
        private static Vector3 HipsOffset(GorillaFighter f)
        {
            var hips = f.Bone("Hips");
            return hips != null && f.body != null ? hips.position - f.body.position : Vector3.zero;
        }

        /// Moves the root by how far the hips have travelled (flat) and the body back by the same: the body is
        /// drawn exactly where the recording puts it, and the root stays under it.
        private static void RideAlong(GorillaFighter f, Vector3 anchor, Vector3 hips0, float k = 1f)
        {
            if (f.body == null) return;
            Vector3 d = HipsOffset(f) - hips0;
            d.y = 0f;
            f.transform.position = anchor + d * k;
            f.body.localPosition = -d;
        }

        private void HideSwords(GorillaFighter f)
        {
            foreach (var r in f.GetComponentsInChildren<Renderer>())
                if (r.enabled && r.name.IndexOf("Sword", System.StringComparison.OrdinalIgnoreCase) >= 0) { r.enabled = false; pairedHidden.Add(r); }
        }

        /// Undoes what a paired move changed (also when one is cut short).
        private void EndPaired()
        {
            if (paired == null) return;
            paired = null;
            foreach (var r in pairedHidden) if (r != null) r.enabled = true;
            pairedHidden.Clear();
            if (pose != null) pose.free = false;
            if (body != null) body.localPosition = Vector3.zero;
            if (opponent == null) return;
            if (opponent.pose != null) opponent.pose.free = false;
            if (opponent.body != null) opponent.body.localPosition = Vector3.zero;
        }

        /// Puts each fighter's root where the recording left its body, then hands back to the normal moves.
        private void FinishPaired()
        {
            var v = opponent;
            Vector3 Flat(Vector3 p, GorillaFighter f) => new Vector3(p.x, f.transform.position.y, p.z);
            var hips = Bone("Hips");
            var theirHips = v.Bone("Hips");
            var theirHead = v.Bone("Head");
            Vector3 me = hips != null ? Flat(hips.position, this) : transform.position;
            Vector3 them = theirHips != null ? Flat(theirHips.position, v) : v.transform.position;
            // Lying with the feet toward where the body faces (how the lying and get-up clips are made).
            Vector3 feet = theirHips != null && theirHead != null ? theirHips.position - theirHead.position : -grabDir;
            feet.y = 0f;
            Vector3 myHipsWas = hips != null ? hips.position : transform.position;
            Vector3 theirHipsWas = theirHips != null ? theirHips.position : v.transform.position;
            Quaternion myTurn = body != null ? body.rotation : Quaternion.identity;
            EndPaired();
            transform.position = ClampToArena(me);
            v.transform.position = ClampToArena(them);
            // The one lying down cuts to the lying pose (turned the way those clips lie) and the one standing blends
            // into the stance with the facing the move ended with; both bodies then slide onto their roots from
            // exactly where the recording left their hips (SettleLate).
            Quaternion theirTurn = v.body != null ? v.body.rotation : Quaternion.identity;
            if (v.body != null && feet.sqrMagnitude > 1e-4f) theirTurn = Quaternion.LookRotation(feet.normalized);
            v.LieOnBack(0f);
            Settle(v, theirHipsWas, theirTurn); // (before getting up starts, so it fades in: see StartBlend)
            LeaveLying(v);
            EndGrab();
            Settle(this, myHipsWas, myTurn);
        }
    }
}
