using System.Collections.Generic;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// Megaton's two steel arms: they glow, crackle, vent steam, and the right forearm can fire off its elbow on a chain.
    ///
    /// The power level reads from the colour alone (Preston's combined design):
    ///   tier 1  Spark Plug         electric blue, arcs crackling over the knuckles
    ///   tier 2  Rocket Fist        cyan, white steam out of the elbows
    ///   tier 3  Overclock Barrage  molten orange-gold, plasma arcs
    ///   tier 4  Critical Mass      reactor red
    ///
    /// The glow is a second skin over only the arms (the same mesh and bones, only the arm triangles, a little
    /// puffed out, drawn over it in the colour), so the steel itself lights up and nothing else does.
    /// The flying forearm is cut out of his own skin the moment it fires (same texture), and the real forearm is
    /// folded away to nothing at the elbow until it locks back on.
    [DefaultExecutionOrder(500)] // after GorillaBody (100) and the finishers (200) have posed the body
    public class GorillaMegatonArms : MonoBehaviour
    {
        public static readonly Color Static = new Color(0.3f, 0.6f, 1f);
        public static readonly Color Vent = new Color(0.35f, 0.95f, 1f);
        public static readonly Color Molten = new Color(1f, 0.6f, 0.12f);
        public static readonly Color Reactor = new Color(1f, 0.16f, 0.06f);
        private static readonly Color SteamColor = new Color(0.92f, 0.95f, 0.98f, 0.55f);

        public static Color TierColor(int tier) => tier <= 1 ? Static : tier == 2 ? Vent : tier == 3 ? Molten : Reactor;

        private GorillaFighter f;
        private ArmGlow glow;
        private float level, levelTo, holdUntil, fadeSeconds = 0.5f;
        private Color color = Static;
        private int tier;
        private float nextArc, nextSteam, steamUntil, steamSize;

        // The right forearm, fired off on a chain.
        private Transform foreArm, hand;
        private Vector3 foreArmScale = Vector3.one;
        private bool armOff;
        private Transform rocket;              // pivot at the elbow end of the flying piece
        private GameObject rocketMesh;
        private readonly List<Transform> links = new List<Transform>();
        private Material chainMat;
        private GameObject chainRoot;
        private float nextTrail;

        public static GorillaMegatonArms For(GorillaFighter f)
        {
            if (f == null) return null;
            var a = f.GetComponent<GorillaMegatonArms>();
            if (a == null) { a = f.gameObject.AddComponent<GorillaMegatonArms>(); a.f = f; }
            return a;
        }

        private void Start()
        {
            if (f == null) f = GetComponent<GorillaFighter>();
            foreArm = f != null ? f.Bone("RightForeArm") : null;
            hand = f != null ? f.Bone("RightHand") : null;
            if (foreArm != null) foreArmScale = foreArm.localScale;
        }

        private void EnsureGlow()
        {
            if (glow != null || f == null) return;
            glow = ArmGlow.Build(Skin(f.transform), "Megaton arm glow");
        }

        /// The fighter's own skin (the biggest skinned mesh under it).
        public static SkinnedMeshRenderer Skin(Transform root)
        {
            SkinnedMeshRenderer best = null;
            int most = -1;
            foreach (var s in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (s.sharedMesh == null || s.name.Contains("glow")) continue;
                if (s.sharedMesh.vertexCount > most) { most = s.sharedMesh.vertexCount; best = s; }
            }
            return best;
        }

        // ----- the glow -----

        /// Lights the arms up in this tier's colour and keeps them lit for this long (then they cool off).
        public void Glow(int tierNow, float amount, float seconds, float fade = 0.5f)
        {
            EnsureGlow();
            tier = tierNow;
            color = TierColor(tierNow);
            levelTo = Mathf.Max(levelTo, amount);
            if (amount > level) level = Mathf.Lerp(level, amount, 0.5f);
            holdUntil = Mathf.Max(holdUntil, GorillaClock.time + seconds);
            fadeSeconds = Mathf.Max(0.05f, fade);
        }

        /// Sets the glow directly (the barrage heats up blow by blow).
        public void Heat(Color c, float amount, float seconds, int tierNow)
        {
            EnsureGlow();
            color = c;
            tier = tierNow;
            level = levelTo = amount;
            holdUntil = GorillaClock.time + seconds;
        }

        /// Steam out of both elbows (and the shoulders when it's big) for this long.
        public void Steam(float seconds, float size = 1f)
        {
            steamUntil = Mathf.Max(steamUntil, GorillaClock.time + seconds);
            steamSize = size;
        }

        public void Cool() { levelTo = 0f; holdUntil = 0f; }

        public bool Hot => level > 0.05f;

        private void Update()
        {
            if (GorillaClock.Frozen) return; // online, waiting for the other player: nothing moves
            // The forearm is folded away only while it's drawn: the animation and the arm IK always see a whole arm.
            if (armOff && foreArm != null) foreArm.localScale = foreArmScale;
        }

        private void LateUpdate()
        {
            if (GorillaClock.Frozen) return; // online, waiting for the other player: nothing moves
            if (f == null) return;
            if (GorillaClock.time > holdUntil) levelTo = 0f;
            level = Mathf.MoveTowards(level, levelTo, Time.deltaTime / (levelTo > level ? 0.12f : fadeSeconds));
            if (glow != null)
            {
                glow.Set(color, level * (0.85f + 0.15f * Mathf.Sin(GorillaClock.time * (tier >= 3 ? 30f : 14f))));
                glow.Visible(level > 0.02f && !f.IsKO && SkinVisible());
            }
            if (level > 0.15f && GorillaClock.time > nextArc && !f.IsKO) { nextArc = GorillaClock.time + (tier >= 3 ? 0.04f : 0.07f); Arcs(); }
            if (GorillaClock.time < steamUntil && GorillaClock.time > nextSteam && !f.IsKO) { nextSteam = GorillaClock.time + 0.06f; Puffs(steamSize); }
            if (armOff && foreArm != null) foreArm.localScale = foreArmScale * 0.001f;
            DrawChain();
        }

        private bool SkinVisible()
        {
            var s = Skin(f.transform);
            return s != null && s.enabled && s.gameObject.activeInHierarchy;
        }

        /// Little jagged arcs of electricity crawling over the arm plates.
        private void Arcs()
        {
            foreach (var side in new[] { "Left", "Right" })
            {
                var el = f.Bone(side + "ForeArm"); var ha = f.Bone(side + "Hand"); var sh = f.Bone(side + "Arm");
                if (el == null || ha == null) continue;
                if (side == "Right" && armOff) continue;
                Vector3 a = Random.value < 0.5f || sh == null ? Vector3.Lerp(el.position, ha.position, Random.value) : Vector3.Lerp(sh.position, el.position, Random.value);
                Vector3 b = a + Random.onUnitSphere * 0.16f * f.scale;
                Vector3 mid = (a + b) * 0.5f + Random.onUnitSphere * 0.05f * f.scale;
                Color c = Color.Lerp(color, Color.white, 0.45f);
                GorillaSuperFx.Streak(a, mid, c, 0.012f * f.scale, 0.08f);
                GorillaSuperFx.Streak(mid, b, c, 0.01f * f.scale, 0.08f);
                if (Random.value < 0.35f) GorillaSuperFx.Flash(ha.position, color, (0.12f + 0.1f * tier) * f.scale, 0.1f);
            }
        }

        private void Puffs(float size)
        {
            foreach (var side in new[] { "Left", "Right" })
            {
                var el = f.Bone(side + "ForeArm");
                if (el != null) GorillaSuperFx.Puff(el.position + Random.insideUnitSphere * 0.05f * f.scale, SteamColor, 0.28f * size * f.scale, 0.55f);
                var sh = f.Bone(side + "Arm");
                if (sh != null && size > 1.2f) GorillaSuperFx.Puff(sh.position + Vector3.up * 0.05f * f.scale, SteamColor, 0.25f * size * f.scale, 0.5f);
            }
        }

        // ----- the rocket fist -----

        public bool ArmOut => armOff;
        public Vector3 Elbow => foreArm != null ? foreArm.position : transform.position + Vector3.up * f.height * 0.6f;
        /// Where the flying fist's knuckles are right now.
        public Vector3 FistAt => rocket != null ? rocket.position + rocket.forward * fistLength : Elbow;
        private float fistLength = 0.5f;
        public float FistLength => fistLength;

        /// The right forearm fires off its elbow. Returns false when it can't (no forearm bone).
        public bool Launch()
        {
            if (armOff || foreArm == null || hand == null || f == null) return false;
            var skin = Skin(f.transform);
            if (skin == null || skin.sharedMesh == null || !skin.sharedMesh.isReadable) return false;
            var piece = CutForearm(skin);
            if (piece == null) return false;
            // The pivot sits at the elbow, pointing down the forearm toward the knuckles.
            Vector3 dir = hand.position - foreArm.position;
            fistLength = dir.magnitude * 1.25f; // past the wrist to the knuckles
            rocket = new GameObject("Rocket fist").transform;
            rocket.SetPositionAndRotation(foreArm.position, Quaternion.LookRotation(dir.sqrMagnitude > 1e-6f ? dir.normalized : f.Forward, Vector3.up));
            piece.transform.SetParent(rocket, true);
            rocketMesh = piece;
            armOff = true;
            // A puff and a bang at the elbow as it fires.
            GorillaSuperFx.Flash(foreArm.position, Vent, 0.6f * f.scale, 0.15f);
            GorillaSuperFx.Ring(foreArm.position, Color.white, 0.35f * f.scale, 0.25f, dir);
            for (int i = 0; i < 4; i++) GorillaSuperFx.Puff(foreArm.position + Random.insideUnitSphere * 0.08f * f.scale, SteamColor, 0.35f * f.scale, 0.5f);
            return true;
        }

        /// Puts the flying forearm here, pointing this way (world). Leaves a hot trail behind it.
        public void Fly(Vector3 elbowEnd, Vector3 pointing, Color trail)
        {
            if (rocket == null) return;
            Vector3 was = rocket.position;
            rocket.position = elbowEnd;
            if (pointing.sqrMagnitude > 1e-6f) rocket.rotation = Quaternion.LookRotation(pointing.normalized, Vector3.up);
            if (GorillaClock.time > nextTrail && (elbowEnd - was).sqrMagnitude > 1e-6f)
            {
                nextTrail = GorillaClock.time + 0.02f;
                GorillaSuperFx.Flash(elbowEnd, trail, 0.3f * f.scale, 0.12f);
                GorillaSuperFx.Puff(elbowEnd, SteamColor, 0.22f * f.scale, 0.3f);
            }
        }

        /// The chain yanked it home: it locks back on with a clank.
        public void Relock(bool clank = true)
        {
            if (!armOff) return;
            armOff = false;
            if (foreArm != null) foreArm.localScale = foreArmScale;
            if (rocket != null) Destroy(rocket.gameObject);
            rocket = null; rocketMesh = null;
            HideChain();
            if (clank && foreArm != null)
            {
                GorillaSuperFx.Flash(foreArm.position, Color.white, 0.45f * f.scale, 0.12f);
                GorillaSlash.At(foreArm.position, 0.7f * f.scale, 2, new Color(1f, 0.85f, 0.5f));
                GorillaSuperFx.Puff(foreArm.position, SteamColor, 0.4f * f.scale, 0.5f);
            }
        }

        private void DrawChain()
        {
            if (!armOff || rocket == null || foreArm == null) { HideChain(); return; }
            Vector3 a = foreArm.position, b = rocket.position;
            float len = Vector3.Distance(a, b);
            float link = 0.085f * f.scale;
            int n = Mathf.Clamp(Mathf.CeilToInt(len / link), 0, 90);
            if (chainRoot == null)
            {
                chainRoot = new GameObject("Rocket fist chain");
                chainMat = new Material(Shader.Find("Standard")) { color = new Color(0.32f, 0.33f, 0.36f) };
                if (chainMat.HasProperty("_Metallic")) chainMat.SetFloat("_Metallic", 0.9f);
                if (chainMat.HasProperty("_Glossiness")) chainMat.SetFloat("_Glossiness", 0.6f);
            }
            chainRoot.SetActive(true);
            while (links.Count < n)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                Destroy(g.GetComponent<Collider>());
                g.name = "Link";
                g.transform.SetParent(chainRoot.transform, false);
                var r = g.GetComponent<Renderer>();
                r.sharedMaterial = chainMat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                links.Add(g.transform);
            }
            Vector3 dir = len > 1e-4f ? (b - a) / len : Vector3.forward;
            // A real chain sags a little while it's slack (not when it's pulling hard).
            for (int i = 0; i < links.Count; i++)
            {
                var l = links[i];
                if (i >= n) { l.gameObject.SetActive(false); continue; }
                l.gameObject.SetActive(true);
                float k = (i + 0.5f) / n;
                Vector3 p = Vector3.Lerp(a, b, k) + Vector3.down * Mathf.Sin(k * Mathf.PI) * 0.04f * f.scale;
                l.position = p;
                // Links alternate a quarter turn, like a real chain.
                l.rotation = Quaternion.LookRotation(dir) * Quaternion.Euler(90f, 0f, i % 2 == 0 ? 0f : 90f);
                l.localScale = new Vector3(0.05f, 0.06f, 0.02f) * f.scale;
            }
        }

        private void HideChain()
        {
            if (chainRoot != null) chainRoot.SetActive(false);
        }

        /// A mesh of just the right forearm and hand as they're posed this frame, in world space, with his texture.
        private GameObject CutForearm(SkinnedMeshRenderer skin)
        {
            var mesh = skin.sharedMesh;
            var weights = mesh.boneWeights;
            var bones = skin.bones;
            if (weights == null || weights.Length != mesh.vertexCount || bones == null) return null;
            var keep = new bool[bones.Length];
            for (int i = 0; i < bones.Length; i++)
                if (bones[i] != null && (bones[i].name.Contains("RightForeArm") || bones[i].name.Contains("RightHand"))) keep[i] = true;
            // Skinned by hand (each kept point through its bones, as posed this frame): exact world positions,
            // whatever rotation or scale the model was imported with.
            var v = mesh.vertices; var n = mesh.normals; var uv = mesh.uv; var binds = mesh.bindposes;
            var mats = new Matrix4x4[bones.Length];
            for (int i = 0; i < bones.Length; i++) mats[i] = bones[i] != null && i < binds.Length ? bones[i].localToWorldMatrix * binds[i] : Matrix4x4.identity;
            Vector3 origin = skin.transform.position;
            var map = new Dictionary<int, int>();
            var nv = new List<Vector3>(); var nn = new List<Vector3>(); var nuv = new List<Vector2>(); var tris = new List<int>();
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                var t = mesh.GetTriangles(s);
                for (int i = 0; i + 2 < t.Length; i += 3)
                {
                    if (!Kept(weights[t[i]], keep) || !Kept(weights[t[i + 1]], keep) || !Kept(weights[t[i + 2]], keep)) continue;
                    for (int j = 0; j < 3; j++)
                    {
                        int o = t[i + j];
                        if (!map.TryGetValue(o, out int m))
                        {
                            m = nv.Count; map[o] = m;
                            var w = weights[o];
                            Vector3 pos = Vector3.zero, nor = Vector3.zero;
                            Vector3 nrm = n != null && n.Length > o ? n[o] : Vector3.up;
                            void Add(int b, float wt) { if (wt <= 0f || b < 0 || b >= mats.Length) return; pos += mats[b].MultiplyPoint3x4(v[o]) * wt; nor += mats[b].MultiplyVector(nrm) * wt; }
                            Add(w.boneIndex0, w.weight0); Add(w.boneIndex1, w.weight1); Add(w.boneIndex2, w.weight2); Add(w.boneIndex3, w.weight3);
                            nv.Add(pos - origin);
                            nn.Add(nor.sqrMagnitude > 1e-8f ? nor.normalized : Vector3.up);
                            nuv.Add(uv != null && uv.Length > o ? uv[o] : Vector2.zero);
                        }
                        tris.Add(m);
                    }
                }
            }
            if (tris.Count == 0) return null;
            var cut = new Mesh { name = "Megaton forearm" };
            if (nv.Count > 65000) cut.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            cut.SetVertices(nv); cut.SetNormals(nn); cut.SetUVs(0, nuv); cut.SetTriangles(tris, 0);
            cut.RecalculateBounds();
            var go = new GameObject("Flying forearm");
            go.transform.position = skin.transform.position;
            go.AddComponent<MeshFilter>().sharedMesh = cut;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = skin.sharedMaterial;
            return go;
        }

        private static bool Kept(BoneWeight w, bool[] keep)
        {
            int best = w.boneIndex0; float bw = w.weight0;
            if (w.weight1 > bw) { best = w.boneIndex1; bw = w.weight1; }
            if (w.weight2 > bw) { best = w.boneIndex2; bw = w.weight2; }
            if (w.weight3 > bw) { best = w.boneIndex3; }
            return best >= 0 && best < keep.Length && keep[best];
        }

        private void OnDisable() => Relock(false);

        private void OnDestroy()
        {
            Relock(false);
            if (glow != null) glow.Destroy();
            if (chainRoot != null) Destroy(chainRoot);
            if (chainMat != null) Destroy(chainMat);
        }
    }

    /// A glowing second skin over just the arms of a fighter (the same bones, only the arm triangles, puffed out a
    /// touch and drawn over it in the colour). Lives outside the fighter so nothing that walks the fighter's renderers trips on it.
    public class ArmGlow
    {
        private SkinnedMeshRenderer shell;
        private Material mat;

        private static readonly Dictionary<Mesh, Mesh> shells = new Dictionary<Mesh, Mesh>();

        public static ArmGlow Build(SkinnedMeshRenderer skin, string name)
        {
            if (skin == null || skin.sharedMesh == null || !skin.sharedMesh.isReadable) return null;
            var src = skin.sharedMesh;
            if (!shells.TryGetValue(src, out var m) || m == null)
            {
                m = ShellOf(skin);
                if (m == null) return null;
                shells[src] = m;
            }
            var go = new GameObject(name);
            go.transform.SetPositionAndRotation(skin.transform.position, skin.transform.rotation);
            var r = go.AddComponent<SkinnedMeshRenderer>();
            r.sharedMesh = m;
            r.bones = skin.bones;
            r.rootBone = skin.rootBone;
            r.updateWhenOffscreen = true;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            var sh = Shader.Find("Sprites/Default"); // tints the steel the colour (added light washed it out to white)
            var mat = new Material(sh);
            r.sharedMaterial = mat;
            r.enabled = false;
            return new ArmGlow { shell = r, mat = mat };
        }

        private static Mesh ShellOf(SkinnedMeshRenderer skin)
        {
            var src = skin.sharedMesh;
            var bones = skin.bones;
            var w = src.boneWeights;
            if (bones == null || w == null || w.Length != src.vertexCount) return null;
            var arm = new bool[bones.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i] == null) continue;
                string b = bones[i].name;
                arm[i] = b.EndsWith("LeftArm") || b.EndsWith("RightArm") || b.Contains("ForeArm") || b.Contains("LeftHand") || b.Contains("RightHand");
            }
            var verts = src.vertices; var normals = src.normals;
            float push = src.bounds.size.magnitude * 0.0025f; // a few millimetres out from the steel, so it never flickers through
            var puffed = new Vector3[verts.Length];
            for (int i = 0; i < verts.Length; i++) puffed[i] = verts[i] + (normals != null && normals.Length == verts.Length ? normals[i] * push : Vector3.zero);
            var tris = new List<int>();
            for (int s = 0; s < src.subMeshCount; s++)
            {
                var t = src.GetTriangles(s);
                for (int i = 0; i + 2 < t.Length; i += 3)
                    if (Arm(w[t[i]], arm) && Arm(w[t[i + 1]], arm) && Arm(w[t[i + 2]], arm)) { tris.Add(t[i]); tris.Add(t[i + 1]); tris.Add(t[i + 2]); }
            }
            if (tris.Count == 0) return null;
            var m = new Mesh { name = src.name + " arm glow", indexFormat = src.indexFormat };
            m.vertices = puffed;
            if (normals != null && normals.Length == verts.Length) m.normals = normals;
            m.uv = src.uv;
            m.boneWeights = w;
            m.bindposes = src.bindposes;
            m.SetTriangles(tris, 0);
            m.bounds = src.bounds;
            return m;
        }

        private static bool Arm(BoneWeight w, bool[] arm)
        {
            int best = w.boneIndex0; float bw = w.weight0;
            if (w.weight1 > bw) { best = w.boneIndex1; bw = w.weight1; }
            if (w.weight2 > bw) { best = w.boneIndex2; bw = w.weight2; }
            if (w.weight3 > bw) { best = w.boneIndex3; }
            return best >= 0 && best < arm.Length && arm[best];
        }

        public void Set(Color c, float amount)
        {
            if (mat == null) return;
            var col = new Color(c.r, c.g, c.b, Mathf.Clamp01(amount) * 0.62f);
            if (mat.HasProperty("_TintColor")) mat.SetColor("_TintColor", col);
            mat.color = col;
        }

        public void Visible(bool on) { if (shell != null) shell.enabled = on; }

        public void Destroy()
        {
            if (shell != null) Object.Destroy(shell.gameObject);
            if (mat != null) Object.Destroy(mat);
        }
    }
}
