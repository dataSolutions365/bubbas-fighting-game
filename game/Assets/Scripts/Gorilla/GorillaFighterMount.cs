using UnityEngine;

namespace Bubba.Gorilla
{
    /// The recorded ground-and-pound and chest slam end with the attacker kneeling astride the one on the floor. The
    /// recordings were made by two people of the same size: with a bigger attacker (Megaton) his kneeling hips come
    /// out too high and too far up the body, so his groin was in the other one's face. While he is down on them this
    /// moves his body back along theirs until his hips are over their stomach (a third of the way from the bottom
    /// of the ribs to the neck at most), lowers him until his hips sit just above their chest, and spreads his knees
    /// out to the sides by as much as he was lowered, so his knees stay on the mat instead of sinking into it.
    public partial class GorillaFighter
    {
        private Vector3 mountShift;          // world offset applied to the body this frame (eased)
        private float mountKnees;            // degrees each thigh is turned out (eased)
        private float mountThick = -1f;      // their body's thickness over the stomach (measured once per move)
        private int mountFrame = -1;
        private PairedMove mountMove;
#if UNITY_EDITOR
        public string mountNote = "";
#endif

        private bool Mounting => paired != null && (paired == GroundPound || paired == ChestSlam) && opponent != null;

        /// Runs once a frame after the animation (and before the grab recorder's pictures).
        private void MountFix()
        {
            if (mountFrame == Time.frameCount) return;
            mountFrame = Time.frameCount;
            if (body == null) return;
            NoteStandingHips();
            if (!Mounting) { mountShift = Vector3.zero; mountKnees = 0f; mountThick = -1f; mountMove = null; return; }
            if (mountMove != paired) { mountMove = paired; mountThick = -1f; mountShift = Vector3.zero; mountKnees = 0f; }
            var v = opponent;
            var hips = Bone("Hips");
            var vHips = v.Bone("Hips"); var vChest = v.Bone("Spine1") ?? v.Bone("Spine"); var vNeck = v.Bone("Neck") ?? v.Bone("Head");
            if (hips == null || vHips == null || vChest == null || vNeck == null) return;

            // Only while they lie flat and he is down low on them (not while he takes them down or gets up again).
            Vector3 axis = vNeck.position - vHips.position;
            float flat = Mathf.Abs(axis.y) / Mathf.Max(0.01f, axis.magnitude);
            axis.y = 0f;
            float standHips = StandingHips;
            float floor = v.transform.position.y;
            float low = hips.position.y - floor;
            bool on = flat < 0.5f && axis.sqrMagnitude > 1e-4f && low < standHips * 0.9f;
#if UNITY_EDITOR
            mountNote = $"flat {flat:0.00} low {low:0.00} stand {standHips:0.00} on {on}";
#endif
            Vector3 wantShift = Vector3.zero;
            float wantKnees = 0f;
            if (on)
            {
                axis.Normalize();
                Vector3 drawn = hips.position; // where the recording puts his hips (the body is put back under its root every frame)
                float Along(Vector3 p) => Vector3.Dot(p - vHips.position, axis);
                float chest = Along(vChest.position), neck = Along(vNeck.position);
                float most = chest + (neck - chest) * 0.3f;
                float back = Mathf.Max(0f, Along(drawn) - most);
                if (mountThick < 0f) mountThick = Mathf.Max(0.05f, TopOver(v, vChest.position, 0.1f * v.scale) - vChest.position.y);
                float top = vChest.position.y + mountThick;
                float sit = top + standHips * 0.12f; // his hips just above their body, as when two the same size do it
                // (a little up as well, off a thick body like Jacke's: never down into it)
                float drop = Mathf.Max(-standHips * 0.1f, drawn.y - sit);
                drop = Mathf.Min(drop, standHips * 0.25f);
                // Kneeling up tall to swing down (the chest slam's hammer blow): moved back, but not pulled down.
                drop *= Mathf.Clamp01((standHips * 0.85f - low) / (standHips * 0.2f));
                wantShift = -axis * back + Vector3.down * drop;
                // Knees out by enough to make up the drop: a thigh of length L hanging straight down rises
                // L(1 - cos a) at its knee when turned out by a.
                var thigh = Bone("LeftUpLeg"); var knee = Bone("LeftLeg");
                float L = thigh != null && knee != null ? (thigh.position - knee.position).magnitude : standHips * 0.45f;
                wantKnees = Mathf.Acos(Mathf.Clamp(1f - Mathf.Max(0f, drop) / Mathf.Max(0.05f, L), 0.2f, 1f)) * Mathf.Rad2Deg;
            }
            float ease = 1f - Mathf.Exp(-Time.deltaTime * 10f);
            mountShift = Vector3.Lerp(mountShift, wantShift, ease);
            mountKnees = Mathf.Lerp(mountKnees, wantKnees, ease);
            if (mountShift.sqrMagnitude < 1e-6f && mountKnees < 0.05f) return;
            body.position += mountShift;
            SpreadKnee(Bone("LeftUpLeg"), 1f);
            SpreadKnee(Bone("RightUpLeg"), -1f);
        }

        /// Turns a thigh out to the side (about his facing) by mountKnees.
        private void SpreadKnee(Transform thigh, float side)
        {
            if (thigh == null) return;
            Vector3 fwd = body.forward; fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-4f) return;
            thigh.rotation = Quaternion.AngleAxis(-side * mountKnees, fwd.normalized) * thigh.rotation;
        }

        private float standingHips = -1f;
        /// How high his hips are standing up (first measured when he stands in the round).
        private float StandingHips => standingHips > 0f ? standingHips : height * 0.52f;
        private void NoteStandingHips()
        {
            if (standingHips > 0f || paired != null || IsDown || IsKO) return;
            var h = Bone("Hips");
            if (h != null && body != null) standingHips = h.position.y - transform.position.y - body.localPosition.y;
        }

        /// The top of a fighter's body within r of a spot (their skin, baked once).
        private static float TopOver(GorillaFighter f, Vector3 at, float r)
        {
            float best = at.y;
            var mesh = new Mesh();
            foreach (var smr in f.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!smr.enabled) continue;
                smr.BakeMesh(mesh); // baked at world size, relative to the renderer (so no scale on top)
                var m = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
                var verts = mesh.vertices;
                for (int i = 0; i < verts.Length; i++)
                {
                    var p = m.MultiplyPoint3x4(verts[i]);
                    float dx = p.x - at.x, dz = p.z - at.z;
                    if (dx * dx + dz * dz <= r * r && p.y > best) best = p.y;
                }
            }
            Destroy(mesh);
            return best;
        }
    }
}
