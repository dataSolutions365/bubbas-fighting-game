using UnityEngine;

namespace Bubba.Intro
{
    /// The intro film's camera look, made without any post-processing package (shader:
    /// Resources/IntroFx/IntroPost): camera motion blur, depth of field for close-ups, bloom on lights
    /// and neon, filmic tone mapping, a grade with cold blue shadows and warm highlights, a touch of
    /// chromatic aberration, vignette and film grain, plus ambient occlusion and anamorphic streaks. IntroCinematic sets the focus for each shot.
    [RequireComponent(typeof(Camera))]
    public class IntroPost : MonoBehaviour
    {
        public float bloomThreshold = 0.8f, bloomKnee = 0.45f, bloomIntensity = 0.75f;
        public float exposure = 1.2f, contrast = 1.1f, saturation = 1.08f, vignette = 0.32f, grain = 0.035f, chroma = 0.004f;
        [Tooltip("RGB tint for the shadows, A = how much.")]
        public Color shadowTint = new Color(0.36f, 0.5f, 0.72f, 0.45f);
        [Tooltip("RGB tint for the highlights, A = how much.")]
        public Color highlightTint = new Color(0.62f, 0.5f, 0.4f, 0.35f);
        [Tooltip("Depth of field: 0 = off, else the largest blur (fraction of screen height).")]
        public float dof;
        public float focusDistance = 3f, focusRange = 3f;
        [Tooltip("Camera motion blur: 0 = off, 1 = a full frame's movement (a 360 degree shutter).")]
        public float motion = 0.5f;
        [Tooltip("When set, the finished picture goes here (shrunk if the camera renders bigger: supersampling).")]
        public RenderTexture output;
        [Tooltip("Ambient occlusion: how dark (0 = off) and how far it reaches (metres).")]
        public float ao = 0.7f, aoRadius = 0.4f;
        [Tooltip("Anamorphic streaks off bright lights: 0 = off.")]
        public float streak = 0.9f;
        public Color streakTint = new Color(0.55f, 0.7f, 1f);

        private Material mat;
        private Camera cam;
        private Matrix4x4 prevVP;
        private Vector3 prevPos;
        private Quaternion prevRot;
        private bool hasPrev;
        private int seed;
        private readonly RenderTexture[] mips = new RenderTexture[8];

        private void OnEnable()
        {
            cam = GetComponent<Camera>();
            cam.depthTextureMode |= DepthTextureMode.Depth;
            var shader = Resources.Load<Shader>("IntroFx/IntroPost");
            if (shader != null && shader.isSupported) mat = new Material(shader) { hideFlags = HideFlags.DontSave };
            else Debug.LogWarning("IntroPost: shader missing or not supported, no post-processing.");
        }

        private void OnRenderImage(RenderTexture src, RenderTexture dst)
        {
            if (mat == null) { Graphics.Blit(src, dst); return; }
            int w = src.width, h = src.height;
            var fmt = RenderTextureFormat.DefaultHDR;

            // Motion blur from the camera's own movement. A cut (a jump of the camera) gets none.
            var vp = GL.GetGPUProjectionMatrix(cam.projectionMatrix, false) * cam.worldToCameraMatrix;
            bool cut = !hasPrev || Vector3.Distance(prevPos, cam.transform.position) > 1.2f || Quaternion.Angle(prevRot, cam.transform.rotation) > 25f;
            mat.SetMatrix("_InvVP", vp.inverse);
            mat.SetMatrix("_PrevVP", cut ? vp : prevVP);
            mat.SetFloat("_MotionAmount", cut ? 0f : motion);
            prevVP = vp; prevPos = cam.transform.position; prevRot = cam.transform.rotation; hasPrev = true;
            var a = RenderTexture.GetTemporary(w, h, 0, fmt);
            if (ao > 0.001f)
            {
                mat.SetFloat("_AO", ao);
                mat.SetFloat("_AORadius", aoRadius);
                var o = RenderTexture.GetTemporary(w, h, 0, fmt);
                Graphics.Blit(src, o, mat, 6);
                Graphics.Blit(o, a, mat, 4);
                RenderTexture.ReleaseTemporary(o);
            }
            else Graphics.Blit(src, a, mat, 4);

            if (dof > 0.0005f)
            {
                mat.SetFloat("_FocusDist", focusDistance);
                mat.SetFloat("_FocusRange", Mathf.Max(0.1f, focusRange));
                mat.SetFloat("_DofRadius", dof);
                var b = RenderTexture.GetTemporary(w, h, 0, fmt);
                Graphics.Blit(a, b, mat, 3);
                RenderTexture.ReleaseTemporary(a);
                a = b;
            }

            // Bloom: bright parts, halved again and again, then added back up.
            mat.SetFloat("_Threshold", bloomThreshold);
            mat.SetFloat("_Knee", bloomKnee);
            int n = 0, mw = w / 2, mh = h / 2;
            mips[n] = RenderTexture.GetTemporary(mw, mh, 0, fmt);
            Graphics.Blit(a, mips[n], mat, 0);
            while (n + 1 < mips.Length && mw > 16 && mh > 16)
            {
                mw /= 2; mh /= 2;
                mips[n + 1] = RenderTexture.GetTemporary(mw, mh, 0, fmt);
                Graphics.Blit(mips[n], mips[n + 1], mat, 1);
                n++;
            }
            for (int i = n - 1; i >= 0; i--) Graphics.Blit(mips[i + 1], mips[i], mat, 2);

            mat.SetTexture("_BloomTex", mips[0]);
            mat.SetFloat("_BloomIntensity", bloomIntensity);
            mat.SetFloat("_Exposure", exposure);
            mat.SetFloat("_Contrast", contrast);
            mat.SetFloat("_Saturation", saturation);
            mat.SetFloat("_Vignette", vignette);
            mat.SetFloat("_Grain", grain);
            mat.SetFloat("_CA", chroma);
            mat.SetFloat("_Streak", streak);
            mat.SetColor("_StreakTint", streakTint);
            mat.SetColor("_ShadowTint", shadowTint);
            mat.SetColor("_HighlightTint", highlightTint);
            mat.SetFloat("_Seed", seed = (seed + 1) % 997);
            Graphics.Blit(a, output != null ? output : dst, mat, 5);

            RenderTexture.ReleaseTemporary(a);
            for (int i = 0; i <= n; i++) { RenderTexture.ReleaseTemporary(mips[i]); mips[i] = null; }
        }
    }
}
