using System.Collections.Generic;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// The quick map on the way to bear country: North America on a dark sea, Alaska white with snow, and a glowing
    /// streak arcing up from the arena to it, with its name. Built as a picture held right in front of the camera,
    /// so the camera sees it like everything else (and so does the learn clip).
    public class GorillaTripMap : MonoBehaviour
    {
        // The map shows longitude -175..-50, latitude 12..76.
        private const float West = -184f, East = -50f, South = 6f, North = 84f;
        private static readonly Vector2 Arena = new Vector2(-95f, 38f), Alaska = new Vector2(-151f, 64f);
        private static Texture2D tex;

        /// Where the map hangs, far from everything, so the camera sees nothing else while it's up.
        public static readonly Vector3 Home = new Vector3(0f, -800f, 0f);
        public static readonly Color SeaColor = new Color(0.04f, 0.11f, 0.24f);
        private Transform board;
        private readonly List<Transform> dots = new List<Transform>();
        private Transform head;
        private TextMesh label, labelShadow, from;

        public static GorillaTripMap Make()
        {
            var m = new GameObject("Trip map").AddComponent<GorillaTripMap>();
            m.Build();
            return m;
        }

        private static Material Flat(Texture2D t, Color c, bool glow)
        {
            var shader = glow ? Shader.Find("Legacy Shaders/Particles/Additive") ?? Shader.Find("Sprites/Default") : Shader.Find("Sprites/Default");
            var m = new Material(shader) { mainTexture = t, color = c, renderQueue = 4000 };
            if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", c);
            return m;
        }

        private Transform Quad(string name, Material m, int order)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(q.GetComponent<Collider>());
            q.name = name;
            q.transform.SetParent(board, false);
            var r = q.GetComponent<Renderer>();
            r.sharedMaterial = m; r.sortingOrder = order;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            return q.transform;
        }

        private void Build()
        {
            board = new GameObject("Board").transform;
            board.SetParent(transform, false);
            // Open sea behind the map, so a screen of any shape is filled and the whole map still fits on it.
            var seaMat = Flat(Texture2D.whiteTexture, new Color(0.04f, 0.11f, 0.24f), false); seaMat.renderQueue = 3998;
            Quad("Sea", seaMat, -1).localScale = new Vector3(8f, 8f, 1f);
            var mapMat = Flat(Picture(), Color.white, false); mapMat.renderQueue = 3999;
            var map = Quad("Map", mapMat, 0);
            map.localScale = new Vector3(16f / 9f, 1f, 1f);
            var glow = Flat(GorillaStage.Soft(), new Color(0.75f, 0.92f, 1f, 1f), true);
            for (int i = 0; i < 40; i++) { var d = Quad("Streak", glow, 1); d.gameObject.SetActive(false); dots.Add(d); }
            head = Quad("Streak head", Flat(GorillaStage.Soft(), Color.white, true), 2);
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            labelShadow = Label("ALASKA", font, new Color(0.02f, 0.05f, 0.12f), 0.11f);
            label = Label("ALASKA", font, new Color(1f, 0.85f, 0.3f), 0.11f);
            from = Label("THE ARENA", font, new Color(1f, 0.85f, 0.3f), 0.06f);
        }

        private TextMesh Label(string text, Font font, Color c, float size)
        {
            var g = new GameObject(text);
            g.transform.SetParent(board, false);
            var t = g.AddComponent<TextMesh>();
            t.text = text; t.font = font; t.fontSize = 96; t.characterSize = size * 0.1f;
            t.anchor = TextAnchor.MiddleCenter; t.alignment = TextAlignment.Center; t.color = c; t.fontStyle = FontStyle.BoldAndItalic;
            var r = g.GetComponent<MeshRenderer>();
            r.sharedMaterial = new Material(font.material) { renderQueue = 4001 };
            r.sortingOrder = 3;
            return t;
        }

        /// A point on the map (longitude, latitude) on the board, which is 16:9 wide and 1 tall, centred.
        private static Vector3 OnBoard(Vector2 lonLat, float z) =>
            new Vector3(((lonLat.x - West) / (East - West) - 0.5f) * 16f / 9f, (lonLat.y - South) / (North - South) - 0.5f, z);

        /// Points the camera at the map, k (0..1) of the way through the flight.
        public void Show(Camera cam, float k, bool home = false)
        {
            transform.position = Home;
            transform.rotation = Quaternion.identity;
            board.localScale = Vector3.one;
            // Back far enough that the whole map fits inside the film bars, whatever the screen's shape.
            float tan = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float fitTall = 0.5f / (0.8f * tan), fitWide = (16f / 9f) * 0.5f / (0.8f * tan * Mathf.Max(0.3f, cam.aspect));
            float d = fitWide * 0.8f; // edge to edge across the screen (the film bars trim a little top and bottom)
            cam.transform.position = Home - Vector3.forward * d;
            cam.transform.rotation = Quaternion.identity;
            cam.backgroundColor = SeaColor;

            Vector3 a = OnBoard(Arena, -0.001f), b = OnBoard(Alaska, -0.001f);
            Vector3 alaskaAt = b, arenaAt = a;
            if (home) { a = alaskaAt; b = arenaAt; } // the way back: Alaska to the arena
            Vector3 c = (a + b) * 0.5f + Vector3.up * 0.22f;
            Vector3 P(float u) => (1 - u) * (1 - u) * a + 2 * (1 - u) * u * c + u * u * b;
            float reach = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k / 0.8f));
            for (int i = 0; i < dots.Count; i++)
            {
                float u = i / (float)(dots.Count - 1) * reach;
                dots[i].gameObject.SetActive(reach > 0.01f);
                dots[i].localPosition = P(u);
                dots[i].localScale = Vector3.one * (0.012f + 0.02f * (u / Mathf.Max(0.01f, reach)));
            }
            head.localPosition = P(reach) + Vector3.back * 0.001f;
            head.localScale = Vector3.one * 0.08f;
            label.transform.localPosition = alaskaAt + new Vector3(0.06f, -0.09f, -0.004f); // under it, clear of the film bar
            labelShadow.transform.localPosition = alaskaAt + new Vector3(0.064f, -0.094f, -0.003f);
            float show = home ? 1f - Mathf.Clamp01(k * 2f - 0.4f) : Mathf.Clamp01(k * 3f);
            label.color = new Color(1f, 0.85f, 0.3f, show);
            labelShadow.color = new Color(0.02f, 0.05f, 0.12f, show);
            from.transform.localPosition = arenaAt + new Vector3(0f, -0.06f, -0.002f);
            from.color = new Color(1f, 0.85f, 0.3f, home ? 1f : 1f - Mathf.Clamp01(k * 2f - 0.6f));
        }

        // Rough outline of North America (longitude, latitude), clockwise from the Bering Strait.
        private static readonly Vector2[] Coast =
        {
            new Vector2(-168f, 66f), new Vector2(-163f, 69f), new Vector2(-156f, 71.3f), new Vector2(-141f, 69.6f), new Vector2(-128f, 70f),
            new Vector2(-115f, 68.5f), new Vector2(-100f, 68f), new Vector2(-95f, 72f), new Vector2(-82f, 70f), new Vector2(-85f, 66f),
            new Vector2(-94f, 60f), new Vector2(-92f, 57f), new Vector2(-82f, 52f), new Vector2(-79f, 55f), new Vector2(-77f, 61f),
            new Vector2(-72f, 61f), new Vector2(-65f, 60f), new Vector2(-60f, 55f), new Vector2(-55f, 52f), new Vector2(-60f, 47f),
            new Vector2(-66f, 45f), new Vector2(-70f, 42f), new Vector2(-76f, 38f), new Vector2(-76f, 35f), new Vector2(-81f, 31f),
            new Vector2(-80f, 25.5f), new Vector2(-82f, 27f), new Vector2(-84f, 30f), new Vector2(-90f, 29f), new Vector2(-97f, 27.5f),
            new Vector2(-97.5f, 22f), new Vector2(-95f, 18.5f), new Vector2(-90f, 21f), new Vector2(-87f, 21.5f), new Vector2(-88f, 16f),
            new Vector2(-92f, 14.5f), new Vector2(-98f, 16f), new Vector2(-105f, 20f), new Vector2(-109f, 24f), new Vector2(-112f, 29f),
            new Vector2(-110f, 23f), new Vector2(-114f, 28f), new Vector2(-117f, 32.5f), new Vector2(-120.5f, 34.5f), new Vector2(-124f, 40f),
            new Vector2(-124.5f, 48f), new Vector2(-127f, 51f), new Vector2(-131f, 55f), new Vector2(-136f, 58.5f), new Vector2(-141f, 60f),
            new Vector2(-147f, 61f), new Vector2(-152f, 59f), new Vector2(-157f, 57f), new Vector2(-163f, 54.8f), new Vector2(-160f, 58.5f),
            new Vector2(-164f, 60f), new Vector2(-166f, 62f), new Vector2(-165f, 64.5f),
        };

        private static bool Inside(Vector2 p, Vector2[] poly)
        {
            bool inside = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
                if ((poly[i].y > p.y) != (poly[j].y > p.y) && p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
                    inside = !inside;
            return inside;
        }

        private static Texture2D Picture()
        {
            if (tex != null) return tex;
            // The painted map (made from real coastlines; tools/blender/15_trip_map.py), else a rough one drawn here.
            var painted = Resources.Load<Texture2D>("PolarBear/TripMap");
            if (painted != null) return tex = painted;
            const int W = 640, H = 360;
            tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[W * H];
            var land = new bool[W * H];
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
            {
                var ll = new Vector2(Mathf.Lerp(West, East, (x + 0.5f) / W), Mathf.Lerp(South, North, (y + 0.5f) / H));
                land[y * W + x] = Inside(ll, Coast);
            }
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
            {
                float lon = Mathf.Lerp(West, East, (x + 0.5f) / W), lat = Mathf.Lerp(South, North, (y + 0.5f) / H);
                bool l = land[y * W + x];
                bool shore = false;
                for (int dy = -1; dy <= 1 && !shore; dy++) for (int dx = -1; dx <= 1; dx++)
                {
                    int xx = Mathf.Clamp(x + dx, 0, W - 1), yy = Mathf.Clamp(y + dy, 0, H - 1);
                    if (land[yy * W + xx] != l) { shore = true; break; }
                }
                float n = Mathf.PerlinNoise(x * 0.04f, y * 0.04f);
                Color c;
                if (!l) c = Color.Lerp(new Color(0.03f, 0.09f, 0.2f), new Color(0.05f, 0.15f, 0.3f), n);
                else
                {
                    // Greens in the south, tundra browns, then snow and ice up north; Alaska bright white.
                    float cold = Mathf.Clamp01((lat - 45f) / 22f);
                    c = Color.Lerp(new Color(0.2f, 0.34f, 0.2f), new Color(0.5f, 0.52f, 0.44f), cold);
                    c = Color.Lerp(c, new Color(0.82f, 0.88f, 0.95f), Mathf.Clamp01((lat - 60f) / 8f));
                    if (lon < -141f) c = Color.Lerp(new Color(0.88f, 0.94f, 1f), Color.white, n);
                    c *= 0.85f + 0.15f * n;
                }
                if (shore) c = Color.Lerp(c, new Color(0.75f, 0.9f, 1f), 0.8f);
                // The border between Alaska and Canada, and faint lines of latitude and longitude.
                if (l && Mathf.Abs(lon + 141f) < 0.25f && lat > 60f) c = Color.Lerp(c, new Color(0.3f, 0.45f, 0.7f), 0.8f);
                if (Mathf.Abs(Mathf.Repeat(lon, 15f)) < 0.2f || Mathf.Abs(Mathf.Repeat(lat, 10f)) < 0.15f) c = Color.Lerp(c, new Color(0.6f, 0.75f, 0.9f), 0.12f);
                c.a = 1f;
                px[y * W + x] = c;
            }
            tex.SetPixels(px); tex.Apply();
            return tex;
        }
    }
}
