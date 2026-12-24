using UnityEngine;

namespace Bubba.Gorilla
{
    /// Sits a fighter down (her rig has no sitting recording): after the animation and the body's own fixes have
    /// posed her, each thigh is swung forward until it is level, each shin hangs straight down from the knee, the
    /// feet keep the angle they had, and the whole body drops until the feet are back where they were. The upper
    /// body keeps whatever the animation is playing, so she can gesture and point while seated.
    /// Her gown is skinned to her hips alone (a stiff bell), so bent legs never show through it. While she sits, her
    /// mesh is swapped for a copy whose skirt front is shared between her hips and her shins, so it slopes out over
    /// her knees (her lap) and hangs from them, with the back left on her hips, behind her on the seat.
    [DefaultExecutionOrder(210)] // after GorillaBody (100) and the finishers (200)
    public class GorillaQueenSit : MonoBehaviour
    {
        public float target;          // 0 standing, 1 seated
        public float amount;          // eased toward target
        public float speed = 2.5f;    // how fast (full sit in about 1 / speed seconds)
        private Transform body, hips, spine;
        private Transform[] legs;     // thigh, shin, foot; left then right
        private Vector3 dropped, leftAt; // last frame's drop, and where it left the body (undone if nobody reset it)
        private SkinnedMeshRenderer skin;
        private Mesh standing, seated;
        private static readonly System.Collections.Generic.Dictionary<Mesh, Mesh> seatedOf = new System.Collections.Generic.Dictionary<Mesh, Mesh>();

        public static GorillaQueenSit On(GorillaFighter f)
        {
            var s = f.GetComponent<GorillaQueenSit>();
            if (s == null) s = f.gameObject.AddComponent<GorillaQueenSit>();
            s.body = f.body;
            s.hips = f.Bone("Hips");
            s.spine = f.Bone("Spine");
            s.legs = new[] { f.Bone("LeftUpLeg"), f.Bone("LeftLeg"), f.Bone("LeftFoot"), f.Bone("RightUpLeg"), f.Bone("RightLeg"), f.Bone("RightFoot") };
            if (s.skin == null)
            {
                foreach (var r in f.GetComponentsInChildren<SkinnedMeshRenderer>())
                    if (r.enabled && r.sharedMesh != null && (s.skin == null || r.sharedMesh.vertexCount > s.skin.sharedMesh.vertexCount)) s.skin = r;
            }
            return s;
        }

        /// How high her hips will be above her feet once seated (the shin's length plus the foot's height).
        public static float SeatHeight(GorillaFighter f)
        {
            var knee = f.Bone("LeftLeg"); var foot = f.Bone("LeftFoot");
            if (knee == null || foot == null) return f.height * 0.27f;
            return (knee.position - foot.position).magnitude + Mathf.Max(0.04f, foot.position.y - f.transform.position.y);
        }

