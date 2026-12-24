using System.Collections.Generic;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// The joystick and buttons for playing on a phone or tablet. They show up
    /// by themselves on phones, and on anything else once the screen is touched.
    public class GorillaTouch
    {
        private struct Pointer { public int id; public Vector2 at; public bool began; }

        private class Button
        {
            public string text;
            public Vector2 at;      // centre, in screen pixels from the top left
            public float radius;
            public Color color;
            public bool held, pressed, show;
        }

        private readonly Dictionary<string, Button> buttons = new Dictionary<string, Button>();
        private readonly List<Pointer> pointers = new List<Pointer>();
        /// What the big button after a knockout says (ladder: NEXT FIGHT).
        public string rematchLabel = "REMATCH";
        /// Tag team: what the TAG button says (null hides it), and whether a tag can happen right now.
        public string tagLabel;
        public bool tagReady;
        /// Tag team: your partner's picture at the top of the screen. Tapping it tags them in.
        public Rect tagZone;
        /// The partner's picture was tapped this frame.
        public bool TagZoneTapped { get; private set; }
        private int stickId = -99;
        private Vector2 stickHome, stickAt;
        private bool showStick;
        private float overSince = -1f;
        private Texture2D disc;
        /// "?touch" at the end of the web address shows the buttons on a computer, for testing.
        private readonly bool testing = Application.absoluteURL != null && Application.absoluteURL.Contains("touch");

        public bool Active { get; private set; }
        /// Where the joystick points, -1 to 1 each way.
        public Vector2 Stick { get; private set; }

        public GorillaTouch()
        {
            Active = testing || Application.isMobilePlatform;
        }

        /// The review clips: show the phone buttons on a computer.
        public void ForceActive() => Active = true;

        public bool Pressed(string name) => buttons.TryGetValue(name, out var b) && b.show && b.pressed;
        public bool Held(string name) => buttons.TryGetValue(name, out var b) && b.show && b.held;

        /// Call once per frame, before reading the buttons.
        /// itemInReach: there is something to pick up or throw right now, so the ITEM button shows.
        public void Tick(GorillaFighter me, bool over, bool itemInReach = false)
        {
            ReadPointers();
            if (pointers.Count > 0 && !testing) Active = true;
            TagZoneTapped = false;
            if (!over && tagZone.width > 0f)
                foreach (var p in pointers)
                    if (p.began && tagZone.Contains(p.at)) TagZoneTapped = true;
            Stick = Vector2.zero;
            showStick = !over;
            if (!Active) return;

            foreach (var b in buttons.Values) b.show = false;
            if (!over) overSince = -1f;
            else if (overSince < 0f) overSince = Time.unscaledTime;
            if (over)
            {
                // A short wait, so mashing PUNCH at the end doesn't hit REMATCH and skip the shop.
                if (Time.unscaledTime - overSince > 2f)
                {
                    Place("Rematch", rematchLabel, 0, 0.1f, new Color(0.9f, 0.25f, 0.15f), 1.35f);
                    Place("Menu", "MENU", 0, 1.5f, new Color(0.3f, 0.3f, 0.35f), 1.1f);
                }
            }
            else
            {
                bool hold = me.IsHolding;
                Place("Punch", hold ? "GROUND\nPUNCH" : "PUNCH", 0, 0, new Color(0.85f, 0.25f, 0.2f));
                Place("Kick", "KICK", 1, 0, new Color(0.9f, 0.5f, 0.15f));
                Place("Power", hold && me.CanChokeSlam ? "CHOKE\nSLAM" : "POWER", 2, 0, new Color(0.75f, 0.2f, 0.45f));
                Place("Grab", hold ? "THROW" : "GRAB", 3, 0, new Color(0.25f, 0.6f, 0.3f));
                // BLOCK, for the left thumb: just right of where the joystick rests, along the bottom. Hold it to keep
                // the guard up (holding the joystick away from the other fighter still works too).
                {
                    float u = Unit, size = 1.1f;
                    PlaceAt("Block", "BLOCK", new Vector2(Screen.safeArea.x * 0.5f + Screen.height * (0.26f + 0.13f * 1.15f) + 10f * size * u,
                        Screen.height - 12f * size * u), new Color(0.2f, 0.45f, 0.85f), size);
                }
                // Jump and duck are on the joystick: up and down.
                // ITEM only shows when there is something within reach to pick up (or held to throw).
                if (itemInReach) Place("Item", "ITEM", 0, 1, new Color(0.5f, 0.42f, 0.3f));
                if (me.HasWeapon && me.weapon != null) Place("Hammer", "HAMMER", 1, 1, new Color(0.4f, 0.4f, 0.45f));
                // Tag team: TAG above GRAB, bright when the partner can come in, dim while it waits.
                if (tagLabel != null) Place("Tag", tagLabel, 3, 1, tagReady ? new Color(0.15f, 0.55f, 0.95f) : new Color(0.2f, 0.3f, 0.45f));
                if (me.SpecialReady)
                {
                    // Each special shows once the meter has enough bars for it.
                    var gold = new Color(0.95f, 0.7f, 0.1f);
                    if (me.CanAfford(2)) Place("Ultimate", GorillaFighter.SignatureName(me.ultimate).ToUpper().Replace(" ", "\n"), 0, 2, gold);
                    Place("Signature", GorillaFighter.SignatureName(me.signature).ToUpper().Replace(" ", "\n"), 1, 2, gold);
                    for (int i = 0; i < 2; i++)
                        if (i < me.specials.Length && me.specials[i] != null && me.CanAfford(GorillaFighter.BarsFor(me.specials[i])))
                            Place("Special" + i, me.specials[i].displayName.ToUpper().Replace(" ", "\n"), 2 + i, 2, gold);
                    if (me.SuperReady) Place("Super", "SUPER!", 0, 3.1f, new Color(0.85f, 0.2f, 0.75f), 1.15f);
                }
            }

            foreach (var b in buttons.Values)
            {
                b.held = b.pressed = false;
                if (!b.show) continue;
                foreach (var p in pointers)
                {
                    if (p.id == stickId || (p.at - b.at).magnitude > b.radius * 1.08f) continue;
                    b.held = true;
                    b.pressed |= p.began;
                }
            }

            // The joystick appears wherever the left thumb lands.
            float reach = Screen.height * 0.13f;
            bool found = false;
            foreach (var p in pointers)
            {
                if (p.began && stickId == -99 && !over && p.at.x < Screen.width * 0.42f && p.at.y > Screen.height * 0.25f && !OnButton(p.at)) { stickId = p.id; stickHome = p.at; }
                if (p.id != stickId) continue;
                found = true;
                stickAt = stickHome + Vector2.ClampMagnitude(p.at - stickHome, reach);
                Vector2 d = (stickAt - stickHome) / reach;
                Stick = d.magnitude < 0.2f ? Vector2.zero : new Vector2(d.x, -d.y);
            }
            if (!found) stickId = -99;
        }

        /// One button-size step: buttons and gaps are measured in these.
        private static float Unit => Mathf.Min(Screen.height, Screen.width * 0.56f) / 100f;

        /// A touch that lands on a button (BLOCK sits in the joystick's half) presses it and doesn't start the joystick.
        private bool OnButton(Vector2 at)
        {
            foreach (var b in buttons.Values)
                if (b.show && (at - b.at).magnitude <= b.radius * 1.08f) return true;
            return false;
        }

        private void PlaceAt(string name, string text, Vector2 at, Color color, float size = 1f)
        {
            if (!buttons.TryGetValue(name, out var b)) buttons[name] = b = new Button();
            b.text = text;
            b.radius = 8.6f * Unit * size;
            b.at = at;
            b.color = color;
            b.show = true;
        }

        private void Place(string name, string text, int column, float row, Color color, float size = 1f)
        {
            if (!buttons.TryGetValue(name, out var b)) buttons[name] = b = new Button();
            float u = Mathf.Min(Screen.height, Screen.width * 0.56f) / 100f;
            b.text = text;
            b.radius = 8.6f * u * size;
            b.at = new Vector2(Screen.width - Screen.safeArea.x * 0.5f - (11f * size + 18.5f * column) * u, Screen.height - (12f * size + 18.5f * row) * u);
            b.color = color;
            b.show = true;
        }

        private void ReadPointers()
        {
            pointers.Clear();
#if ENABLE_LEGACY_INPUT_MANAGER
            for (int i = 0; i < UnityEngine.Input.touchCount; i++)
            {
                var t = UnityEngine.Input.GetTouch(i);
                if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) continue;
                pointers.Add(new Pointer { id = t.fingerId, at = new Vector2(t.position.x, Screen.height - t.position.y), began = t.phase == TouchPhase.Began });
            }
            if (pointers.Count == 0 && testing && UnityEngine.Input.GetMouseButton(0))
            {
                Vector2 m = UnityEngine.Input.mousePosition;
                pointers.Add(new Pointer { id = 50, at = new Vector2(m.x, Screen.height - m.y), began = UnityEngine.Input.GetMouseButtonDown(0) });
            }
#endif
        }

        public void Draw()
        {
            if (!Active || Event.current.type != EventType.Repaint) return;
            if (disc == null) disc = Disc();
            float reach = Screen.height * 0.13f;
            Vector2 home = stickId == -99 ? new Vector2(Screen.height * 0.26f, Screen.height * 0.76f) : stickHome;
            if (showStick) Circle(home, reach * 1.15f, new Color(1f, 1f, 1f, 0.16f));
            if (showStick) Circle(stickId == -99 ? home : stickAt, reach * 0.5f, new Color(1f, 1f, 1f, 0.45f));
            if (style == null)
            {
                style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, wordWrap = false, clipping = TextClipping.Overflow };
                style.normal.textColor = Color.white;
            }
            foreach (var b in buttons.Values)
            {
                if (!b.show) continue;
                var c = b.color;
                c.a = b.held ? 0.95f : 0.6f;
                Circle(b.at, b.radius, c);
                int longest = Longest(b.text);
                style.fontSize = Mathf.Max(8, (int)Mathf.Min(b.radius * 0.42f, b.radius * 2.5f / longest));
                GUI.Label(new Rect(b.at.x - b.radius, b.at.y - b.radius, b.radius * 2f, b.radius * 2f), b.text, style);
            }
        }

        private GUIStyle style;

        /// The longest line of a button label (no strings made, so nothing to clean up every frame).
        private static int Longest(string text)
        {
            int best = 1, run = 0;
            foreach (char ch in text) { if (ch == '\n') run = 0; else best = Mathf.Max(best, ++run); }
            return best;
        }

        private void Circle(Vector2 at, float radius, Color c)
        {
            GUI.color = c;
            GUI.DrawTexture(new Rect(at.x - radius, at.y - radius, radius * 2f, radius * 2f), disc);
            GUI.color = Color.white;
        }

        private static Texture2D Disc()
        {
            const int n = 128;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = new Vector2(x - n / 2f + 0.5f, y - n / 2f + 0.5f).magnitude;
                t.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(n / 2f - d)));
            }
            t.Apply();
            return t;
        }
    }
}
