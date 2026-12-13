using System.Collections.Generic;
using UnityEngine;

namespace Bubba.Intro
{
    /// Everything drawn on top of the film: black letterbox bars, a dark vignette, flashes, fades,
    /// fighter name cards and titles. It is real geometry seen by a second camera (not OnGUI), so it
    /// shows up both on screen and in recorded frames.
    ///
    /// Units: the screen is 1 tall (y from -0.5 to 0.5) and Aspect wide, centred on 0.
    public class IntroOverlay : MonoBehaviour
    {
        public const int Layer = 31;
        public const float BarHeight = 0.128f; // 2.39 : 1 picture inside 16:9

        public Camera view;
        public float Aspect => view != null ? view.aspect : 16f / 9f;
        public float Top => 0.5f - BarHeight;

        private Material baseMat;
        private Font font;
        private Transform root;
        private Renderer flash, fade, dim, vignette, barTop, barBottom;
        private readonly List<Card> cards = new List<Card>();

        /// A block of text with a coloured slab behind it, animated in and out.
        public class Card
        {
            public Transform root;
            public float shownAt, hideAt = 1e9f;
            public System.Action<Card, float, float> animate; // (card, seconds since shown, seconds until hidden)
            public readonly List<Transform> parts = new List<Transform>();
            public readonly List<Vector3> homes = new List<Vector3>();
            public readonly List<Renderer> fades = new List<Renderer>();
            public readonly List<Color> colors = new List<Color>();
        }

        public static IntroOverlay Create(Camera main)
        {
            var go = new GameObject("Intro overlay");
            var o = go.AddComponent<IntroOverlay>();
            o.Build(main);
            return o;
        }

        private void Build(Camera main)
        {
            // Its own camera, far away from the stage, that sees only the overlay layer.
            transform.position = new Vector3(0f, -5000f, 0f);
            view = gameObject.AddComponent<Camera>();
            view.orthographic = true;
            view.orthographicSize = 0.5f;
            view.clearFlags = CameraClearFlags.Depth;
            view.cullingMask = 1 << Layer;
            view.depth = main.depth + 1f;
            view.nearClipPlane = 0.01f; view.farClipPlane = 20f;
            view.allowHDR = false; view.allowMSAA = true;
            main.cullingMask &= ~(1 << Layer);

            var keep = Resources.Load<Material>("KeepShaders/Sprites");
            baseMat = keep != null ? new Material(keep) : new Material(Shader.Find("Sprites/Default"));
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            root = new GameObject("Overlay items").transform;
            root.SetParent(transform, false);
            root.localPosition = new Vector3(0f, 0f, 5f);

            vignette = Quad("Vignette", Vignette(), Color.black, 0f, 0f, 16f / 9f + 0.04f, 1.04f, 0f, 10);
            dim = Quad("Dim", null, Color.black, 0f, 0f, 4f, 1.02f, 0f, 15);
            flash = Quad("Flash", null, Color.white, 0f, 0f, 4f, 1.02f, 0f, 90);
            fade = Quad("Fade", null, Color.black, 0f, 0f, 4f, 1.02f, 0f, 95);
            barTop = Quad("Bar top", null, Color.black, 0f, 0.5f - BarHeight / 2f + 0.25f, 4f, BarHeight + 0.5f, 0f, 100);
            barBottom = Quad("Bar bottom", null, Color.black, 0f, -0.5f + BarHeight / 2f - 0.25f, 4f, BarHeight + 0.5f, 0f, 100);
            SetAlpha(flash, 0f);
            SetAlpha(dim, 0f);
            SetAlpha(fade, 1f);
            SetAlpha(vignette, 0.75f);
        }

        public void Flash(float a) => SetAlpha(flash, Mathf.Clamp01(a));
        public void Fade(float a) => SetAlpha(fade, Mathf.Clamp01(a));
        /// Darkens the picture under the words (titles stay bright).
        public void Dim(float a) => SetAlpha(dim, Mathf.Clamp01(a));
        public void Vignette(float a) => SetAlpha(vignette, Mathf.Clamp01(a));
        public void FlashColor(Color c) { c.a = flash.sharedMaterial.color.a; flash.sharedMaterial.color = c; }

