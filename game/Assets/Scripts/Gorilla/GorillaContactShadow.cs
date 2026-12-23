using UnityEngine;

namespace Bubba.Gorilla
{
    /// A soft dark patch on the floor right under a fighter's feet. The sun's shadow starts a little away from the
    /// feet (shadow bias), which makes fighters look like they float; this patch ties them to the ground.
    public class GorillaContactShadow : MonoBehaviour
    {
        static Texture2D tex;
        GorillaFighter f;
        Transform hips, patch;
        Material mat;
        float size;

        public static void Add(GorillaFighter fighter)
        {
            var c = fighter.gameObject.AddComponent<GorillaContactShadow>();
            c.f = fighter;
        }

        void Start()
        {
            hips = f.Bone("Hips");
            size = f.height * 0.5f;
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "Contact shadow";
            Destroy(q.GetComponent<Collider>());
            patch = q.transform;
            patch.rotation = Quaternion.Euler(90f, 0f, 0f);
            mat = new Material(Shader.Find("Sprites/Default")) { mainTexture = Tex(), renderQueue = 2990 };
            var r = q.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        void LateUpdate()
        {
            if (GorillaClock.Frozen) return; // online, waiting for the other player: nothing moves
            if (patch == null) return;
            var at = hips != null ? hips.position : transform.position;
            // Jumping or knocked high: the patch shrinks and fades.
            float lift = Mathf.Clamp01((at.y - f.height * 0.5f) / f.height);
            float s = size * Mathf.Lerp(1f, 0.6f, lift);
            patch.position = new Vector3(at.x, 0.015f, at.z);
            patch.localScale = new Vector3(s * 1.25f, s, 1f);
            mat.color = new Color(0f, 0f, 0f, Mathf.Lerp(0.75f, 0.15f, lift));
            patch.gameObject.SetActive(f.isActiveAndEnabled && f.gameObject.activeInHierarchy);
        }

        void OnDestroy() { if (patch != null) Destroy(patch.gameObject); if (mat != null) Destroy(mat); }

        static Texture2D Tex()
        {
            if (tex != null) return tex;
            const int n = 64;
            tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - d); a = a * a * (3f - 2f * a);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px); tex.Apply();
            return tex;
        }
    }
}
