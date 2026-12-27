using System.Collections.Generic;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// Sea Witch (Chrome Sea's LIGHTS OUT; Preston 12-27 "I do like the sea witch kind of feel", first version): she
    /// raises her arms and a flood bursts up through the arena and sweeps them away... onto the deck of a pirate ship
    /// on a stormy sea at night. Lightning. Out of the waves behind the ship she rises as a giant sea witch, silver
    /// tentacles coiling up round the ship. They squeeze and the ship snaps in two; one tentacle wraps round them and
    /// drags them down under the waves. A few bubbles, the last one pops, and they're gone. Back in the arena she
    /// smiles. Kid-safe: a splash and bubbles, nothing scary for long. Filmed like a movie: its own shots, hard cuts.
    public partial class GorillaFinisher
    {
        private const float SwCall = 0.3f, SwFlood = 0.6f, SwIn = 1.2f, SwDeck = 1.7f, SwRise = 2.5f, SwRisen = 3.5f,
            SwCoil = 3.2f, SwSqueeze = 4.3f, SwSnap = 4.9f, SwGrab = 5.3f, SwDrag = 5.7f, SwUnder = 6.4f, SwPop = 7.1f,
            SwHome = 7.5f, SwEnd = 9.3f;

        private static readonly Vector3 SeaAt = new Vector3(0f, -600f, 400f);
        private const int SwTentacles = 6, SwSegs = 28;
        private const float SwGiant = 8f; // how many times her own height

        private Transform swSet, swShipL, swShipR, swWave, swGiantT;
        private Light swLightning;
        private readonly List<Transform> swSwell = new List<Transform>();
        private readonly List<Transform[]> swTent = new List<Transform[]>();
        private Transform[] swGiantFrom, swGiantTo;
        private readonly List<Renderer> swWinnerOff = new List<Renderer>();
        private int swStep;
        private bool swMoved, swFogSaved, swFogWas, swWinnerHidden;
        private Vector3 swMovedPos, swFrom, swFwd, swSide;
        private Quaternion swMovedRot;
        private float swNextFlash;

        private Vector3 SwAt(float x, float y, float z) => SeaAt + new Vector3(x, y, z);
        private static readonly Vector3 SwDeckSpot = new Vector3(0.5f, 2.4f, 0f); // on the ship's deck (ship along X)

        private void BeginSeaWitch()
        {
            swStep = 0; swMoved = swFogSaved = swWinnerHidden = false; swNextFlash = 1.4f;
            swTent.Clear(); swSwell.Clear(); swWinnerOff.Clear();
            var cam = Camera.main;
            Vector3 f = cam != null ? cam.transform.forward : Vector3.forward; f.y = 0f;
            swFwd = f.sqrMagnitude > 1e-4f ? f.normalized : Vector3.forward;
            swSide = Vector3.Cross(Vector3.up, swFwd);
            swFrom = spot;
            BuildSea();
            MakeSeaGiant();
            victim.HoldPose(false);
            winner?.FinisherMove(1f, "SpellCast2", "SpellCast", "Taunt");
            winner?.Announce("THE SEA IS CALLING.");
        }

        private void BuildSea()
        {
            swSet = new GameObject("Stormy sea").transform;
            swSet.position = SeaAt;
            made.Add(swSet.gameObject);
            Transform P(PrimitiveType t, string n, Color c, Vector3 at, Vector3 size, Vector3 euler = default, Transform parent = null)
            {
                var s = Shape(t, n, c);
                LitSolid(s, c);
                s.SetParent(parent != null ? parent : swSet, false);
                s.localPosition = at; s.localScale = size; s.localRotation = Quaternion.Euler(euler);
                return s;
            }
            P(PrimitiveType.Sphere, "Storm sky", new Color(0.06f, 0.08f, 0.12f, 1f), new Vector3(0f, 0f, 0f), Vector3.one * 260f);
            var rnd = new System.Random(3);
            for (int i = 0; i < 40; i++)
            {
                float a = (float)rnd.NextDouble() * Mathf.PI * 2f, d = 40f + (float)rnd.NextDouble() * 70f, s = 14f + (float)rnd.NextDouble() * 20f;
                P(PrimitiveType.Sphere, "Storm cloud", new Color(0.16f, 0.18f, 0.24f, 1f), new Vector3(Mathf.Cos(a) * d, 28f + (float)rnd.NextDouble() * 10f, Mathf.Sin(a) * d), new Vector3(s, s * 0.35f, s));
            }
            // The sea: a dark base and a grid of swell tiles that heave (moved every frame).
            P(PrimitiveType.Cube, "Deep sea", new Color(0.02f, 0.08f, 0.12f, 1f), new Vector3(0f, -0.6f, 0f), new Vector3(240f, 1f, 240f));
            for (int x = -7; x <= 7; x++)
                for (int z = -7; z <= 7; z++)
                {
                    var tile = P(PrimitiveType.Cube, "Swell", new Color(0.05f, 0.18f + 0.03f * ((x + z) & 1), 0.24f, 1f), new Vector3(x * 6f, -0.2f, z * 6f), new Vector3(6.1f, 0.6f, 6.1f));
                    swSwell.Add(tile);
                }
            // The pirate ship, in two halves (bow and stern) that snap apart.
            var hull = new Color(0.28f, 0.15f, 0.08f, 1f);
            var deck = new Color(0.45f, 0.3f, 0.17f, 1f);
            var sail = new Color(0.85f, 0.8f, 0.68f, 1f);
            swShipL = new GameObject("Ship stern").transform; swShipL.SetParent(swSet, false);
            swShipR = new GameObject("Ship bow").transform; swShipR.SetParent(swSet, false);
            foreach (var half in new[] { swShipL, swShipR })
            {
                float sgn = half == swShipL ? -1f : 1f;
                P(PrimitiveType.Cube, "Hull", hull, new Vector3(sgn * 4f, 1f, 0f), new Vector3(8f, 2.6f, 4.2f), default, half);
                P(PrimitiveType.Cube, "Deck", deck, new Vector3(sgn * 4f, 2.32f, 0f), new Vector3(8f, 0.12f, 4f), default, half);
                P(PrimitiveType.Cube, "Rail", hull, new Vector3(sgn * 4f, 2.7f, 2.05f), new Vector3(8f, 0.6f, 0.15f), default, half);
                P(PrimitiveType.Cube, "Rail", hull, new Vector3(sgn * 4f, 2.7f, -2.05f), new Vector3(8f, 0.6f, 0.15f), default, half);
                P(PrimitiveType.Cylinder, "Mast", hull, new Vector3(sgn * 4.5f, 7.5f, 0f), new Vector3(0.35f, 5.2f, 0.35f), default, half);
                P(PrimitiveType.Cube, "Sail", sail, new Vector3(sgn * 4.5f, 8f, 0.3f), new Vector3(0.08f, 5f, 4.6f), new Vector3(0f, 90f, 0f), half);
                P(PrimitiveType.Cube, "Yard", hull, new Vector3(sgn * 4.5f, 10.6f, 0.2f), new Vector3(0.2f, 0.2f, 5.2f), default, half);
                for (int i = 0; i < 3; i++) P(PrimitiveType.Cylinder, "Cannon port", new Color(0.05f, 0.05f, 0.05f, 1f), new Vector3(sgn * (1.6f + i * 2.2f), 1.3f, -2.12f), new Vector3(0.4f, 0.05f, 0.4f), new Vector3(90f, 0f, 0f), half);
            }
            P(PrimitiveType.Cube, "Stern cabin", hull, new Vector3(-7f, 3.4f, 0f), new Vector3(2.4f, 2f, 4.2f), default, swShipL);
            P(PrimitiveType.Sphere, "Stern lantern", new Color(1f, 0.7f, 0.3f, 1f), new Vector3(-8.3f, 4.6f, 0f), Vector3.one * 0.5f, default, swShipL);
            P(PrimitiveType.Cube, "Bowsprit", hull, new Vector3(9.4f, 3f, 0f), new Vector3(3.2f, 0.25f, 0.25f), new Vector3(0f, 0f, 18f), swShipR);
            P(PrimitiveType.Cube, "Flag", new Color(0.05f, 0.05f, 0.05f, 1f), new Vector3(4.5f, 11.4f, 0.7f), new Vector3(0.04f, 0.9f, 1.4f), default, swShipR);
            P(PrimitiveType.Sphere, "Skull", Color.white, new Vector3(4.47f, 11.45f, 0.7f), new Vector3(0.05f, 0.35f, 0.35f), default, swShipR);
            // The flood wave that carries them out of the arena (moved in the arena, not part of the sea).
            swWave = Shape(PrimitiveType.Sphere, "Flood wave", new Color(0.2f, 0.55f, 0.7f, 0.85f));
            swWave.localScale = Vector3.zero;
            // Silver tentacles: chains of balls, thick at the root, thin at the tip.
            var silver = new Color(0.36f, 0.22f, 0.46f, 1f);   // deep sea-witch purple
            var sucker = new Color(0.86f, 0.7f, 0.78f, 1f);
            for (int k = 0; k < SwTentacles; k++)
            {
                var segs = new Transform[SwSegs];
                for (int i = 0; i < SwSegs; i++)
                {
                    float th = Mathf.Lerp(1.6f, 0.3f, i / (float)(SwSegs - 1));
                    segs[i] = P(PrimitiveType.Sphere, "Tentacle", i % 4 == 3 ? sucker : silver, new Vector3(0f, -30f, 0f), i % 4 == 3 ? Vector3.one * th * 0.8f : Vector3.one * th);
                }
                swTent.Add(segs);
            }
            // Light: a cold storm fill, the ship's lantern, and lightning that flashes now and then.
            void Lamp(Vector3 at, Color c, float range, float inten)
            {
                var g = new GameObject("Sea light"); g.transform.SetParent(swSet, false); g.transform.localPosition = at;
                var l = g.AddComponent<Light>(); l.type = LightType.Point; l.color = c; l.range = range; l.intensity = inten; l.shadows = LightShadows.None;
            }
            Lamp(new Vector3(-6f, 16f, -14f), new Color(0.5f, 0.62f, 0.8f), 60f, 1.8f);
            Lamp(new Vector3(-8.3f, 5f, 0f), new Color(1f, 0.65f, 0.3f), 10f, 2f);
            var lg = new GameObject("Lightning"); lg.transform.SetParent(swSet, false); lg.transform.localPosition = new Vector3(10f, 40f, 20f);
            swLightning = lg.AddComponent<Light>(); swLightning.type = LightType.Point; swLightning.color = new Color(0.85f, 0.9f, 1f); swLightning.range = 140f; swLightning.intensity = 0f; swLightning.shadows = LightShadows.None;
        }

        /// The giant sea witch: a copy of Chrome Sea, posed like her every frame, rising out of the waves.
        private void MakeSeaGiant()
        {
            var src = winner != null ? winner.GetComponentInChildren<Animator>() : null;
            if (src == null) return;
            var go = Instantiate(src.gameObject);
            go.name = "Giant sea witch";
            swGiantFrom = src.GetComponentsInChildren<Transform>(true);
            swGiantTo = go.GetComponentsInChildren<Transform>(true);
            made.Add(go);
            swGiantT = go.transform;
            swGiantT.localScale = src.transform.lossyScale * SwGiant;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                r.enabled = r is SkinnedMeshRenderer || r is MeshRenderer;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;
            }
            foreach (var ps in go.GetComponentsInChildren<ParticleSystem>()) Destroy(ps.gameObject);
            foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>()) Destroy(mb);
            var animator = go.GetComponent<Animator>();
            if (animator != null) animator.enabled = false;
            go.SetActive(false);
        }

        private Vector3 SwTentBase(int k) => SwAt(Mathf.Lerp(-9f, 9f, k / (float)(SwTentacles - 1)), -1f, (k % 2 == 0 ? 1f : -1f) * 4.2f);

        private void SeaWitch(float t)
        {
            if (swStep == 0 && t > SwFlood)
            {
                swStep = 1;
                Burst(spot, 50, new Color(0.4f, 0.75f, 0.95f), Color.white, 7f, 0.35f * S, 3f, false, 1f);
                victim.VictimMove(1.2f, "Thrown", "HitHead");
            }
            if (swStep == 1 && t > SwDeck)
            {
                swStep = 2;
                Burst(SwAt(SwDeckSpot.x, SwDeckSpot.y, SwDeckSpot.z), 30, new Color(0.4f, 0.7f, 0.9f), Color.white, 4f, 0.3f, 4f, false, 0.9f);
                victim.VictimMove(1f, "Dizzy", "HitHead");
            }
            if (swStep == 2 && t > SwRise) { swStep = 3; if (swGiantT != null) swGiantT.gameObject.SetActive(true); winner?.Announce("COME TO ME..."); }
            if (swStep == 3 && t > SwSnap)
            {
                swStep = 4;
                Burst(SwAt(0f, 2f, 0f), 60, new Color(0.45f, 0.3f, 0.17f), new Color(0.28f, 0.15f, 0.08f), 8f, 0.3f, 6f, false, 1.4f);
                Burst(SwAt(0f, 0.5f, 0f), 40, new Color(0.4f, 0.7f, 0.9f), Color.white, 6f, 0.4f, 5f, false, 1.2f);
            }
            if (swStep == 4 && t > SwGrab) { swStep = 5; victim.VictimMove(1f, "Thrown", "HitHead"); }
            if (swStep == 5 && t > SwUnder)
            {
                swStep = 6;
                Vector3 at = SwAt(SwDeckSpot.x + 3f, 0f, SwDeckSpot.z + 6f);
                Hide();
                Burst(at, 40, new Color(0.4f, 0.7f, 0.9f), Color.white, 5f, 0.4f, 5f, false, 1f);
            }
            if (swStep == 6 && t > SwUnder + 0.25f)
            {
                swStep = 7;
                Burst(SwAt(SwDeckSpot.x + 3f, 0.1f, SwDeckSpot.z + 6f), 12, new Color(0.7f, 0.9f, 1f), Color.white, 1f, 0.35f, -1f, false, 1.2f); // bubbles
            }
            if (swStep == 7 && t > SwPop)
            {
                swStep = 8;
                Burst(SwAt(SwDeckSpot.x + 3f, 0.4f, SwDeckSpot.z + 6f), 10, Color.white, new Color(0.7f, 0.9f, 1f), 2.5f, 0.12f, 0f, true, 0.35f); // the last bubble pops
            }
            if (swStep == 8 && t > SwHome) { swStep = 9; winner?.FinisherMove(1f, "Taunt", "Idle"); winner?.Announce("SLEEP WITH THE FISH, DARLING."); }
        }

        private void SeaWitchLate(float t)
        {
            bool atSea = t >= SwIn && t < SwHome;
            if (atSea && !swFogSaved) { swFogWas = RenderSettings.fog; swFogSaved = true; RenderSettings.fog = false; }
            if (!atSea && swFogSaved) { RenderSettings.fog = swFogWas; swFogSaved = false; }
            // The flood wave in the arena.
            if (swWave != null)
            {
                float k = Ease(SwCall, SwFlood, t) * (1f - Ease(SwIn - 0.1f, SwIn, t));
                swWave.position = swFrom - swFwd * 2f + swFwd * 18f * Mathf.Max(0f, t - SwFlood) + Vector3.up * 0.5f;
                swWave.localScale = new Vector3(9f, 4.5f, 5f) * k * S;
                swWave.rotation = Quaternion.LookRotation(swFwd);
            }
            // The swell heaves, the ship rocks.
            foreach (var tile in swSwell)
            {
                Vector3 lp = tile.localPosition;
                lp.y = -0.2f + 0.45f * Mathf.Sin(t * 1.6f + lp.x * 0.25f + lp.z * 0.18f);
                tile.localPosition = lp;
            }
            float roll = 6f * Mathf.Sin(t * 1.3f), heave = 0.3f * Mathf.Sin(t * 1.6f);
            float snap = Ease(SwSnap, SwSnap + 1.2f, t);
            if (swShipL != null)
            {
                swShipL.localPosition = new Vector3(-0.8f * snap, heave - 2.5f * snap * snap, 0f);
                swShipL.localRotation = Quaternion.Euler(roll, 0f, -28f * snap);
                swShipR.localPosition = new Vector3(0.8f * snap, heave - 2.5f * snap * snap, 0f);
                swShipR.localRotation = Quaternion.Euler(roll, 0f, 28f * snap);
            }
            if (swLightning != null)
            {
                if (atSea && t > swNextFlash) { swNextFlash = t + 0.9f + 0.5f * Mathf.Sin(t * 13f); swLightning.intensity = 6f; }
                swLightning.intensity = Mathf.MoveTowards(swLightning.intensity, 0f, Time.deltaTime * 30f);
            }
            // The giant witch rising behind the ship (only her top half out of the water), posed like Chrome Sea.
            if (swGiantT != null && swGiantT.gameObject.activeSelf)
            {
                if (swGiantFrom != null && swGiantTo != null && swGiantFrom.Length == swGiantTo.Length)
                    for (int i = 1; i < swGiantTo.Length; i++)
                        if (swGiantFrom[i] != null && swGiantTo[i] != null) { swGiantTo[i].localRotation = swGiantFrom[i].localRotation; swGiantTo[i].localPosition = swGiantFrom[i].localPosition; }
                float gh = (winner != null ? winner.height : 1.65f) * SwGiant;
                float rise = Ease(SwRise, SwRisen, t) * (1f - Ease(SwPop, SwHome, t));
                swGiantT.position = SwAt(2f, Mathf.Lerp(-gh * 1.05f, -gh * 0.45f, rise), 16f);
                swGiantT.rotation = Quaternion.LookRotation(Vector3.back);
                if (t > SwHome) swGiantT.gameObject.SetActive(false);
            }
            // Tentacles: up out of the sea round the ship, waving; they wrap and squeeze; one takes them down.
            float coil = Ease(SwCoil, SwSqueeze, t) * (1f - Ease(SwUnder, SwPop, t));
            for (int k = 0; k < swTent.Count; k++)
            {
                var segs = swTent[k];
                Vector3 b = SwTentBase(k);
                bool grabber = k == 3;
                Vector3 inward = (SwAt(0f, 0f, 0f) - b); inward.y = 0f; inward.Normalize();
                for (int i = 0; i < segs.Length; i++)
                {
                    float u = i / (float)(segs.Length - 1);
                    float len = 9f * coil;
                    Vector3 p = b + Vector3.up * len * u + inward * Mathf.Sin(u * Mathf.PI) * 2.5f * coil;
                    p += Vector3.Cross(Vector3.up, inward) * Mathf.Sin(t * 3f + k + u * 5f) * 0.9f * u;
                    // Squeezing: the top curls over onto the deck.
                    float sq = Ease(SwSqueeze, SwSnap, t);
                    p += inward * sq * 3f * u * u - Vector3.up * sq * 5f * u * u;
                    if (grabber && t > SwGrab)
                    {
                        Vector3 tip = victim != null && !hidden ? victim.transform.position + Vector3.up * victim.height * 0.5f : SwAt(SwDeckSpot.x + 3f, -2f, SwDeckSpot.z + 6f);
                        p = Vector3.Lerp(p, Vector3.Lerp(b + Vector3.up * 3f, tip, u), Ease(SwGrab, SwGrab + 0.3f, t));
                    }
                    segs[i].position = p;
                }
            }
            // Them.
            if (t > SwFlood && !hidden)
            {
                swMovedPos = victim.transform.position; swMovedRot = victim.transform.rotation; swMoved = true;
                Vector3 p; Quaternion r;
                Vector3 deckAt = SwAt(SwDeckSpot.x, SwDeckSpot.y + heave, SwDeckSpot.z);
                Vector3 under = SwAt(SwDeckSpot.x + 3f, -4f, SwDeckSpot.z + 6f);
                if (t < SwIn) { float u = t - SwFlood; p = swFrom + swFwd * 18f * u + Vector3.up * (0.8f + 3f * u); r = Quaternion.LookRotation(-swFwd) * Quaternion.Euler(-30f - 300f * u, 0f, 0f); }
                else if (t < SwDeck) { float k = (t - SwIn) / (SwDeck - SwIn); p = Vector3.Lerp(SwAt(-14f, 8f, -6f), deckAt, k) + Vector3.up * 3f * k * (1f - k); r = Quaternion.Euler(-80f - 300f * k, 90f, 0f); }
                else if (t < SwGrab) { p = deckAt + Vector3.down * 1.2f * Ease(SwSnap, SwSnap + 0.6f, t); r = Quaternion.LookRotation(Vector3.forward); }
                else if (t < SwDrag)
                {
                    // Wrapped up and lifted off the deck.
                    float k = Ease(SwGrab, SwDrag, t);
                    p = Vector3.Lerp(deckAt, deckAt + Vector3.up * 3f + Vector3.forward * 3f, k);
                    r = Quaternion.Euler(-20f * k, 0f, 10f * Mathf.Sin(t * 9f));
                }
                else { float k = Ease(SwDrag, SwUnder, t); p = Vector3.Lerp(deckAt + Vector3.up * 3f + Vector3.forward * 3f, under, k * k); r = Quaternion.Euler(-40f - 100f * k, 0f, 0f); }
                victim.transform.SetPositionAndRotation(p, Quaternion.identity);
                if (victim.body != null) victim.body.rotation = r;
            }
            // Chrome Sea herself is hidden while the giant is out.
            SetSwWinnerShown(!(t >= SwIn && t < SwHome));
            SeaWitchShot(t);
        }

        private void SetSwWinnerShown(bool on)
        {
            if (winner == null || on == !swWinnerHidden) return;
            if (!on)
            {
                foreach (var r in winner.GetComponentsInChildren<Renderer>()) if (r.enabled && !(r is ParticleSystemRenderer)) { r.enabled = false; swWinnerOff.Add(r); }
                swWinnerHidden = true;
            }
            else
            {
                foreach (var r in swWinnerOff) if (r != null) r.enabled = true;
                swWinnerOff.Clear();
                swWinnerHidden = false;
            }
        }

        private void SeaWitchShot(float t)
        {
            ShotFov = 0f;
            if (t > SwEnd) { HasShot = false; return; }
            float h = winner != null ? winner.height : 1.65f;
            Vector3 me = winner != null ? winner.transform.position : spot - swSide * 2f;
            if (t < SwIn)
            {
                Vector3 mid = Vector3.Lerp(me, spot, 0.5f);
                ShotPos = mid - swSide * 6f * S + Vector3.up * 1.6f * S; ShotLook = mid + swFwd * 2f + Vector3.up * 1.2f * S;
            }
            else if (t < SwRise)
            {
                // On deck in the storm: they come flying in on the wave.
                ShotPos = SwAt(-5f, 4.5f, -8f); ShotLook = SwAt(SwDeckSpot.x, 2.8f, SwDeckSpot.z);
                ShotFov = 55f;
            }
            else if (t < SwSnap)
            {
                // Low, from the waves: the giant witch rises behind the ship, the tentacles coil up.
                ShotPos = SwAt(-3f, 1.5f, -22f); ShotLook = SwAt(1f, 9f, 6f);
                ShotFov = 60f;
            }
            else if (t < SwUnder + 0.1f)
            {
                // Close: the ship snaps; wrapped up and dragged under.
                ShotPos = SwAt(-7f, 8f, -19f); ShotLook = SwAt(SwDeckSpot.x + 1.5f, 2f, SwDeckSpot.z + 3f); // back off: the sinking halves tip toward this side
                ShotFov = 55f;
            }
            else if (t < SwHome)
            {
                // Just above the water: bubbles, the last one pops.
                ShotPos = SwAt(SwDeckSpot.x + 8f, 1.6f, SwDeckSpot.z + 12f); ShotLook = SwAt(SwDeckSpot.x + 3f, 0.2f, SwDeckSpot.z + 6f); // well clear of the hull
                ShotFov = 45f;
            }
            else
            {
                ShotPos = me - swFwd * h * 2.6f + swSide * h * 0.6f + Vector3.up * h * 0.75f; ShotLook = me + Vector3.up * h * 0.8f; // her whole head in
            }
            HasShot = true;
        }

        private void UnmoveSeaVictim()
        {
            if (!swMoved || victim == null) return;
            swMoved = false;
            victim.transform.SetPositionAndRotation(swMovedPos, swMovedRot);
        }

        private void ReleaseSeaWitch()
        {
            if (swFogSaved) { RenderSettings.fog = swFogWas; swFogSaved = false; }
            SetSwWinnerShown(true);
        }
    }
}
