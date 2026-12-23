using System.Collections.Generic;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// The knockout finishers. Played on the fighter who was just knocked out, when the fight is over.
    ///   Underworld (Fire King): they burst into flames, a glowing lava pit opens under them and they
    ///                           sink down into it, then it closes.
    ///   Shatter (Ice Queen):    frost creeps over them until they're an ice statue of themselves (their own
    ///                           body turns to ice, needles of ice burst up round their feet), she sends a
    ///                           frosty kiss their way, cracks of light run through them and the statue
    ///                           bursts into ice shards.
    /// Nothing gory: only fire, lava, ice and light. Everything comes back as it was when they're
    /// no longer knocked out (a rematch, the next round).
    [DefaultExecutionOrder(200)] // after GorillaBody has put the body on the floor
    public partial class GorillaFinisher : MonoBehaviour
    {
        public enum Kind { Underworld, Shatter, HammerHome, Cyclone, TailLaunch, ShadowCut, ChromeTide, SteelCrush, BigDaddy, F5, MindTide, TommyGun, GiantZinc, RoyalDecree, MeteorDrop, DragonForm, HydraulicSlam, CriticalMass }

        /// How long the finisher runs (game seconds). The arena waits this long before the K.O. banner.
        public static float Length(Kind k) => k == Kind.Underworld ? 3f : k == Kind.Shatter ? 2.8f : MoreLength(k);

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
            if (winner.fighterId == "fireking") return Kind.DragonForm;
            if (winner.fighterId == "icequeen") return Kind.Shatter;
            return MoreFor(winner.fighterId);
        }

        public static GorillaFinisher Play(GorillaFighter victim, GorillaFighter winner, Kind kind)
        {
            var old = victim.GetComponent<GorillaFinisher>();
            if (old != null) { old.Restore(); Destroy(old); }
            var f = victim.gameObject.AddComponent<GorillaFinisher>();
            f.victim = victim; f.winner = winner; f.kind = kind; f.start = GorillaClock.time;
            f.Begin();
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
                GorillaIce.Spikes(spot, 0.75f * S, StatueBurst + 0.1f);
                Frost(block.position, 40);
                winner?.Announce("FROZEN SOLID!");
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
            if (!victim.IsKO) { Restore(); Destroy(this); return; }
            float t = GorillaClock.time - start;
            if (kind == Kind.Underworld) Underworld(t); else if (kind == Kind.Shatter) Shatter(t); else RunMore(t);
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
            else if (kind != Kind.Shatter)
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

        private const float StatueKiss = 0.6f, StatueCrack = 1.35f, StatueBurst = 1.75f;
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
                Color c = Color.Lerp(iceBase[i], ice, k * 0.8f);
                c.a = iceBase[i].a;
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
                if (m.HasProperty("_Color")) m.SetColor("_Color", c);
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", new Color(0.25f, 0.45f, 0.6f) * k);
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

        private void Shatter(float t)
        {
            // Frost creeps over them (0 to 0.5 s): an ice statue of themselves.
            if (!burst) IceOver(Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.5f)));
            if (lamp != null) lamp.intensity = burst ? Mathf.Max(0f, 3f - (t - StatueBurst) * 4f) : 1.5f * Mathf.Clamp01(t / 0.3f) + (cracked ? 1f : 0f);
            if (step == 0 && t > StatueKiss)
            {
                step = 1;
                winner?.FinisherMove(1f, "Taunt", "Flex", "Victory");
                winner?.Announce("A KISS GOODBYE...");
            }
            // Her frosty kiss drifts across to them: a trail of cold mist from her to the statue.
            if (step == 1 && t > StatueKiss + 0.25f && t < StatueCrack && winner != null && GorillaClock.time > kissPuff)
            {
                kissPuff = GorillaClock.time + 0.04f;
                var head = winner.Bone("Head");
                Vector3 a = head != null ? head.position : winner.transform.position + Vector3.up * winner.height * 0.85f;
                Vector3 b = block != null ? block.position : spot + Vector3.up;
                float k = Mathf.Clamp01((t - StatueKiss - 0.25f) / (StatueCrack - StatueKiss - 0.3f));
                Vector3 p = Vector3.Lerp(a, b, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.3f;
                GorillaSuperFx.Puff(p, new Color(0.85f, 0.95f, 1f, 0.6f), 0.35f * S, 0.5f);
                GorillaSuperFx.Flash(p, new Color(0.7f, 0.9f, 1f), 0.15f * S, 0.2f);
            }
            if (!cracked && t > StatueCrack)
            {
                cracked = true;
                // Cracks of light run through the statue.
                for (int i = 0; i < 6; i++) GorillaSuperFx.Flash(OnStatue(), Color.white, Random.Range(0.18f, 0.32f) * S, 0.35f);
                GorillaIce.Shatter(OnStatue(), 0.6f * S, 5);
                Frost(block != null ? block.position : spot, 20);
                winner?.Announce("CRACK...");
            }
            if (!burst && t > StatueBurst)
            {
                burst = true;
                Vector3 mid = block != null ? block.position : spot + Vector3.up * victim.height * 0.5f;
                Hide();
                if (block != null) block.gameObject.SetActive(false);
                for (int i = 0; i < 4; i++) GorillaIce.Shatter(OnStatue(), 0.9f * S, 8);
                GorillaSuperFx.Flash(mid, new Color(0.75f, 0.92f, 1f), 1.6f * S, 0.35f);
                // The whole thing bursts into ice shards and a puff of frost.
                for (int i = 0; i < 26; i++)
                {
                    var shard = Shape(PrimitiveType.Cube, "Ice shard", i % 3 == 0 ? new Color(0.95f, 0.99f, 1f, 0.9f) : new Color(0.72f, 0.94f, 1f, 0.9f));
                    shard.position = mid + new Vector3(Random.Range(-0.4f, 0.4f) * S, Random.Range(-0.5f, 0.5f) * victim.height, Random.Range(-0.4f, 0.4f) * S);
                    shard.rotation = Random.rotation;
                    shard.localScale = new Vector3(Random.Range(0.06f, 0.16f), Random.Range(0.12f, 0.34f), Random.Range(0.05f, 0.12f)) * S;
                    var fly = shard.gameObject.AddComponent<GorillaSuperRubble>();
                    Vector3 out_ = shard.position - mid; out_.y = 0f;
                    fly.vel = out_.normalized * Random.Range(2f, 5f) * S + Vector3.up * Random.Range(2f, 5.5f) * S;
                }
                Frost(mid, 90);
                var frostDisc = SoftDisc("Frost", new Color(0.75f, 0.93f, 1f, 0.7f));
                frostDisc.position = spot + Vector3.up * 0.015f;
                frostDisc.localScale = new Vector3(2.6f * S, 2.6f * S, 1f);
                winner?.Announce("SHATTERED!");
            }
            // The shards fade out as they settle.
            if (burst && t > StatueBurst + 0.45f)
            {
                float a = Mathf.Clamp01(1f - (t - StatueBurst - 0.45f) / 0.6f) * 0.9f;
                foreach (var g in made)
                    if (g != null && g.name == "Ice shard") g.GetComponent<Renderer>().sharedMaterial.color = new Color(0.72f, 0.94f, 1f, a);
            }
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
            Unsink();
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
