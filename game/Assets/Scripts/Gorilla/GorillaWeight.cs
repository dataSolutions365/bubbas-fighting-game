using UnityEngine;

namespace Bubba.Gorilla
{
    /// The body behind every strike, laid over the animation:
    /// 1. the shoulders coil back during the wind-up and turn through on the hit,
    ///    and the fighter leans back to load, then into the punch (or away from a kick, for balance);
    /// 2. after the hit the body springs back with a little overshoot (follow-through), slower for heavy fighters;
    /// 3. the head turns against the shoulders, so the eyes stay on the target;
    /// 4. a faint streak follows the fist or foot on hard strikes, like a smear in hand-drawn animation.
    /// Runs before GorillaBody, so the reach still puts the fist on the target and the feet stay planted.
    [DefaultExecutionOrder(90)]
    public class GorillaWeight : MonoBehaviour
    {
        [Tooltip("Scales the whole effect for this fighter (0 turns it off).")]
        [Range(0f, 1.5f)] public float amount = 1f;
        [Tooltip("Streaks behind fists and feet on hard strikes.")]
        public bool streaks = true;

        private GorillaFighter fighter;
        private Transform[] spine;
        private Transform neck, head;
        private TrailRenderer[] trails;
        private string[] trailLimbs;
        private float yaw, yawVel, lean, leanVel, dip, dipVel;

        public static GorillaWeight Add(GorillaFighter f)
        {
            var w = f.gameObject.GetComponent<GorillaWeight>();
            if (w == null) w = f.gameObject.AddComponent<GorillaWeight>();
            w.fighter = f;
            w.spine = new[] { f.Bone("Spine"), f.Bone("Spine1"), f.Bone("Spine2") };
            w.neck = f.Bone("Neck");
            w.head = f.Bone("Head");
            // The dino's hand-keyed moves barely move his body: he gets a stronger layer, and a little less hold.
            if (f.fighterId == "dino") { w.amount = 1.5f; if (f.heft < 0f) f.heft = 0.7f; }
            w.MakeTrails();
            return w;
        }

        private void MakeTrails()
        {
            trailLimbs = new[] { "LeftHand", "RightHand", "LeftFoot", "RightFoot" };
            trails = new TrailRenderer[trailLimbs.Length];
            var shader = Shader.Find("Sprites/Default");
            if (shader == null) return;
            var mat = new Material(shader);
            float h = fighter.Heft;
            for (int i = 0; i < trailLimbs.Length; i++)
            {
                var bone = fighter.Bone(trailLimbs[i]);
                if (bone == null) continue;
                var go = new GameObject("Strike streak");
                go.transform.SetParent(bone, false);
                var t = go.AddComponent<TrailRenderer>();
                t.time = 0.08f + 0.05f * h;
                t.minVertexDistance = 0.02f;
                t.widthMultiplier = (i < 2 ? 0.2f : 0.24f) * (0.75f + 0.6f * h) * Mathf.Max(0.6f, fighter.height / 1.9f);
                t.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
                t.material = mat;
                t.startColor = new Color(1f, 1f, 1f, 0.32f);
                t.endColor = new Color(1f, 1f, 1f, 0f);
                t.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                t.receiveShadows = false;
                t.emitting = false;
                trails[i] = t;
            }
        }

        private void LateUpdate()
        {
            if (GorillaClock.Frozen) return; // online, waiting for the other player: nothing moves
            if (fighter == null || fighter.body == null) return;
            float dt = Time.deltaTime;
            var s = fighter.Strike;
            float H = fighter.Heft;
            float yawTo = 0f, leanTo = 0f, dipTo = 0f;
            bool driving = false;
            if (s.side != 0f && amount > 0f)
            {
                float hard = 0.5f + 0.5f * s.heavy;
                float coil = (5f + 13f * H) * hard * (s.kick ? 0.5f : 1f);
                float through = (4f + 9f * H) * hard * (s.kick ? 0.4f : 1f);
                float back = s.kick ? 0f : 2f + 4f * H;
                float into = s.kick ? -(2f + 5f * H) : (3f + 9f * H) * hard;
                float sink = s.kick ? 0f : (0.08f + 0.3f * H) * hard;
                float p = s.p;
                if (p < s.cockAt)
                {
                    float k = Mathf.SmoothStep(0f, 1f, p / Mathf.Max(0.01f, s.cockAt));
                    yawTo = s.side * coil * k;
                    leanTo = -back * k;
                    dipTo = sink * k; // sink into the legs to load the hit
                    driving = true;
                }
                else if (p < s.hitAt)
                {
                    float k = Mathf.InverseLerp(s.cockAt, s.hitAt, p);
                    k *= k; // speeds up into the hit
                    yawTo = Mathf.Lerp(s.side * coil, -s.side * through, k);
                    leanTo = Mathf.Lerp(-back, into, k);
                    dipTo = sink * (1f - k); // and drive up out of them into it
                    driving = true;
                }
                else
                {
                    float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(s.hitAt, Mathf.Min(1f, s.followTo + 0.25f), p));
                    yawTo = -s.side * through * (1f - k);
                    leanTo = into * (1f - k);
                }
                yawTo *= amount; leanTo *= amount; dipTo *= amount;
            }
            if (!fighter.InHitstop)
            {
                // Tight while the strike drives the body; looser after, so it settles with a little overshoot.
                float stiff = driving ? 700f : Mathf.Lerp(260f, 110f, H);
                float damp = driving ? 0.9f : 0.5f;
                Spring(ref yaw, ref yawVel, yawTo, stiff, damp, dt);
                Spring(ref lean, ref leanVel, leanTo, stiff, damp, dt);
                Spring(ref dip, ref dipVel, dipTo, stiff, damp, dt);
            }
            Apply();
            if (fighter.pose != null && dip > 0.005f) fighter.pose.crouch = Mathf.Max(fighter.pose.crouch, Mathf.Min(0.6f, dip));
            Streaks(s);
            KeepApart(dt);
        }

