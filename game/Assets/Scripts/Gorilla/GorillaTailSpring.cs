using UnityEngine;

namespace Bubba.Gorilla
{
    /// The dino's tail trails behind when the game turns or moves his whole body (the Jaw Clamp spin,
    /// getting knocked back, jumps): it swings out, overshoots a little and settles. The animation
    /// clips already swing the tail for his own moves; this adds the part they can't know about.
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

        private float yaw, yawVel, pitch, pitchVel;
        private Vector3 lastPos;
        private Vector3 lastFwd;
        private bool ready;

        private void LateUpdate()
        {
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
        }
    }
}
