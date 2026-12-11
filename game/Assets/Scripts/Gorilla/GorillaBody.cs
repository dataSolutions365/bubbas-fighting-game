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
        /// Both hands hold on to this point (0 to 1).
        [HideInInspector] public float grip;
        [HideInInspector] public Vector3 gripAt;
        [HideInInspector] public Transform[] arms; // left upper, lower, hand, right upper, lower, hand

        // Contact: which limb reaches for what, and how strongly (0 to 1).
        [HideInInspector] public Transform upper, lower, tip;
        [HideInInspector] public Vector3 target;
        [HideInInspector] public float weight;

        /// For lying down flat, and not sinking into cars and dumpsters.
        [HideInInspector] public Transform hips, chest, head;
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
        }

        private float Lowest()
        {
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

        private void LateUpdate()
        {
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
            if (weight > 0.01f && upper != null && lower != null && tip != null) Reach(upper, lower, tip, target, weight);
            if (grip > 0.01f && arms != null && arms.Length == 6)
            {
                for (int i = 0; i < 6; i += 3)
                    if (arms[i] != null && arms[i + 1] != null && arms[i + 2] != null) Reach(arms[i], arms[i + 1], arms[i + 2], gripAt, grip);
            }
        }

        /// There's no crouch animation, so the crouch is made here: the whole body drops,
        /// then each leg is bent back down to where its foot was standing.
        private void Crouch()
        {
            if (legs == null)
            {
                string[] names = { "LeftUpLeg", "LeftLeg", "LeftFoot", "RightUpLeg", "RightLeg", "RightFoot" };
                legs = new Transform[6];
                for (int i = 0; i < 6; i++) legs[i] = Find(model, names[i]);
            }
            for (int i = 0; i < 6; i++) if (legs[i] == null) return;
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
        private static void Reach(Transform upper, Transform lower, Transform tip, Vector3 target, float weight)
        {
            Vector3 a = upper.position, b = lower.position, c = tip.position;
            float l1 = Vector3.Distance(a, b), l2 = Vector3.Distance(b, c);
            Vector3 goal = Vector3.Lerp(c, target, weight);
            Vector3 dir = goal - a;
            float d = Mathf.Clamp(dir.magnitude, Mathf.Abs(l1 - l2) * 1.05f + 0.001f, (l1 + l2) * 0.995f);
            if (dir.sqrMagnitude < 1e-6f) return;
            dir.Normalize();
            Vector3 bend = Vector3.ProjectOnPlane(b - a, dir);
            if (bend.sqrMagnitude < 1e-6f) bend = Vector3.ProjectOnPlane(Vector3.down, dir);
            float x = (l1 * l1 - l2 * l2 + d * d) / (2f * d);
            Vector3 elbow = a + dir * x + bend.normalized * Mathf.Sqrt(Mathf.Max(0f, l1 * l1 - x * x));
            upper.rotation = Quaternion.FromToRotation(b - a, elbow - a) * upper.rotation;
            lower.rotation = Quaternion.FromToRotation(tip.position - lower.position, a + dir * d - lower.position) * lower.rotation;
        }
    }
}
