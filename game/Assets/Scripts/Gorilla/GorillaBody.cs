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

        private struct Point { public Transform bone; public Vector3 local; public float w; }
        private Point[][] points = new Point[0][];
        private float baseY, lift;
        private bool ready;

        /// Picks a few hundred skin points spread over the mesh, used to find the lowest point of the pose.
        public void Init(SkinnedMeshRenderer skin)
        {
            baseY = model.localPosition.y;
            var mesh = skin.sharedMesh;
            if (mesh == null || !mesh.isReadable) return;
            var verts = mesh.vertices; var weights = mesh.boneWeights; var binds = mesh.bindposes; var bones = skin.bones;
            int step = Mathf.Max(1, verts.Length / 1500);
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
                if (p.Count > 0) list.Add(p.ToArray());
            }
            points = list.ToArray();
            ready = points.Length > 0;
        }

        private float Lowest()
        {
            float low = float.MaxValue;
            foreach (var p in points)
            {
                float y = 0f, sum = 0f;
                foreach (var q in p) { y += q.bone.TransformPoint(q.local).y * q.w; sum += q.w; }
                if (y / sum < low) low = y / sum;
            }
            return low;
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
                if (!airborne) lift = -gap > lift || lift + gap < 0.06f ? -gap : Mathf.MoveTowards(lift, -gap, 4f * Time.deltaTime);
                else if (gap + lift < 0f) lift = -gap;
                model.localPosition = new Vector3(pos.x, baseY + lift, pos.z);
            }

            if (weight > 0.01f && upper != null && lower != null && tip != null) Reach(upper, lower, tip, target, weight);
            if (grip > 0.01f && arms != null && arms.Length == 6)
            {
                for (int i = 0; i < 6; i += 3)
                    if (arms[i] != null && arms[i + 1] != null && arms[i + 2] != null) Reach(arms[i], arms[i + 1], arms[i + 2], gripAt, grip);
            }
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
