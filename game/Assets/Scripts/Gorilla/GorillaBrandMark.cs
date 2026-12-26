using UnityEngine;

namespace Bubba.Gorilla
{
    /// The MEGATON stamp the factory press leaves on a fighter's chest: raised metal letters glowing white-hot,
    /// cooling to orange, then fading away a few seconds into the fight. A mark like a stamped part, nothing more.
    /// Rides on their chest bone. Switch: GorillaFighter.FactoryBrandOn.
    public class GorillaBrandMark : MonoBehaviour
    {
        private TextMesh text;
        private Light lamp;
        private Material plateMat, letterMat;
        private GorillaFighter who;
        private Transform chest;
        private float depth;

        /// Stays on the front of the chest, out past any armour, and turns in the chest's plane so the letters read
        /// the right way up to the camera however they're lying.
        private void LateUpdate()
        {
            if (GorillaClock.Frozen) return;
            if (who == null || chest == null) return;
            var neck = who.Bone("Neck"); var hips = who.Bone("Hips");
            var la = who.Bone("LeftArm"); var ra = who.Bone("RightArm");
            if (neck == null || hips == null || la == null || ra == null) return;
            Vector3 up = (neck.position - hips.position).normalized;
            Vector3 front = Vector3.Cross(ra.position - la.position, up);
            if (front.sqrMagnitude < 1e-6f) return;
            front.Normalize();
            var cam = Camera.main;
            Vector3 read = cam != null ? Vector3.ProjectOnPlane(cam.transform.up, front) : up;
            if (read.sqrMagnitude < 1e-4f) read = up;
            transform.position = chest.position + front * depth + up * 0.03f;
            transform.rotation = Quaternion.LookRotation(-front, read.normalized);
        }
        private float heatAt, coolFrom = -1f, coolFor = 3f;
        private const float FadeSeconds = 1.4f;

