using System.Collections;
using System.Linq;
using Bubba.Gorilla;
using UnityEngine;

namespace Bubba.Intro
{
    /// The two newest fighters' close-ups, after Ice Queen's and before the boss:
    ///   Metal Zinc, in the robot factory: a stare-down with Speed Zinc, his twin, seen over Speed Zinc's shoulder;
    ///   then the camera slides past Speed Zinc as Metal Zinc's saw-blade hands spin up, throwing sparks.
    ///   Sir Aurelius, at the castle tournament: his war horse gallops in behind him and rears up as he draws his sword.
    ///   (The horse is the game's static model: the gallop is the legs swinging and the body bobbing, as in Royal Joust.)
    public partial class IntroCinematic
    {
        private static readonly Color SparkColor = new Color(1f, 0.62f, 0.2f);
        private static readonly Color GoldGlow = new Color(1f, 0.82f, 0.4f);

        private static readonly string[] ClipNames =
        {
            "FightIdle", "BoxIdle", "Idle", "Taunt", "Flex", "Victory", "PowerUp", "SwordPowerUp", "SwordGuard", "SwordHeavy", "SwordChop",
            "SwordSlash", "SwordOutward", "Uppercut", "Jab", "Cross", "PowerPunch", "Throw", "Kick", "Walk", "Run",
        };

        private static void LogClips(GorillaFighter f) =>
            Debug.Log("INTRO clips " + f.displayName + ": " + string.Join(", ", ClipNames.Where(n => f.anim.Has(n)).Select(n => n + "=" + f.anim.Length(n).ToString("0.00"))));

        private static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            for (int i = 0; i < t.childCount; i++) { var c = FindDeep(t.GetChild(i), name); if (c != null) return c; }
            return null;
        }

        // ----- Ice Queen's freeze

