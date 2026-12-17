using UnityEngine;

namespace Bubba.Gorilla
{
    /// F5's flying junk with Preston's models (Resources/Finishers/Junk_Crate, Junk_Barrel and Junk_Tire, made by
    /// tools/blender/12_finisher_props.py, each one metre on its longest side): crates, barrels and tires of mixed
    /// sizes whirling round the funnel. And how it ends: flung out of the funnel and slammed into the mat.
    public partial class GorillaFinisher
    {
        // Thrown out of the tornado, hitting the mat, and how far out (in their own sizes).
        private const float F5Fling = 2.7f, F5Land = 3.05f, F5Throw = 2.6f;

        private static readonly string[] JunkNames = { "Junk_Crate", "Junk_Barrel", "Junk_Tire" };
        private static readonly Vector2[] JunkSizes = { new Vector2(0.4f, 0.7f), new Vector2(0.5f, 0.8f), new Vector2(0.45f, 0.7f) };

        /// Wide from the side all the way through: Speed Zinc, the whole tornado, and where they land.
        private void F5Shot(float t)
        {
            if (winner == null || victim == null) { HasShot = false; return; }
            SideShot(new Vector3(spot.x, 0f, spot.z) + away * (F5Throw + 1.2f) * S, 3.6f * S, 1.7f * S, Ease(F5Fling, F5Land + 0.3f, t) * 0.06f);
        }

        /// Keeps a piece of junk out of the line from the camera to the winner: inside a tube round that line
        /// (as wide as the winner, plus the piece's own size) it's pushed out to the tube's edge.
        private Vector3 ClearOfView(Vector3 p, float size)
        {
            var cam = Camera.main;
            if (cam == null || winner == null) return p;
            Vector3 c = cam.transform.position;
            Vector3 w = winner.transform.position + Vector3.up * winner.height * 0.5f;
            Vector3 seg = w - c;
            if (seg.sqrMagnitude < 1e-4f) return p;
            float k = Mathf.Clamp01(Vector3.Dot(p - c, seg) / seg.sqrMagnitude);
            Vector3 q = c + seg * k;
            Vector3 off = p - q;
            float room = (winner.height * 0.6f + size) * Mathf.Lerp(0.5f, 1f, k);
            if (off.sqrMagnitude >= room * room) return p;
            if (off.sqrMagnitude < 1e-6f) off = Vector3.up;
            return q + off.normalized * room;
        }

        /// One piece of junk for slot i (null: no models, so the old boxes and cylinders are used).
        private Transform JunkModel(int i)
        {
            int k = i % JunkNames.Length;
            var prefab = Resources.Load<GameObject>("Finishers/" + JunkNames[k]);
            if (prefab == null) return null;
            var go = Instantiate(prefab);
            made.Add(go);
            var mat = FinisherMat(JunkNames[k]);
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                if (mat != null) r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
            go.transform.localScale = prefab.transform.localScale * Random.Range(JunkSizes[k].x, JunkSizes[k].y);
            return go.transform;
        }
    }
}
