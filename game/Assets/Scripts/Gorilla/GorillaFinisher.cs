using System.Collections.Generic;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// The knockout finishers. Played on the fighter who was just knocked out, when the fight is over.
    ///   Underworld (Fire King): they burst into flames, a glowing lava pit opens under them and they
    ///                           sink down into it, then it closes.
    ///   Shatter (Ice Queen):    they freeze solid in a block of ice where they stand, it cracks,
    ///                           and the whole thing bursts into ice shards.
    /// Nothing gory: only fire, lava, ice and light. Everything comes back as it was when they're
    /// no longer knocked out (a rematch, the next round).
    [DefaultExecutionOrder(200)] // after GorillaBody has put the body on the floor
    public class GorillaFinisher : MonoBehaviour
    {
        public enum Kind { Underworld, Shatter }

        /// How long the finisher runs (game seconds). The arena waits this long before the K.O. banner.
        public static float Length(Kind k) => k == Kind.Underworld ? 2.6f : 2.2f;

        private static readonly Color Lava = new Color(1f, 0.4f, 0.05f);
        private static readonly Color Ice = new Color(0.6f, 0.9f, 1f);

        private GorillaFighter victim, winner;
        private Kind kind;
        private float start, sink;
        private Vector3 spot;
        private bool hidden, cracked, burst;
        private readonly List<Renderer> turnedOff = new List<Renderer>();
        private readonly List<GameObject> made = new List<GameObject>();
        private readonly List<Material> mats = new List<Material>();
        private Transform pit, pitGlow, block;
        private ParticleSystem flames;
        private Light lamp;

        public bool Done => Time.time > start + Length(kind);
        public float StartedAt => start;

        /// The finisher the winner does, or null for an ordinary knockout.
        public static Kind? For(GorillaFighter winner)
        {
            if (winner == null) return null;
            if (winner.fighterId == "fireking") return Kind.Underworld;
            if (winner.fighterId == "icequeen") return Kind.Shatter;
            return null;
        }

        public static GorillaFinisher Play(GorillaFighter victim, GorillaFighter winner, Kind kind)
        {
            var old = victim.GetComponent<GorillaFinisher>();
            if (old != null) { old.Restore(); Destroy(old); }
            var f = victim.gameObject.AddComponent<GorillaFinisher>();
            f.victim = victim; f.winner = winner; f.kind = kind; f.start = Time.time;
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

        private void Begin()
        {
            spot = victim.transform.position;
            if (victim.body != null) { Vector3 b = victim.body.position; spot.x = b.x; spot.z = b.z; }
            spot.y = 0f;
            if (kind == Kind.Underworld)
            {
                // On fire from head to toe.
                flames = GorillaStage.Flames(victim.transform, Vector3.up * 0.5f * victim.height, new Vector3(0.7f, victim.height * 0.7f, 0.7f) * 1f, 160f, 0.8f * S);
                made.Add(flames.gameObject);
                GorillaSuperFx.Flash(spot + Vector3.up * victim.height * 0.5f, Lava, 1.4f * S, 0.4f);
                winner?.Announce("TO THE UNDERWORLD!");
            }
            else
            {
                // Frozen solid where they stand, mid-fall.
                victim.HoldPose(true);
                block = Shape(PrimitiveType.Cube, "Finisher ice", new Color(0.62f, 0.9f, 1f, 0f));
                block.position = spot + Vector3.up * victim.height * 0.5f;
                block.rotation = Quaternion.LookRotation(victim.Forward);
                block.localScale = new Vector3(victim.Radius * 2.8f, victim.height * 1.12f, victim.Radius * 2.8f);
                GorillaSuperFx.Ring(spot + Vector3.up * 0.03f, Ice, 0.7f * S, 0.5f);
                GorillaSuperFx.Flash(block.position, Ice, 1.2f * S, 0.35f);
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
            if (victim == null) { Destroy(this); return; }
            if (!victim.IsKO) { Restore(); Destroy(this); return; }
            float t = Time.time - start;
            if (kind == Kind.Underworld) Underworld(t); else Shatter(t);
        }

        private void LateUpdate()
        {
            if (victim == null || !victim.IsKO || kind != Kind.Underworld) return;
            float t = Time.time - start;
            // Down into the pit: slowly at first, then gone.
            float k = Mathf.Clamp01((t - 0.75f) / 1.1f);
            sink = k * k * (victim.height + 0.6f * S) * 1.2f;
            if (sink > 0f && victim.body != null) victim.body.position -= Vector3.up * sink;
        }

        /// Puts the body back up where the fighter left it, before anything else runs this frame
        /// (GorillaFinisherUndo calls this first thing). LateUpdate sinks it again once the frame is posed.
        public void Unsink()
        {
            if (sink != 0f && victim != null && victim.body != null) victim.body.position += Vector3.up * sink;
            sink = 0f;
        }

        private void Underworld(float t)
        {
            float r = Mathf.Max(victim.height * 0.75f, 1.1f * S);
            // The pit opens (0.25 to 0.7 s), stays while they sink, closes at the end (2.1 to 2.5 s).
            float open = Mathf.Clamp01((t - 0.25f) / 0.45f) * (1f - Mathf.Clamp01((t - 2.1f) / 0.4f));
            if (t >= 0.25f && pit == null)
            {
                pitGlow = Shape(PrimitiveType.Cylinder, "Lava pit glow", new Color(1f, 0.45f, 0.05f, 0.85f));
                pit = Shape(PrimitiveType.Cylinder, "Lava pit", new Color(0.12f, 0.01f, 0f, 1f));
                GorillaSuperFx.Ring(spot + Vector3.up * 0.03f, Lava, 0.9f * S, 0.5f);
                winner?.Announce("BURN!");
            }
            if (pit != null)
            {
                float e = 1f - (1f - open) * (1f - open);
                pitGlow.position = spot + Vector3.up * 0.012f;
                pitGlow.localScale = new Vector3(r * 2.3f * e, 0.004f, r * 2.3f * e);
                pit.position = spot + Vector3.up * 0.018f;
                pit.localScale = new Vector3(r * 1.9f * e, 0.004f, r * 1.9f * e);
                pit.Rotate(0f, 90f * Time.deltaTime, 0f);
                // The rim glows brighter and dimmer like boiling lava.
                pitGlow.GetComponent<Renderer>().sharedMaterial.color = new Color(1f, 0.38f + 0.15f * Mathf.Sin(t * 14f), 0.05f, 0.85f * Mathf.Max(open, 0.01f));
            }
            if (lamp != null) lamp.intensity = 3.5f * Mathf.Max(open, t < 0.25f ? t * 4f : 0f);
            // Bursts of fire spit up from the pit now and then.
            if (open > 0.5f && Mathf.Repeat(t, 0.3f) < Time.deltaTime)
            {
                Vector3 at = spot + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * Random.Range(0.2f, 0.9f) * r;
                GorillaSuperFx.Flash(at + Vector3.up * 0.2f, Lava, 0.5f * S, 0.25f);
            }
            if (!hidden && t > 1.9f)
            {
                // All the way under: put them out of sight so nothing pokes through the floor.
                Hide();
                if (flames != null) flames.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                GorillaSuperFx.Flash(spot + Vector3.up * 0.2f, Lava, 1.2f * S, 0.35f);
            }
        }

        private void Shatter(float t)
        {
            // The ice grows over them (0 to 0.3 s) and gets cloudier.
            if (block != null)
            {
                float a = Mathf.Clamp01(t / 0.3f) * 0.42f;
                block.GetComponent<Renderer>().sharedMaterial.color = new Color(0.62f, 0.9f, 1f, a);
            }
            if (lamp != null) lamp.intensity = burst ? Mathf.Max(0f, 3f - (t - 1.15f) * 4f) : 1.5f * Mathf.Clamp01(t / 0.3f);
            if (!cracked && t > 0.8f)
            {
                cracked = true;
                // Cracks run across the ice.
                for (int i = 0; i < 7; i++)
                {
                    var c = Shape(PrimitiveType.Cube, "Crack", new Color(1f, 1f, 1f, 0.9f));
                    c.SetParent(block, false);
                    c.localPosition = new Vector3(Random.Range(-0.3f, 0.3f), Random.Range(-0.35f, 0.35f), -0.51f * (i % 2 == 0 ? 1f : -1f));
                    c.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 180f));
                    c.localScale = new Vector3(Random.Range(0.3f, 0.7f), 0.012f, 0.01f);
                }
                GorillaSuperFx.Flash(block.position, Color.white, 0.6f * S, 0.15f);
                winner?.Announce("CRACK...");
            }
            if (!burst && t > 1.15f)
            {
                burst = true;
                Vector3 mid = block != null ? block.position : spot + Vector3.up * victim.height * 0.5f;
                Hide();
                if (block != null) block.gameObject.SetActive(false);
                // The whole thing bursts into ice shards and a puff of frost.
                for (int i = 0; i < 26; i++)
                {
                    var shard = Shape(PrimitiveType.Cube, "Ice shard", new Color(0.72f, 0.94f, 1f, 0.9f));
                    shard.position = mid + new Vector3(Random.Range(-0.4f, 0.4f) * S, Random.Range(-0.5f, 0.5f) * victim.height, Random.Range(-0.4f, 0.4f) * S);
                    shard.rotation = Random.rotation;
                    shard.localScale = new Vector3(Random.Range(0.06f, 0.16f), Random.Range(0.12f, 0.34f), Random.Range(0.05f, 0.12f)) * S;
                    var fly = shard.gameObject.AddComponent<GorillaSuperRubble>();
                    Vector3 out_ = shard.position - mid; out_.y = 0f;
                    fly.vel = out_.normalized * Random.Range(2f, 5f) * S + Vector3.up * Random.Range(2f, 5.5f) * S;
                }
                GorillaSuperFx.Flash(mid, Ice, 2f * S, 0.45f);
                GorillaSuperFx.Flash(mid, Color.white, 1f * S, 0.2f);
                GorillaSuperFx.Ring(spot + Vector3.up * 0.03f, Ice, 1.1f * S, 0.6f);
                GorillaSlash.Puff(spot, victim.height);
                winner?.Announce("SHATTERED!");
            }
            // The shards fade out as they settle.
            if (burst && t > 1.6f)
            {
                float a = Mathf.Clamp01(1f - (t - 1.6f) / 0.6f) * 0.9f;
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
        private void Update() { if (finisher != null) finisher.Unsink(); }
    }
}