        /// The game freezes a fighter in a see-through box ("Ice block"), which Preston found horrible. Here the box is
        /// hidden: frost creeps up his body instead (his materials turn icy blue with a frosty sheen), jagged ice crystals
        /// grow on his limbs, and when the freeze ends the ice bursts off him in shards.
        private IEnumerator FrostOver(GorillaFighter f, float from, float to)
        {
            var mats = new System.Collections.Generic.List<(Material m, Color c, bool emit, Color e)>();
            var crystals = new System.Collections.Generic.List<GameObject>();
            float frozenAt = -1f, s = f.height / 1.8f;
            Transform block = null;
            string[] bones = { "Hips", "Spine1", "Spine2", "LeftArm", "RightArm", "LeftForeArm", "RightForeArm", "LeftUpLeg", "RightUpLeg", "LeftLeg", "RightLeg", "Head" };
            while (clock < to)
            {
                if (clock >= from)
                {
                    if (block == null)
                        foreach (Transform c in f.transform) if (c.name == "Ice block") { block = c; break; }
                    if (block != null && frozenAt < 0f)
                    {
                        frozenAt = clock;
                        foreach (var r in f.GetComponentsInChildren<Renderer>())
                        {
                            if (r.transform == block) continue;
                            if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                            foreach (var m in r.materials)
                            {
                                bool hasC = m.HasProperty("_Color");
                                bool hasE = m.HasProperty("_EmissionColor");
                                mats.Add((m, hasC ? m.color : Color.white, hasE, hasE ? m.GetColor("_EmissionColor") : Color.black));
                                if (hasE) m.EnableKeyword("_EMISSION");
                            }
                        }
                        // Jagged crystals on the limbs, growing in over a third of a second.
                        for (int i = 0; i < bones.Length; i++)
                        {
                            var b = f.Bone(bones[i]);
                            if (b == null) continue;
                            for (int k = 0; k < (i < 3 ? 2 : 1); k++)
                            {
                                var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                                Destroy(g.GetComponent<Collider>());
                                g.name = "Intro frost crystal";
                                g.GetComponent<Renderer>().material = new Material(Shader.Find("Sprites/Default")) { color = new Color(0.72f, 0.9f, 1f, 0.55f) };
                                g.transform.SetParent(b, false);
                                g.transform.localPosition = Random.insideUnitSphere * 0.06f;
                                g.transform.rotation = Random.rotation;
                                float len = Random.Range(0.12f, 0.24f) * s;
                                StartCoroutine(Grow(g.transform, Vector3.one * 0.005f, new Vector3(0.035f * s, len, 0.035f * s) / Mathf.Max(0.01f, b.lossyScale.x), 0.3f + 0.04f * i));
                                crystals.Add(g);
                            }
                        }
                        snd.PlayAt(clock, IntroSound.Sfx.Swish, 0.6f);
                    }
                    if (block != null)
                    {
                        var br = block.GetComponent<Renderer>();
                        if (br != null) br.enabled = false;
                        // The frost creeps on: the colour cools to ice blue and a pale frosty glow comes up.
                        float k = Mathf.Clamp01((clock - frozenAt) / 0.35f);
                        foreach (var (m, c, emit, e) in mats)
                        {
                            if (m == null) continue;
                            if (m.HasProperty("_Color")) m.color = Color.Lerp(c, new Color(0.62f, 0.82f, 1f, c.a) * Mathf.Max(0.6f, c.grayscale + 0.35f), k * 0.85f);
                            if (emit) m.SetColor("_EmissionColor", Color.Lerp(e, new Color(0.08f, 0.18f, 0.3f), k));
                        }
                    }
                    if (frozenAt >= 0f && block == null) break; // the game melted the block: he breaks free
                }
                yield return null;
            }
            if (frozenAt < 0f) yield break;
            // He breaks free: the ice bursts off him in shards and his colour comes back.
            foreach (var (m, c, emit, e) in mats)
            {
                if (m == null) continue;
                if (m.HasProperty("_Color")) m.color = c;
                if (emit) m.SetColor("_EmissionColor", e);
            }
            foreach (var g in crystals) if (g != null) Destroy(g);
            Vector3 mid = f.transform.position + Vector3.up * f.height * 0.5f;
            for (int i = 0; i < 18; i++) StartCoroutine(Shard(mid + Random.insideUnitSphere * 0.35f * s, s));
            snd.PlayAt(clock, IntroSound.Sfx.Clang, 0.7f);
            shake = Mathf.Max(shake, 0.5f);
        }

