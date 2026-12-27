using UnityEngine;

namespace Bubba.Gorilla
{
    /// Real-looking ice for the Ice Queen: lit, glossy crystal shards (six-sided and pointed, catching the
    /// light) and drifting frost mist, instead of see-through boxes and a straight laser line.
    public class GorillaIce : MonoBehaviour
    {
        private static Mesh crystal;

        /// A six-sided crystal, 1 tall: a short base under the floor, a long body and a sharp point.
        private static Mesh Crystal()
        {
            if (crystal != null) return crystal;
            const int sides = 6;
            var v = new System.Collections.Generic.List<Vector3>();
            var t = new System.Collections.Generic.List<int>();
            // Faceted: every triangle gets its own corners so each face catches the light on its own.
            Vector3 Ring(int i, float y, float r) { float a = i * Mathf.PI * 2f / sides; return new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r); }
            void Tri(Vector3 a, Vector3 b, Vector3 c) { int n = v.Count; v.Add(a); v.Add(b); v.Add(c); t.Add(n); t.Add(n + 1); t.Add(n + 2); }
            Vector3 tip = new Vector3(0f, 1f, 0f), bottom = new Vector3(0f, -0.1f, 0f);
            for (int i = 0; i < sides; i++)
            {
                Vector3 lo0 = Ring(i, 0f, 0.5f), lo1 = Ring(i + 1, 0f, 0.5f), hi0 = Ring(i, 0.72f, 0.42f), hi1 = Ring(i + 1, 0.72f, 0.42f);
                Tri(lo0, hi0, hi1); Tri(lo0, hi1, lo1); // body
                Tri(hi0, tip, hi1);                     // point
                Tri(lo1, bottom, lo0);                  // base
            }
            crystal = new Mesh { name = "Ice crystal" };
            crystal.SetVertices(v);
            crystal.SetTriangles(t, 0);
            crystal.RecalculateNormals();
            crystal.RecalculateBounds();
            return crystal;
        }