        private void LateUpdate()
        {
            if (GorillaClock.Frozen) return;
            amount = Mathf.MoveTowards(amount, target, Time.deltaTime * speed);
            Dress(target > 0f); // back to the stiff gown as soon as she starts to stand (the lap folds into a box as her legs straighten)
            if (body != null && dropped != Vector3.zero && (body.localPosition - leftAt).sqrMagnitude < 1e-10f) body.position -= dropped;
            dropped = Vector3.zero;
            if (amount <= 0.001f || body == null || legs == null) return;
            foreach (var b in legs) if (b == null) return;
            float k = amount * amount * (3f - 2f * amount);
            Vector3 f = body.forward; f.y = 0f;
            if (f.sqrMagnitude < 1e-4f) return;
            f.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, f);
            float footY = (legs[2].position.y + legs[5].position.y) * 0.5f;
            for (int i = 0; i < 6; i += 3)
            {
                Transform thigh = legs[i], shin = legs[i + 1], foot = legs[i + 2];
                float side = i == 0 ? -1f : 1f;
                Quaternion footWas = foot.rotation;
                // Thigh: level and forward, knees a little apart.
                Vector3 thighWant = (f + right * side * 0.04f + Vector3.down * 0.08f).normalized;
                Vector3 thighNow = (shin.position - thigh.position).normalized;
                thigh.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(thighNow, thighWant), k) * thigh.rotation;
                // Shin: straight down from the knee.
                Vector3 shinWant = (Vector3.down - f * 0.4f).normalized; // feet tucked back under the seat, out of sight behind the hem
                Vector3 shinNow = (foot.position - shin.position).normalized;
                Vector3 shinLerp = Vector3.Slerp(shinNow, shinWant, Mathf.Min(1f, k * 2.5f)); // shins hang straight early, so the hem never lifts
                shin.rotation = Quaternion.FromToRotation(shinNow, shinLerp) * shin.rotation;
                foot.rotation = footWas;
            }
            // Sitting back against the throne, a little.
            if (spine != null) spine.rotation = Quaternion.AngleAxis(-8f * k, right) * spine.rotation;
            // Down until the feet are back on what they stood on.
            float footNow = (legs[2].position.y + legs[5].position.y) * 0.5f;
            dropped = Vector3.down * (footNow - footY);
            body.position += dropped;
            leftAt = body.localPosition;
        }

        /// The seated skirt on (true) or the stiff one back (false).
        private void Dress(bool sit)
        {
            if (skin == null) return;
            if (sit)
            {
                if (seated == null)
                {
                    standing = skin.sharedMesh;
                    if (!seatedOf.TryGetValue(standing, out seated)) { seated = SeatedSkirt(skin); seatedOf[standing] = seated; }
                }
                if (seated != null && skin.sharedMesh != seated) skin.sharedMesh = seated;
            }
            else if (standing != null && skin.sharedMesh != standing) skin.sharedMesh = standing;
        }

        private void OnDestroy() { if (skin != null && standing != null) skin.sharedMesh = standing; }

        private static int BoneIndex(Transform[] bones, string n)
        {
            for (int i = 0; i < bones.Length; i++)
                if (bones[i] != null && (bones[i].name == n || bones[i].name.EndsWith(":" + n))) return i;
            return -1;
        }

        /// A copy of her mesh with the skirt front moved off her hips onto her legs (null if the rig lacks a bone).
        private static Mesh SeatedSkirt(SkinnedMeshRenderer smr)
        {
            var src = smr.sharedMesh;
            if (!src.isReadable) return null;
            var bones = smr.bones;
            int hip = BoneIndex(bones, "Hips"), lThigh = BoneIndex(bones, "LeftUpLeg"), rThigh = BoneIndex(bones, "RightUpLeg"),
                lShin = BoneIndex(bones, "LeftLeg"), rShin = BoneIndex(bones, "RightLeg"), lFoot = BoneIndex(bones, "LeftFoot"), lToe = BoneIndex(bones, "LeftToeBase");
            if (hip < 0 || lThigh < 0 || rThigh < 0 || lShin < 0 || rShin < 0 || lFoot < 0) return null;
            var binds = src.bindposes;
            Vector3 At(int i) => binds[i].inverse.MultiplyPoint3x4(Vector3.zero); // where the bone was when she was skinned
            Vector3 hipAt = At(hip), foot = At(lFoot);
            Vector3 up = (hipAt - foot).normalized;
            float leg = (hipAt - foot).magnitude;
            Vector3 fwd = lToe >= 0 ? At(lToe) - foot : Vector3.Cross(At(lThigh) - At(rThigh), up);
            fwd = Vector3.ProjectOnPlane(fwd, up).normalized;
            if (fwd.sqrMagnitude < 0.5f || leg < 1e-4f) return null;
            Vector3 right = Vector3.Cross(up, fwd);
            float leftSide = Vector3.Dot(At(lThigh) - hipAt, right) >= 0f ? 1f : -1f;

            var verts = src.vertices;
            var counts = src.GetBonesPerVertex();
            var weights = src.GetAllBoneWeights();
            var outCounts = new byte[verts.Length];
            var outW = new System.Collections.Generic.List<BoneWeight1>(weights.Length + verts.Length * 2);
            var one = new System.Collections.Generic.List<BoneWeight1>(8);
            int k = 0;
            for (int v = 0; v < verts.Length; v++)
            {
                one.Clear();
                float onHips = 0f;
                for (int j = 0; j < counts[v]; j++, k++)
                {
                    var w = weights[k];
                    if (w.boneIndex == hip) onHips += w.weight; else one.Add(w);
                }
                Vector3 d = verts[v] - hipAt;
                float height = Vector3.Dot(d, up);
                Vector3 flat = Vector3.ProjectOnPlane(d, up);
                float r = Mathf.Max(0.02f * leg, flat.magnitude);
                // Only the skirt: below the hips, mostly on the hips bone. Front gets moved; sides partly; back stays.
                float front = height < -0.05f * leg && onHips > 0.3f ? Mathf.Clamp01((Vector3.Dot(flat, fwd) / r - 0.1f) / 0.7f) : 0f;
                front = front * front * (3f - 2f * front);
                if (front > 0.001f)
                {
                    bool left = Vector3.Dot(flat, right) * leftSide >= 0f;
                    // All of it onto the shin, shared with the hips: blended between the two, the fabric slopes
                    // from her waist out over her knees (her lap) and hangs down from them. (Two bones a vertex:
                    // the web build skins no more, and a hard thigh/shin split tore a shelf in it at the knee.)
                    int to = left ? lShin : rShin;
                    float moved = onHips * front;
                    onHips -= moved;
                    one.Add(new BoneWeight1 { boneIndex = to, weight = moved });
                }
                if (onHips > 0f) one.Add(new BoneWeight1 { boneIndex = hip, weight = onHips });
                one.Sort((a, b) => b.weight.CompareTo(a.weight));
                outCounts[v] = (byte)one.Count;
                outW.AddRange(one);
            }
            var m = Object.Instantiate(src);
            m.name = src.name + " (seated)";
            var nc = new Unity.Collections.NativeArray<byte>(outCounts, Unity.Collections.Allocator.Temp);
            var nw = new Unity.Collections.NativeArray<BoneWeight1>(outW.ToArray(), Unity.Collections.Allocator.Temp);
            m.SetBoneWeights(nc, nw);
            nc.Dispose(); nw.Dispose();
            return m;
        }
    }
}
