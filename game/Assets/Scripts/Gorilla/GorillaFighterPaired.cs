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
            name = "ChestSlam", text = "CHEST SLAM!", apart = 0.62f, thuds = new[] { 27 }, thudDamage = 8f,
            blows = new[] { 71, 107 }, blowDamage = 2.5f, endFrame = 0, // a punch, then a two-fist hammer blow
        };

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
                         : g == Grab.Throw ? ChestSlam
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
            pairedFrom = transform.position;
            pairedThemAt = v.transform.position;
            pairedHips = HipsOffset(this);
            pairedTheirHips = HipsOffset(v);
            // The recording already has the feet and bodies on the floor: no lifting or crouching on top of it.
            if (pose != null) { pose.free = true; pose.weight = 0f; pose.grip = 0f; }
            if (v.pose != null) { v.pose.free = true; v.pose.weight = 0f; }
            // Recorded empty-handed: swords (held props) are hidden for it.
            HideSwords(this);
            HideSwords(v);
            IsDucking = false;
            anim.Play("Paired" + m.name + "_A", false, 1f, true, 0.1f);
            v.anim.Play("Paired" + m.name + "_V", false, 1f, true, 0.1f);
            v.anim.Paused = false;
        }

        private void PairedTick(float t)
        {
            var v = opponent;
            var m = paired;
            // Over the blend into the move (both start from the same standing pose), their hips are pulled to the
            // recorded spot in front of mine; then the spot stays put and the recordings carry the bodies.
            var myHips = Bone("Hips");
            var theirHips = v.Bone("Hips");
            if (t < 0.12f && myHips != null && theirHips != null)
            {
                Vector3 shift = myHips.position + grabDir * m.apart * pairedSize - theirHips.position;
                shift.y = 0f;
                pairedThemAt += shift * 0.5f;
            }
            // Each root rides along under its body (the recordings carry the travel in the hips), so the camera,
            // the ring and the next move know where the fighters really are.
            RideAlong(this, pairedFrom, pairedHips);
            RideAlong(v, pairedThemAt, pairedTheirHips);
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

        private Vector3 pairedHips, pairedTheirHips;
        private readonly System.Collections.Generic.List<Renderer> pairedHidden = new System.Collections.Generic.List<Renderer>();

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
        private static void RideAlong(GorillaFighter f, Vector3 anchor, Vector3 hips0)
        {
            if (f.body == null) return;
            Vector3 d = HipsOffset(f) - hips0;
            d.y = 0f;
            f.transform.position = anchor + d;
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
            EndPaired();
            transform.position = ClampToArena(me);
            v.transform.position = ClampToArena(them);
            if (v.body != null && feet.sqrMagnitude > 1e-4f) v.body.rotation = Quaternion.LookRotation(feet.normalized);
            // Cut (no blend) to poses whose bodies sit on their roots: a blend would draw the moved root plus the
            // recording's own offset for a moment.
            v.LieOnBack(0f);
            LeaveLying(v);
            EndGrab();
            if (body != null && v != null) body.rotation = Quaternion.LookRotation(ToOpponent);
            anim.Play(anim.CurrentClip ?? "Idle", true, 1f, true, 0f);
        }
    }
}