        public static GorillaBrandMark On(GorillaFighter who)
        {
            if (who == null) return null;
            var chest = who.Bone("Spine2") ?? who.Bone("Spine1") ?? who.Bone("Spine");
            if (chest == null || who.body == null) return null;
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null) return null;
            var root = new GameObject("MEGATON stamp");
            var mark = root.AddComponent<GorillaBrandMark>();
            // On the front of the chest, letters upright along their body: worked out from the bones, so it's right
            // however the animation has laid them (on their back on the belt, the body still faces level).
            var neck = who.Bone("Neck");
            var hips = who.Bone("Hips");
            var la = who.Bone("LeftArm") ?? who.Bone("LeftShoulder");
            var ra = who.Bone("RightArm") ?? who.Bone("RightShoulder");
            Vector3 up = neck != null && hips != null ? (neck.position - hips.position).normalized : who.body.up;
            Vector3 right = la != null && ra != null ? (ra.position - la.position) : who.body.right;
            Vector3 front = Vector3.Cross(right, up);
            if (front.sqrMagnitude < 1e-6f) front = who.body.forward;
            front.Normalize();
            float depth = 0.3f * who.height / 1.95f;
            root.transform.position = chest.position + front * depth + (neck != null ? (neck.position - chest.position) * 0.05f : Vector3.zero);
            root.transform.rotation = Quaternion.LookRotation(-front, up); // a TextMesh is read from its -Z side
            root.transform.SetParent(chest, true);
            mark.who = who; mark.chest = chest; mark.depth = depth;
            mark.text = Make(root.transform, font, "Letters", 1f);
            // A dark steel plate behind the letters, so the hot letters stand out on any armour or shirt.
            var mf0 = mark.text.GetComponent<MeshFilter>();
            bool got = mf0 != null && mf0.sharedMesh != null && mf0.sharedMesh.bounds.size.x > 1e-3f;
            Vector3 size = got ? mf0.sharedMesh.bounds.size : new Vector3(0.47f, 0.1f, 0f);
            Vector3 mid = got ? mf0.sharedMesh.bounds.center : Vector3.zero;
            var plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(plate.GetComponent<Collider>());
            plate.name = "Stamp plate";
            plate.transform.SetParent(root.transform, false);
            plate.transform.localPosition = new Vector3(0f, mid.y, 0.012f);
            plate.transform.localScale = new Vector3(size.x * 1.75f, Mathf.Max(size.y, 0.08f) * 1.35f, 0.01f);
            var pr = plate.GetComponent<Renderer>();
            var sh = Shader.Find("Unlit/Color");
            // Drawn over whatever armour sits in front of the chest (a shoulder plate kept covering half the word).
            var over = Shader.Find("Hidden/Internal-Colored");
            if (over != null)
            {
                mark.plateMat = new Material(over) { color = new Color(0.1f, 0.08f, 0.07f), renderQueue = 3100 };
                mark.plateMat.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.Always);
                mark.plateMat.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
                mark.plateMat.SetInt("_ZWrite", 0);
                pr.sharedMaterial = mark.plateMat;
            }
            else if (sh != null) { mark.plateMat = new Material(sh) { color = new Color(0.1f, 0.08f, 0.07f) }; pr.sharedMaterial = mark.plateMat; }
            mark.letterMat = new Material(font.material) { renderQueue = 3101 };
            mark.letterMat.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);
            mark.text.GetComponent<MeshRenderer>().sharedMaterial = mark.letterMat;
            // Fit across the chest.
            var mf = mark.text.GetComponent<MeshFilter>();
            float want = 0.55f * who.height / 1.95f;
            float have = mf != null && mf.sharedMesh != null ? mf.sharedMesh.bounds.size.x : 0f;
            if (have < 1e-3f) have = 0.47f; // (about how wide 7 bold letters come out at this size)
            root.transform.localScale *= want / have;
            // It glows: a little orange light on their chest while it's hot.
            mark.lamp = new GameObject("Stamp glow").AddComponent<Light>();
            mark.lamp.transform.SetParent(root.transform, false);
            mark.lamp.transform.localPosition = Vector3.back * 0.15f / Mathf.Max(1e-3f, root.transform.lossyScale.z);
            mark.lamp.type = LightType.Point; mark.lamp.color = new Color(1f, 0.5f, 0.12f); mark.lamp.range = 1.2f;
            mark.Heat();
            return mark;
        }

        private static TextMesh Make(Transform parent, Font font, string name, float size)
        {
            var t = new GameObject(name).AddComponent<TextMesh>();
            t.transform.SetParent(parent, false);
            t.transform.localScale = Vector3.one * size;
            if (size > 1f) t.transform.localPosition = Vector3.forward * 0.002f; // the glow just behind the letters
            t.text = "MEGATON"; t.font = font; t.fontSize = 96; t.characterSize = 0.01f;
            t.anchor = TextAnchor.MiddleCenter; t.alignment = TextAlignment.Center; t.fontStyle = FontStyle.Bold;
            t.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            return t;
        }

        private void OnDestroy() { if (plateMat != null) Destroy(plateMat); if (letterMat != null) Destroy(letterMat); }

        /// A fresh stamp: white-hot again.
        public void Heat() { heatAt = GorillaClock.time; coolFrom = -1f; }

        /// Start the fade: it holds `seconds`, then fades out and is gone.
        public void Cool(float seconds) { coolFor = seconds; coolFrom = GorillaClock.time; }

        private void Update()
        {
            if (GorillaClock.Frozen) return;
            if (!GorillaFighter.FactoryBrandOn) { Destroy(gameObject); return; }
            float hot = Mathf.Clamp01((GorillaClock.time - heatAt) / 3f);
            Color c = Color.Lerp(new Color(1f, 0.82f, 0.3f), new Color(1f, 0.45f, 0.08f), hot);
            float a = 1f;
            if (coolFrom >= 0f)
            {
                float r = GorillaClock.time - coolFrom - coolFor;
                if (r > 0f) a = 1f - Mathf.Clamp01(r / FadeSeconds);
                if (r > FadeSeconds) { Destroy(gameObject); return; }
            }
            if (text != null) text.color = new Color(c.r, c.g, c.b, a);
            if (plateMat != null) plateMat.color = new Color(0.1f, 0.08f, 0.07f, a);
            foreach (Transform ch in transform) if (ch.name == "Stamp plate") ch.gameObject.SetActive(a > 0.35f);
            if (lamp != null) lamp.intensity = a * Mathf.Lerp(2.5f, 0.9f, hot);
        }
    }
}
