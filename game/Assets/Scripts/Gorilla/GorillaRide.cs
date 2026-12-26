using UnityEngine;

namespace Bubba.Gorilla
{
    /// Puts a fighter in the saddle (no rig has a riding recording): after the animation and the body's own fixes
    /// have posed him, his hips are turned to face the way the saddle faces, each thigh goes out and forward over
    /// the horse's sides, each shin hangs down along them, and the whole body is moved so his hips sit on the saddle.
    /// The upper body keeps whatever the animation plays. A lance, if he has one, is put in his right fist last,
    /// pointing where he aims it. Sir Aurelius's Royal Joust.
    [DefaultExecutionOrder(210)] // after GorillaBody (100) and the finishers (200)
    public class GorillaRide : MonoBehaviour
    {
        public Transform saddle;      // where his hips sit, facing the way the horse faces (null: not riding)
        public Transform lance;       // held in his right fist, its grip at the lance's own origin, point along its +Z
        public Vector3 lanceAim;      // the way the lance points (world)
        public float lean;            // degrees forward over the horse's neck
        public System.Action<Vector3, Vector3> carry; // told where the lance's tip is and which way it points, once it's in his fist
        private GorillaFighter fighter;
        private Transform body, hips, spine, hand;
        private Transform[] legs;     // thigh, shin, foot; left then right
        private Vector3 moved, leftAt; // last frame's move, and where it left the body (undone if nobody reset it)

        public static GorillaRide On(GorillaFighter f)
        {
            var r = f.GetComponent<GorillaRide>();
            if (r == null) r = f.gameObject.AddComponent<GorillaRide>();
            r.fighter = f;
            r.body = f.body;
            r.hips = f.Bone("Hips");
            r.spine = f.Bone("Spine");
            r.hand = f.Bone("RightHand");
            r.legs = new[] { f.Bone("LeftUpLeg"), f.Bone("LeftLeg"), f.Bone("LeftFoot"), f.Bone("RightUpLeg"), f.Bone("RightLeg"), f.Bone("RightFoot") };
            return r;
        }

        private void LateUpdate()
        {
            if (GorillaClock.Frozen) return;
            if (body != null && moved != Vector3.zero && (body.localPosition - leftAt).sqrMagnitude < 1e-10f) body.position -= moved;
            moved = Vector3.zero;
            if (fighter != null && !fighter.InSuper) { saddle = null; lance = null; carry = null; }
            if (saddle == null || body == null || hips == null || legs == null) { Hold(); return; }
            foreach (var b in legs) if (b == null) { Hold(); return; }
            Vector3 f = saddle.forward; f.y = 0f;
            if (f.sqrMagnitude < 1e-4f) { Hold(); return; }
            f.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, f);
            // Hips square to the horse (a fighting stance turns them side-on).
            Vector3 across = legs[3].position - legs[0].position; across.y = 0f;
            if (across.sqrMagnitude > 1e-6f) hips.rotation = Quaternion.FromToRotation(Vector3.Cross(across.normalized, Vector3.up), f) * hips.rotation;
            for (int i = 0; i < 6; i += 3)
            {
                Transform thigh = legs[i], shin = legs[i + 1], foot = legs[i + 2];
                float side = i == 0 ? -1f : 1f;
                // Thigh: out over the horse's side and forward, sloping down.
                Vector3 thighWant = (f * 0.55f + right * side * 0.55f + Vector3.down * 0.62f).normalized;
                Vector3 thighNow = (shin.position - thigh.position).normalized;
                thigh.rotation = Quaternion.FromToRotation(thighNow, thighWant) * thigh.rotation;
                // Shin: down along the horse's flank, heel a little back.
                Vector3 shinWant = (Vector3.down + right * side * 0.12f - f * 0.22f).normalized;
                Vector3 shinNow = (foot.position - shin.position).normalized;
                shin.rotation = Quaternion.FromToRotation(shinNow, shinWant) * shin.rotation;
                // Toes forward in the stirrup.
                Vector3 toes = foot.childCount > 0 ? foot.GetChild(0).position - foot.position : f;
                toes = Vector3.ProjectOnPlane(toes, Vector3.up);
                if (toes.sqrMagnitude > 1e-6f) foot.rotation = Quaternion.FromToRotation(toes.normalized, (f + Vector3.down * 0.2f).normalized) * foot.rotation;
            }
            if (spine != null && Mathf.Abs(lean) > 0.01f) spine.rotation = Quaternion.AngleAxis(lean, right) * spine.rotation;
            moved = saddle.position - hips.position;
            body.position += moved;
            leftAt = body.localPosition;
            Hold();
        }

        /// The lance in his fist.
        private void Hold()
        {
            if (lance == null || hand == null) return;
            if (lanceAim.sqrMagnitude < 1e-6f) return;
            lance.rotation = Quaternion.LookRotation(lanceAim.normalized);
            lance.position = hand.position;
            carry?.Invoke(lance.position + lance.forward * 3.05f * lance.lossyScale.z, lance.forward);
        }

        private void OnDestroy()
        {
            if (body != null && moved != Vector3.zero && (body.localPosition - leftAt).sqrMagnitude < 1e-10f) body.position -= moved;
        }
    }
}
