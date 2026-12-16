using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// Loads the arena models Preston makes in Hyper3D (.glb, saved in Resources/ArenaModels as name.glb.bytes)
    /// without any package: meshes, the node tree and PBR materials (base colour, normal map, emission),
    /// turned into Standard-shader objects. Each file is read once and kept as a hidden template; Place() clones it.
    /// Rodin's .glb files are plain (no Draco or meshopt compression), which is all this reads.
    public static class GorillaGlb
    {
        private static readonly Dictionary<string, GameObject> templates = new Dictionary<string, GameObject>();
        private static readonly HashSet<string> missing = new HashSet<string>();

        /// Whether the model file is in the build.
        public static bool Has(string name) => Template(name) != null;

        /// A copy of the model standing on the ground at <paramref name="at"/>, scaled so it is <paramref name="height"/> metres tall,
        /// turned <paramref name="yaw"/> degrees. Null when the model isn't there (the caller keeps its code-built stand-in).
        public static Transform Place(Transform parent, string name, Vector3 at, float height, float yaw = 0f, bool shadows = false)
        {
            var t = Template(name);
            if (t == null) return null;
            var go = UnityEngine.Object.Instantiate(t, parent, false);
            go.name = name;
            go.hideFlags = HideFlags.None;
            go.SetActive(true);
            var b = Bounds(go);
            float s = b.size.y > 0.001f ? height / b.size.y : 1f;
            go.transform.localScale = Vector3.one * s;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            // Sit it on the ground, centred on the spot.
            Vector3 foot = go.transform.localRotation * new Vector3(b.center.x, b.min.y, b.center.z) * s;
            go.transform.localPosition = at - foot;
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
            {
                r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = shadows;
            }
            return go.transform;
        }

        /// The model's bounds in its own space (before Place scales and turns it).
        private static Bounds Bounds(GameObject go)
        {
            var b = new Bounds();
            bool any = false;
            var root = go.transform;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
            {
                var mb = mf.sharedMesh.bounds;
                var m = root.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var p = m.MultiplyPoint3x4(c);
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
                }
            }
            return b;
        }

        private static GameObject Template(string name)
        {
            if (templates.TryGetValue(name, out var t) && t != null) return t;
            if (missing.Contains(name)) return null;
            var file = Resources.Load<TextAsset>("ArenaModels/" + name + ".glb");
            if (file == null) { missing.Add(name); return null; }
            try
            {
                t = Load(file.bytes, name);
                t.SetActive(false);
                t.hideFlags = HideFlags.HideAndDontSave;
                UnityEngine.Object.DontDestroyOnLoad(t);
                return templates[name] = t;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"GorillaGlb: couldn't read {name}.glb ({e.Message}); using the built-in shapes instead.");
                missing.Add(name);
                return null;
            }
        }

        // ------------------------------------------------------------ reading the file

        private class Doc
        {
            public Json json;
            public byte[] bin;
            public readonly Dictionary<int, Texture2D> textures = new Dictionary<int, Texture2D>();
            public readonly Dictionary<int, Material> materials = new Dictionary<int, Material>();
        }

        public static GameObject Load(byte[] data, string name)
        {
            if (data.Length < 20 || BitConverter.ToUInt32(data, 0) != 0x46546C67) throw new Exception("not a .glb file");
            int at = 12;
            var doc = new Doc();
            while (at + 8 <= data.Length)
            {
                int len = BitConverter.ToInt32(data, at), type = BitConverter.ToInt32(data, at + 4);
                if (type == 0x4E4F534A) doc.json = Json.Parse(Encoding.UTF8.GetString(data, at + 8, len));
                else if (type == 0x004E4942) { doc.bin = new byte[len]; Buffer.BlockCopy(data, at + 8, doc.bin, 0, len); }
                at += 8 + len;
            }
            if (doc.json == null) throw new Exception("no JSON chunk");
            foreach (var ext in doc.json["extensionsRequired"].Items)
                if (ext.Str != "KHR_materials_pbrSpecularGlossiness" && ext.Str != "KHR_texture_transform")
                    throw new Exception("needs " + ext.Str + " (export without compression)");

            var root = new GameObject(name);
            var scenes = doc.json["scenes"];
            int scene = doc.json["scene"].IsNull ? 0 : doc.json["scene"].Int;
            var nodes = scenes.Count > 0 ? scenes[scene]["nodes"] : null;
            if (nodes != null) foreach (var n in nodes.Items) Node(doc, n.Int, root.transform);
            else for (int i = 0; i < doc.json["nodes"].Count; i++) Node(doc, i, root.transform);
            return root;
        }

        private static void Node(Doc doc, int index, Transform parent)
        {
            var n = doc.json["nodes"][index];
            var go = new GameObject(n["name"].IsNull ? "node" + index : n["name"].Str);
            go.transform.SetParent(parent, false);
            if (!n["matrix"].IsNull)
            {
                var m = new Matrix4x4();
                for (int i = 0; i < 16; i++) m[i % 4, i / 4] = n["matrix"][i].Float;
                Vector3 p = m.GetColumn(3);
                Quaternion q = m.rotation;
                Vector3 s = m.lossyScale;
                go.transform.localPosition = new Vector3(-p.x, p.y, p.z);
                go.transform.localRotation = new Quaternion(q.x, -q.y, -q.z, q.w);
                go.transform.localScale = s;
            }
            else
            {
                if (!n["translation"].IsNull) go.transform.localPosition = new Vector3(-n["translation"][0].Float, n["translation"][1].Float, n["translation"][2].Float);
                if (!n["rotation"].IsNull) go.transform.localRotation = new Quaternion(n["rotation"][0].Float, -n["rotation"][1].Float, -n["rotation"][2].Float, n["rotation"][3].Float);
                if (!n["scale"].IsNull) go.transform.localScale = new Vector3(n["scale"][0].Float, n["scale"][1].Float, n["scale"][2].Float);
            }
            if (!n["mesh"].IsNull) MeshInto(doc, n["mesh"].Int, go);
            foreach (var c in n["children"].Items) Node(doc, c.Int, go.transform);
        }

        private static void MeshInto(Doc doc, int index, GameObject go)
        {
            var prims = doc.json["meshes"][index]["primitives"];
            var verts = new List<Vector3>(); var norms = new List<Vector3>(); var uvs = new List<Vector2>(); var cols = new List<Color>();
            var subs = new List<List<int>>(); var mats = new List<Material>();
            bool hasNormals = true, hasColors = false;
            foreach (var p in prims.Items)
            {
                int mode = p["mode"].IsNull ? 4 : p["mode"].Int;
                if (mode != 4) continue; // triangles only
                var attr = p["attributes"];
                int baseV = verts.Count;
                var pos = Floats(doc, attr["POSITION"].Int, out int pc);
                int count = pos.Length / pc;
                for (int i = 0; i < count; i++) verts.Add(new Vector3(-pos[i * 3], pos[i * 3 + 1], pos[i * 3 + 2]));
                if (!attr["NORMAL"].IsNull)
                {
                    var nr = Floats(doc, attr["NORMAL"].Int, out _);
                    for (int i = 0; i < count; i++) norms.Add(new Vector3(-nr[i * 3], nr[i * 3 + 1], nr[i * 3 + 2]));
                }
                else { hasNormals = false; for (int i = 0; i < count; i++) norms.Add(Vector3.up); }
                if (!attr["TEXCOORD_0"].IsNull)
                {
                    var uv = Floats(doc, attr["TEXCOORD_0"].Int, out _);
                    for (int i = 0; i < count; i++) uvs.Add(new Vector2(uv[i * 2], 1f - uv[i * 2 + 1]));
                }
                else for (int i = 0; i < count; i++) uvs.Add(Vector2.zero);
                if (!attr["COLOR_0"].IsNull)
                {
                    hasColors = true;
                    var c = Floats(doc, attr["COLOR_0"].Int, out int cc);
                    for (int i = 0; i < count; i++) cols.Add(new Color(c[i * cc], c[i * cc + 1], c[i * cc + 2], cc > 3 ? c[i * cc + 3] : 1f));
                }
                else for (int i = 0; i < count; i++) cols.Add(Color.white);

                var tris = new List<int>();
                if (!p["indices"].IsNull)
                {
                    var idx = Ints(doc, p["indices"].Int);
                    for (int i = 0; i + 2 < idx.Length; i += 3) { tris.Add(baseV + idx[i]); tris.Add(baseV + idx[i + 2]); tris.Add(baseV + idx[i + 1]); }
                }
                else for (int i = 0; i + 2 < count; i += 3) { tris.Add(baseV + i); tris.Add(baseV + i + 2); tris.Add(baseV + i + 1); }
                subs.Add(tris);
                mats.Add(p["material"].IsNull ? DefaultMat() : Mat(doc, p["material"].Int));
            }
            if (subs.Count == 0) return;
            var mesh = new Mesh { name = go.name, indexFormat = verts.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            mesh.SetVertices(verts); mesh.SetNormals(norms); mesh.SetUVs(0, uvs);
            if (hasColors) mesh.SetColors(cols);
            mesh.subMeshCount = subs.Count;
            for (int i = 0; i < subs.Count; i++) mesh.SetTriangles(subs[i], i);
            if (!hasNormals) mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = mats.ToArray();
        }

        // ------------------------------------------------------------ accessors

        private static float[] Floats(Doc doc, int accessor, out int comps)
        {
            var a = doc.json["accessors"][accessor];
            comps = Comps(a["type"].Str);
            int count = a["count"].Int, ctype = a["componentType"].Int;
            bool norm = !a["normalized"].IsNull && a["normalized"].Bool;
            var outp = new float[count * comps];
            if (a["bufferView"].IsNull) return outp;
            var bv = doc.json["bufferViews"][a["bufferView"].Int];
            int off = (bv["byteOffset"].IsNull ? 0 : bv["byteOffset"].Int) + (a["byteOffset"].IsNull ? 0 : a["byteOffset"].Int);
            int size = CSize(ctype), stride = bv["byteStride"].IsNull ? size * comps : bv["byteStride"].Int;
            for (int i = 0; i < count; i++)
                for (int c = 0; c < comps; c++)
                {
                    int p = off + i * stride + c * size;
                    float v;
                    switch (ctype)
                    {
                        case 5126: v = BitConverter.ToSingle(doc.bin, p); break;
                        case 5121: v = doc.bin[p]; if (norm) v /= 255f; break;
                        case 5120: v = (sbyte)doc.bin[p]; if (norm) v = Mathf.Max(v / 127f, -1f); break;
                        case 5123: v = BitConverter.ToUInt16(doc.bin, p); if (norm) v /= 65535f; break;
                        case 5122: v = BitConverter.ToInt16(doc.bin, p); if (norm) v = Mathf.Max(v / 32767f, -1f); break;
                        default: v = BitConverter.ToUInt32(doc.bin, p); break;
                    }
                    outp[i * comps + c] = v;
                }
            return outp;
        }

        private static int[] Ints(Doc doc, int accessor)
        {
            var a = doc.json["accessors"][accessor];
            int count = a["count"].Int, ctype = a["componentType"].Int;
            var bv = doc.json["bufferViews"][a["bufferView"].Int];
            int off = (bv["byteOffset"].IsNull ? 0 : bv["byteOffset"].Int) + (a["byteOffset"].IsNull ? 0 : a["byteOffset"].Int);
            int size = CSize(ctype);
            var outp = new int[count];
            for (int i = 0; i < count; i++)
            {
                int p = off + i * size;
                outp[i] = ctype == 5121 ? doc.bin[p] : ctype == 5123 ? BitConverter.ToUInt16(doc.bin, p) : (int)BitConverter.ToUInt32(doc.bin, p);
            }
            return outp;
        }

        private static int Comps(string type) => type == "SCALAR" ? 1 : type == "VEC2" ? 2 : type == "VEC3" ? 3 : type == "VEC4" ? 4 : type == "MAT4" ? 16 : 1;
        private static int CSize(int ctype) => ctype == 5120 || ctype == 5121 ? 1 : ctype == 5122 || ctype == 5123 ? 2 : 4;

        // ------------------------------------------------------------ materials and textures

        private static Material defaultMat;
        private static Material DefaultMat() => defaultMat != null ? defaultMat : defaultMat = new Material(Shader.Find("Standard")) { color = Color.gray };

        private static Material Mat(Doc doc, int index)
        {
            if (doc.materials.TryGetValue(index, out var m)) return m;
            var j = doc.json["materials"][index];
            m = new Material(Shader.Find("Standard")) { name = j["name"].IsNull ? "material" + index : j["name"].Str };
            var pbr = j["pbrMetallicRoughness"];
            Color baseC = Color.white;
            if (!pbr["baseColorFactor"].IsNull) baseC = new Color(pbr["baseColorFactor"][0].Float, pbr["baseColorFactor"][1].Float, pbr["baseColorFactor"][2].Float, pbr["baseColorFactor"][3].Float);
            m.color = baseC;
            if (!pbr["baseColorTexture"].IsNull) m.mainTexture = Tex(doc, pbr["baseColorTexture"]["index"].Int, false);
            float metal = pbr["metallicFactor"].IsNull ? 1f : pbr["metallicFactor"].Float;
            float rough = pbr["roughnessFactor"].IsNull ? 1f : pbr["roughnessFactor"].Float;
            // The metal/roughness map isn't read (it would need repacking for Standard); use the factors, leaning matte.
            m.SetFloat("_Metallic", pbr["metallicRoughnessTexture"].IsNull ? metal : Mathf.Min(metal, 0.2f));
            m.SetFloat("_Glossiness", Mathf.Clamp01(1f - rough) * (pbr["metallicRoughnessTexture"].IsNull ? 1f : 0.5f));
            if (!j["normalTexture"].IsNull)
            {
                var nt = Tex(doc, j["normalTexture"]["index"].Int, true);
                if (nt != null)
                {
                    m.SetTexture("_BumpMap", nt);
                    m.SetFloat("_BumpScale", j["normalTexture"]["scale"].IsNull ? 1f : j["normalTexture"]["scale"].Float);
                    m.EnableKeyword("_NORMALMAP");
                }
            }
            if (!j["emissiveTexture"].IsNull || !j["emissiveFactor"].IsNull)
            {
                Color e = j["emissiveFactor"].IsNull ? Color.white : new Color(j["emissiveFactor"][0].Float, j["emissiveFactor"][1].Float, j["emissiveFactor"][2].Float);
                if (e.maxColorComponent > 0.001f)
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", e);
                    if (!j["emissiveTexture"].IsNull) m.SetTexture("_EmissionMap", Tex(doc, j["emissiveTexture"]["index"].Int, false));
                }
            }
            string alpha = j["alphaMode"].IsNull ? "OPAQUE" : j["alphaMode"].Str;
            if (alpha == "MASK")
            {
                // Leaves and blossom cards: cut out, seen from both sides isn't possible in Standard, so keep the cutoff modest.
                m.SetFloat("_Mode", 1f);
                m.SetFloat("_Cutoff", j["alphaCutoff"].IsNull ? 0.5f : j["alphaCutoff"].Float);
                m.EnableKeyword("_ALPHATEST_ON");
                m.renderQueue = 2450;
            }
            else if (alpha == "BLEND")
            {
                m.SetFloat("_Mode", 2f);
                m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.EnableKeyword("_ALPHABLEND_ON");
                m.renderQueue = 3000;
            }
            return doc.materials[index] = m;
        }

        private static Texture2D Tex(Doc doc, int index, bool linear)
        {
            int key = index * 2 + (linear ? 1 : 0);
            if (doc.textures.TryGetValue(key, out var t)) return t;
            var tj = doc.json["textures"][index];
            if (tj["source"].IsNull) return null;
            var img = doc.json["images"][tj["source"].Int];
            if (img["bufferView"].IsNull) return null; // only images packed inside the .glb
            var bv = doc.json["bufferViews"][img["bufferView"].Int];
            int off = bv["byteOffset"].IsNull ? 0 : bv["byteOffset"].Int, len = bv["byteLength"].Int;
            var bytes = new byte[len];
            Buffer.BlockCopy(doc.bin, off, bytes, 0, len);
            t = new Texture2D(2, 2, TextureFormat.RGBA32, true, linear) { wrapMode = TextureWrapMode.Repeat, anisoLevel = 4 };
            if (!t.LoadImage(bytes, false)) return null;
            // 2K textures are more than a phone needs for a background prop: halve anything over 1024.
            if (t.width > 1024 || t.height > 1024)
            {
                var rt = RenderTexture.GetTemporary(t.width / 2, t.height / 2, 0, RenderTextureFormat.ARGB32, linear ? RenderTextureReadWrite.Linear : RenderTextureReadWrite.sRGB);
                Graphics.Blit(t, rt);
                var small = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, true, linear) { wrapMode = TextureWrapMode.Repeat, anisoLevel = 4 };
                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                small.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                small.Apply(true, true);
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
                UnityEngine.Object.Destroy(t);
                t = small;
            }
            else t.Apply(true, true);
            return doc.textures[key] = t;
        }

        // ------------------------------------------------------------ a small JSON reader (glTF only needs this much)

        private class Json
        {
            private object v;
            private static readonly Json Null = new Json();
            public bool IsNull => v == null;
            public string Str => v as string;
            public float Float => v is double d ? (float)d : 0f;
            public int Int => v is double d ? (int)d : 0;
            public bool Bool => v is bool b && b;
            public int Count => v is List<Json> l ? l.Count : 0;
            public IEnumerable<Json> Items => v as List<Json> ?? new List<Json>();
            public Json this[int i] => v is List<Json> l && i >= 0 && i < l.Count ? l[i] : Null;
            public Json this[string k] => v is Dictionary<string, Json> o && o.TryGetValue(k, out var j) ? j : Null;

            public static Json Parse(string s) { int i = 0; return Value(s, ref i); }

            private static void Ws(string s, ref int i) { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }

            private static Json Value(string s, ref int i)
            {
                Ws(s, ref i);
                char c = s[i];
                if (c == '{')
                {
                    var o = new Dictionary<string, Json>(); i++;
                    Ws(s, ref i);
                    if (s[i] == '}') { i++; return new Json { v = o }; }
                    while (true)
                    {
                        Ws(s, ref i);
                        string k = (string)Value(s, ref i).v;
                        Ws(s, ref i); i++; // :
                        o[k] = Value(s, ref i);
                        Ws(s, ref i);
                        if (s[i++] == '}') return new Json { v = o };
                    }
                }
                if (c == '[')
                {
                    var l = new List<Json>(); i++;
                    Ws(s, ref i);
                    if (s[i] == ']') { i++; return new Json { v = l }; }
                    while (true)
                    {
                        l.Add(Value(s, ref i));
                        Ws(s, ref i);
                        if (s[i++] == ']') return new Json { v = l };
                    }
                }
                if (c == '"')
                {
                    var sb = new StringBuilder(); i++;
                    while (s[i] != '"')
                    {
                        if (s[i] == '\\')
                        {
                            i++;
                            char e = s[i];
                            if (e == 'u') { sb.Append((char)Convert.ToInt32(s.Substring(i + 1, 4), 16)); i += 4; }
                            else sb.Append(e == 'n' ? '\n' : e == 't' ? '\t' : e == 'r' ? '\r' : e == 'b' ? '\b' : e == 'f' ? '\f' : e);
                        }
                        else sb.Append(s[i]);
                        i++;
                    }
                    i++;
                    return new Json { v = sb.ToString() };
                }
                if (s.Length - i >= 4 && string.CompareOrdinal(s, i, "true", 0, 4) == 0) { i += 4; return new Json { v = true }; }
                if (s.Length - i >= 5 && string.CompareOrdinal(s, i, "false", 0, 5) == 0) { i += 5; return new Json { v = false }; }
                if (s.Length - i >= 4 && string.CompareOrdinal(s, i, "null", 0, 4) == 0) { i += 4; return Null; }
                int st = i;
                while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
                return new Json { v = double.Parse(s.Substring(st, i - st), System.Globalization.CultureInfo.InvariantCulture) };
            }
        }
    }
}
