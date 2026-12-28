using System.Collections.Generic;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// Touches up the animated pose every frame so fights look solid:
    /// 1. stretches the legs (boss gorilla),
    /// 2. keeps the lowest point of the body exactly on the floor,
    /// 3. bends the striking arm or leg so the fist or foot really lands on the target.
    [DefaultExecutionOrder(100)]
    public class GorillaBody : MonoBehaviour
    {
        public Transform model;
        public Transform[] thighs = new Transform[0];
        public float legStretch = 1f;
        /// True while jumping: the body may leave the floor (but never sink into it).
        public bool airborne;
        /// A left-right jump: the body follows the arc exactly, the clip adds no height of its own.
        [HideInInspector] public bool hop;
        /// Not standing at all: held upside down, falling, or running around a planet.
        [HideInInspector] public bool free;
        /// Only the body itself rests on the floor (legs, hips, back, arms, head): a cape, spikes, a tail or a
        /// loose sword can't hold it up off the ground. Set for a fighter down on the floor beside the raised ring.
        [HideInInspector] public bool bodyOnly;
        /// Both hands hold on to this point (0 to 1).
        [HideInInspector] public float grip;
        [HideInInspector] public Vector3 gripAt;
        [HideInInspector] public Transform[] arms; // left upper, lower, hand, right upper, lower, hand

        /// A spot on a bone (often on the other fighter's skin), followed wherever that bone goes this frame.
        public struct Anchor
        {
            public Transform bone;
            public Vector3 local;
            public bool Ok => bone != null;
            public Vector3 At => bone.TransformPoint(local);
            public static Anchor On(Transform bone, Vector3 world) =>
                bone == null ? default : new Anchor { bone = bone, local = bone.InverseTransformPoint(world) };
        }

        // Grappling: each hand holds its own spot on the other fighter (0 to 1), like a real lock-up,
        // instead of both hands going to one point.
        [HideInInspector] public float holdLeft, holdRight;
        [HideInInspector] public Anchor leftAt, rightAt;
        /// Moving the hands to new spots: from these (swap 0) to leftAt and rightAt (swap 1).
        [HideInInspector] public Anchor leftFrom, rightFrom;
        [HideInInspector] public float swap = 1f;
        /// Which way the elbows point while holding (world; zero = as animated). Out and down wraps the arms around.
        [HideInInspector] public Vector3 elbowsOut;
        /// Legs wrapped round the other fighter (climbing on them): how much, where each foot goes, and which way
        /// the knees point (same frame as elbowsOut).
        [HideInInspector] public float holdLegs;
        [HideInInspector] public Anchor leftFootAt, rightFootAt;
        [HideInInspector] public Vector3 kneesOut;
        /// The fighter these hands hold: its body is put in place first, so the hands land where it is drawn this frame.
        [HideInInspector] public GorillaBody holding;

        // Head aim (the dino's bite): the neck and head turn so the front of the teeth reach this point.
        [HideInInspector] public Transform aimNeck, aimHead;
        [HideInInspector] public Anchor aimTip;
        [HideInInspector] public Vector3 aimAt;
        [HideInInspector] public float aimWeight;

        // Pinned (hanging from the jaws): the whole drawn body moves so this spot of it sits on that spot.
        [HideInInspector] public Anchor pinMine, pinTo;
        [HideInInspector] public float pin;
        /// The body pinTo belongs to: it is settled first.
        [HideInInspector] public GorillaBody pinBody;
        /// About how big this fighter is (1 = 1.8 m), for guesses when the skin can't be read.
        [HideInInspector] public float size = 1f;
        private Vector3 pinShift;
        private int placedFrame = -1, settledFrame = -1;

        // Contact: which limb reaches for what, and how strongly (0 to 1).
        [HideInInspector] public Transform upper, lower, tip;
        [HideInInspector] public Vector3 target;
        [HideInInspector] public float weight;

        /// For lying down flat, and not sinking into cars and dumpsters.
        [HideInInspector] public Transform hips, chest, head;
        /// Bending forward at the waist, in degrees (a big fighter reaching down to grab a small one).
        [HideInInspector] public float stoop;
        /// The spine bones the bend is shared over, lowest first.
        [HideInInspector] public Transform[] spine;
        /// 0 standing, 1 crouched: the hips sink and the knees bend while the feet stay put.
        [HideInInspector] public float crouch;
        /// Which way the fighter faces, so the knees bend forward.
        [HideInInspector] public Vector3 facing = Vector3.forward;
        private Transform[] legs; // left thigh, shin, foot, right thigh, shin, foot
        public System.Func<Vector3, float, GorillaProp> propAt;
        private Vector3 shove;
        /// Moves the drawn body back when a move carries it into the other fighter (set by GorillaWeight).
        [HideInInspector] public Vector3 push;
        private float[] heights = new float[0];

        private struct Point { public Transform bone; public Vector3 local; public float w; }
        private Point[][] points = new Point[0][];
        private float baseX, baseY, baseZ, lift;
        private bool ready;
        /// How far the lowest point of the body hangs above the floor after this frame's fix (0 in the air).
        [HideInInspector] public float Floating;

        /// Picks a few hundred skin points spread over the mesh, used to find the lowest point of the pose.
        public void Init(SkinnedMeshRenderer skin)
        {
            baseX = model.localPosition.x;
            baseY = model.localPosition.y;
            baseZ = model.localPosition.z;
            var mesh = skin.sharedMesh;
            if (mesh == null || !mesh.isReadable) return;
            var verts = mesh.vertices; var weights = mesh.boneWeights; var binds = mesh.bindposes; var bones = skin.bones;
            int step = Mathf.Max(1, verts.Length / 600); // enough to find the lowest point, cheap on phones
            var list = new List<Point[]>();
            for (int i = 0; i < verts.Length; i += step)
            {
                var b = weights[i];
                var p = new List<Point>();
                void Add(int bone, float w)
                {
                    if (w > 0.01f) p.Add(new Point { bone = bones[bone], local = binds[bone].MultiplyPoint3x4(verts[i]), w = w });
                }
                Add(b.boneIndex0, b.weight0); Add(b.boneIndex1, b.weight1); Add(b.boneIndex2, b.weight2); Add(b.boneIndex3, b.weight3);
                // A sword or club built into the mesh hangs off a hand: it would hold the body up off the floor.
                if (p.Count == 1 && p[0].bone != null && p[0].bone.name.Contains("Hand")
                    && Vector3.Distance(p[0].bone.TransformPoint(p[0].local), p[0].bone.position) > 0.3f) continue;
                if (p.Count > 0) list.Add(p.ToArray());
            }
            points = list.ToArray();
            ready = points.Length > 0;
            var core = new List<Point[]>();
            foreach (var p in points)
            {
                bool all = true;
                foreach (var q in p) if (q.bone == null || !IsBodyBone(q.bone.name)) { all = false; break; }
                if (all) core.Add(p);
            }
            bodyPoints = core.Count > 20 ? core.ToArray() : points;
        }

        private Point[][] bodyPoints = new Point[0][];
        private static readonly string[] BodyParts = { "Hips", "Spine", "Chest", "Neck", "Head", "Shoulder", "Arm", "Hand", "Leg", "Foot", "Toe", "Knee", "Thigh", "Calf", "Pelvis" };
        private static readonly string[] NotBody = { "Cape", "Cloak", "Tail", "Spike", "Quill", "Hair", "Sword", "Blade", "Weapon", "Prop", "Skirt", "Scarf" };
        private static bool IsBodyBone(string n)
        {
            foreach (var x in NotBody) if (n.IndexOf(x, System.StringComparison.OrdinalIgnoreCase) >= 0) return false;
            foreach (var x in BodyParts) if (n.IndexOf(x, System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        private float Lowest()
        {
            var points = bodyOnly ? bodyPoints : this.points;
            float low = float.MaxValue;
            if (heights.Length != points.Length) heights = new float[points.Length];
            for (int i = 0; i < points.Length; i++)
            {
                float y = 0f, sum = 0f;
                foreach (var q in points[i]) { y += q.bone.TransformPoint(q.local).y * q.w; sum += q.w; }
                heights[i] = y / sum;
                if (heights[i] < low) low = heights[i];
            }
            // Lying down, a dangling scarf or spike shouldn't hold the whole body up.
            if (airborne || hop || hips == null || chest == null) return low;
            float flat = Mathf.InverseLerp(0.6f, 0.35f, Mathf.Abs((chest.position - hips.position).normalized.y))
                         * Mathf.InverseLerp(0.75f, 0.55f, hips.position.y - low);
            if (flat <= 0f) return low;
            System.Array.Sort(heights);
            return Mathf.Lerp(low, Mathf.Min(heights[heights.Length / 10], low + 0.4f), flat);
        }

        /// How far the body must move to stay out of a car or dumpster.
        private Vector3 OutOfProps()
        {
            Vector3 most = Vector3.zero;
            if (propAt == null || free) return most;
            for (int i = 0; i < 3; i++)
            {
                var b = i == 0 ? hips : i == 1 ? chest : head;
                if (b == null) continue;
                const float room = 0.28f;
                var prop = propAt(b.position, room);
                if (prop == null) continue;
                Vector3 at = prop.transform.position, d = b.position - at;
                // Back toward the middle of the street.
                float side = Mathf.Sign(prop.atEnd ? at.x : at.z);
                float deep = prop.atEnd ? prop.half.x + room + d.x * side : prop.half.y + room + d.z * side;
                if (deep <= 0f) continue;
                Vector3 push = (prop.atEnd ? Vector3.left : Vector3.back) * side * deep;
                if (push.sqrMagnitude > most.sqrMagnitude) most = push;
            }
            return most;
        }

        private void LateUpdate() { if (GorillaClock.Frozen) return; Settle(); }

        /// Finishes this frame's pose (once a frame, whoever asks first).
        public void Settle()
        {
            if (settledFrame == Time.frameCount) return;
            settledFrame = Time.frameCount;
            Place();
            if (holding != null) holding.Place();
            Aim();
            Stoop();
            if (weight > 0.01f && upper != null && lower != null && tip != null) Reach(upper, lower, tip, target, weight);
            if (grip > 0.01f && arms != null && arms.Length == 6)
            {
                for (int i = 0; i < 6; i += 3)
                    if (arms[i] != null && arms[i + 1] != null && arms[i + 2] != null) Reach(arms[i], arms[i + 1], arms[i + 2], gripAt, grip);
            }
            if (arms != null && arms.Length == 6)
            {
                Hold(0, leftFrom, leftAt, holdLeft, -1f);
                Hold(3, rightFrom, rightAt, holdRight, 1f);
            }
            if (holdLegs > 0.01f && Legs())
            {
                Wrap(0, leftFootAt, -1f);
                Wrap(3, rightFootAt, 1f);
            }
        }

        private void Stoop()
        {
            if (stoop < 0.5f || spine == null || spine.Length == 0) return;
            Vector3 right = Vector3.Cross(Vector3.up, facing);
            if (right.sqrMagnitude < 1e-4f) return;
            right.Normalize();
            float each = stoop / spine.Length;
            foreach (var b in spine) if (b != null) b.rotation = Quaternion.AngleAxis(each, right) * b.rotation;
        }

        /// Thigh, shin and foot of each leg, found once. False if the rig has none.
        private bool Legs()
        {
            if (legs == null)
            {
                string[] names = { "LeftUpLeg", "LeftLeg", "LeftFoot", "RightUpLeg", "RightLeg", "RightFoot" };
                legs = new Transform[6];
                for (int i = 0; i < 6; i++) legs[i] = Find(model, names[i]);
            }
            for (int i = 0; i < 6; i++) if (legs[i] == null) return false;
            return true;
        }

        /// One leg round the other fighter: the foot to its spot, the knee out to the side.
        private void Wrap(int i, Anchor at, float side)
        {
            if (!at.Ok) return;
            Vector3 f = facing; f.y = 0f;
            f = f.sqrMagnitude > 1e-4f ? f.normalized : Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, f);
            Vector3 hint = right * side * kneesOut.x + Vector3.up * kneesOut.y + f * kneesOut.z;
            Reach(legs[i], legs[i + 1], legs[i + 2], at.At, holdLegs, hint);
        }

        /// Forgets how far the body was raised to keep it off the floor. While a whole SUPER! counts as airborne the
        /// raise only ever grows (the pinball spin, upside down, pushed it up a body height), and he hung in the air
        /// back in the arena; the next frame raises it again only as far as the floor needs.
        public void ResetLift() => lift = 0f;

        /// Where the whole body is drawn: on the floor, out of props and the other fighter, crouched, or pinned.
        private void Place()
        {
            if (placedFrame == Time.frameCount) return;
            placedFrame = Time.frameCount;
            model.position -= pinShift; // last frame's pin (a held body's height isn't reset below)
            pinShift = Vector3.zero;
            foreach (var t in thighs) if (t != null) t.localScale = Vector3.one * legStretch;

            if (ready && !free)
            {
                var pos = model.localPosition;
                model.localPosition = new Vector3(pos.x, baseY, pos.z);
                // The floor for this fighter is its root; a scripted jump raises the parent.
                float gap = Lowest() - model.parent.position.y;
                if (!airborne) lift = -gap > lift || lift + gap < 0.06f ? -gap : Mathf.MoveTowards(lift, -gap, (hop ? 14f : 24f) * Time.deltaTime);
                else if (gap + lift < 0f) lift = -gap;
                model.localPosition = new Vector3(pos.x, baseY + lift, pos.z);
                Floating = airborne || hop ? 0f : gap + lift;
            }

            model.localPosition = new Vector3(baseX, model.localPosition.y, baseZ);
            shove = Vector3.MoveTowards(shove, OutOfProps(), 9f * Time.deltaTime);
            model.position += shove;
            model.position += push; // kept out of the other fighter (GorillaWeight)

            if (crouch > 0.01f && !airborne && !hop) Crouch();
            if (pin > 0.01f && pinMine.Ok && pinTo.Ok)
            {
                if (pinBody != null) pinBody.Settle(); // the jaws first, then this body hangs from them
                Vector3 d = (pinTo.At - pinMine.At) * Mathf.Clamp01(pin);
                // never pulled down through the floor
                if (ready) d.y = Mathf.Max(d.y, Mathf.Min(0f, model.parent.position.y - Lowest()));
                pinShift = d;
                model.position += d;
            }
        }

        /// One hand on its spot. side: -1 left, 1 right (which way that elbow points when wrapping round).
        private void Hold(int i, Anchor from, Anchor at, float w, float side)
        {
            if (w < 0.01f || !at.Ok || arms[i] == null || arms[i + 1] == null || arms[i + 2] == null) return;
            Vector3 hint = Vector3.zero;
            if (elbowsOut.sqrMagnitude > 1e-4f)
            {
                Vector3 f = facing; f.y = 0f;
                Vector3 right = f.sqrMagnitude > 1e-4f ? Vector3.Cross(Vector3.up, f.normalized) : Vector3.right;
                // elbowsOut: x = out to the side, y = up (negative: down), z = forward, in this fighter's own frame
                hint = right * side * elbowsOut.x + Vector3.up * elbowsOut.y + f.normalized * elbowsOut.z;
            }
            Vector3 goal = swap < 1f && from.Ok ? Vector3.Lerp(from.At, at.At, Mathf.SmoothStep(0f, 1f, swap)) : at.At;
            Reach(arms[i], arms[i + 1], arms[i + 2], goal, w, hint);
        }

        /// Turns the neck, then the head, so the teeth point at aimAt (at most 35 and 30 degrees).
        private void Aim()
        {
            if (aimWeight < 0.01f || !aimTip.Ok) return;
            Turn(aimNeck, 0.55f * aimWeight, 35f);
            Turn(aimHead, aimWeight, 30f);
        }

        private void Turn(Transform bone, float w, float most)
        {
            if (bone == null) return;
            Vector3 from = aimTip.At - bone.position, to = aimAt - bone.position;
            if (from.sqrMagnitude < 1e-6f || to.sqrMagnitude < 1e-6f) return;
            Quaternion.FromToRotation(from, to).ToAngleAxis(out float angle, out Vector3 axis);
            if (angle > 180f) angle -= 360f;
            angle = Mathf.Clamp(angle * w, -most, most);
            bone.rotation = Quaternion.AngleAxis(angle, axis) * bone.rotation;
        }

        /// The point of this body's skin furthest along dir, among skin mostly moved by one of these bones
        /// (for example the upper back: the Spine2 skin furthest behind). Null bones are skipped.
        /// Falls back to the first bone itself, pushed out by about a torso's half depth.
        public Anchor Surface(Vector3 dir, float outward, params Transform[] among)
        {
            dir.Normalize();
            Transform best = null; Vector3 bestAt = Vector3.zero; float most = float.MinValue;
            foreach (var pt in points)
            {
                Point top = pt[0];
                foreach (var q in pt) if (q.w > top.w) top = q;
                if (System.Array.IndexOf(among, top.bone) < 0) continue;
                Vector3 at = Vector3.zero; float sum = 0f;
                foreach (var q in pt) { at += q.bone.TransformPoint(q.local) * q.w; sum += q.w; }
                at /= sum;
                float d = Vector3.Dot(at - top.bone.position, dir);
                if (d > most) { most = d; best = top.bone; bestAt = at; }
            }
            if (best == null)
            {
                foreach (var b in among) if (b != null) { best = b; break; }
                if (best == null) return default;
                bestAt = best.position + dir * 0.15f * size;
            }
            return Anchor.On(best, bestAt + dir * outward);
        }

        /// The point of this body's skin nearest to a spot (where the jaws close on it), among these bones.
        public Anchor Nearest(Vector3 spot, params Transform[] among)
        {
            Transform best = null; Vector3 bestAt = Vector3.zero; float near = float.MaxValue;
            foreach (var pt in points)
            {
                Point top = pt[0];
                foreach (var q in pt) if (q.w > top.w) top = q;
                if (System.Array.IndexOf(among, top.bone) < 0) continue;
                Vector3 at = Vector3.zero; float sum = 0f;
                foreach (var q in pt) { at += q.bone.TransformPoint(q.local) * q.w; sum += q.w; }
                at /= sum;
                float d = (at - spot).sqrMagnitude;
                if (d < near) { near = d; best = top.bone; bestAt = at; }
            }
            if (best == null)
            {
                foreach (var b in among) if (b != null) { best = b; break; }
                if (best == null) return default;
                bestAt = best.position;
            }
            return Anchor.On(best, bestAt);
        }

        /// How far in front of the root (along dir, flat) the chest and belly skin reach.
        public float Front(Vector3 dir)
        {
            dir.y = 0f; dir.Normalize();
            float most = 0f; bool any = false;
            foreach (var pt in points)
            {
                Point top = pt[0];
                foreach (var q in pt) if (q.w > top.w) top = q;
                if (top.bone != chest && top.bone != hips && (chest == null || top.bone != chest.parent)) continue;
                Vector3 at = Vector3.zero; float sum = 0f;
                foreach (var q in pt) { at += q.bone.TransformPoint(q.local) * q.w; sum += q.w; }
                float d = Vector3.Dot(at / sum - model.parent.position, dir);
                if (!any || d > most) { most = d; any = true; }
            }
            return any ? most : 0.3f * size;
        }

        /// There's no crouch animation, so the crouch is made here: the whole body drops,
        /// then each leg is bent back down to where its foot was standing.
        private void Crouch()
        {
            if (!Legs()) return;
            float leg = Vector3.Distance(legs[0].position, legs[1].position) + Vector3.Distance(legs[1].position, legs[2].position);
            float k = Mathf.SmoothStep(0f, 1f, crouch);
            Vector3 left = legs[2].position, right = legs[5].position;
            Quaternion leftTurn = legs[2].rotation, rightTurn = legs[5].rotation;
            model.position += Vector3.down * (leg * 0.36f * k);
            // Lean in a little, head down behind the guard.
            Vector3 fwd = facing; fwd.y = 0f;
            if (chest != null && fwd.sqrMagnitude > 1e-4f)
                chest.rotation = Quaternion.AngleAxis(16f * k, Vector3.Cross(Vector3.up, fwd.normalized)) * chest.rotation;
            Bend(legs[0], legs[1], legs[2], left, fwd);
            Bend(legs[3], legs[4], legs[5], right, fwd);
            legs[2].rotation = leftTurn; legs[5].rotation = rightTurn; // feet stay flat
        }

        /// Like Reach, but the knee always folds toward the front.
        private static void Bend(Transform upper, Transform lower, Transform tip, Vector3 target, Vector3 front)
        {
            Vector3 a = upper.position, b = lower.position;
            float l1 = Vector3.Distance(a, b), l2 = Vector3.Distance(b, tip.position);
            Vector3 dir = target - a;
            if (dir.sqrMagnitude < 1e-6f) return;
            float d = Mathf.Clamp(dir.magnitude, Mathf.Abs(l1 - l2) * 1.05f + 0.001f, (l1 + l2) * 0.995f);
            dir.Normalize();
            Vector3 bend = Vector3.ProjectOnPlane(front.sqrMagnitude > 1e-4f ? front : b - a, dir);
            if (bend.sqrMagnitude < 1e-6f) bend = Vector3.ProjectOnPlane(b - a, dir);
            float x = (l1 * l1 - l2 * l2 + d * d) / (2f * d);
            Vector3 knee = a + dir * x + bend.normalized * Mathf.Sqrt(Mathf.Max(0f, l1 * l1 - x * x));
            upper.rotation = Quaternion.FromToRotation(b - a, knee - a) * upper.rotation;
            lower.rotation = Quaternion.FromToRotation(tip.position - lower.position, a + dir * d - lower.position) * lower.rotation;
        }

        private static Transform Find(Transform root, string name)
        {
            if (root.name == name || root.name.EndsWith(":" + name)) return root;
            foreach (Transform c in root)
            {
                var hit = Find(c, name);
                if (hit != null) return hit;
            }
            return null;
        }

        /// Two-bone reach that keeps the elbow or knee bending the way the animation has it.
        private static void Reach(Transform upper, Transform lower, Transform tip, Vector3 target, float weight, Vector3 bendHint = default)
        {
            Vector3 a = upper.position, b = lower.position, c = tip.position;
            float l1 = Vector3.Distance(a, b), l2 = Vector3.Distance(b, c);
            Vector3 goal = Vector3.Lerp(c, target, weight);
            Vector3 dir = goal - a;
            float d = Mathf.Clamp(dir.magnitude, Mathf.Abs(l1 - l2) * 1.05f + 0.001f, (l1 + l2) * 0.995f);
            if (dir.sqrMagnitude < 1e-6f) return;
            dir.Normalize();
            Vector3 bend = Vector3.ProjectOnPlane(b - a, dir);
            if (bendHint.sqrMagnitude > 1e-6f)
            {
                // Lean the elbow toward the hint (wrapping an arm around somebody), keeping a little of the animation.
                Vector3 hinted = Vector3.ProjectOnPlane(bendHint, dir);
                if (hinted.sqrMagnitude > 1e-6f) bend = Vector3.Lerp(bend.normalized, hinted.normalized, 0.85f);
            }
            if (bend.sqrMagnitude < 1e-6f) bend = Vector3.ProjectOnPlane(Vector3.down, dir);
            float x = (l1 * l1 - l2 * l2 + d * d) / (2f * d);
            Vector3 elbow = a + dir * x + bend.normalized * Mathf.Sqrt(Mathf.Max(0f, l1 * l1 - x * x));
            upper.rotation = Quaternion.FromToRotation(b - a, elbow - a) * upper.rotation;
            lower.rotation = Quaternion.FromToRotation(tip.position - lower.position, a + dir * d - lower.position) * lower.rotation;
        }
    }
}