        private Transform hips, chest, otherHips, otherChest;

        /// How far in front of its root (along dir) the hips or chest are drawn, whichever is further.
        private static float Front(Transform hips, Transform chest, Vector3 push, Vector3 root, Vector3 dir)
        {
            float f = Vector3.Dot(hips.position - push - root, dir);
            if (chest != null) f = Mathf.Max(f, Vector3.Dot(chest.position - push - root, dir));
            return f;
        }

        /// Some moves carry the body forward inside the animation (a lunge in the clip itself). Then the drawn
        /// body slides into, or right through, the other fighter, and they seem to end up behind it. Hold the
        /// drawn body back by however far its own move carried it in too deep.
        private void KeepApart(float dt)
        {
            var pose = fighter.pose;
            var other = fighter.opponent;
            if (pose == null) return;
            Vector3 want = Vector3.zero;
            if (other != null && other.pose != null && fighter.Solid && other.Solid)
            {
                if (hips == null) { hips = fighter.Bone("Hips"); chest = fighter.Bone("Spine2"); }
                if (otherHips == null) { otherHips = other.Bone("Hips"); otherChest = other.Bone("Spine2"); }
                if (hips != null && otherHips != null)
                {
                    Vector3 dir = fighter.ToOpponent;
                    // How far forward the body is drawn, from the animation alone (without last frame's hold-back).
                    float mine = Front(hips, chest, pose.push, fighter.transform.position, dir);
                    float theirs = -Front(otherHips, otherChest, other.pose.push, other.transform.position, -dir);
                    float rootsApart = Vector3.Dot(other.transform.position - fighter.transform.position, dir);
                    float apart = rootsApart + theirs - mine;
                    float overlap = (fighter.Radius + other.Radius) * 0.55f - apart;
                    if (overlap > 0f && mine > 0f) want = -dir * Mathf.Min(overlap, mine);
                }
            }
            pose.push = Vector3.MoveTowards(pose.push, want, 10f * dt);
        }

        private static void Spring(ref float x, ref float v, float to, float stiff, float damp, float dt)
            => GorillaSpring.Step(ref x, ref v, to, stiff, damp, Mathf.Min(dt, 0.05f));

        private void Apply()
        {
            if (Mathf.Abs(yaw) < 0.02f && Mathf.Abs(lean) < 0.02f) return;
            Vector3 fwd = fighter.Forward;
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
            float[] share = { 0.35f, 0.35f, 0.3f };
            for (int i = 0; i < spine.Length; i++)
            {
                if (spine[i] == null) continue;
                spine[i].rotation = Quaternion.AngleAxis(lean * share[i], right) * Quaternion.AngleAxis(yaw * share[i], Vector3.up) * spine[i].rotation;
            }
            // Eyes stay on the target: the head turns back against the shoulders.
            if (neck != null) neck.rotation = Quaternion.AngleAxis(-yaw * 0.25f, Vector3.up) * neck.rotation;
            if (head != null) head.rotation = Quaternion.AngleAxis(-lean * 0.4f, right) * Quaternion.AngleAxis(-yaw * 0.4f, Vector3.up) * head.rotation;
        }

        private void Streaks(GorillaFighter.StrikeInfo s)
        {
            if (trails == null) return;
            bool hard = streaks && s.side != 0f && !s.weapon && s.heavy > 0.25f;
            float from = s.cockAt + (s.hitAt - s.cockAt) * 0.3f;
            for (int i = 0; i < trails.Length; i++)
            {
                var t = trails[i];
                if (t == null) continue;
                bool on = hard && s.limb == trailLimbs[i] && s.p >= from && s.p <= s.followTo && !fighter.InHitstop;
                if (on && !t.emitting) t.Clear();
                t.emitting = on;
            }
        }
    }
}
