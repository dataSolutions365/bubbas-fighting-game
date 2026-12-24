using UnityEngine;

namespace Bubba.Gorilla
{
    /// The Ice Queen's summoned polar bear (Preston's model, Resources/PolarBear): nine feet tall on its hind legs.
    /// It bursts up out of the snow behind her opponent, rears back and roars, then brings both paws crashing down
    /// on them, and sinks back into the snow. The FBX has bones but no animation; this poses them by hand.
    public class GorillaPolarBear : MonoBehaviour
    {
        /// The fur's tint over its texture (the model came out cream; this cools it toward ice white).
        public static Color Tint = new Color(0.9f, 0.95f, 1f);
        public const float Feet9 = 2.74f;

        // Beats, seconds from when it's made.
        public float rise = 0.8f, rear = 0.6f, swipe = 0.25f, life = 2.3f;
        private float born, height;
        private Vector3 at, face;
        private Transform model, chest, head, lArm, rArm, lFore, rFore;
        private Quaternion fix;
        private readonly System.Collections.Generic.Dictionary<Transform, Quaternion> rest = new System.Collections.Generic.Dictionary<Transform, Quaternion>();
        private float puff;

        /// A bear `height` metres tall at `at`, facing `face`. Null if the model isn't in the build.
        public static GorillaPolarBear Make(Vector3 at, Vector3 face, float height, float rise, float rear, float swipe, float life)
        {
            var prefab = Resources.Load<GameObject>("PolarBear/PolarBear");
            if (prefab == null) return null;
            face.y = 0f;
            if (face.sqrMagnitude < 1e-4f) face = Vector3.forward;
            var root = new GameObject("Polar bear");
            var b = root.AddComponent<GorillaPolarBear>();
            b.at = new Vector3(at.x, 0f, at.z); b.face = face.normalized; b.height = height;
            b.rise = rise; b.rear = rear; b.swipe = swipe; b.life = life;
            b.born = GorillaClock.time;
            var go = Instantiate(prefab, root.transform);
            b.model = go.transform;
            b.Dress(go);
            b.Rig();
            b.Pose(0f);
            return b;
        }

        private void Dress(GameObject go)
        {
            var color = Resources.Load<Texture2D>("PolarBear/PolarBear_Color");
            var normal = Resources.Load<Texture2D>("PolarBear/PolarBear_Normal");
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null || UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline == null) shader = Shader.Find("Standard");
            var mat = new Material(shader) { color = Tint };
            if (color != null) { mat.mainTexture = color; if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", color); }
            if (normal != null && mat.HasProperty("_BumpMap")) { mat.SetTexture("_BumpMap", normal); mat.EnableKeyword("_NORMALMAP"); }
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.2f);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.2f);
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                r.sharedMaterial = mat;
                if (r is SkinnedMeshRenderer sk) sk.updateWhenOffscreen = true;
            }
        }

        private Transform Bone(string n)
        {
            foreach (var t in model.GetComponentsInChildren<Transform>()) if (t.name == n) return t;
            return null;
        }

        /// Finds the bones, which way the model faces and how big it was made.
        private void Rig()
        {
            chest = Bone("Chest"); head = Bone("Head");
            lArm = Bone("LeftArm"); rArm = Bone("RightArm"); lFore = Bone("LeftForeArm"); rFore = Bone("RightForeArm");
            foreach (var t in new[] { chest, head, lArm, rArm, lFore, rFore }) if (t != null) rest[t] = t.localRotation;
            var spine = Bone("Spine");
            Vector3 fwd = Vector3.forward;
            if (spine != null && lFore != null && rFore != null) { fwd = (lFore.position + rFore.position) * 0.5f - spine.position; fwd.y = 0f; }
            fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : Vector3.forward;
            fix = Quaternion.Inverse(Quaternion.LookRotation(fwd)) * model.rotation;
            var rs = model.GetComponentsInChildren<Renderer>();
            float tall = 1.9f;
            if (rs.Length > 0) { var bb = rs[0].bounds; foreach (var r in rs) bb.Encapsulate(r.bounds); tall = Mathf.Max(0.1f, bb.size.y); }
            model.localScale *= height / tall;
        }

        private void Update()
        {
            if (GorillaClock.Frozen) return;
            float t = GorillaClock.time - born;
            if (t > life + 0.05f) { Destroy(gameObject); return; }
            Pose(t);
            // Snow pouring off it as it comes up out of the floor and as it goes back down.
            if ((t < rise || t > life - 0.4f) && GorillaClock.time > puff)
            {
                puff = GorillaClock.time + 0.08f;
                GorillaIce.Mist(at + Vector3.up * Random.Range(0.1f, 0.6f) * height, height * 0.25f, 1);
            }
        }

        public static void Smooth(ref float k) => k = k * k * (3f - 2f * k);

        private void Pose(float t)
        {
            // Up out of the snow, and back down into it at the end.
            float up = Mathf.Clamp01(t / rise); Smooth(ref up);
            float down = Mathf.Clamp01((t - (life - 0.4f)) / 0.4f); Smooth(ref down);
            float rearK = Mathf.Clamp01((t - rise) / rear); Smooth(ref rearK);
            float hitK = Mathf.Clamp01((t - rise - rear) / swipe); hitK *= hitK; // falling: faster and faster
            float after = Mathf.Clamp01((t - rise - rear - swipe - 0.25f) / 0.5f); Smooth(ref after);
            float lean = Mathf.Lerp(-12f * rearK, 22f, hitK) * (1f - after);
            Vector3 right = Vector3.Cross(Vector3.up, face);
            transform.position = at + face * 0.35f * height * hitK * (1f - after) * 0.5f + Vector3.down * height * ((1f - up) * 0.95f + down * 0.95f);
            transform.rotation = Quaternion.AngleAxis(lean, right) * Quaternion.LookRotation(face);
            model.localRotation = fix;
            model.localPosition = Vector3.zero;
            foreach (var kv in rest) kv.Key.localRotation = kv.Value;
            // Rear back and roar, then both paws come down on them.
            float chestA = Mathf.Lerp(-14f * rearK, 26f, hitK) * (1f - after);
            float headA = Mathf.Lerp(-26f * rearK, 10f, hitK) * (1f - after);
            float armA = Mathf.Lerp(-55f * rearK, 85f, hitK) * (1f - after);
            float foreA = Mathf.Lerp(-30f * rearK, 30f, hitK) * (1f - after);
            Turn(chest, chestA, right);
            Turn(head, headA, right);
            Turn(lArm, armA, right); Turn(rArm, armA, right);
            Turn(lFore, foreA, right); Turn(rFore, foreA, right);
        }

        /// Pitches a bone about the bear's sideways axis: positive tips it forward and down.
        private static void Turn(Transform b, float degrees, Vector3 right)
        {
            if (b == null || Mathf.Abs(degrees) < 0.01f) return;
            b.rotation = Quaternion.AngleAxis(degrees, right) * b.rotation;
        }

        /// Where its paws come down (on the floor in front of it), for the hit.
        public Vector3 Strike => at + face * height * 0.4f;

        public void SinkNow()
        {
            float t = GorillaClock.time - born;
            if (t < life - 0.4f) born -= (life - 0.4f) - t;
        }
    }
}