        /// 0 = bars off, 1 = full letterbox.
        public void Bars(float k)
        {
            float off = (1f - Mathf.Clamp01(k)) * (BarHeight + 0.01f);
            barTop.transform.localPosition = new Vector3(0f, 0.5f - BarHeight / 2f + 0.25f + off, 0f);
            barBottom.transform.localPosition = new Vector3(0f, -0.5f + BarHeight / 2f - 0.25f - off, 0f);
        }

        // ------------------------------------------------------------------ cards

        /// A fighter's name card: a slanted slab in their colour slides in from the left, the name
        /// slams on top of it, and the role sits above in small letters.
        public Card NameCard(string name, string role, Color color, float now, bool boss)
        {
            var c = NewCard("Name card " + name, now);
            float left = -Aspect / 2f;
            float y = -Top + (boss ? 0.2f : 0.17f);
            float nameH = boss ? 0.12f : 0.095f;
            // The words first, so the slab can be made as wide as the name really is.
            var shadow = Text("Name shadow", name, new Color(0f, 0f, 0f, 0.8f), left + 0.07f + 0.006f, y - 0.006f, nameH, TextAnchor.MiddleLeft, 23, c.root);
            var big = Text("Name", name, Color.white, left + 0.07f, y, nameH, TextAnchor.MiddleLeft, 24, c.root);
            var small = Text("Role", role, Color.white, left + 0.075f, y + nameH * 0.98f + 0.028f, 0.034f, TextAnchor.MiddleLeft, 24, c.root);
            float nameW = big.bounds.size.x, roleW = small.bounds.size.x;
            if (nameW <= 0.001f) nameW = name.Length * nameH * 0.75f;
            // Long names (SIR AURELIUS) are shrunk so the whole card stays inside the safe area, with room for its drift.
            float room = Aspect * 0.78f - 0.07f - 0.06f - nameH * 0.25f;
            if (nameW > room)
            {
                float k = room / nameW;
                big.transform.localScale *= k; shadow.transform.localScale *= k;
                nameW *= k;
            }
            if (roleW <= 0.001f) roleW = role.Length * 0.034f * 0.75f;
            float slabW = Mathf.Min(Aspect * 0.9f, 0.07f + nameW + 0.06f + nameH * 0.25f);
            // Long dark slab, then the coloured one, then a thin bright edge.
            Add(c, Quad("Shade", null, new Color(0f, 0f, 0f, 0.55f), left + slabW / 2f + 0.03f, y - 0.012f, slabW + 0.12f, nameH * 1.5f, 0.32f, 20, c.root));
            Add(c, Quad("Slab", null, color, left + slabW / 2f, y, slabW, nameH * 1.32f, 0.32f, 21, c.root));
            Add(c, Quad("Edge", null, Color.white, left + slabW + 0.016f, y, 0.012f, nameH * 1.32f, 0.32f, 22, c.root));
            Add(c, Quad("Stripe", null, color, left + 0.075f + roleW + 0.1f, y + nameH * 0.98f + 0.026f, 0.16f, 0.006f, 0f, 21, c.root));
            Add(c, shadow);
            Add(c, big);
            Add(c, small);
            c.animate = (card, t, left2) =>
            {
                // Each piece slides in from the left, the slab first, the words a moment later; all slide off right.
                for (int i = 0; i < card.parts.Count; i++)
                {
                    // (the name's shadow and the name move together: a gap between them read as doubled letters while sliding)
                    float delay = i < 3 ? 0f : i == 4 || i == 5 ? 0.065f : 0.05f + (i - 3) * 0.015f;
                    float k = Mathf.Clamp01((t - delay) / 0.22f);
                    k = 1f - Mathf.Pow(1f - k, 3f);
                    float x = Mathf.Lerp(-Aspect * 0.9f, 0f, k);
                    // A slow drift while it holds, like the camera is still moving.
                    x += t * 0.012f;
                    if (left2 < 0.25f) x += Mathf.Pow(1f - Mathf.Clamp01(left2 / 0.25f), 2f) * Aspect * 1.2f;
                    card.parts[i].localPosition = card.homes[i] + new Vector3(x, 0f, 0f);
                }
            };
            return c;
        }