        private IEnumerator Shard(Vector3 at, float s)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(g.GetComponent<Collider>());
            g.name = "Intro ice shard";
            var mat = new Material(Shader.Find("Sprites/Default")) { color = new Color(0.75f, 0.92f, 1f, 0.7f) };
            g.GetComponent<Renderer>().material = mat;
            g.transform.position = at; g.transform.rotation = Random.rotation;
            g.transform.localScale = new Vector3(0.03f, Random.Range(0.06f, 0.14f), 0.02f) * s;
            Vector3 v = (Random.onUnitSphere + Vector3.up * 0.6f).normalized * Random.Range(2f, 4.5f) * s;
            Vector3 spin = Random.onUnitSphere * 720f;
            float t0 = clock;
            while (clock - t0 < 0.6f && g != null)
            {
                float dt = RealDt;
                v += Physics.gravity * dt;
                g.transform.position += v * dt;
                g.transform.Rotate(spin * dt, Space.World);
                mat.color = new Color(0.75f, 0.92f, 1f, 0.7f * (1f - (clock - t0) / 0.6f));
                if (g.transform.position.y < 0.02f) { var p = g.transform.position; g.transform.position = new Vector3(p.x, 0.02f, p.z); v = Vector3.zero; }
                yield return null;
            }
            if (g != null) Destroy(g);
        }

        // ----- Metal Zinc

        private IEnumerator MetalZincHero()
        {
            var f = fighters[MetalZinc]; var twin = fighters[Hog];
            float start = TNew + 4f * NewLen, s = f.height / 1.8f;
            NewHeroSetup(f, MetalZinc, IntroSets.Kind.Factory, ZincFreeze);
            widen = null; // its own camera: over Speed Zinc's shoulder, then round to the front
            OnlyShow(MetalZinc, Hog);
            float gapZ = -2.7f * s;
            twin.opponent = null;
            twin.ResetFighter(new Vector3(-0.45f * s, 0f, gapZ)); // a little to the left, so Metal Zinc shows past his right shoulder
            twin.body.rotation = Quaternion.LookRotation(Vector3.forward);
            if (twin.pose != null) twin.pose.facing = Vector3.forward;
            twin.anim.Play(ClipOf(twin, "FightIdle", "BoxIdle", "Idle"), true);
            LogClips(f);
            SetLights(2.2f, 5.2f, 3.6f, 0.5f);

            Shot(t =>
            {
                Vector3 head = Head(f), chest = Chest(f), th = Head(twin);
                float u = Smooth(t, 1.0f, ZincFreeze);
                // Behind Speed Zinc's right shoulder, creeping in, then round to Metal Zinc's front three-quarter, close.
                Vector3 a = new Vector3(0.75f * s, th.y + 0.12f * s, gapZ - 1.7f * s) + Vector3.forward * 0.15f * t;
                Vector3 b = new Vector3(0.95f * s, chest.y - 0.02f * s, -2.0f * s);
                Vector3 look = Vector3.Lerp(Vector3.Lerp(chest, head, 0.55f), Vector3.Lerp(chest, head, 0.4f), u);
                Cam(Vector3.Lerp(a, b, u), look, Mathf.Lerp(28f, 37f, u), Mathf.Lerp(0f, -3f, u));
                AimLights(f, chest);
            });

            var hands = new[] { f.Bone("RightHand"), f.Bone("LeftHand") };
            ParticleSystem[] sparks = new ParticleSystem[2];
            Light[] glow = new Light[2];
            for (int i = 0; i < 2; i++)
            {
                if (hands[i] == null) continue;
                sparks[i] = Sparks(hands[i], s);
                temp.Add(sparks[i]);
                var l = new GameObject("Intro saw glow").AddComponent<Light>();
                l.transform.SetParent(hands[i], false);
                l.type = LightType.Point; l.color = SparkColor; l.range = 1.6f * s; l.intensity = 0f; l.shadows = LightShadows.None;
                glow[i] = l;
                tempGo.Add(l.gameObject);
            }
            string rev = ClipOf(f, "Taunt", "Flex", "FightIdle");
            int step = 0;
            float nextBuzz = 0f;
            snd.PlayAt(clock + 0.1f, IntroSound.Sfx.Whoosh, 0.5f);
            yield return NewHeroLoop(f, MetalZinc, start, t =>
            {
                if (step == 0 && t >= 1.05f) { step = 1; f.anim.Play(rev, false, 1f, true, 0.15f); snd.PlayAt(clock, IntroSound.Sfx.Clang, 0.8f); }
                if (step >= 1)
                {
                    // The saws spin up: sparks thicker and the glow brighter as they get going, a rising buzz.
                    float k = Smooth(t, 1.1f, 2.0f);
                    for (int i = 0; i < 2; i++)
                    {
                        if (sparks[i] == null) continue;
                        var em = sparks[i].emission; em.rateOverTime = Mathf.Lerp(15f, 90f, k);
                        if (!sparks[i].isPlaying) sparks[i].Play();
                        glow[i].intensity = (0.3f + 0.6f * k) * (0.75f + 0.25f * Mathf.PerlinNoise(t * 25f, i * 3f));
                    }
                    if (t >= nextBuzz) { nextBuzz = t + Mathf.Lerp(0.2f, 0.09f, k); snd.PlayAt(clock, IntroSound.Sfx.Swish, 0.25f + 0.35f * k); }
                }
            }, ZincLen, ZincFreeze);
            twin.transform.position = new Vector3(500f + Hog * 20f, 0f, 0f);
        }

        /// A spray of hot orange sparks off a spinning saw blade: fast, short-lived, falling.
        private ParticleSystem Sparks(Transform hand, float s)
        {
            var ps = GorillaStage.Particles(hand, Vector3.zero, GorillaStage.Soft(), true);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.15f, 0.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f * s, 6f * s);
            main.startSize = new ParticleSystem.MinMaxCurve(0.008f * s, 0.018f * s);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.5f, 0.12f, 0.7f), new Color(1f, 0.75f, 0.35f, 0.8f)); // hot orange, never white: the bloom whitens them enough
            main.gravityModifier = 1.4f;
            main.maxParticles = 600;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Circle; shape.radius = 0.1f * s;
            var em = ps.emission; em.rateOverTime = 0f;
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.04f; r.lengthScale = 1.5f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.8f, 0.5f), 0f), new GradientColorKey(new Color(1f, 0.4f, 0.1f), 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            return ps;
        }

        // ----- Sir Aurelius

        private IEnumerator SirAureliusHero()
        {
            var f = fighters[SirAurelius];
            float start = TNew + 4f * NewLen + ZincLen, s = f.height / 1.95f;
            NewHeroSetup(f, SirAurelius, IntroSets.Kind.Castle, KnightFreeze);
            widen = null; // its own low camera, with room for the horse
            SwordIn(f, 0);
            LogClips(f);
            SetLights(2.4f, 4.8f, 3.2f, 0.6f);

            // The war horse.
            var horse = new GameObject("Intro war horse").transform;
            tempGo.Add(horse.gameObject);
            var legs = new Transform[4]; var rest = new Quaternion[4];
            float hind = -1f, top = 2.2f;
            var prefab = Resources.Load<GameObject>("SirAurelius/Horse");
            if (prefab != null)
            {
                var m = Instantiate(prefab, horse, false);
                foreach (var c in m.GetComponentsInChildren<Collider>()) Destroy(c);
                string[] names = { "FrontLeft", "FrontRight", "BackLeft", "BackRight" };
                for (int i = 0; i < 4; i++) { legs[i] = FindDeep(m.transform, names[i]); if (legs[i] != null) rest[i] = legs[i].localRotation; }
                var rs = m.GetComponentsInChildren<Renderer>();
                if (rs.Length > 0)
                {
                    var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                    hind = b.min.z; top = b.max.y; // the horse is built at the origin facing +Z: its back end and height
                }
            }
            else Debug.LogWarning("Intro: SirAurelius/Horse missing");
            horse.localScale = Vector3.one * s;
            Vector3 from = new Vector3(-4.2f * s, 0f, 12f * s), to = new Vector3(-2.2f * s, 0f, 1.3f * s);
            Quaternion heading = Quaternion.LookRotation(to - from);
            float rear = 0f, beat = 0f;
            Vector3 hpos = from;
            const float Arrive = 1.15f;

            void PoseHorse(float t)
            {
                // Galloping in (easing off at the end), then up on the hind legs: the body turns about the back hooves.
                float k = Mathf.Clamp01(t / Arrive);
                hpos = Vector3.Lerp(from, to, Mathf.Sin(k * Mathf.PI * 0.5f));
                beat += RealDt * Mathf.PI * 2f * Mathf.Lerp(2.6f, 1.6f, k);
                rear = 27f * Smooth(t, Arrive - 0.05f, Arrive + 0.4f) + 2f * Mathf.Sin(t * 5f) * Smooth(t, Arrive + 0.4f, Arrive + 0.6f);
                Quaternion rot = heading * Quaternion.Euler(-rear, 0f, 0f);
                Vector3 pivotLocal = new Vector3(0f, 0f, hind) * s;
                Vector3 pivot = hpos + heading * pivotLocal;
                horse.rotation = rot;
                float bob = t < Arrive ? Mathf.Abs(Mathf.Sin(beat)) * 0.08f * s : 0f;
                horse.position = pivot - rot * pivotLocal + Vector3.up * bob;
                float[] lag = { 0f, 0.18f, 0.5f, 0.68f };
                for (int i = 0; i < 4; i++)
                {
                    if (legs[i] == null) continue;
                    float swing = t < Arrive ? Mathf.Sin(beat + lag[i] * Mathf.PI * 2f) * 32f
                        : i < 2 ? -38f + Mathf.Sin(t * 9f + i * 1.7f) * 22f   // front legs pawing the air
                        : 12f;                                                  // back legs braced under him
                    legs[i].localRotation = rest[i] * Quaternion.Euler(swing, 0f, 0f);
                }
            }
            PoseHorse(0f);

            Shot(t =>
            {
                Vector3 chest = Chest(f), head = Head(f);
                Vector3 horseMid = horse.position + Vector3.up * top * 0.55f * s;
                float u = Smooth(t, 0.2f, KnightFreeze);
                // Low on the ground off his right side, looking past him at the horse coming in; it settles on him.
                Vector3 pos = Vector3.Lerp(new Vector3(1.7f * s, 0.32f * s, -3.7f * s), new Vector3(1.1f * s, 0.62f * s, -2.55f * s), u);
                Vector3 look = Vector3.Lerp(Vector3.Lerp(horseMid, chest, 0.45f), Vector3.Lerp(chest, head, 0.35f) + Vector3.left * 0.25f * s, Smooth(t, 0.6f, 2.0f));
                Cam(pos, look, Mathf.Lerp(42f, 37f, u), Mathf.Lerp(2f, -2f, u));
                AimLights(f, chest);
            });

            var tip = f.Bone("SwordTip");
            string draw = ClipOf(f, "SwordPowerUp", "SwordGuard", "Flex");
            int step = 0;
            float nextHoof = 0f;
            yield return NewHeroLoop(f, SirAurelius, start, t =>
            {
                PoseHorse(t);
                if (t < Arrive && t >= nextHoof)
                {
                    nextHoof = t + 0.19f;
                    float near = Mathf.Clamp01(t / Arrive);
                    snd.PlayAt(clock, IntroSound.Sfx.Thump, 0.25f + 0.5f * near);
                    Vector3 g = new Vector3(hpos.x, 0.05f, hpos.z);
                    GorillaSuperFx.Streak(g, g - horse.forward * 1.2f * s, new Color(0.6f, 0.52f, 0.42f, 0.5f), 0.3f * s, 0.35f);
                }
                if (step == 0 && t >= Arrive - 0.05f)
                {
                    step = 1;
                    Vector3 hooves = hpos + heading * new Vector3(0f, 0f, hind) * s; hooves.y = 0f;
                    arena.IntroImpact.DustRing(hooves, 1.5f);
                    arena.IntroImpact.DustRing(hpos, 1.1f);
                    shake = Mathf.Max(shake, 0.6f);
                    snd.PlayAt(clock, IntroSound.Sfx.ThumpBig, 0.8f);
                    snd.PlayAt(clock + 0.05f, IntroSound.Sfx.Whoosh, 0.7f);
                }
                if (step == 1 && t >= 1.3f) { step = 2; Drive(f, draw); snd.PlayAt(clock + 0.25f, IntroSound.Sfx.Swish, 0.9f); }
                if (step == 2)
                {
                    f.anim.DrivenPart = 0.9f * Smooth(t, 1.3f, 2.4f);
                    if (t >= 1.55f) SwordIn(f, 1);
                    if (t >= 2.35f)
                    {
                        // The blade catches the sun.
                        step = 3;
                        Vector3 p = tip != null ? tip.position : Head(f) + Vector3.up * 0.5f * s;
                        GorillaSuperFx.Flash(p, GoldGlow, 0.1f * s, 0.25f);
                        snd.PlayAt(clock, IntroSound.Sfx.Clang, 0.6f);
                    }
                }
            }, KnightLen, KnightFreeze);
        }
    }
}
