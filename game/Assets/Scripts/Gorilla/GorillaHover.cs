using UnityEngine;

namespace Bubba.Gorilla
{
    /// Chrome Sea never touches the floor: she floats a little above it with a slow bob,
    /// toes pointed and legs hanging loose. Runs after GorillaBody has put the feet on the floor.
    [DefaultExecutionOrder(150)]
    public class GorillaHover : MonoBehaviour
    {
        public GorillaFighter fighter;
        public Transform model;
        [Tooltip("How high she floats, in metres (for a 1.65 m fighter).")]
        public float height = 0.32f;
        [Tooltip("How far up and down the bob goes, in metres.")]
        public float bob = 0.06f;
        public float bobSpeed = 1.7f;

        private Transform leftFoot, rightFoot, leftShin, rightShin;
        private float phase;
        private float on = 1f;
        /// What was added last frame, and where that left the model: if nothing has put the model back since
        /// (a paired move with the body pose off), the old lift comes off first, so it never piles up.
        private float lifted;
        private Vector3 leftAt;

        public static GorillaHover Add(GorillaFighter f, Transform model)
        {
            var h = f.gameObject.AddComponent<GorillaHover>();
            h.fighter = f;
            h.model = model;
            h.leftFoot = Find(model, "LeftFoot"); h.rightFoot = Find(model, "RightFoot");
            h.leftShin = Find(model, "LeftLeg"); h.rightShin = Find(model, "RightLeg");
            h.phase = Random.value * 10f;
            return h;
        }

        private void LateUpdate()
        {
            if (GorillaClock.Frozen) return; // online, waiting for the other player: nothing moves
            if (fighter == null || model == null) return;
            // Lying flat or held by someone: no floating.
            bool ground = fighter.IsKO || fighter.heldBy != null || fighter.IsDown || (fighter.pose != null && fighter.pose.free);
            on = Mathf.MoveTowards(on, ground ? 0f : 1f, Time.deltaTime * 3f);
            if (lifted != 0f && (model.localPosition - leftAt).sqrMagnitude < 1e-10f) model.position -= Vector3.up * lifted;
            lifted = 0f;
            if (on <= 0.001f) return;
            float k = fighter.height / 1.65f;
            float y = (height + bob * Mathf.Sin((GorillaClock.time + phase) * bobSpeed * Mathf.PI)) * k * on;
            model.position += Vector3.up * y;
            lifted = y;
            leftAt = model.localPosition;
            // Loose legs: the shins swing back a touch and the toes point down.
            float sway = Mathf.Sin((GorillaClock.time + phase) * bobSpeed * Mathf.PI * 0.5f) * 4f;
            Vector3 side = Vector3.Cross(Vector3.up, fighter.Forward).normalized;
            if (side.sqrMagnitude < 0.5f) return;
            Bend(leftShin, side, (10f + sway) * on);
            Bend(rightShin, side, (14f - sway) * on);
            Bend(leftFoot, side, 28f * on);
            Bend(rightFoot, side, 28f * on);
        }

        private static void Bend(Transform t, Vector3 axis, float degrees)
        {
            if (t != null) t.rotation = Quaternion.AngleAxis(degrees, axis) * t.rotation;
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
    }
}