        /// Big centred words (a title or a tag line). style: 0 = thin tag line, 1 = title slam, 2 = FIGHT!
        /// overFade: drawn over the black fade (the cold open's words go up on a black screen).
        public Card Words(string text, Color color, float height, float y, float now, int style, bool overFade = false)
        {
            var c = NewCard("Words " + text, now);
            int o = overFade ? 40 : 0;
            if (style == 2)
            {
                Add(c, Text("Glow", text, new Color(color.r, color.g, color.b, 0.35f), 0.01f, y - 0.008f, height * 1.04f, TextAnchor.MiddleCenter, 60 + o, c.root));
            }
            if (style >= 1) Add(c, Text("Shadow", text, new Color(0f, 0f, 0f, 0.85f), 0.008f, y - 0.008f, height, TextAnchor.MiddleCenter, 61 + o, c.root));
            Add(c, Text("Text", text, color, 0f, y, height, TextAnchor.MiddleCenter, 62 + o, c.root));
            c.animate = (card, t, left) =>
            {
                float a, s;
                if (style == 0)
                {
                    // Fades in, creeps bigger, fades out.
                    a = Mathf.Clamp01(t / 0.25f) * Mathf.Clamp01(left / 0.25f);
                    s = 1f + t * 0.03f;
                }
                else
                {
                    // Slams in from big, with a little bounce; fades out at the end.
                    float k = Mathf.Clamp01(t / 0.16f);
                    s = Mathf.Lerp(style == 2 ? 2.4f : 1.9f, 1f, 1f - Mathf.Pow(1f - k, 3f));
                    if (t > 0.16f) s = 1f + 0.035f * Mathf.Exp(-(t - 0.16f) * 9f) * Mathf.Sin((t - 0.16f) * 40f) + (t - 0.16f) * 0.02f;
                    a = Mathf.Clamp01(t / 0.08f) * Mathf.Clamp01(left / 0.3f);
                }
                card.root.localScale = Vector3.one * s;
                for (int i = 0; i < card.fades.Count; i++)
                {
                    var col = card.colors[i]; col.a *= a;
                    SetColor(card.fades[i], col);
                }
            };
            return c;
        }

        /// The game's name, stacked like on the home screen: CHAMPIONS / ~ OF THE ~ / REALM in bold gold
        /// with a thick black outline (eight black copies around each line). Slams in like a title.
        public Card GameTitle(float y, float height, float now)
        {
            var c = NewCard("Game title", now);
            var gold = new Color(1f, 0.8f, 0.36f); // #FFCC5C, the home screen's gold
            var lines = new[] { ("CHAMPIONS", height, y + height * 0.9f), ("~ OF THE ~", height * 0.42f, y), ("REALM", height, y - height * 0.9f) };
            foreach (var (text, h, ly) in lines)
            {
                float o = h * 0.075f;
                for (int i = 0; i < 8; i++)
                {
                    float a = i * Mathf.PI / 4f;
                    Add(c, Text("Outline", text, Color.black, Mathf.Cos(a) * o, ly + Mathf.Sin(a) * o, h, TextAnchor.MiddleCenter, 61, c.root, FontStyle.Bold));
                }
                Add(c, Text("Text", text, gold, 0f, ly, h, TextAnchor.MiddleCenter, 62, c.root, FontStyle.Bold));
            }
            c.animate = (card, t, left) =>
            {
                float k = Mathf.Clamp01(t / 0.16f);
                float s = Mathf.Lerp(1.9f, 1f, 1f - Mathf.Pow(1f - k, 3f));
                if (t > 0.16f) s = 1f + 0.035f * Mathf.Exp(-(t - 0.16f) * 9f) * Mathf.Sin((t - 0.16f) * 40f) + (t - 0.16f) * 0.02f;
                float a = Mathf.Clamp01(t / 0.08f) * Mathf.Clamp01(left / 0.3f);
                card.root.localScale = Vector3.one * s;
                for (int i = 0; i < card.fades.Count; i++)
                {
                    var col = card.colors[i]; col.a *= a;
                    SetColor(card.fades[i], col);
                }
            };
            return c;
        }

