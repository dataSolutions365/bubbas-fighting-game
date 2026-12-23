using UnityEngine;

namespace Bubba.Gorilla
{
    /// The dino's tail trails behind when the game turns or moves his whole body (the Jaw Clamp spin,
    /// getting knocked back, jumps): it swings out, overshoots a little and settles. The animation
    /// clips already swing the tail for his own moves; this adds the part they can't know about.
    /// Last of all it keeps every tail joint above the floor (a heavy move that drops the hips no longer sinks the tail into it).
    [DefaultExecutionOrder(170)] // after GorillaBody has put the feet on the floor
    public class GorillaTailSpring : MonoBehaviour
    {
        [Tooltip("The fighter's body: the tail reacts to how it turns and moves.")]
        public Transform root;
        [Tooltip("Tail bones from the hips out to the tip.")]
        public Transform[] bones = new Transform[0];
        public float stiffness = 55f;
        public float damping = 7f;
        [Tooltip("Degrees of swing for each degree per second the body turns.")]
        public float swingPerTurn = 0.08f;
        [Tooltip("Degrees of swing for each metre per second the body moves sideways or up and down.")]
        public float swingPerSpeed = 7f;
        public float maxAngle = 40f;
        [Tooltip("The lowest a tail joint may go, in metres above the floor (the arena sets 0.05 x the fighter's scale).")]
        public float floorY = 0.05f;

        private float yaw, yawVel, pitch, pitchVel;
        private Vector3 lastPos;
        private Vector3 lastFwd;
        private bool ready;

        private void LateUpdate()
        {
            if (GorillaClock.Frozen) return; // online, waiting for the other player: nothing moves
            float dt = Time.deltaTime;
            if (root == null || bones.Length == 0 || dt <= 0f) return;
            Vector3 fwd = Vector3.ProjectOnPlane(root.forward, Vector3.up);
            if (!ready || fwd.sqrMagnitude < 1e-6f)
            {
                lastPos = root.position; lastFwd = fwd; ready = true;
                return;
            }
            float turn = Vector3.SignedAngle(lastFwd, fwd, Vector3.up) / dt;
            Vector3 vel = (root.position - lastPos) / dt;
            lastPos = root.position;
            lastFwd = fwd;
            if (vel.sqrMagnitude > 900f) vel = Vector3.zero; // moved to a new spot (a new round, a fling): no swing

            float side = Vector3.Dot(vel, root.right);
            float yawWant = Mathf.Clamp(-turn * swingPerTurn + side * swingPerSpeed, -maxAngle, maxAngle);
            float pitchWant = Mathf.Clamp(-vel.y * swingPerSpeed, -maxAngle * 0.6f, maxAngle * 0.6f);
            // springs (a few small steps so it stays steady at low frame rates)
            int steps = Mathf.CeilToInt(dt / 0.01f);
            float h = dt / steps;
            for (int i = 0; i < steps; i++)
            {
                yawVel += (stiffness * (yawWant - yaw) - damping * yawVel) * h;
                yaw += yawVel * h;
                pitchVel += (stiffness * (pitchWant - pitch) - damping * pitchVel) * h;
                pitch += pitchVel * h;
            }
            yaw = Mathf.Clamp(yaw, -maxAngle * 1.3f, maxAngle * 1.3f);
            pitch = Mathf.Clamp(pitch, -maxAngle, maxAngle);

            // Spread the bend down the tail, more towards the tip.
            float total = 0f;
            for (int i = 0; i < bones.Length; i++) total += i + 1f;
            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i] == null) continue;
                float share = (i + 1f) / total;
                bones[i].rotation = Quaternion.AngleAxis(yaw * share, Vector3.up) * Quaternion.AngleAxis(pitch * share, root.right) * bones[i].rotation;
            }
            KeepAboveFloor();
        }

        /// Root to tip: any joint whose end is under floorY turns up (round the level line across it) until the end is on it.
        private void KeepAboveFloor()
        {
            float lastLen = 0f;
            for (int i = 0; i < bones.Length; i++)
            {
                var b = bones[i];
                if (b == null) continue;
                Vector3 end;
                if (i + 1 < bones.Length && bones[i + 1] != null) end = bones[i + 1].position;
                else
                {
                    Transform before = i > 0 && bones[i - 1] != null ? bones[i - 1] : b.parent;
                    if (before == null || lastLen <= 0f) continue;
                    end = b.position + (b.position - before.position).normalized * lastLen;
                }
                Vector3 seg = end - b.position;
                float len = seg.magnitude;
                lastLen = len;
                if (end.y >= floorY || len < 1e-4f) continue;
                Vector3 axis = Vector3.Cross(seg, Vector3.up);
                if (axis.sqrMagnitude < 1e-8f) continue;
                float want = Mathf.Asin(Mathf.Clamp((floorY - b.position.y) / len, -1f, 1f));
                float now = Mathf.Asin(Mathf.Clamp(seg.y / len, -1f, 1f));
                b.rotation = Quaternion.AngleAxis((want - now) * Mathf.Rad2Deg, axis.normalized) * b.rotation;
            }
        }
    }
}
