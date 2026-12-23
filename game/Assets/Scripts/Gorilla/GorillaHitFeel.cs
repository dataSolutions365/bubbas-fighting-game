using UnityEngine;

namespace Bubba.Gorilla
{
    /// Makes hits look like they land. On top of the hit reaction animation:
    /// 1. the spine and head snap away from the hit on the frame it lands, hold there through the
    ///    hit freeze, then spring back (with a little overshoot, like a real body);
    /// 2. the fighter who got hit shudders along the hit during the freeze.
    /// Runs after GorillaBody, so the feet stay planted and strikes still touch.
    [DefaultExecutionOrder(120)]
    public class GorillaHitFeel : MonoBehaviour
    {
        [Tooltip("Degrees the upper body snaps back on the hardest hits.")]
        public float bodyDegrees = 20f;
        [Tooltip("Degrees the head snaps back on the hardest hits to the head.")]
        public float headDegrees = 32f;
        [Tooltip("Stiffness of the spring that brings the body back. Higher = quicker.")]
        public float stiffness = 170f;
        [Tooltip("1 = no bounce, lower = more wobble after the hit.")]
        [Range(0.2f, 1f)] public float damping = 0.55f;
        [Tooltip("Scales all of the above for this fighter (smaller for big, heavy fighters; 0 turns it off).")]
        [Range(0f, 1.5f)] public float amount = 1f;
        [Tooltip("Metres the fighter shudders during the hit freeze (hardest hits, before scaling with size).")]
        public float shudder = 0.05f;

        private GorillaFighter fighter;
        private Transform model;
        private Transform spine2, neck, head;

        private Vector3 axis = Vector3.forward; // tilt axis (flat, at right angles to the hit)
        private Vector3 hitDir = Vector3.right;
        private float angle, speed;             // how far the body is tilted now, and how fast it moves
        private float headShare;                // how much of the tilt goes into the head (more for head hits)
        private float twist;                    // a small turn around the spine, so no two hits look the same
        private float shake;                    // shudder size for this hit
        private bool frozen;                    // held at the peak during the hit freeze
        [Tooltip("Metres the whole body is knocked back along the hit on the hardest hits (springs back). Works for every fighter, even with amount 0.")]
        public float knock = 0.16f;
        private float knockAt, knockSpeed;      // the whole body thrown back along the hit, and its spring

        public void Init(GorillaFighter f, Transform modelRoot)
        {
            fighter = f;
            model = modelRoot;
            spine2 = Find(modelRoot, "Spine2");
            neck = Find(modelRoot, "Neck");
            head = Find(modelRoot, "Head");
        }

        /// dir: the way the hit pushes (flat). strength: 0 to 1 (1 = a knockdown hit).
        public void Recoil(Vector3 dir, float strength, bool toHead)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-6f) return;
            hitDir = dir.normalized;
            axis = Vector3.Cross(Vector3.up, hitDir).normalized;
            strength = Mathf.Clamp01(strength);
            // The whole body is thrown back along the hit, then springs home.
            float knockPeak = knock * strength * (fighter != null ? Mathf.Clamp(fighter.scale, 0.7f, 1.3f) : 1f);
            knockAt = Mathf.Max(knockPeak, knockAt * 0.5f + knockPeak * 0.5f);
            knockSpeed = 0f;
            frozen = true;
            if (amount <= 0f) return;
            float peak = (toHead ? headDegrees : bodyDegrees) * strength * amount;
            // A new hit snaps straight to its peak (never softer than the one still showing).
            angle = Mathf.Max(peak, angle * 0.5f + peak * 0.5f);
            speed = 0f;
            headShare = toHead ? 0.65f : 0.3f;
            twist = Random.Range(-1f, 1f) * 6f * strength * amount;
            shake = shudder * strength * (fighter != null ? Mathf.Max(0.7f, fighter.scale) : 1f);
            frozen = true;
        }

        private void LateUpdate()
        {
            if (GorillaClock.Frozen) return; // online, waiting for the other player: nothing moves
            if (fighter == null) return;
            float dt = Time.deltaTime;
            if (frozen && !fighter.InHitstop) frozen = false;
            if (!frozen)
            {
                // Spring back to the animated pose.
                GorillaSpring.Step(ref angle, ref speed, 0f, stiffness, damping, dt);
                twist = Mathf.MoveTowards(twist, 0f, 40f * dt);
                shake = 0f;
                if (Mathf.Abs(angle) < 0.05f && Mathf.Abs(speed) < 0.5f) { angle = 0f; speed = 0f; }
                GorillaSpring.Step(ref knockAt, ref knockSpeed, 0f, 110f, 0.75f, dt);
                if (Mathf.Abs(knockAt) < 0.001f && Mathf.Abs(knockSpeed) < 0.01f) knockAt = knockSpeed = 0f;
            }
            if (knockAt != 0f && model != null) model.position += hitDir * knockAt;
            if (Mathf.Abs(angle) < 0.01f && twist == 0f && shake == 0f) return;

            float body = 1f - headShare;
            Tilt(spine2, angle * body, twist * 0.6f);
            Tilt(neck, angle * headShare * 0.4f, twist * 0.2f);
            Tilt(head, angle * headShare * 0.6f, 0f);

            if (frozen && shake > 0f && model != null)
            {
                // A fast shudder along the hit while the freeze lasts.
                float wobble = Mathf.Sin(GorillaClock.unscaledTime * 2f * Mathf.PI * 28f);
                model.position += hitDir * wobble * shake;
            }
        }

        private void Tilt(Transform bone, float degrees, float turn)
        {
            if (bone == null) return;
            bone.rotation = Quaternion.AngleAxis(degrees, axis) * Quaternion.AngleAxis(turn, Vector3.up) * bone.rotation;
        }

        private static Transform Find(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t)
            {
                var hit = Find(c, name);
                if (hit != null) return hit;
            }
            return null;
        }
    }
}

namespace Bubba.Gorilla
{
    /// A damped spring stepped in small pieces. One big step per frame blows up when the frame rate
    /// drops (a slow phone, a busy tab): the old single-step springs flung fighters metres off screen at 5 fps.
    public static class GorillaSpring
    {
        public static void Step(ref float x, ref float v, float to, float stiff, float damp, float dt)
        {
            dt = UnityEngine.Mathf.Min(dt, 0.1f); // a hitch longer than this just pauses the wobble
            if (dt <= 0f) return;
            float c = 2f * UnityEngine.Mathf.Sqrt(stiff) * damp;
            int steps = UnityEngine.Mathf.CeilToInt(dt / (1f / 120f));
            float h = dt / steps;
            for (int i = 0; i < steps; i++)
            {
                v += (stiff * (to - x) - c * v) * h;
                x += v * h;
            }
        }
    }
}