        public void Hide(Card c, float now, float after = 0.3f) { if (c != null) c.hideAt = Mathf.Min(c.hideAt, now + after); }

        public void ClearCards()
        {
            foreach (var c in cards) if (c.root != null) Destroy(c.root.gameObject);
            cards.Clear();
        }

        /// Moves the cards along. now = film seconds.
        public void Tick(float now)
        {
            for (int i = cards.Count - 1; i >= 0; i--)
            {
                var c = cards[i];
                if (now > c.hideAt + 0.01f) { Destroy(c.root.gameObject); cards.RemoveAt(i); continue; }
                c.animate?.Invoke(c, now - c.shownAt, c.hideAt - now);
            }
        }

        private Card NewCard(string name, float now)
        {
            var c = new Card { shownAt = now };
            c.root = new GameObject(name).transform;
            c.root.SetParent(root, false);
            cards.Add(c);
            return c;
        }

        private static void Add(Card c, Renderer r)
        {
            c.parts.Add(r.transform);
            c.homes.Add(r.transform.localPosition);
            c.fades.Add(r);
            c.colors.Add(r is MeshRenderer && r.GetComponent<TextMesh>() != null ? r.GetComponent<TextMesh>().color : r.sharedMaterial.color);
        }

        // ------------------------------------------------------------------ building blocks

        /// A flat box (or a slanted one: skew moves the top edge right by skew x its height).
        private Renderer Quad(string name, Texture2D tex, Color c, float x, float y, float w, float h, float skew, int order, Transform parent = null)
        {
            var go = new GameObject(name) { layer = Layer };
            go.transform.SetParent(parent != null ? parent : root, false);
            go.transform.localPosition = new Vector3(x, y, 0f);
            var mesh = new Mesh();
            float s = skew * h * 0.5f;
            mesh.vertices = new[] { new Vector3(-w / 2f - s, -h / 2f, 0f), new Vector3(w / 2f - s, -h / 2f, 0f), new Vector3(-w / 2f + s, h / 2f, 0f), new Vector3(w / 2f + s, h / 2f, 0f) };
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            var m = new Material(baseMat) { color = c };
            if (tex != null) m.mainTexture = tex;
            r.sharedMaterial = m;
            r.sortingOrder = order;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return r;
        }

        private Renderer Text(string name, string text, Color c, float x, float y, float height, TextAnchor anchor, int order, Transform parent, FontStyle fontStyle = FontStyle.BoldAndItalic)
        {
            var go = new GameObject(name) { layer = Layer };
            go.transform.SetParent(parent != null ? parent : root, false);
            go.transform.localPosition = new Vector3(x, y, 0f);
            var tm = go.AddComponent<TextMesh>();
            tm.font = font;
            tm.fontSize = 160;
            tm.fontStyle = fontStyle;
            tm.anchor = anchor;
            tm.alignment = TextAlignment.Left;
            tm.text = text;
            tm.color = c;
            // TextMesh: one line is about fontSize x characterSize / 10 units tall (capitals are ~0.7 of that).
            tm.characterSize = height / (tm.fontSize * 0.1f) / 0.72f;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = font.material;
            r.sortingOrder = order;
            return r;
        }

        private static void SetAlpha(Renderer r, float a)
        {
            var c = r.sharedMaterial.color; c.a = a; r.sharedMaterial.color = c;
            r.enabled = a > 0.001f;
        }

        private static void SetColor(Renderer r, Color c)
        {
            var tm = r.GetComponent<TextMesh>();
            if (tm != null) tm.color = c; else r.sharedMaterial.color = c;
        }

        private static Texture2D Vignette()
        {
            const int n = 128;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
                    float d = Mathf.Sqrt(u * u * 0.8f + v * v * 1.1f);
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((d - 0.55f) / 0.75f));
                    px[y * n + x] = new Color(1f, 1f, 1f, a);
                }
            t.SetPixels(px);
            t.Apply();
            return t;
        }
    }
}
