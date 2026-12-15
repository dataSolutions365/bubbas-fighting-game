using System.Collections.Generic;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// Street junk modelled in code so it matches the painted alley behind it: galvanized trash cans
    /// with ribs, dents and a lid, and big green dumpsters with a sloped front, plastic lids and wheels.
    /// Each one is a few hundred triangles with a texture made in code, so phones are fine.
    public static class GorillaJunk
    {
        // ------------------------------------------------------------------ trash can

        public const float CanHeight = 0.74f, CanRadius = 0.27f;

        /// A dented galvanized trash can, its middle at the root (so it can tumble when thrown).
        public static GameObject TrashCan(Transform parent, int seed)
        {
            var rng = new System.Random(seed);
            var root = new GameObject("Trash can");
            root.transform.SetParent(parent, false);
            var mat = Metal("can", Galvanized(), 0.5f, 0.3f);

            // A few dents, each an (angle, height, depth, size) on the side.
            var dents = new List<Vector4>();
            int n = 1 + rng.Next(3);
            for (int i = 0; i < n; i++)
                dents.Add(new Vector4((float)rng.NextDouble() * Mathf.PI * 2f, 0.15f + (float)rng.NextDouble() * 0.7f, 0.012f + (float)rng.NextDouble() * 0.022f, 0.25f + (float)rng.NextDouble() * 0.3f));

            // The body: tapered a little toward the bottom, with three raised ribs and a rolled rim.
            var body = new List<Vector2>(); // (radius, height from the bottom)
            body.Add(new Vector2(0f, 0.02f));
            body.Add(new Vector2(0.2f, 0.02f));
            body.Add(new Vector2(0.225f, 0f));
            body.Add(new Vector2(0.245f, 0.03f));
            const int steps = 44;
            for (int i = 0; i <= steps; i++)
            {
                float t = (float)i / steps, y = 0.04f + t * (CanHeight - 0.1f);
                float r = Mathf.Lerp(0.245f, 0.268f, t);
                foreach (float rib in new[] { 0.16f, 0.5f, 0.84f })
                {
                    float k = (t - rib) / 0.035f;
                    r += 0.012f * Mathf.Exp(-k * k);
                }
                body.Add(new Vector2(r, y));
            }
            float top = CanHeight - 0.05f;
            body.Add(new Vector2(0.282f, top + 0.005f));
            body.Add(new Vector2(0.284f, top + 0.02f));
            body.Add(new Vector2(0.27f, top + 0.028f));
            body.Add(new Vector2(0.258f, top + 0.012f));
            body.Add(new Vector2(0.25f, top - 0.04f)); // inside, so the open top shows a wall
            body.Add(new Vector2(0f, top - 0.05f));
            Part(root.transform, "Can", Lathe(body, 36, dents, CanHeight), mat, Vector3.down * CanHeight * 0.5f);

            // The lid: a low dome with a lip, sitting a touch crooked.
            // (Bottom middle first, out along the underside, down round the lip, then up over the dome.)
            var lid = new List<Vector2>
            {
                new Vector2(0f, 0.01f), new Vector2(0.282f, 0.004f), new Vector2(0.28f, -0.02f), new Vector2(0.292f, -0.022f),
                new Vector2(0.298f, 0f), new Vector2(0.29f, 0.018f), new Vector2(0.25f, 0.035f), new Vector2(0.18f, 0.058f),
                new Vector2(0.09f, 0.072f), new Vector2(0f, 0.075f),
            };
            var lidGo = Part(root.transform, "Can lid", Lathe(lid, 36, null, 1f), mat, Vector3.up * (CanHeight * 0.5f - 0.03f));
            lidGo.transform.localRotation = Quaternion.Euler((float)rng.NextDouble() * 4f - 2f, (float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 4f - 2f);
            // The handle on the lid, and one on each side of the can.
            Bar(lidGo.transform, new Vector3(0f, 0.105f, 0f), new Vector3(0.16f, 0.018f, 0.03f), mat);
            Bar(lidGo.transform, new Vector3(-0.07f, 0.09f, 0f), new Vector3(0.018f, 0.04f, 0.03f), mat);
            Bar(lidGo.transform, new Vector3(0.07f, 0.09f, 0f), new Vector3(0.018f, 0.04f, 0.03f), mat);
            for (int s = -1; s <= 1; s += 2)
            {
                Bar(root.transform, new Vector3(0.3f * s, 0.2f, 0f), new Vector3(0.025f, 0.035f, 0.14f), mat);
                Bar(root.transform, new Vector3(0.285f * s, 0.2f, 0.065f), new Vector3(0.04f, 0.035f, 0.015f), mat);
                Bar(root.transform, new Vector3(0.285f * s, 0.2f, -0.065f), new Vector3(0.04f, 0.035f, 0.015f), mat);
            }
            return root;
        }

        /// Spins a side profile (radius, height) around the up axis. Dents push the side in.
        private static Mesh Lathe(List<Vector2> profile, int seg, List<Vector4> dents, float height)
        {
            int rows = profile.Count;
            var v = new Vector3[rows * (seg + 1)];
            var uv = new Vector2[v.Length];
            for (int j = 0; j < rows; j++)
                for (int i = 0; i <= seg; i++)
                {
                    float a = (float)i / seg * Mathf.PI * 2f, r = profile[j].x, y = profile[j].y;
                    if (dents != null && r > 0.2f)
                        foreach (var d in dents)
                        {
                            float da = Mathf.DeltaAngle(a * Mathf.Rad2Deg, d.x * Mathf.Rad2Deg) * Mathf.Deg2Rad, dy = (y / height - d.y) * 2.2f;
                            r -= d.z * Mathf.Exp(-(da * da + dy * dy) / (d.w * d.w));
                        }
                    v[j * (seg + 1) + i] = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                    uv[j * (seg + 1) + i] = new Vector2((float)i / seg * 3f, y / Mathf.Max(0.2f, height) * 1.2f);
                }
            var tri = new List<int>();
            for (int j = 0; j < rows - 1; j++)
                for (int i = 0; i < seg; i++)
                {
                    int a = j * (seg + 1) + i, b = a + 1, c = a + seg + 1, e = c + 1;
                    // Profiles go up the outside: wind so the outside faces out.
                    tri.Add(a); tri.Add(c); tri.Add(b);
                    tri.Add(b); tri.Add(c); tri.Add(e);
                }
            var m = new Mesh { name = "Lathe" };
            m.vertices = v; m.uv = uv; m.SetTriangles(tri, 0);
            m.RecalculateNormals();
            // Smooth across the seam where the circle closes.
            var nr = m.normals;
            for (int j = 0; j < rows; j++)
            {
                int a = j * (seg + 1), b = a + seg;
                var avg = (nr[a] + nr[b]).normalized;
                nr[a] = nr[b] = avg;
            }
            m.normals = nr;
            m.RecalculateBounds();
            return m;
        }

        // ------------------------------------------------------------------ dumpster

        /// A front-load dumpster standing on the ground at the root, long side along X.
        /// Returns the lids (the part that gets crushed).
        public static Transform Dumpster(Transform root, int seed)
        {
            var rng = new System.Random(seed);
            var paint = Metal("dumpster", DumpsterPaint(), 0.15f, 0.28f);
            var dark = Metal("dumpsterdark", DumpsterPaint(), 0.1f, 0.2f);
            dark.color = new Color(0.55f, 0.6f, 0.58f);
            var plastic = new Material(Shader.Find("Standard")) { color = new Color(0.06f, 0.065f, 0.07f), mainTexture = GorillaStage.Make("plastic", 128, (x, y) => { float g = 0.85f + 0.15f * Mathf.PerlinNoise(x * 30f, y * 30f); return new Color(g, g, g); }) };
            plastic.SetFloat("_Glossiness", 0.45f);
            var rubber = new Material(Shader.Find("Standard")) { color = new Color(0.04f, 0.04f, 0.04f) };
            rubber.SetFloat("_Glossiness", 0.15f);

            const float L = 2.1f, D = 1.1f, H = 1.18f, lift = 0.14f, slope = 0.32f;
            // The body: the front leans back toward the bottom, like the real thing.
            Vector3 P(float x, float y, float z) => new Vector3(x, y, z);
            float zb = D * 0.5f, zf = -D * 0.5f, zfLow = zf + slope;
            var hull = new[]
            {
                P(-L / 2, lift, zfLow), P(L / 2, lift, zfLow), P(L / 2, lift, zb), P(-L / 2, lift, zb),
                P(-L / 2, lift + H, zf), P(L / 2, lift + H, zf), P(L / 2, lift + H, zb), P(-L / 2, lift + H, zb),
            };
            var m = new MeshBuilder();
            m.Quad(hull[0], hull[1], hull[5], hull[4]); // front (sloped)
            m.Quad(hull[2], hull[3], hull[7], hull[6]); // back
            m.Quad(hull[3], hull[0], hull[4], hull[7]); // left
            m.Quad(hull[1], hull[2], hull[6], hull[5]); // right
            m.Quad(hull[3], hull[2], hull[1], hull[0]); // bottom
            m.Quad(hull[4], hull[5], hull[6], hull[7]); // top (under the lids, shows when one is open)
            Part(root, "Dumpster", m.Mesh(), paint, Vector3.zero);

            // A heavy rim round the top, ribs down the front and back, and the fork pockets on the sides.
            float yTop = lift + H;
            Bar(root, new Vector3(0f, yTop - 0.04f, zf - 0.03f), new Vector3(L + 0.06f, 0.09f, 0.07f), paint);
            Bar(root, new Vector3(0f, yTop - 0.04f, zb + 0.03f), new Vector3(L + 0.06f, 0.09f, 0.07f), paint);
            Bar(root, new Vector3(-L / 2 - 0.03f, yTop - 0.04f, 0f), new Vector3(0.07f, 0.09f, D + 0.06f), paint);
            Bar(root, new Vector3(L / 2 + 0.03f, yTop - 0.04f, 0f), new Vector3(0.07f, 0.09f, D + 0.06f), paint);
            float lean = Mathf.Atan2(slope, H) * Mathf.Rad2Deg;
            for (int i = -2; i <= 2; i++)
            {
                if (i == 0) continue;
                float x = i * 0.42f;
                var rib = Bar(root, new Vector3(x, lift + H * 0.5f, (zf + zfLow) * 0.5f - 0.03f), new Vector3(0.07f, H / Mathf.Cos(lean * Mathf.Deg2Rad), 0.06f), dark);
                rib.transform.localRotation = Quaternion.Euler(-lean, 0f, 0f);
                Bar(root, new Vector3(x, lift + H * 0.5f, zb + 0.03f), new Vector3(0.07f, H, 0.06f), dark);
            }
            for (int s = -1; s <= 1; s += 2)
            {
                Bar(root, new Vector3(s * (L / 2 + 0.07f), lift + H * 0.62f, 0f), new Vector3(0.14f, 0.16f, D * 0.8f), dark);
                Bar(root, new Vector3(s * (L / 2 + 0.03f), lift + 0.06f, 0f), new Vector3(0.06f, 0.12f, D * 0.9f), dark);
            }

            // Four caster wheels.
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    float wx = sx * (L / 2 - 0.18f), wz = sz > 0 ? zb - 0.16f : zfLow + 0.16f;
                    Bar(root, new Vector3(wx, lift - 0.02f, wz), new Vector3(0.12f, 0.04f, 0.12f), dark);
                    var w = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    Object.Destroy(w.GetComponent<Collider>());
                    w.name = "Wheel";
                    w.transform.SetParent(root, false);
                    w.transform.localPosition = new Vector3(wx, 0.065f, wz);
                    w.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    w.transform.localScale = new Vector3(0.13f, 0.025f, 0.13f);
                    w.GetComponent<Renderer>().sharedMaterial = rubber;
                }

            // Two black plastic lids hinged at the back, one shut, one sitting a little open.
            var lids = new GameObject("Dumpster lids").transform;
            lids.SetParent(root, false);
            lids.localPosition = new Vector3(0f, yTop + 0.01f, zb);
            float open = 4f + (float)rng.NextDouble() * 10f;
            for (int s = -1; s <= 1; s += 2)
            {
                var hinge = new GameObject("Lid").transform;
                hinge.SetParent(lids, false);
                hinge.localPosition = new Vector3(s * L / 4f, 0f, 0f);
                hinge.localRotation = Quaternion.Euler(s < 0 ? -open : -1f, 0f, 0f);
                var lid = new MeshBuilder();
                float w = L / 2f - 0.02f, d = D + 0.1f;
                // A shallow lid: flat top with a raised middle panel and a lip that drops over the rim.
                lid.Box(new Vector3(0f, 0.02f, -d / 2), new Vector3(w, 0.04f, d));
                lid.Box(new Vector3(0f, 0.055f, -d / 2), new Vector3(w * 0.8f, 0.03f, d * 0.75f));
                lid.Box(new Vector3(0f, -0.03f, -d + 0.02f), new Vector3(w, 0.08f, 0.04f));
                Part(hinge, "Lid", lid.Mesh(), plastic, Vector3.zero);
            }
            return lids;
        }

        /// Painted green steel: chipped, scratched, rust running down from the top, grime at the bottom.
        private static Texture2D DumpsterPaint() => GorillaStage.Make("dumpsterpaint", 512, (u, v) =>
        {
            float n = Fbm(u * 8f, v * 8f);
            var green = new Color(0.16f, 0.3f, 0.22f) * Mathf.Lerp(0.8f, 1.15f, n);
            // Rust: blotches, plus streaks dripping down.
            float blotch = Mathf.Clamp01((Fbm(u * 5f + 13f, v * 5f) - 0.58f) * 5f);
            float streak = Mathf.Clamp01((Mathf.PerlinNoise(u * 60f, v * 2f + 4f) - 0.62f) * 4f) * Mathf.Clamp01(v * 1.4f - 0.1f);
            float rust = Mathf.Max(blotch, streak * 0.7f);
            var c = Color.Lerp(green, new Color(0.36f, 0.19f, 0.1f) * Mathf.Lerp(0.7f, 1.2f, Fbm(u * 40f, v * 40f)), rust);
            // Scratches through to bare metal.
            float scratch = Mathf.Clamp01(1f - Mathf.Abs(Mathf.PerlinNoise(u * 3f + v * 25f, v * 3f) - 0.5f) * 80f) * Mathf.Clamp01((Fbm(u * 4f, v * 4f + 9f) - 0.5f) * 6f);
            c = Color.Lerp(c, new Color(0.5f, 0.5f, 0.48f), scratch * 0.7f);
            // Dirt from the street, heavier at the bottom.
            c *= Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(v * 2.2f + Fbm(u * 12f, v * 3f) * 0.4f - 0.15f));
            return c;
        });

        /// Galvanized steel: a crystal sheen, grime low down and a few rust spots.
        private static Texture2D Galvanized() => GorillaStage.Make("galvanized", 512, (u, v) =>
        {
            float spangle = Mathf.Floor(Mathf.PerlinNoise(u * 70f, v * 70f) * 6f) / 6f;
            float g = Mathf.Lerp(0.42f, 0.58f, spangle * 0.5f + Fbm(u * 10f, v * 10f) * 0.5f); // dull, weathered steel: the rainy night lights it, not a showroom
            var c = new Color(g, g * 1.01f, g * 1.03f);
            float grime = Mathf.Clamp01(1f - v * 1.6f + (Fbm(u * 9f + 2f, v * 4f) - 0.5f) * 0.8f);
            float drip = Mathf.Clamp01((Mathf.PerlinNoise(u * 45f, v * 1.5f + 3f) - 0.6f) * 4f);
            c = Color.Lerp(c, new Color(0.2f, 0.19f, 0.17f), Mathf.Max(grime * 0.8f, drip * 0.5f));
            float rust = Mathf.Clamp01((Fbm(u * 7f + 21f, v * 7f) - 0.66f) * 6f);
            return Color.Lerp(c, new Color(0.42f, 0.25f, 0.13f), rust * 0.8f);
        });

        // ------------------------------------------------------------------ helpers

        private static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();

        private static Material Metal(string key, Texture2D tex, float metal, float shine)
        {
            if (mats.TryGetValue(key, out var m) && m != null) return m;
            m = new Material(Shader.Find("Standard")) { color = Color.white, mainTexture = tex };
            m.SetFloat("_Metallic", metal);
            m.SetFloat("_Glossiness", shine);
            return mats[key] = m;
        }

        private static GameObject Part(Transform parent, string name, Mesh mesh, Material mat, Vector3 at)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        private static GameObject Bar(Transform parent, Vector3 at, Vector3 size, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(go.GetComponent<Collider>());
            go.name = "Part";
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static float Fbm(float x, float y) =>
            Mathf.PerlinNoise(x, y) * 0.55f + Mathf.PerlinNoise(x * 2.03f + 17f, y * 2.03f) * 0.3f + Mathf.PerlinNoise(x * 4.1f, y * 4.1f + 31f) * 0.15f;

        /// Flat-shaded quads and boxes, UVs in metres.
        private class MeshBuilder
        {
            private readonly List<Vector3> v = new List<Vector3>();
            private readonly List<Vector2> uv = new List<Vector2>();
            private readonly List<int> t = new List<int>();

            /// Corners counter-clockwise seen from outside.
            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int i = v.Count;
                Vector3 n = Vector3.Cross(b - a, d - a).normalized;
                Vector3 ax = (b - a).normalized, ay = Vector3.Cross(n, ax);
                foreach (var p in new[] { a, b, c, d })
                {
                    v.Add(p);
                    uv.Add(new Vector2(Vector3.Dot(p, ax), Vector3.Dot(p, ay)) * 0.45f);
                }
                t.Add(i); t.Add(i + 2); t.Add(i + 1);
                t.Add(i); t.Add(i + 3); t.Add(i + 2);
            }

            public void Box(Vector3 c, Vector3 s)
            {
                Vector3 h = s * 0.5f;
                Vector3 P(float x, float y, float z) => c + new Vector3(h.x * x, h.y * y, h.z * z);
                Quad(P(-1, -1, -1), P(1, -1, -1), P(1, 1, -1), P(-1, 1, -1));
                Quad(P(1, -1, 1), P(-1, -1, 1), P(-1, 1, 1), P(1, 1, 1));
                Quad(P(-1, -1, 1), P(-1, -1, -1), P(-1, 1, -1), P(-1, 1, 1));
                Quad(P(1, -1, -1), P(1, -1, 1), P(1, 1, 1), P(1, 1, -1));
                Quad(P(-1, 1, -1), P(1, 1, -1), P(1, 1, 1), P(-1, 1, 1));
                Quad(P(-1, -1, 1), P(1, -1, 1), P(1, -1, -1), P(-1, -1, -1));
            }

            public Mesh Mesh()
            {
                var m = new Mesh { name = "Junk" };
                m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0);
                m.RecalculateNormals(); m.RecalculateBounds();
                return m;
            }
        }
    }
}
