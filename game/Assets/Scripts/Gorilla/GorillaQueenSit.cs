using UnityEngine;

namespace Bubba.Gorilla
{
    /// Sits a fighter down (her rig has no sitting recording): after the animation and the body's own fixes have
    /// posed her, each thigh is swung forward until it is level, each shin hangs straight down from the knee, the
    /// feet keep the angle they had, and the whole body drops until the feet are back where they were. The upper
    /// body keeps whatever the animation is playing, so she can gesture and point while seated.
    [DefaultExecutionOrder(210)] // after GorillaBody (100) and the finishers (200)
    public class GorillaQueenSit : MonoBehaviour
    {
        public float target;          // 0 standing, 1 seated
        public float amount;          // eased toward target
        public float speed = 2.5f;    // how fast (full sit in about 1 / speed seconds)
        private Transform body, hips;
        private Transform[] legs;     // thigh, shin, foot; left then right
        private Vector3 dropped, leftAt; // last frame's drop, and where it left the body (undone if nobody reset it)

        public static GorillaQueenSit On(GorillaFighter f)
        {
            var s = f.GetComponent<GorillaQueenSit>();
            if (s == null) s = f.gameObject.AddComponent<GorillaQueenSit>();
            s.body = f.body;
            s.hips = f.Bone("Hips");
            s.legs = new[] { f.Bone("LeftUpLeg"), f.Bone("LeftLeg"), f.Bone("LeftFoot"), f.Bone("RightUpLeg"), f.Bone("RightLeg"), f.Bone("RightFoot") };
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
                Vector3 thighWant = (f + right * side * 0.12f + Vector3.down * 0.08f).normalized;
                Vector3 thighNow = (shin.position - thigh.position).normalized;
                thigh.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(thighNow, thighWant), k) * thigh.rotation;
                // Shin: straight down from the knee, the foot a touch forward.
                Vector3 shinWant = (Vector3.down + f * 0.12f).normalized;
                Vector3 shinNow = (foot.position - shin.position).normalized;
                Vector3 shinLerp = Vector3.Slerp(shinNow, shinWant, k);
                shin.rotation = Quaternion.FromToRotation(shinNow, shinLerp) * shin.rotation;
                foot.rotation = footWas;
            }
            // Down until the feet are back on what they stood on.
            float footNow = (legs[2].position.y + legs[5].position.y) * 0.5f;
            dropped = Vector3.down * (footNow - footY);
#if UNITY_EDITOR
            if (GorillaClock.frame % 6 == 0)
                Debug.Log($"SIT amount={amount:0.00} drop={footNow - footY:0.000} thigh={(legs[1].position - legs[0].position).normalized} shin={(legs[2].position - legs[1].position).normalized} hipsY={(hips != null ? hips.position.y : -1f):0.00}");
#endif
            body.position += dropped;
            leftAt = body.localPosition;
        }
    }
}
