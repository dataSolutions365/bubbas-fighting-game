using System.Collections.Generic;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// Big Daddy with Preston's T-Rex (Resources/Finishers/TRex, made by tools/blender/11_trex.py). Its bones are
    /// moved here every frame: a real walk (each foot lands, stays planted on the mat while the body passes over it,
    /// then lifts and swings forward to its next spot, with two-bone IK on each leg), the tail swaying, the head
    /// bobbing, the jaw roaring and snapping shut. It keeps the old giant's path, timing, lift and camera
    /// (GorillaFinisherBigDaddy.cs), and the old giant copy of Intaragias is still used if the model is missing.
    public partial class GorillaFinisher
    {
        private Transform trex;
        private readonly Dictionary<string, Transform> trexBones = new Dictionary<string, Transform>();
        private readonly Dictionary<Transform, Quaternion> trexRest = new Dictionary<Transform, Quaternion>();
        private Quaternion trexFix = Quaternion.identity;
        private Vector3 trexHeadDir, trexJawDir;
        private float trexUnit = 1f, trexLift = 0.1f, trexLeg = 0.5f, trexInSteps, trexOutSteps;
        private readonly Vector3[] trexNeutral = new Vector3[2], trexPlant = new Vector3[2], trexFrom = new Vector3[2], trexTo = new Vector3[2];
        private readonly Quaternion[] trexFootRest = new Quaternion[2];
        private readonly float[] trexLastPhase = new float[2];

        // In the model's own metres (11_trex.py): hips to head bone, the head bone to the snout tip, the jaw bone to
        // the chin; and the part of each step a foot is on the mat.
        private const float TRexHipsToHead = 0.6708f, TRexHeadLen = 0.34f, TRexJawLen = 0.266f, TRexStance = 0.6f;

        private static readonly string[] TRexOrder =
        {
            "Root", "Hips", "Spine1", "Spine2", "Neck", "Head", "Jaw", "Tail1", "Tail2", "Tail3", "Tail4", "Tail5", "Tail6",
            "ThighL", "ShinL", "FootL", "ToeL", "ThighR", "ShinR", "FootR", "ToeR", "ArmL", "HandL", "ArmR", "HandR",
        };

        private Transform TB(string n) => trexBones.TryGetValue(n, out var t) ? t : null;

        /// A finisher model's own material (Resources/Finishers/<name>.mat, with its textures). Loading it by name
        /// alone can bring the plain white material Unity makes inside the .fbx of the same name instead.
        private static Material FinisherMat(string name)
        {
            Material any = null;
            foreach (var m in Resources.LoadAll<Material>("Finishers/" + name))
            {
                if (m.mainTexture != null) return m;
                any = any != null ? any : m;
            }
            return any;
        }

        /// Makes the T-Rex, as tall as the old giant (three and a half Intaragiases), and learns its rest pose
        /// standing at the origin facing +Z. False: no model, so the old giant is used.
        private bool MakeTRex()
        {
            var prefab = Resources.Load<GameObject>("Finishers/TRex");
            if (prefab == null || winner == null) return false;
            var go = Instantiate(prefab);
            go.name = "Big Daddy (T-Rex)";
            made.Add(go);
            trex = go.transform;
            var mat = FinisherMat("TRex");
            var rs = go.GetComponentsInChildren<Renderer>();
            foreach (var r in rs)
            {
                if (mat != null) r.sharedMaterial = mat;
                if (r is SkinnedMeshRenderer sk) sk.updateWhenOffscreen = true; // its bones move far from the rest bounds
            }
            foreach (var a in go.GetComponentsInChildren<Animator>()) a.enabled = false;
            trexBones.Clear(); trexRest.Clear();
            foreach (var tr in go.GetComponentsInChildren<Transform>())
                if (System.Array.IndexOf(TRexOrder, tr.name) >= 0 && !trexBones.ContainsKey(tr.name)) { trexBones[tr.name] = tr; trexRest[tr] = tr.localRotation; }
            var hips = TB("Hips"); var head = TB("Head"); var jaw = TB("Jaw");
            if (rs.Length == 0 || hips == null || head == null || TB("ThighL") == null || TB("ThighR") == null || TB("ShinL") == null
                || TB("ShinR") == null || TB("FootL") == null || TB("FootR") == null)
            {
                Destroy(go); trex = null; return false;
            }
            Vector3 fwd = head.position - hips.position; fwd.y = 0f; fwd.Normalize();
            trexFix = Quaternion.Inverse(Quaternion.LookRotation(fwd, Vector3.up)) * trex.rotation;
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            trex.localScale *= winner.height * BDSize / Mathf.Max(0.05f, b.size.y);
            trex.SetPositionAndRotation(Vector3.zero, trexFix);
            trexUnit = (head.position - hips.position).magnitude / TRexHipsToHead;
            // The head points straight ahead; the jaw (made wide open) runs from its hinge forward and down.
            trexHeadDir = Quaternion.Inverse(head.rotation) * Vector3.forward;
            trexJawDir = jaw != null ? Quaternion.Inverse(jaw.rotation) * new Vector3(0f, -0.15f, 0.22f).normalized : Vector3.forward;
            trexLeg = 0f;
            for (int i = 0; i < 2; i++)
            {
                string s = i == 0 ? "L" : "R";
                var thigh = TB("Thigh" + s); var shin = TB("Shin" + s); var foot = TB("Foot" + s);
                trexNeutral[i] = foot.position;
                trexFootRest[i] = Quaternion.Inverse(trex.rotation) * foot.rotation;
                trexLeg = Mathf.Max(trexLeg, (shin.position - thigh.position).magnitude + (foot.position - shin.position).magnitude);
            }
            // Standing, the feet are side by side under the hips (the model was made mid-stride).
            float midZ = (trexNeutral[0].z + trexNeutral[1].z) * 0.5f;
            for (int i = 0; i < 2; i++) trexNeutral[i].z = midZ;
            trexLift = trexLeg * 0.18f;
            trexInSteps = 0f;
            return true;
        }

        // ----- where it is: the old giant's path, and a step clock that only runs while it walks -----

        private void TRexBodyAt(float t, out Vector3 pos, out Vector3 face)
        {
            if (t < BDStop)
            {
                float k = Mathf.Clamp01((t - BDAppear) / (BDStop - BDAppear));
                float e = Mathf.Lerp(k, 1f - (1f - k) * (1f - k), 0.4f); // steady, slowing a little at the end
                pos = Vector3.Lerp(bdStart, bdStand, e);
                Vector3 path = (bdStand - bdStart).normalized;
                face = Vector3.Slerp(path, bdFace, Ease(BDStop - 0.35f, BDStop, t)).normalized;
            }
            else if (t < BDTurn) { pos = bdStand; face = bdFace; }
            else
            {
                Vector3 back = (bdStart - bdStand).normalized;
                face = Vector3.Slerp(bdFace, back, Ease(BDTurn, BDOut, t)).normalized;
                float k = Mathf.Clamp01((t - BDOut) / (BDEnd - BDOut));
                pos = Vector3.Lerp(bdStand, bdStart, k * k * 0.4f + k * 0.6f);
            }
            pos.y = 0f;
        }

        /// Steps taken by time t (one step = one foot moved), following the ground it has covered so its feet never
        /// slide: an even number on the way in, so it stops with both feet down; none while it stands; two to turn on
        /// the spot; then the walk out.
        private float TRexClock(float t)
        {
            if (t < BDStop)
            {
                float k = Mathf.Clamp01((t - BDAppear) / (BDStop - BDAppear));
                return trexInSteps * Mathf.Lerp(k, 1f - (1f - k) * (1f - k), 0.4f);
            }
            if (t < BDTurn) return trexInSteps;
            float o = Mathf.Clamp01((t - BDOut) / (BDEnd - BDOut));
            return trexInSteps + 2f * Mathf.Clamp01((t - BDTurn) / (BDOut - BDTurn)) + (trexOutSteps - 2f) * (o * o * 0.4f + o * 0.6f);
        }

        /// Where foot i stands when the step clock reads c, kept within the walk it belongs to (in or out).
        private Vector3 TRexSpot(int i, float c, bool walkingIn)
        {
            float lo = walkingIn ? BDAppear : BDTurn, hi = walkingIn ? BDStop : BDEnd;
            for (int n = 0; n < 24; n++) { float m = (lo + hi) * 0.5f; if (TRexClock(m) < c) lo = m; else hi = m; }
            TRexBodyAt((lo + hi) * 0.5f, out var pos, out var face);
            return pos + Quaternion.LookRotation(face) * trexNeutral[i];
        }

        private void PlaceTRex(float t)
        {
            if (trex == null || winner == null) return;
            float H = winner.height * BDSize;
            if (trexInSteps <= 0f)
            {
                // About three-quarters of its leg length per step; both feet start on the mat.
                float stride = Mathf.Max(0.2f, trexLeg * 0.75f);
                float dist = (bdStand - bdStart).magnitude;
                trexInSteps = 2f * Mathf.Max(2, Mathf.RoundToInt(dist / stride * 0.5f));
                trexOutSteps = 2f + 2f * Mathf.Max(2, Mathf.RoundToInt(dist / stride * 0.5f));
                for (int i = 0; i < 2; i++) trexPlant[i] = TRexSpot(i, 0f, true);
                trexLastPhase[0] = 0f; trexLastPhase[1] = 0.5f;
            }
            TRexBodyAt(t, out var pos, out var face);
            float clock = TRexClock(t);
            bool walking = (t >= BDAppear && t < BDStop) || t >= BDTurn;
            bool walkingIn = t < BDTurn;
            // A crouched stance (the legs bent, so the feet reach the mat wherever they're planted); the body dips
            // as a foot takes its weight and rises as it passes over it.
            float bob = -0.05f * H - (walking ? 0.02f * H * Mathf.Abs(Mathf.Cos(clock * Mathf.PI)) : 0f);
            foreach (var kv in trexRest) kv.Key.localRotation = kv.Value;
            Quaternion baseRot = Quaternion.LookRotation(face) * trexFix;
            trex.SetPositionAndRotation(pos + Vector3.up * bob, baseRot);
            Vector3 right = Vector3.Cross(Vector3.up, face);

            // Swaying with each step: the hips roll, the tail swings in an S, the head bobs.
            float sway = walking ? Mathf.Sin(clock * Mathf.PI) : 0f;
            Turn(TB("Hips"), Quaternion.AngleAxis(4f * sway, face));
            for (int i = 0; i < 6; i++)
                Turn(TB("Tail" + (i + 1)), Quaternion.AngleAxis((4f + 2f * i) * Mathf.Sin(clock * Mathf.PI - i * 0.7f + t * 1.3f), Vector3.up));
            Turn(TB("Neck"), Quaternion.AngleAxis((walking ? 4f : 1.5f) * Mathf.Sin(clock * Mathf.PI * 2f + 0.5f) + 1.5f * Mathf.Sin(t * 2.1f), right));

            // The roar: head thrown up, jaw at its widest, shaking. The lunge: tipping forward from the hips, head
            // down onto them; then up again with a gulp.
            float roar = Ease(BDStop - 0.15f, BDStop + 0.1f, t) * (1f - Ease(BDRoarEnd - 0.1f, BDRoarEnd + 0.05f, t));
            float lunge = Ease(BDRoarEnd, BDBite, t) * (1f - Ease(BDBite + 0.05f, BDHold, t));
            // After the bite: head up, holding them in its jaws for all to see, a shake, then the gulp.
            float raise = Ease(BDBite + 0.05f, BDHold, t) * (1f - Ease(BDGulp + 0.1f, BDTurn, t));
            Turn(TB("Spine2"), Quaternion.AngleAxis(-5f * roar, right));
            Turn(TB("Neck"), Quaternion.AngleAxis(-14f * roar + 3f * roar * Mathf.Sin(t * 45f), right));
            if (lunge > 0f)
            {
                var hips = TB("Hips");
                Vector3 pivot = hips != null ? hips.position : trex.position;
                Quaternion tip = Quaternion.AngleAxis(24f * lunge, right);
                trex.SetPositionAndRotation(pivot + tip * (trex.position - pivot), tip * trex.rotation);
                Turn(TB("Neck"), Quaternion.AngleAxis(18f * lunge, right));
                Turn(TB("Head"), Quaternion.AngleAxis(10f * lunge, right));
                // The rest of the way to them with the whole body (its feet stay where they are).
                // Its jaws close just behind them (seen from the camera), so its snout doesn't hide them.
                Vector3 target = new Vector3(spot.x, victim != null ? victim.height * 0.5f * S : 0.8f, spot.z) - CamSide() * 0.25f * S;
                Vector3 fix = (target - TRexMouth()) * lunge;
                fix.y = Mathf.Max(fix.y, -0.06f * H);
                Vector3 flat = new Vector3(fix.x, 0f, fix.z);
                if (flat.magnitude > 0.22f * H) fix = flat.normalized * 0.22f * H + Vector3.up * fix.y;
                trex.position += fix;
            }
            if (raise > 0f)
            {
                Turn(TB("Spine2"), Quaternion.AngleAxis(-6f * raise, right));
                Turn(TB("Neck"), Quaternion.AngleAxis(-20f * raise, right));
                Turn(TB("Head"), Quaternion.AngleAxis(-8f * raise, right) * Quaternion.AngleAxis(5f * raise * Mathf.Sin(t * 26f), face)); // a shake of its prey
            }
            if (t > BDGulp && t < BDTurn + 0.1f)
                Turn(TB("Neck"), Quaternion.AngleAxis(-8f * Mathf.Sin((t - BDGulp) * 18f) * (1f - Ease(BDGulp, BDTurn + 0.1f, t)), right));
            // Its little arms twitch.
            Turn(TB("ArmL"), Quaternion.AngleAxis(10f * Mathf.Sin(t * 5f), right));
            Turn(TB("ArmR"), Quaternion.AngleAxis(10f * Mathf.Sin(t * 5f + 1.3f), right));

            // The jaw (made wide open): nearly shut while it walks, widest in the roar, wide as it lunges, snapped
            // shut on the bite.
            float open = 0.12f + 0.08f * Mathf.Sin(t * 3f);
            open = Mathf.Max(open, roar * (0.95f + 0.05f * Mathf.Sin(t * 40f)));
            if (t >= BDRoarEnd - 0.1f && t < BDBite) open = Mathf.Max(open, 0.9f);
            if (t >= BDBite && t < BDGulp + 0.3f) open = Mathf.Lerp(0.9f, 0f, Ease(BDBite, BDBite + 0.06f, t));
            if (t > BDGulp - 0.1f && t < BDGulp + 0.12f) open = 0.55f * Mathf.Sin(Mathf.PI * (t - (BDGulp - 0.1f)) / 0.22f); // the toss and gulp
            var jaw = TB("Jaw"); var head = TB("Head");
            if (jaw != null && head != null)
                Swing(jaw, jaw.rotation * trexJawDir, head.rotation * trexHeadDir, (1f - open) * 30f);

            // The legs: each foot planted where it landed, or lifting and swinging over to where it lands next.
            for (int i = 0; i < 2; i++)
            {
                string s = i == 0 ? "L" : "R";
                var thigh = TB("Thigh" + s); var shin = TB("Shin" + s); var foot = TB("Foot" + s);
                float p = Mathf.Repeat(clock * 0.5f + i * 0.5f, 1f);
                Vector3 target; float pitch = 0f;
                if (!walking || p < TRexStance)
                {
                    if (walking && trexLastPhase[i] >= TRexStance)
                    {
                        // A footfall: dust, a ring, a jolt.
                        trexPlant[i] = trexTo[i];
                        Vector3 at = new Vector3(trexPlant[i].x, 0.05f, trexPlant[i].z);
                        GorillaSuperFx.Ring(at, Dust, 0.16f * H, 0.45f);
                        Burst(at + Vector3.up * 0.2f, 14, Dust, new Color(0.4f, 0.36f, 0.3f), 2.5f, 0.35f, 0.2f, false, 0.8f);
                        bdBump = 1f;
                    }
                    target = trexPlant[i];
                }
                else
                {
                    if (trexLastPhase[i] < TRexStance)
                    {
                        // Lifting off: where it will land, half-way through its next time on the mat.
                        trexFrom[i] = trexPlant[i];
                        float c0 = clock - 2f * p;
                        trexTo[i] = TRexSpot(i, c0 + 2f + TRexStance, walkingIn);
                    }
                    float sw = (p - TRexStance) / (1f - TRexStance);
                    target = Vector3.Lerp(trexFrom[i], trexTo[i], Mathf.SmoothStep(0f, 1f, sw)) + Vector3.up * trexLift * Mathf.Sin(sw * Mathf.PI);
                    pitch = -25f * Mathf.Sin(sw * Mathf.PI);
                }
                if (walking) trexLastPhase[i] = p;
                TwoBoneIK(thigh, shin, foot, target);
                foot.rotation = Quaternion.AngleAxis(pitch, right) * baseRot * trexFootRest[i];
            }
            bdBump = Mathf.MoveTowards(bdBump, 0f, Time.deltaTime * 5f);
            bdMouth = TRexMouth();
            if (bdLamp != null) bdLamp.transform.position = pos + CamSide() * 0.6f * H + Vector3.up * 0.8f * H + face * 0.3f * H;
        }

        private Vector3 HeadTip()
        {
            var head = TB("Head");
            return head.position + head.rotation * trexHeadDir * TRexHeadLen * trexUnit;
        }

        private Vector3 JawTip()
        {
            var jaw = TB("Jaw");
            return jaw == null ? HeadTip() : jaw.position + jaw.rotation * trexJawDir * TRexJawLen * trexUnit;
        }

        /// Inside its mouth: between the snout and the chin, a little back from the tips.
        private Vector3 TRexMouth()
        {
            var head = TB("Head");
            if (head == null) return trex.position;
            Vector3 tip = Vector3.Lerp(HeadTip(), JawTip(), 0.5f);
            return Vector3.Lerp(head.position, tip, 0.75f);
        }

        /// Puts the ankle (the foot bone's position) on the target: the knee bends to the right distance in the
        /// plane it already bends in, then the whole leg turns from the hip to point at the target.
        private static void TwoBoneIK(Transform thigh, Transform shin, Transform foot, Vector3 target)
        {
            Vector3 h = thigh.position, k = shin.position, a = foot.position;
            float l1 = (k - h).magnitude, l2 = (a - k).magnitude;
            float d = Mathf.Clamp((target - h).magnitude, Mathf.Abs(l1 - l2) + 1e-3f, (l1 + l2) * 0.999f);
            Vector3 n = Vector3.Cross(h - k, a - k);
            if (n.sqrMagnitude > 1e-10f)
            {
                float want = Mathf.Acos(Mathf.Clamp((l1 * l1 + l2 * l2 - d * d) / (2f * l1 * l2), -1f, 1f)) * Mathf.Rad2Deg;
                float now = Vector3.Angle(h - k, a - k);
                shin.rotation = Quaternion.AngleAxis(want - now, n.normalized) * shin.rotation;
            }
            thigh.rotation = Quaternion.FromToRotation(foot.position - h, target - h) * thigh.rotation;
        }
    }
}