        // Real ice isn't one flat colour: thick crystals look deep cyan, thin ones nearly white.
        // Each shard picks one of these, so a cluster has depth. (Kept opaque: a see-through
        // Standard material can lose its shader variant in the web build.)
        private static Material[] ices;
        internal static Material Ice()
        {
            if (ices == null)
            {
                var shader = Shader.Find("Standard");
                var tints = new[] { new Color(0.55f, 0.78f, 0.95f), new Color(0.74f, 0.9f, 1f), new Color(0.92f, 0.97f, 1f) };
                var glows = new[] { new Color(0.05f, 0.22f, 0.4f), new Color(0.12f, 0.3f, 0.45f), new Color(0.3f, 0.42f, 0.5f) };
                ices = new Material[tints.Length];
                for (int i = 0; i < tints.Length; i++)
                {
                    var m = new Material(shader != null ? shader : Shader.Find("Sprites/Default")) { name = "Ice " + i, color = tints[i] };
                    if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.97f);
                    if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.05f);
                    if (m.HasProperty("_EmissionColor"))
                    {
                        m.EnableKeyword("_EMISSION");
                        m.SetColor("_EmissionColor", glows[i]); // a cold glow from inside
                    }
                    ices[i] = m;
                }
            }
            return ices[Random.Range(0, ices.Length)];
        }

        internal static Transform Shard(Transform parent, Vector3 at, Quaternion rot, Vector3 scale)
        {
            var g = new GameObject("Ice shard");
            g.transform.SetParent(parent, false);
            g.transform.position = at;
            g.transform.rotation = rot;
            g.transform.localScale = scale;
            g.AddComponent<MeshFilter>().sharedMesh = Crystal();
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = Ice();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            return g.transform;
        }

        // ----- a cluster of spikes bursting out of the floor -----

        private Transform root;
        private float born, life, grow = 0.09f;
        private Vector3 full;

        /// Four or five crystals burst up out of the floor, leaning out, with frost mist rolling off them.
        public static void Spikes(Vector3 at, float size, float seconds = 0.9f)
        {
            at.y = 0f;
            var go = new GameObject("Ice spikes");
            go.transform.position = at;
            var fx = go.AddComponent<GorillaIce>();
            fx.root = go.transform; fx.born = GorillaClock.time; fx.life = seconds; fx.full = Vector3.one;
            // Many thin needles read as ice; a few fat ones read as plastic blocks.
            int n = Random.Range(8, 11);
            for (int i = 0; i < n; i++)
            {
                float h = (i == 0 ? 1.6f : Random.Range(0.5f, 1.35f)) * size;
                float w = (i == 0 ? 0.2f : Random.Range(0.07f, 0.15f)) * size;
                Vector3 off = i == 0 ? Vector3.zero : Quaternion.Euler(0f, i * 360f / (n - 1) + Random.Range(-25f, 25f), 0f) * Vector3.forward * Random.Range(0.15f, 0.35f) * size;
                Quaternion lean = Quaternion.LookRotation(off.sqrMagnitude > 1e-4f ? off : Vector3.forward) * Quaternion.Euler(90f - Random.Range(55f, 75f) * (i == 0 ? 0.15f : 1f), 0f, 0f);
                lean = Quaternion.FromToRotation(Vector3.up, lean * Vector3.forward); // point up and outwards
                Shard(go.transform, at + off, lean * Quaternion.Euler(0f, Random.Range(0f, 60f), 0f), new Vector3(w, h, w));
            }
            go.transform.localScale = new Vector3(1f, 0.01f, 1f);
            // Light caught on the tips: a cold white sparkle as they burst up.
            GorillaSuperFx.Flash(at + Vector3.up * 1.1f * size, new Color(0.8f, 0.92f, 1f), 0.5f * size, 0.25f);
            Mist(at + Vector3.up * 0.3f * size, size, 5);
        }

        // ----- frozen solid: a crust of crystals round the body -----

        private bool encase;
        private Transform follow;

        /// Freezes a fighter in a crust of glossy crystals growing round the legs and body (not a see-through box).
        /// It follows them and shatters into chips when it melts.
        public static GameObject Encase(Transform body, float height, float radius, float seconds)
        {
            var go = new GameObject("Ice block");
            go.transform.position = body.position; // follows them (not parented: a fighter can be scaled)
            var fx = go.AddComponent<GorillaIce>();
            fx.root = go.transform; fx.born = GorillaClock.time; fx.life = seconds; fx.encase = true; fx.follow = body; fx.full = new Vector3(radius, height, radius);
            const int n = 24; // many thin needles, like the Spikes, not a few fat blocks
            for (int i = 0; i < n; i++)
            {
                // Thick and tall round the feet and legs, thinning out up the chest.
                float k = i / (float)(n - 1);
                float y = Mathf.Lerp(0f, height * 0.62f, k * k);
                Vector3 side = Quaternion.Euler(0f, i * 137.5f + Random.Range(-15f, 15f), 0f) * Vector3.forward;
                Vector3 at = body.position + Vector3.up * y + side * radius * Mathf.Lerp(0.95f, 0.7f, k);
                float h = Mathf.Lerp(0.8f, 0.4f, k) * height * Random.Range(0.7f, 1.15f);
                float w = Mathf.Lerp(0.2f, 0.11f, k) * radius * 2f;
                // Pointing up and a little outwards, so the body still shows between them.
                var dir = (Vector3.up + side * Random.Range(0.25f, 0.6f)).normalized;
                Shard(go.transform, at, Quaternion.FromToRotation(Vector3.up, dir) * Quaternion.Euler(0f, Random.Range(0f, 60f), 0f), new Vector3(w, h, w));
            }
            go.transform.localScale = new Vector3(1f, 0.01f, 1f);
            Mist(body.position + Vector3.up * height * 0.3f, height * 0.6f, 4);
            return go;
        }

        /// Frost mist: a few soft white puffs that drift up and fade.
        public static void Mist(Vector3 at, float size, int puffs)
        {
            for (int i = 0; i < puffs; i++)
                GorillaSuperFx.Puff(at + Random.insideUnitSphere * 0.35f * size, new Color(0.9f, 0.96f, 1f, 0.45f), size * Random.Range(0.6f, 1.1f), Random.Range(0.6f, 1f));
        }

        // ----- a shard of ice shot from her hand -----

        private Vector3 from, to, vel, spinAxis;
        private bool chip;
        private Vector3 chipScale;
        private float flight;
        private bool flying, shattered;

        /// A spear of ice flies from her hand to the target and shatters on it.
        public static void Bolt(Vector3 a, Vector3 b, float size)
        {
            var go = new GameObject("Frost bolt");
            var fx = go.AddComponent<GorillaIce>();
            fx.from = a; fx.to = b; fx.flying = true; fx.born = GorillaClock.time;
            fx.flight = Mathf.Clamp(Vector3.Distance(a, b) / 24f, 0.05f, 0.3f);
            Vector3 d = (b - a).normalized;
            go.transform.position = a;
            go.transform.rotation = Quaternion.FromToRotation(Vector3.up, d);
            fx.root = go.transform;
            Shard(go.transform, a, go.transform.rotation, new Vector3(0.12f, 0.75f, 0.12f) * size);
            var trail = go.AddComponent<TrailRenderer>();
            trail.time = 0.15f;
            trail.widthMultiplier = 0.12f * size;
            trail.material = new Material(Shader.Find("Sprites/Default"));
            trail.startColor = new Color(0.85f, 0.95f, 1f, 0.6f);
            trail.endColor = new Color(0.6f, 0.85f, 1f, 0f);
            fx.full = Vector3.one * size;
            Mist(a, 0.6f * size, 2);
        }

        /// Breaks into tumbling chips of ice with a puff of frost.
        public static void Shatter(Vector3 at, float size, int chips = 10)
        {
            var go = new GameObject("Ice chips");
            go.transform.position = at;
            for (int i = 0; i < chips; i++)
            {
                float s = Random.Range(0.05f, 0.12f) * size;
                var chip = Shard(null, at + Random.insideUnitSphere * 0.15f * size, Random.rotation, new Vector3(s, s * 2.2f, s));
                var fly = chip.gameObject.AddComponent<GorillaIce>();
                fly.root = chip; fly.born = GorillaClock.time; fly.chip = true; fly.chipScale = chip.localScale;
                fly.vel = Random.onUnitSphere * Random.Range(2f, 4.5f) + Vector3.up * 2f;
                fly.spinAxis = Random.onUnitSphere;
                Destroy(chip.gameObject, 0.9f);
            }
            Destroy(go, 1f);
            Mist(at, size, 4);
        }

        private void Update()
        {
            if (GorillaClock.Frozen) return; // online, waiting for the other player: nothing moves
            float t = GorillaClock.time - born;
            if (chip)
            {
                // A chip of ice: falls, bounces once or twice on the floor, tumbling.
                vel.y -= 14f * Time.deltaTime;
                var p = root.position + vel * Time.deltaTime;
                if (p.y < 0.03f) { p.y = 0.03f; vel *= 0.35f; vel.y = Mathf.Abs(vel.y); }
                root.position = p;
                root.Rotate(spinAxis, 720f * Time.deltaTime, Space.World);
                root.localScale = chipScale * Mathf.Clamp01((0.85f - t) / 0.35f); // shrink away instead of all vanishing on one frame
                return;
            }
            if (encase)
            {
                if (follow != null) root.position = follow.position;
                // Grows up the body fast, holds, then shatters.
                float g = Mathf.Clamp01(t / 0.18f);
                root.localScale = new Vector3(1f, Mathf.Max(0.01f, 1f - (1f - g) * (1f - g)), 1f);
                if (t >= life)
                {
                    Shatter(root.position + Vector3.up * full.y * 0.35f, full.y * 0.7f, 14);
                    Destroy(gameObject);
                }
                return;
            }
            if (flying)
            {
                float k = Mathf.Clamp01(t / flight);
                root.position = Vector3.Lerp(from, to, k);
                if (k >= 1f && !shattered)
                {
                    shattered = true;
                    Shatter(to, full.x);
                    foreach (var r in GetComponentsInChildren<MeshRenderer>()) r.enabled = false;
                    Destroy(gameObject, 0.2f);
                }
                return;
            }
            // Spikes: burst up fast, stand, then sink back into the floor.
            float up = Mathf.Clamp01(t / grow);
            float down = Mathf.Clamp01((t - (life - 0.22f)) / 0.22f);
            float y = (1f - (1f - up) * (1f - up)) * (1f - down * down);
            root.localScale = new Vector3(1f, Mathf.Max(0.01f, y), 1f);
            if (t >= life) Destroy(gameObject);
        }
    }
}
