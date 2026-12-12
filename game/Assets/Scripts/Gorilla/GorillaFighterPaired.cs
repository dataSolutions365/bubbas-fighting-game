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
            /// The victim's distance straight in front at the start, for two 1.7 m fighters (the recording's size).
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
            name = "GroundSlaps", text = "GROUND AND POUND!", apart = 1f,
            thuds = new[] { 22 }, blows = new[] { 46, 56, 66, 76, 86 }, thudDamage = 3f, blowDamage = 1.6f,
        };
        private static readonly PairedMove ChestSlam = new PairedMove
        {
            name = "ChestSlam", text = "CHEST SLAM!", apart = 0.9f, thuds = new[] { 28 }, thudDamage = 11f,
            endFrame = 86, // back on his feet; the recording then has a victory pose, arms thrown up at nothing
        };

        private PairedMove paired;
        private int pairedThuds, pairedBlows;
        private Vector3 pairedFrom, pairedThemAt;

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
            // Lined up as recorded: me where I stand, them straight in front (facing me, for most moves).
            float size = (height + v.height) * 0.5f / 1.7f;
            pairedFrom = transform.position;
            pairedThemAt = ClampToArena(pairedFrom + grabDir * m.apart * size);
            if (body != null) { body.localPosition = Vector3.zero; body.rotation = Quaternion.LookRotation(grabDir); }
            if (v.body != null) { v.body.localPosition = Vector3.zero; v.body.rotation = Quaternion.LookRotation(m.faceToFace ? -grabDir : grabDir); }
            // The recording already has the feet and bodies on the floor: no lifting or crouching on top of it.
            if (pose != null) { pose.free = true; pose.weight = 0f; pose.grip = 0f; }
            if (v.pose != null) { v.pose.free = true; v.pose.weight = 0f; }
            IsDucking = false;
            anim.Play("Paired" + m.name + "_A", false, 1f, true, 0.1f);
            v.anim.Play("Paired" + m.name + "_V", false, 1f, true, 0.1f);
            v.anim.Paused = false;
        }

        private void PairedTick(float t)
        {
            var v = opponent;
            var m = paired;
            transform.position = pairedFrom;
            // They're pulled to the spot over the blend into the move.
            v.transform.position = Vector3.Lerp(v.transform.position, pairedThemAt, Mathf.Clamp01(t / 0.1f));
            v.anim.Paused = false;
            string clip = "Paired" + m.name + "_A";
            float frame = anim.Progress * anim.Length(clip) * 30f;
            while (pairedThuds < m.thuds.Length && frame >= m.thuds[pairedThuds])
            {
                var hips = v.Bone("Hips");
                GrabHurt(v, m.thudDamage, pairedThuds == 0 ? m.text : null, hips != null ? hips.position : v.transform.position, true);
                pairedThuds++;
            }
            while (pairedBlows < m.blows.Length && frame >= m.blows[pairedBlows])
            {
                var head = v.Bone("Head");
                GrabHurt(v, m.blowDamage, null, head != null ? head.position : v.transform.position + Vector3.up * v.height, false);
                Hitstop(0.05f);
                pairedBlows++;
            }
            if (anim.Progress < 1f && (m.endFrame <= 0 || frame < m.endFrame)) return;
            FinishPaired();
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
            paired = null;
            if (pose != null) pose.free = false;
            if (v.pose != null) v.pose.free = false;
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
