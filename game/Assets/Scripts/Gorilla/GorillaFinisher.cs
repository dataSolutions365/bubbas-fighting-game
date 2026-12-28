using System.Collections.Generic;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// The knockout finishers. Played on the fighter who was just knocked out, when the fight is over.
    ///   Underworld (Fire King): they burst into flames, a glowing lava pit opens under them and they
    ///                           sink down into it, then it closes.
    ///   Shatter (Ice Queen):    a short movie (about 9 s with the slow motion), shot like the intro film: a wide
    ///                           shot as she glides back away from them and raises her hands; a close-up of her
    ///                           face as her eyes glow; a low wide shot as a snowstorm swirls round them and frost
    ///                           climbs them until they're an ice statue; the camera circles the statue; from
    ///                           behind her, far off, she closes her hand; it bursts into shards in slow motion
    ///                           and she turns her back. The camera shots are in ShatterShot.
    /// Nothing gory: only fire, lava, ice and light. Everything comes back as it was when they're
    /// no longer knocked out (a rematch, the next round).
    [DefaultExecutionOrder(200)] // after GorillaBody has put the body on the floor
    public partial class GorillaFinisher : MonoBehaviour
    {
        public enum Kind { Underworld, Shatter, HammerHome, Cyclone, TailLaunch, ShadowCut, ChromeTide, SteelCrush, BigDaddy, F5, MindTide, TommyGun, GiantZinc, RoyalDecree, MeteorDrop, DragonForm, HydraulicSlam, CriticalMass, RoyalDrag, Trebuchet, WorldLap, StreetToss, Museum, Tower, Volcano, SeaWitch, Junkyard, TimeStop }

        /// How long the finisher runs (game seconds). The arena waits this long before the K.O. banner.
        public static float Length(Kind k) => k == Kind.Underworld ? 3f : k == Kind.Shatter ? StatueEnd : k == Kind.RoyalDrag ? DragEnd : k == Kind.Trebuchet ? TrebEnd : k == Kind.WorldLap ? LapEnd : k == Kind.StreetToss ? TossEnd : k == Kind.Museum ? MusEnd : k == Kind.Tower ? TwEnd : k == Kind.Volcano ? VoEnd : k == Kind.SeaWitch ? SwEnd : k == Kind.Junkyard ? JkEnd : k == Kind.TimeStop ? TsEnd : MoreLength(k);

        private static readonly Color Lava = new Color(1f, 0.4f, 0.05f);
        private static readonly Color Ice = new Color(0.6f, 0.9f, 1f);

        private GorillaFighter victim, winner;
        private Kind kind;
        private float start, sink, spin;
        private Vector3 shift;
        private Vector3 spot;
        private bool hidden, cracked, burst;
        private readonly List<Renderer> turnedOff = new List<Renderer>();
        private readonly List<GameObject> made = new List<GameObject>();
        private readonly List<Material> mats = new List<Material>();
        private Transform pit, pitGlow, pitCore, block;
        private ParticleSystem flames, pitFire;
        private Light lamp;

        public bool Done => GorillaClock.time > start + Length(kind);
        public float StartedAt => start;

        /// The finisher the winner does, or null for an ordinary knockout.
        public static Kind? For(GorillaFighter winner)
        {
            if (winner == null) return null;
            if (winner.fighterId == "fireking") return Kind.Volcano; // first version of Heart of the Volcano (Dragon Form kept, not used)
            if (winner.fighterId == "icequeen") return Kind.Shatter;
            if (winner.fighterId == "siraurelius") return Kind.Trebuchet; // Royal Drag kept, not used (Preston wanted better)
            return MoreFor(winner.fighterId);
        }

        public static GorillaFinisher Play(GorillaFighter victim, GorillaFighter winner, Kind kind)
        {
            var old = victim.GetComponent<GorillaFinisher>();
            if (old != null) { old.Restore(); Destroy(old); }
            var f = victim.gameObject.AddComponent<GorillaFinisher>();
            f.victim = victim; f.winner = winner; f.kind = kind; f.start = GorillaClock.time;
            f.Begin();
            GorillaFinisherFilm.TryPlay(winner, victim); // the movie version, where one has been filmed
            var undo = victim.GetComponent<GorillaFinisherUndo>() ?? victim.gameObject.AddComponent<GorillaFinisherUndo>();
            undo.finisher = f;
            return f;
        }

        private float S => victim.scale;

        private Material Mat(Color c)
        {
            var m = new Material(Shader.Find("Sprites/Default")) { color = c };
            mats.Add(m);
            return m;
        }

        private Transform Shape(PrimitiveType type, string name, Color c)
        {
            var g = GameObject.CreatePrimitive(type);
            g.name = name;
            Destroy(g.GetComponent<Collider>());
            var r = g.GetComponent<Renderer>();
            r.sharedMaterial = Mat(c);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            made.Add(g);
            return g.transform;
        }

        /// Names of set pieces that glow by themselves (they stay unlit and bright); every other solid piece is lit.
        private static readonly string[] SelfLit = { "Moon", "moon", "Sky", "sky", "Lava", "lava", "Glow", "glow", "Fire", "fire",
            "Flame", "flame", "Window", "Spark", "Star", "Beam", "beam", "Lamp", "lamp", "Eye", "Light", "light", "Ember", "ember", "Space", "Cloud", "cloud" };
        private static readonly System.Collections.Generic.Dictionary<Color, Material> litMats = new System.Collections.Generic.Dictionary<Color, Material>();

        /// Gives a solid set piece real light and shade (the set's lamps and the moon light it) instead of the flat
        /// unlit colour, with a little of its own colour glowing so nothing goes pitch black.
        private static void LitSolid(Transform s, Color c)
        {
            if (s == null) return;
            // The sky dome is drawn first, behind everything: the see-through shader writes no depth, so drawn in
            // the usual far-to-near order the dome (its centre close by) covered the moon, the stars and the clouds.
            if (s.name.Contains("sky") || s.name.Contains("Sky") || s.name == "Space") { SkyFirst(s); return; }
            if (c.a < 0.999f) return;
            foreach (var k in SelfLit) if (s.name.Contains(k)) return;
            var r = s.GetComponent<Renderer>();
            if (r != null) r.sharedMaterial = LitMat(c, 0.2f);
        }

        private static void SkyFirst(Transform s)
        {
            var r = s.GetComponent<Renderer>();
            if (r != null && r.sharedMaterial != null) r.sharedMaterial.renderQueue = 1000;
        }

        private static Material LitMat(Color c, float smooth)
        {
            if (litMats.TryGetValue(c, out var have) && have != null) return have;
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null || UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline == null) shader = Shader.Find("Standard");
            var m = new Material(shader) { color = c };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smooth);
            if (m.HasProperty("_EmissionColor")) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c * 0.28f); }
            litMats[c] = m;
            return m;
        }

        /// A flat, soft-edged glow on the floor (a quad with a round, fading texture: no hard edges).
        private Transform SoftDisc(string name, Color c)
        {
            var q = Shape(PrimitiveType.Quad, name, c);
            q.GetComponent<Renderer>().sharedMaterial.mainTexture = GorillaStage.Soft();
            q.rotation = Quaternion.Euler(90f, 0f, 0f);
            return q;
        }

        /// A burst of glittering frost.
        private void Frost(Vector3 at, int count)
        {
            var ps = GorillaStage.Particles(null, at, GorillaStage.Soft(), true);
            made.Add(ps.gameObject);
            var m = ps.main;
            m.loop = false; m.duration = 0.2f;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.2f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(1.5f * S, 4.5f * S);
            m.startSize = new ParticleSystem.MinMaxCurve(0.08f * S, 0.3f * S);
            m.gravityModifier = 0.35f;
            m.maxParticles = count;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.6f, 0.88f, 1f), 1f) },
                      new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
            var col = ps.colorOverLifetime; col.enabled = true; col.color = g;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.4f * S;
            var em = ps.emission; em.rateOverTime = 0f; em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
            ps.Play();
        }

        /// The box around everything drawn for the fighter, as posed right now.
        private Bounds BodyBounds()
        {
            var b = new Bounds(spot + Vector3.up * victim.height * 0.5f, new Vector3(victim.Radius * 2f, victim.height, victim.Radius * 2f));
            bool first = true;
            foreach (var r in victim.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || r is ParticleSystemRenderer || r is TrailRenderer || made.Contains(r.gameObject)) continue;
                if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
            }
            return b;
        }

        private void Begin()
        {
            spot = victim.transform.position;
            if (victim.body != null) { Vector3 b = victim.body.position; spot.x = b.x; spot.z = b.z; }
            spot.y = 0f;
            if (kind == Kind.RoyalDrag) { BeginRoyalDrag(); return; }
            if (kind == Kind.Trebuchet) { BeginTrebuchet(); return; }
            if (kind == Kind.WorldLap) { BeginWorldLap(); return; }
            if (kind == Kind.StreetToss) { BeginStreetToss(); return; }
            if (kind == Kind.Museum) { BeginMuseum(); return; }
            if (kind == Kind.Tower) { BeginTower(); return; }
            if (kind == Kind.Volcano) { BeginVolcano(); return; }
            if (kind == Kind.SeaWitch) { BeginSeaWitch(); return; }
            if (kind == Kind.Junkyard) { BeginJunkyard(); return; }
            if (kind == Kind.TimeStop) { BeginTimeStop(); return; }
            if (kind != Kind.Underworld && kind != Kind.Shatter) { BeginMore(); return; }
            if (kind == Kind.Underworld)
            {
                // On fire from head to toe.
                flames = GorillaStage.Flames(victim.transform, Vector3.up * 0.5f * victim.height, new Vector3(0.7f, victim.height * 0.7f, 0.7f) * 1f, 160f, 0.8f * S);
                made.Add(flames.gameObject);
                winner?.Announce("TO THE UNDERWORLD!");
            }
            else
            {
                // Frozen solid where they stand, mid-fall.
                victim.HoldPose(true);
                // An invisible box round everything (arms, weapon and all): where the ice and the shards come from.
                var fit = BodyBounds();
                block = Shape(PrimitiveType.Cube, "Finisher ice", new Color(0.62f, 0.9f, 1f, 0f));
                Vector3 size = fit.size + Vector3.one * 0.18f * S;
                size.y = Mathf.Max(size.y, 0.6f * S);
                block.position = new Vector3(fit.center.x, Mathf.Max(fit.center.y, size.y * 0.5f), fit.center.z);
                block.localScale = size;
                block.GetComponent<Renderer>().enabled = false;
                FreezeBody();
                if (winner != null)
                {
                    queenStart = winner.transform.position;
                    // Where she backs off to: away from them, a little further than she was.
                    Vector3 off = queenStart - spot; off.y = 0f;
                    off = off.sqrMagnitude > 1e-4f ? off.normalized : Vector3.left;
                    float gap = Vector3.Distance(new Vector3(queenStart.x, 0f, queenStart.z), spot);
                    queenFrom = queenStart + off * Mathf.Clamp(4f * S - gap, 0.6f * S, 2.2f * S);
                    var head = winner.Bone("Head");
                    queenFace = head != null ? head.position : winner.transform.position + Vector3.up * winner.height * 0.9f;
                    winner.FinisherMove(0.8f, "Idle", "FightIdle");
                }
            }
            var lightGo = new GameObject("Finisher light");
            lightGo.transform.position = spot + Vector3.up * 0.6f;
            lamp = lightGo.AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.color = kind == Kind.Underworld ? new Color(1f, 0.45f, 0.1f) : new Color(0.6f, 0.85f, 1f);
            lamp.range = 5f * S;
            lamp.intensity = 0f;
            made.Add(lightGo);
        }

        private void Update()
        {
            if (GorillaClock.Frozen) return; // online, waiting for the other player: nothing moves
            if (victim == null) { Destroy(this); return; }
            if (!victim.IsKO) { GorillaFinisherFilm.Stop(); Restore(); Destroy(this); return; }
            float t = GorillaClock.time - start;
            if (kind == Kind.Underworld) Underworld(t); else if (kind == Kind.Shatter) Shatter(t); else if (kind == Kind.RoyalDrag) RoyalDrag(t); else if (kind == Kind.Trebuchet) Trebuchet(t); else if (kind == Kind.WorldLap) WorldLap(t); else if (kind == Kind.StreetToss) StreetToss(t); else if (kind == Kind.Museum) Museum(t); else if (kind == Kind.Tower) Tower(t); else if (kind == Kind.Volcano) Volcano(t); else if (kind == Kind.SeaWitch) SeaWitch(t); else if (kind == Kind.Junkyard) Junkyard(t); else if (kind == Kind.TimeStop) TimeStop(t); else RunMore(t);
        }

        private void LateUpdate()
        {
            if (GorillaClock.Frozen) return; // online, waiting for the other player: nothing moves
            if (victim == null || !victim.IsKO) return;
            float t = GorillaClock.time - start;
            if (kind == Kind.Underworld)
            {
                // Down into the pit: slowly at first, then gone.
                float k = Mathf.Clamp01((t - 1.05f) / 0.95f);
                sink = Mathf.SmoothStep(0f, 1f, k) * 1.1f * S;
                if (sink > 0f) victim.transform.position -= Vector3.up * sink;
            }
            else if (t > Length(kind) && (kind == Kind.WorldLap || kind == Kind.StreetToss || kind == Kind.Museum || kind == Kind.Tower
                || kind == Kind.Volcano || kind == Kind.SeaWitch || kind == Kind.Junkyard))
            {
                // The movie is over: leave them where they really are (in the arena), or the camera comes home to an
                // empty arena with only their shadows while they're still parked at the far-off set.
                HasShot = false;
            }
            else if (kind == Kind.Shatter) ShatterShot(t);
            else if (kind == Kind.RoyalDrag) RoyalDragLate(t);
            else if (kind == Kind.Trebuchet) TrebuchetLate(t);
            else if (kind == Kind.WorldLap) WorldLapLate(t);
            else if (kind == Kind.StreetToss) StreetTossLate(t);
            else if (kind == Kind.Museum) MuseumLate(t);
            else if (kind == Kind.Tower) TowerLate(t);
            else if (kind == Kind.Volcano) VolcanoLate(t);
            else if (kind == Kind.SeaWitch) SeaWitchLate(t);
            else if (kind == Kind.Junkyard) JunkyardLate(t);
            else if (kind == Kind.TimeStop) TimeStopLate(t);
            else
            {
                // Thrown, lifted or spun: where this frame's finisher wants them, from where they really are.
                MoveMore(t, out shift, out spin);
                if (spin != 0f) victim.transform.rotation *= Quaternion.Euler(0f, spin, 0f);
                victim.transform.position += shift;
                if (IsShow(kind)) LateShow(t);
                else if (kind == Kind.ShadowCut) ShadowShot(t);
            }
        }

        /// Puts the body back up where the fighter left it, before anything else runs this frame
        /// (GorillaFinisherUndo calls this first thing). LateUpdate sinks it again once the frame is posed.
        public void Unsink()
        {
            UnturnVictim();
            UnmoveTrebVictim();
            UnmoveLapVictim();
            UnmoveTossVictim();
            UnmoveMuseumVictim();
            UnmoveTowerVictim();
            UnmoveVolcanoVictim();
            UnmoveSeaVictim();
            UnmoveJunkVictim();
            UnmoveTimeStop();
            if (victim != null)
            {
                if (sink != 0f) victim.transform.position += Vector3.up * sink;
                victim.transform.position -= shift;
                if (spin != 0f) victim.transform.rotation *= Quaternion.Euler(0f, -spin, 0f);
            }
            sink = 0f; spin = 0f; shift = Vector3.zero;
        }

        private void Underworld(float t)
        {
            // The pit opens wherever he ends up lying: under his middle, between hips and chest.
            if (t < 1.1f)
            {
                var hips = victim.Bone("Hips"); var chest = victim.Bone("Spine1") ?? victim.Bone("Spine");
                if (hips != null)
                {
                    Vector3 mid = chest != null ? Vector3.Lerp(hips.position, chest.position, 0.4f) : hips.position;
                    Vector3 want = new Vector3(mid.x, 0f, mid.z);
                    spot = t < 0.3f ? want : Vector3.Lerp(spot, want, 1f - Mathf.Exp(-10f * Time.deltaTime));
                    if (pitFire != null) pitFire.transform.position = spot;
                    if (lamp != null) lamp.transform.position = spot + Vector3.up * 0.6f;
                }
            }
            float r = Mathf.Max(victim.height * 0.75f, 1.1f * S);
            // The pit opens (0.25 to 0.7 s), stays while they sink, closes at the end (2.1 to 2.5 s).
            float open = Mathf.Clamp01((t - 0.25f) / 0.45f) * (1f - Mathf.Clamp01((t - 2.45f) / 0.45f));
            if (t >= 0.25f && pit == null)
            {
                pitGlow = SoftDisc("Lava pit glow", new Color(1f, 0.45f, 0.05f, 0.9f));
                pit = SoftDisc("Lava pit", new Color(0.08f, 0f, 0f, 1f));
                pitCore = SoftDisc("Lava pit core", new Color(0.02f, 0f, 0f, 1f));
                // Fire roaring up out of the whole pit.
                pitFire = GorillaStage.Flames(null, spot, new Vector3(r * 1.2f, 0.05f, r * 1.2f), 0f, 0.8f * S);
                made.Add(pitFire.gameObject);
                winner?.Announce("BURN!");
            }
            if (pit != null)
            {
                float e = 1f - (1f - open) * (1f - open);
                pitGlow.position = spot + Vector3.up * 0.012f;
                pitGlow.localScale = new Vector3(r * 3.4f * e, r * 3.4f * e, 1f);
                pit.position = spot + Vector3.up * 0.02f;
                pit.localScale = new Vector3(r * 3f * e, r * 3f * e, 1f);
                pitCore.position = spot + Vector3.up * 0.025f;
                pitCore.localScale = new Vector3(r * 2.2f * e, r * 2.2f * e, 1f);
                // The glow boils brighter and dimmer like lava.
                pitGlow.GetComponent<Renderer>().sharedMaterial.color = new Color(1f, 0.38f + 0.15f * Mathf.Sin(t * 14f), 0.05f, 0.9f * Mathf.Max(open, 0.01f));
                var em = pitFire.emission; em.rateOverTime = 260f * open;
            }
            if (lamp != null) lamp.intensity = 3.5f * Mathf.Max(open, t < 0.25f ? t * 4f : 0f);
            if (!hidden && t > 2.05f)
            {
                // All the way under: put them out of sight so nothing pokes through the floor.
                Hide();
                if (flames != null) flames.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        // The movie's beats (game seconds; it plays at 0.85x after a moment of slow motion, so about 9.5 s in all).
        private const float StatueBack = 1.3f, StatueFace = 2.3f, StatueIced = 3.7f, StatueOrbit = 4.8f, StatueTap = 5.3f, StatueBurst = 5.45f, StatueEnd = 7.1f;
        private Vector3 queenStart, queenFrom, queenFace;
        private Light faceLamp;
        private readonly List<Renderer> iced = new List<Renderer>();
        private readonly List<Material[]> icedFrom = new List<Material[]>();
        private readonly List<Material> iceMats = new List<Material>();
        private readonly List<Color> iceBase = new List<Color>();
        private float kissPuff;

        /// Gives every part of them its own copy of its materials, so the frost can creep over them (put back in Restore).
        private void FreezeBody()
        {
            foreach (var r in victim.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || r is ParticleSystemRenderer || r is TrailRenderer || made.Contains(r.gameObject)) continue;
                var from = r.sharedMaterials;
                var copies = new Material[from.Length];
                for (int i = 0; i < from.Length; i++)
                {
                    if (from[i] == null) continue;
                    copies[i] = new Material(from[i]);
                    mats.Add(copies[i]);
                    iceMats.Add(copies[i]);
                    iceBase.Add(copies[i].HasProperty("_BaseColor") ? copies[i].GetColor("_BaseColor") : copies[i].HasProperty("_Color") ? copies[i].GetColor("_Color") : Color.white);
                    if (copies[i].HasProperty("_EmissionColor")) copies[i].EnableKeyword("_EMISSION");
                }
                iced.Add(r);
                icedFrom.Add(from);
                r.sharedMaterials = copies;
            }
        }

        /// How frozen they look: 0 as they were, 1 pale glossy ice with a cold glow.
        private void IceOver(float k)
        {
            Color ice = new Color(0.62f, 0.88f, 1f);
            for (int i = 0; i < iceMats.Count; i++)
            {
                var m = iceMats[i];
                if (m == null) continue;
                Color c = Color.Lerp(iceBase[i], ice, k * 0.6f); // (enough of them left to read their face through the ice)
                c.a = iceBase[i].a;
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
                if (m.HasProperty("_Color")) m.SetColor("_Color", c);
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", new Color(0.12f, 0.22f, 0.32f) * k);
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", Mathf.Lerp(0.3f, 0.9f, k));
                if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", Mathf.Lerp(0.3f, 0.9f, k));
            }
        }

        private void Thaw()
        {
            for (int i = 0; i < iced.Count; i++) if (iced[i] != null) iced[i].sharedMaterials = icedFrom[i];
            iced.Clear(); icedFrom.Clear(); iceMats.Clear(); iceBase.Clear();
        }

        private Vector3 OnStatue() => block != null
            ? block.position + Vector3.Scale(new Vector3(Random.Range(-0.35f, 0.35f), Random.Range(-0.4f, 0.4f), Random.Range(-0.35f, 0.35f)), block.localScale)
            : spot + Vector3.up * victim.height * 0.5f;

        // Her LIGHTS OUT has her throne in it (Preston, 12-27): as she finishes gliding back it rises behind her,
        // she steps up and sits, and watches them freeze and shatter from it.
        private const float ShatThroneAt = 0.95f, ShatLiftAt = 0.8f, ShatSitAt = 1.1f, ShatDais = 0.22f;
        private bool shatThrone;
        private GorillaQueenSit shatSit;
        private readonly List<Renderer> hallThroneOff = new List<Renderer>();

        private void ShatterThrone(float t)
        {
            if (winner == null || winner.fighterId != "icequeen") return;
            float ws = Mathf.Max(1f, winner.scale);
            Vector3 d = spot - queenFrom; d.y = 0f;
            d = d.sqrMagnitude > 1e-4f ? d.normalized : Vector3.forward;
            if (!shatThrone && t > ShatThroneAt)
            {
                shatThrone = true;
                // (Placed as in her old SUPER!: the throne's front a little behind her, the seat where she stands.)
                var th = GorillaIceProps.Throne(queenFrom + d * 0.4f * ws, d, ws, StatueEnd - t + 1.5f,
                    ShatDais * ws + GorillaQueenSit.SeatHeight(winner) - 0.08f * ws);
                if (th != null) made.Add(th.gameObject);
                // Her hall's own throne stays empty at the far end otherwise: two thrones on screen. Hidden until Restore.
                var hall = GameObject.Find("ice-throne");
                if (hall != null)
                    foreach (var r in hall.GetComponentsInChildren<Renderer>())
                        if (r.enabled) { r.enabled = false; hallThroneOff.Add(r); }
                shatSit = GorillaQueenSit.On(winner);
                shatSit.speed = 1f / 0.35f;
            }
            if (shatSit == null) return;
            // Up onto the dais once the throne has grown under her, then down onto the seat.
            float lift = Mathf.SmoothStep(0f, ShatDais * ws, Mathf.Clamp01((t - ShatThroneAt - ShatLiftAt) / 0.4f));
            if (winner.body != null) winner.body.localPosition = Vector3.up * lift;
            if (t > ShatThroneAt + ShatSitAt && shatSit.target < 1f)
            {
                shatSit.target = 1f;
                winner.FinisherMove(0.6f, "Idle", "FightIdle");
            }
        }

        private void ReleaseShatterThrone()
        {
            foreach (var r in hallThroneOff) if (r != null) r.enabled = true;
            hallThroneOff.Clear();
            if (shatSit != null) Destroy(shatSit);
            shatSit = null;
            if (shatThrone && winner != null && winner.body != null) winner.body.localPosition = Vector3.zero;
            shatThrone = false;
        }

        private bool crownDimmed;
        private float bloomWas, threshWas, exposureWas, contrastWas;
        private void Shatter(float t)
        {
            // 1. She glides back away from them, over a sheet of ice, and raises her hands.
            if (winner != null && t < StatueBack + 0.1f)
            {
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / (StatueBack - 0.35f)));
                winner.transform.position = Vector3.Lerp(queenStart, queenFrom, k);
                if (winner.body != null) { Vector3 d = spot - winner.transform.position; d.y = 0f; if (d.sqrMagnitude > 1e-4f) winner.body.rotation = Quaternion.LookRotation(d); }
                if (GorillaClock.time > kissPuff && k < 0.98f)
                {
                    kissPuff = GorillaClock.time + 0.08f;
                    GorillaSuperFx.Patch(winner.transform.position, new Color(0.8f, 0.94f, 1f, 0.55f), 0.5f * S, StatueEnd - t);
                }
                if (step == 0 && t > StatueBack - 0.45f) { step = 1; winner.FinisherMove(0.8f, "SpellCast2", "SpellCast", "Taunt"); }
                var head = winner.Bone("Head");
                queenFace = head != null ? head.position : winner.transform.position + Vector3.up * winner.height * 0.9f;
            }
            ShatterThrone(t);
            if (step == 0 && winner == null && t > StatueBack) step = 1;
            if (step == 1 && t > StatueBack)
            {
                step = 10;
                // 2. Her face: her eyes glow cold, frost on her breath, lit from in front so it isn't lost under her crown.
                GorillaSuperFx.Flash(queenFace, new Color(0.6f, 0.9f, 1f), 0.25f * S, 0.8f);
                var lg = new GameObject("Finisher face light");
                faceLamp = lg.AddComponent<Light>();
                faceLamp.type = LightType.Point;
                faceLamp.color = new Color(1f, 0.88f, 0.78f); // warm: the arena's cold light left her skin too blue
                faceLamp.range = 2.5f * Mathf.Max(1f, winner != null ? winner.scale : 1f);
                faceLamp.intensity = 0.7f; // her skin should read like its texture, not white
                faceLamp.renderMode = LightRenderMode.ForcePixel;
                made.Add(lg);
            }
            if (faceLamp != null)
            {
                if (t > StatueFace) { faceLamp.intensity = Mathf.Max(0f, faceLamp.intensity - Time.deltaTime * 6f); }
                else if (fillAt != Vector3.zero) faceLamp.transform.position = fillAt; // a warm fill on her shadow side (from the lens it lit her bright cheek twice as much as the dark one)
                else if (Camera.main != null) faceLamp.transform.position = Vector3.Lerp(queenFace, Camera.main.transform.position, 0.6f);
            }
            if (t > StatueBack && t < StatueFace && GorillaClock.time > kissPuff)
            {
                kissPuff = GorillaClock.time + 0.12f;
                GorillaSuperFx.Puff(queenFace + (winner != null ? winner.ToOpponent : Vector3.forward) * 0.15f, new Color(0.9f, 0.97f, 1f, 0.5f), 0.12f * S, 0.6f);
            }
            // 2. Frost races across the floor to them and climbs up them until they're an ice statue.
            if (step == 10 && t > StatueFace)
            {
                step = 2;
                if (winner != null)
                {
                    Vector3 from = winner.transform.position, to = spot;
                    for (int i = 0; i < 6; i++) GorillaSuperFx.Patch(Vector3.Lerp(from, to, i / 5f), new Color(0.82f, 0.95f, 1f, 0.6f), 0.7f * S, StatueEnd - t + 0.5f);
                }
                GorillaIce.Spikes(spot, 0.75f * S, StatueBurst - t + 0.1f);
                Frost(block != null ? block.position : spot, 40);
                winner?.Announce("FROZEN SOLID!");
            }
            // A snowstorm swirls round them while the frost climbs.
            // A soft snow swirls round them while the frost climbs (the full snowstorm's white streaks cluttered the shot).
            if (step >= 2 && t < StatueOrbit + 0.3f && !burst && GorillaClock.frame % 3 == 0)
            {
                float a = Random.Range(0f, Mathf.PI * 2f);
                Vector3 p = spot + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 1.1f * S * Random.Range(0.6f, 1f) + Vector3.up * Random.Range(0.2f, 2f) * S;
                GorillaSuperFx.Streak(p, p + Vector3.Cross(Vector3.up, p - spot).normalized * 0.4f * S, new Color(0.9f, 0.96f, 1f, 0.3f), 0.012f * S, 0.25f);
                if (Random.value < 0.5f) GorillaIce.Mist(spot + Vector3.up * Random.Range(0.3f, 1.6f) * S, 0.6f * S, 1);
            }
            if (!burst) IceOver(Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - StatueFace) / (StatueIced - StatueFace))));
            if (lamp != null) lamp.intensity = burst ? Mathf.Max(0f, 1.6f - (t - StatueBurst) * 2f) : 0.9f * Mathf.Clamp01((t - StatueFace) / 0.4f) + (cracked ? 0.6f : 0f);
            // 4. From where she stands, far off, she reaches out and closes her hand.
            if (winner != null && t > StatueOrbit && !burst)
            {
                winner.transform.position = queenFrom;
                if (winner.body != null) { Vector3 d = spot - winner.transform.position; d.y = 0f; if (d.sqrMagnitude > 1e-4f) winner.body.rotation = Quaternion.LookRotation(d); }
                if (step == 2) { step = 4; winner.FinisherMove(0.7f, "Cross", "Jab"); }
            }
            if (!cracked && t > StatueTap)
            {
                cracked = true;
                // As her hand closes, cracks of light run through the statue.
                for (int i = 0; i < 6; i++) GorillaSuperFx.Flash(OnStatue(), Color.white, Random.Range(0.18f, 0.32f) * S, 0.35f);
                GorillaIce.Shatter(OnStatue(), 0.6f * S, 5);
                winner?.Announce("CRACK...");
            }
            // 5. The statue bursts into shards; they fly out past the camera.
            if (!burst && t > StatueBurst)
            {
                burst = true;
                Vector3 mid = block != null ? block.position : spot + Vector3.up * victim.height * 0.5f;
                Hide();
                if (block != null) block.gameObject.SetActive(false);
                for (int i = 0; i < 3; i++) GorillaIce.Shatter(OnStatue(), 0.8f * S, 6);
                GorillaSuperFx.Flash(mid, new Color(0.6f, 0.85f, 1f), 0.8f * S, 0.25f);
                Vector3 toCam = Camera.main != null ? Camera.main.transform.position - mid : Vector3.back;
                toCam = toCam.normalized;
                for (int i = 0; i < 30; i++)
                {
                    var shard = Shape(PrimitiveType.Cube, "Ice shard", i % 3 == 0 ? new Color(0.95f, 0.99f, 1f, 0.9f) : new Color(0.72f, 0.94f, 1f, 0.9f));
                    shard.position = mid + new Vector3(Random.Range(-0.4f, 0.4f) * S, Random.Range(-0.5f, 0.5f) * victim.height, Random.Range(-0.4f, 0.4f) * S);
                    shard.rotation = Random.rotation;
                    shard.localScale = new Vector3(Random.Range(0.06f, 0.16f), Random.Range(0.12f, 0.34f), Random.Range(0.05f, 0.12f)) * S;
                    var fly = shard.gameObject.AddComponent<GorillaSuperRubble>();
                    Vector3 out_ = shard.position - mid; out_.y = 0f;
                    // A third of them come straight at the camera.
                    Vector3 dir = i % 3 == 0 ? (toCam + Random.insideUnitSphere * 0.25f).normalized : out_.normalized;
                    fly.vel = dir * Random.Range(2.5f, 5.5f) * S + Vector3.up * Random.Range(1.5f, 4.5f) * S;
                }
                Frost(mid, 45);
                var frostDisc = SoftDisc("Frost", new Color(0.75f, 0.93f, 1f, 0.7f));
                frostDisc.position = spot + Vector3.up * 0.015f;
                frostDisc.localScale = new Vector3(2.6f * S, 2.6f * S, 1f);
                winner?.Announce("SHATTERED!");
            }
            // She turns her back on what's left (seated on her throne, she just stays and watches).
            if (burst && winner != null && winner.body != null && shatSit == null)
            {
                Vector3 d = winner.transform.position - spot; d.y = 0f;
                if (d.sqrMagnitude > 1e-4f) winner.body.rotation = Quaternion.Slerp(winner.body.rotation, Quaternion.LookRotation(d), 1f - Mathf.Exp(-3f * Time.deltaTime));
                if (step == 4 && t > StatueBurst + 0.5f) { step = 5; winner.FinisherMove(0.8f, "Taunt", "Flex", "Idle"); }
            }
            // The shards fade out as they settle.
            if (burst && t > StatueBurst + 0.9f)
            {
                float a = Mathf.Clamp01(1f - (t - StatueBurst - 0.9f) / 0.7f) * 0.9f;
                foreach (var g in made)
                    if (g != null && g.name == "Ice shard") g.GetComponent<Renderer>().sharedMaterial.color = new Color(0.72f, 0.94f, 1f, a);
            }
        }

        /// The Shatter movie's camera: one shot per beat.

        /// Her crown is bright white: in the close-up the glow is turned down so it stays a crown, not a white blob.
        /// Called from the shot itself, so it changes on the same frame as the cut.
        private void CrownGlow(bool close)
        {
            var grade = Camera.main != null ? Camera.main.GetComponent<Bubba.Intro.IntroPost>() : null;
            if (grade == null) return;
            if (close && !crownDimmed) { crownDimmed = true; bloomWas = grade.bloomIntensity; threshWas = grade.bloomThreshold; exposureWas = grade.exposure; contrastWas = grade.contrast; grade.bloomIntensity = bloomWas * 0.3f; grade.bloomThreshold = 1.4f; grade.exposure = exposureWas * 0.45f; grade.contrast = 1f; } // her skin measured ~18% over its texture at 0.7 (v12; x0.45 was the best of 3 takes); flat contrast keeps her eye make-up soft
            else if (!close && crownDimmed) { crownDimmed = false; grade.bloomIntensity = bloomWas; grade.bloomThreshold = threshWas; grade.exposure = exposureWas; grade.contrast = contrastWas; }
        }

        /// The way a fighter's face points right now: the body's forward at the bind pose, carried round by the Head bone
        /// (the skinned mesh's bind pose says how the bone sat when the model faced forward). Falls back to the body.
        private static Vector3 FaceForward(GorillaFighter f, Transform head, Vector3 fallback)
        {
            if (head == null || f.body == null) return fallback;
            foreach (var smr in f.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var bones = smr.bones; var mesh = smr.sharedMesh;
                if (bones == null || mesh == null) continue;
                int i = System.Array.IndexOf(bones, head);
                if (i < 0 || i >= mesh.bindposes.Length) continue;
                Vector3 meshFwd = smr.transform.InverseTransformDirection(f.body.forward);
                Vector3 local = mesh.bindposes[i].MultiplyVector(meshFwd);
                Vector3 dir = head.TransformDirection(local);
                return dir.sqrMagnitude > 1e-6f ? dir.normalized : fallback;
            }
            return fallback;
        }

        private bool closeLast;
        private Vector3 closeFront; // the close-up's direction, set on its first frame
        private Vector3 fillAt;     // where the close-up's face light stands (zero until the close-up starts)
        private int shotSide; // +1 or -1, set on the first frame of the shots (each finisher is a new GorillaFinisher)
        private void ShatterShot(float t)
        {
            // The camera takes up a new shot one frame after it's chosen here (films v4 and v5 measured the glow
            // changing one frame before the cut at both ends), so the glow follows last frame's choice.
            bool closeNow = winner != null && victim != null && t > StatueBack && t < StatueFace && t <= StatueEnd - 0.12f;
            CrownGlow(closeLast);
            closeLast = closeNow;
            ShotFov = 0f;
            if (winner == null || victim == null || t > StatueEnd - 0.12f) { HasShot = false; return; }
            Vector3 statue = block != null ? block.position : spot + Vector3.up * victim.height * 0.5f;
            Vector3 away = spot - queenFrom; away.y = 0f;
            away = away.sqrMagnitude > 1e-4f ? away.normalized : Vector3.right;
            Vector3 side = Vector3.Cross(Vector3.up, away);
            // Keep the camera on the side the fight was filmed from: decided once, on the first shot. (Asked again every
            // frame, the face shot on the far side flipped it back and forth, so the close-up jumped between two angles.)
            if (shotSide == 0) shotSide = Camera.main != null && Vector3.Dot(side, Camera.main.transform.position - spot) < 0f ? -1 : 1;
            side *= shotSide;
            if (t < StatueBack)
            {
                // Wide, from the side and a little low, drifting slowly: her gliding away, them frozen mid-fall.
                float k = t / StatueBack;
                Vector3 mid = Vector3.Lerp(spot, winner.transform.position, 0.5f);
                float wide = Vector3.Distance(spot, queenFrom) * 0.85f + 2.2f * S;
                ShotPos = mid + side * wide + away * Mathf.Lerp(-0.8f, 0.4f, k) * S + Vector3.up * 0.9f * S;
                ShotLook = mid + Vector3.up * 0.8f * S;
            }
            else if (t < StatueFace)
            {
                // Close on her face, pushing in slowly.
                float k = (t - StatueBack) / (StatueFace - StatueBack);
                // In front of her face, the way she's really looking (not just toward them), never inside her head.
                var head = winner.Bone("Head");
                Vector3 face = (head != null ? head.position : queenFace) + Vector3.up * 0.08f * winner.scale;
                // Where her face points (her head turns while she casts): from the Head bone's rest pose, not her body.
                // Decided on the shot's first frame, so the camera holds still while her head moves.
                if (closeFront == Vector3.zero)
                {
                    closeFront = FaceForward(winner, head, winner.body != null ? winner.body.forward : away); closeFront.y = Mathf.Clamp(closeFront.y, -0.15f, 0.5f); // straight into her face: she tips her head back while casting, so a level camera looked up under her chin
                    closeFront = closeFront.sqrMagnitude > 1e-4f ? closeFront.normalized : away;
                }
                Vector3 front = closeFront;
                Vector3 across = Vector3.Cross(Vector3.up, front);
                if (Vector3.Dot(across, side) > 0f) across = -across; // (the far side: her casting arm came across the lens on the near side)
                fillAt = face + (front * 0.8f - across * 0.7f).normalized * 0.9f * Mathf.Max(1f, winner.scale); // the face light: on her shadow side, opposite the lens's offset
                // A portrait: almost straight on, level with her eyes, on a long lens from further back (up close on the
                // normal lens her face came out narrow and stretched, not like her model).
                ShotFov = 22f;
                ShotPos = face + (front + across * 0.22f).normalized * Mathf.Lerp(2.3f, 1.9f, k) * Mathf.Max(1f, winner.scale);
                ShotLook = face;
            }
            else if (t < StatueIced)
            {
                // Low and wide from the floor: the frost racing across to them.
                float k = (t - StatueFace) / (StatueIced - StatueFace);
                Vector3 mid = Vector3.Lerp(queenFrom, spot, 0.6f);
                ShotPos = mid + side * Mathf.Lerp(4.2f, 3.4f, k) * S + Vector3.up * 0.3f;
                ShotLook = Vector3.Lerp(mid, spot, k) + Vector3.up * Mathf.Lerp(0.3f, victim.height * 0.45f, k);
            }
            else if (t < StatueOrbit)
            {
                // Slowly round the statue.
                float k = Mathf.SmoothStep(0f, 1f, (t - StatueIced) / (StatueOrbit - StatueIced));
                Vector3 r = Quaternion.AngleAxis(Mathf.Lerp(-30f, 90f, k), Vector3.up) * side;
                ShotPos = statue + r * 2.6f * S + Vector3.up * 0.35f * victim.height;
                ShotLook = statue;
            }
            else if (t < StatueBurst)
            {
                // Behind her, over her shoulder: her reaching hand, the statue far off.
                Vector3 me = winner.transform.position;
                float k = Mathf.SmoothStep(0f, 1f, (t - StatueOrbit) / (StatueBurst - StatueOrbit));
                if (shatThrone)
                {
                    // Seated, the throne's crystal back is right behind her and filled the lens: from beside the throne
                    // instead, past its arm, with her reaching hand and the statue beyond.
                    ShotPos = me + side * Mathf.Lerp(1.9f, 1.6f, k) * winner.scale + away * 0.35f * winner.scale + Vector3.up * winner.height * 0.75f;
                    ShotLook = Vector3.Lerp(me, statue, 0.6f) + Vector3.up * winner.height * 0.2f;
                }
                else
                {
                    ShotPos = me - away * Mathf.Lerp(1.6f, 1.2f, k) * winner.scale + side * 0.6f * winner.scale + Vector3.up * winner.height * 0.95f;
                    ShotLook = Vector3.Lerp(me, statue, 0.75f) + Vector3.up * winner.height * 0.2f;
                }
            }
            else
            {
                // Face on to the burst: the shards come at the camera.
                ShotPos = statue + side * 2.4f * S - away * 0.6f * S + Vector3.up * 0.2f * victim.height;
                ShotLook = Vector3.Lerp(statue, winner.transform.position + Vector3.up * winner.height * 0.6f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - StatueBurst - 0.2f) / 0.5f)));
            }
            HasShot = true;
        }

        private void Hide()
        {
            if (hidden) return;
            hidden = true;
            foreach (var r in victim.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || made.Contains(r.gameObject) || r is ParticleSystemRenderer) continue;
                r.enabled = false;
                turnedOff.Add(r);
            }
        }

        /// Everything back the way it was.
        public void Restore()
        {
            ShotFov = 0f;
            if (crownDimmed)
            {
                crownDimmed = false;
                var grade = Camera.main != null ? Camera.main.GetComponent<Bubba.Intro.IntroPost>() : null;
                if (grade != null) { grade.bloomIntensity = bloomWas; grade.bloomThreshold = threshWas; grade.exposure = exposureWas; grade.contrast = contrastWas; }
            }
            Unsink();
            ReleaseShatterThrone();
            ReleaseTrebSword();
            ReleaseWorldLap();
            ReleaseStreetToss();
            ReleaseMuseum();
            ReleaseTower();
            ReleaseVolcano();
            ReleaseSeaWitch();
            ReleaseJunkyard();
            ReleaseTimeStop();
            if (victim != null) victim.HoldPose(false);
            Thaw();
            ReleaseShow();
            foreach (var r in turnedOff) if (r != null) r.enabled = true;
            turnedOff.Clear();
            hidden = false;
            foreach (var g in made) if (g != null) Destroy(g);
            made.Clear();
        }

        private void OnDestroy()
        {
            Restore();
            foreach (var m in mats) if (m != null) Destroy(m);
        }
    }

    /// Runs before everything else each frame to take back the finisher's sink, so the fighter's own
    /// code (and a reset for a rematch) always sees the body where it really is.
    [DefaultExecutionOrder(-1000)]
    public class GorillaFinisherUndo : MonoBehaviour
    {
        [System.NonSerialized] public GorillaFinisher finisher;
        private void Update() { if (GorillaClock.Frozen) return; if (finisher != null) finisher.Unsink(); }
    }
}
