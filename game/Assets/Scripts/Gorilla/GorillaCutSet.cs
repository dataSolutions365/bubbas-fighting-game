using System.Collections.Generic;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// A movie set a SUPER! cuts away to (the pinball machine, the rooftop, the lava river, the sunken throne room,
    /// the freight train, ...): built from shapes round the middle of the arena, which hides while it's up (the same
    /// trick as the factory and the 1920s street). The arena keeps its weather on it every frame
    /// (GorillaArenaSuper.CutAwayScene). Only one at a time.
    public class GorillaCutSet : MonoBehaviour
    {
        public static GorillaCutSet Current { get; private set; }
        public Color Sky = new Color(0.03f, 0.04f, 0.08f);
        public Color FogColor = new Color(0.05f, 0.06f, 0.1f);
        public float FogStart = 15f, FogEnd = 90f;
        public Color Ambient = new Color(0.35f, 0.36f, 0.45f);

        private readonly List<Renderer> hidden = new List<Renderer>();
        private readonly List<bool> wasOn = new List<bool>();
        private readonly List<Light> dimmed = new List<Light>();
        private readonly List<Material> mats = new List<Material>();
        private bool fog; private Color fogColor, amSky, amEq, amGround; private float fogStart, fogEnd; private FogMode fogMode;
        private UnityEngine.Rendering.AmbientMode amMode;

        /// Puts up a new set at `centre`, its +Z along `forward`, and hides the arena.
        public static GorillaCutSet Open(string name, Vector3 centre, Vector3 forward)
        {
            if (Current != null) Current.Close();
            var s = new GameObject(name).AddComponent<GorillaCutSet>();
            forward.y = 0f;
            s.transform.SetPositionAndRotation(new Vector3(centre.x, 0f, centre.z), Quaternion.LookRotation(forward.sqrMagnitude > 1e-4f ? forward.normalized : Vector3.forward));
            var stage = FindAnyObjectByType<GorillaStage>();
            if (stage != null)
            {
                foreach (var r in stage.GetComponentsInChildren<Renderer>(true)) { s.hidden.Add(r); s.wasOn.Add(r.enabled); r.enabled = false; }
                foreach (var l in stage.GetComponentsInChildren<Light>()) if (l.enabled) { l.enabled = false; s.dimmed.Add(l); }
            }
            s.fog = RenderSettings.fog; s.fogColor = RenderSettings.fogColor; s.fogStart = RenderSettings.fogStartDistance;
            s.fogEnd = RenderSettings.fogEndDistance; s.fogMode = RenderSettings.fogMode;
            s.amMode = RenderSettings.ambientMode; s.amSky = RenderSettings.ambientSkyColor;
            s.amEq = RenderSettings.ambientEquatorColor; s.amGround = RenderSettings.ambientGroundColor;
            Current = s;
            return s;
        }

        /// A point in the set's own frame, in the world.
        public Vector3 At(float x, float y, float z) => transform.TransformPoint(new Vector3(x, y, z));
        public Vector3 Dir(float x, float z) => transform.TransformDirection(new Vector3(x, 0f, z)).normalized;

        /// A lit shape (or `glow`: unlit, its own colour, for lights, neon and lava).
        public Transform Part(PrimitiveType type, string name, Color c, Vector3 at, Vector3 size, Vector3 euler = default, Transform parent = null, bool glow = false, float metal = 0f)
        {
            var g = GameObject.CreatePrimitive(type);
            g.name = name;
            Destroy(g.GetComponent<Collider>());
            var r = g.GetComponent<Renderer>();
            r.sharedMaterial = glow ? Glow(c) : Lit(c, metal);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            g.transform.SetParent(parent != null ? parent : transform, false);
            g.transform.localPosition = at; g.transform.localScale = size; g.transform.localRotation = Quaternion.Euler(euler);
            return g.transform;
        }

        public Light Lamp(Vector3 at, Color c, float range, float intensity, Transform parent = null)
        {
            var g = new GameObject("Set light");
            g.transform.SetParent(parent != null ? parent : transform, false);
            g.transform.localPosition = at;
            var l = g.AddComponent<Light>();
            l.type = LightType.Point; l.color = c; l.range = range; l.intensity = intensity; l.shadows = LightShadows.None;
            return l;
        }

        private static readonly System.Collections.Generic.Dictionary<Font, Material> depthFonts = new System.Collections.Generic.Dictionary<Font, Material>();

        /// 3D words that hide behind things in front of them (the plain font material draws over everything, so shop
        /// signs showed through the fighters).
        public static void DepthTested(TextMesh tm)
        {
            if (tm == null) return;
            var font = tm.font != null ? tm.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null || font.material == null) return;
            tm.font = font;
            if (!depthFonts.TryGetValue(font, out var m) || m == null)
            {
                var sh = Shader.Find("Bubba/StageText");
                if (sh != null) m = new Material(sh) { mainTexture = font.material.mainTexture };
                else { m = new Material(font.material); m.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.LessEqual); }
                depthFonts[font] = m;
            }
            var r = tm.GetComponent<MeshRenderer>();
            if (r != null) r.sharedMaterial = m;
        }

        public TextMesh Words(string text, Vector3 at, Vector3 euler, float size, Color c, Transform parent = null)
        {
            var g = new GameObject("Set words");
            g.transform.SetParent(parent != null ? parent : transform, false);
            g.transform.localPosition = at; g.transform.localRotation = Quaternion.Euler(euler);
            var tm = g.AddComponent<TextMesh>();
            tm.text = text; tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center;
            tm.characterSize = size; tm.fontSize = 64; tm.color = c;
            DepthTested(tm);
            return tm;
        }

        public Material Lit(Color c, float metal = 0f)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null || UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline == null) shader = Shader.Find("Standard");
            var m = new Material(shader) { color = c };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.25f + metal * 0.5f);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.25f + metal * 0.5f);
            mats.Add(m);
            return m;
        }

        public Material Glow(Color c)
        {
            var m = new Material(Shader.Find("Sprites/Default")) { color = c };
            mats.Add(m);
            return m;
        }

        /// Every frame while it's up (the arena sets its own fog and ambient each frame).
        public void Weather()
        {
            foreach (var r in hidden) if (r != null) r.enabled = false;
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = FogColor;
            RenderSettings.fogStartDistance = FogStart; RenderSettings.fogEndDistance = FogEnd;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = Ambient;
        }

        public void Close()
        {
            for (int i = 0; i < hidden.Count; i++) if (hidden[i] != null) hidden[i].enabled = wasOn[i];
            foreach (var l in dimmed) if (l != null) l.enabled = true;
            RenderSettings.fog = fog; RenderSettings.fogColor = fogColor; RenderSettings.fogStartDistance = fogStart;
            RenderSettings.fogEndDistance = fogEnd; RenderSettings.fogMode = fogMode;
            RenderSettings.ambientMode = amMode; RenderSettings.ambientSkyColor = amSky;
            RenderSettings.ambientEquatorColor = amEq; RenderSettings.ambientGroundColor = amGround;
            if (Current == this) Current = null;
            foreach (var m in mats) if (m != null) Destroy(m);
            Destroy(gameObject);
        }

        private void OnDestroy() { if (Current == this) Current = null; }
    }
}
