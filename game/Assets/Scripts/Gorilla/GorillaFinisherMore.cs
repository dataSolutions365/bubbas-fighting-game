using UnityEngine;

namespace Bubba.Gorilla
{
    /// Everyone else's knockout finishers (Fire King's and Ice Queen's are in GorillaFinisher):
    ///   Hammer Home  (Jacke Nelson):    a hammer blow drives them down into the floor: crater and shockwave.
    ///   Steel Crush  (Megaton):         they're hurled up high and slammed back down into a crater.
    ///   Cyclone      (Speed Zinc):      blue streaks race round them, a tornado lifts and spins them, then flings them away.
    ///   Tail Launch  (Intaragias):      they fly off into the sky, tumbling, until they twinkle out like a star.
    ///   Shadow Cut   (Phantom Warrior): the lights go out, his blade flashes in the dark, and they vanish in smoke.
    ///   Chrome Tide  (Chrome Sea):      a wave of liquid chrome sweeps through and washes them out of the ring.
    /// Nothing gory: dust, light, wind, smoke and water.
    public partial class GorillaFinisher
    {
        private static readonly Color Dust = new Color(0.62f, 0.55f, 0.45f);
        private static readonly Color Zinc = new Color(0.3f, 0.6f, 1f);
        private static readonly Color ChromeBlue = new Color(0.55f, 0.95f, 1f);

        private static float MoreLength(Kind k) => k switch
        {
            Kind.HammerHome => 2.2f,
            Kind.SteelCrush => 2.3f,
            Kind.Cyclone => 2.5f,
            Kind.TailLaunch => 2f,
            Kind.ShadowCut => 2.2f,
            _ => 2.6f, // Chrome Tide
        };

        /// When the arena shakes the camera (game seconds into the finisher).
        public static float ShakeAt(Kind k) => k switch
        {
            Kind.Underworld => 0.3f,
            Kind.Shatter => 1.15f,
            Kind.HammerHome => 0.45f,
            Kind.SteelCrush => 0.95f,
            Kind.Cyclone => 1.7f,
            Kind.TailLaunch => 0.35f,
            Kind.ShadowCut => 0.75f,
            _ => 0.6f,
        };

        private static Kind? MoreFor(string fighterId) => fighterId switch
        {
            "gorilla" => Kind.HammerHome,
            "megaton" => Kind.SteelCrush,
            "hedgehog" => Kind.Cyclone,
            "dino" => Kind.TailLaunch,
            "warrior" => Kind.ShadowCut,
            "chromesea" => Kind.ChromeTide,
            _ => (Kind?)null,
        };

        private Vector3 away;            // flat, from the winner toward the victim
        private int step;                // which beat of the finisher has already happened
        private float nextFx;
        private Transform dark, foam;
        private ParticleSystem wind, spray;
        private Material darkMat;

        private void BeginMore()
        {
            away = winner != null ? victim.transform.position - winner.transform.position : -victim.Forward;
            away.y = 0f;
            away = away.sqrMagnitude > 1e-4f ? away.normalized : Vector3.right;
            step = 0;
            nextFx = 0f;
            winner?.Announce(kind switch
            {
                Kind.HammerHome => "HAMMER HOME!",
                Kind.SteelCrush => "STEEL CRUSH!",
                Kind.Cyclone => "CYCLONE!",
                Kind.TailLaunch => "TAIL LAUNCH!",
                Kind.ShadowCut => "SHADOW CUT...",
                _ => "CHROME TIDE!",
            });
            // The winner swings into the finishing blow.
            if (kind == Kind.HammerHome) winner?.FinisherMove(1.2f, "HammerSmash", "PowerPunch");
            if (kind == Kind.TailLaunch) winner?.FinisherMove(1.3f, "TailSmack", "Sweep", "SpinKick");
            if (kind == Kind.SteelCrush) winner?.FinisherMove(1.1f, "Uppercut", "PowerPunch");
            if (kind == Kind.Cyclone)
            {
                // A swirling column of wind: streaks of air spiralling up round them.
                wind = GorillaStage.Flames(null, spot, new Vector3(1.8f * S, 0.1f, 1.8f * S), 260f, 0.45f * S);
                made.Add(wind.gameObject);
                Recolor(wind, new Color(1f, 1f, 1f), new Color(0.6f, 0.8f, 1f), 0.45f);
                var v = wind.velocityOverLifetime;
                v.orbitalX = new ParticleSystem.MinMaxCurve(0f, 0f);
                v.orbitalY = new ParticleSystem.MinMaxCurve(7f, 10f);
                v.orbitalZ = new ParticleSystem.MinMaxCurve(0f, 0f);
                v.y = new ParticleSystem.MinMaxCurve(2.2f * S, 3.6f * S);
            }
            if (kind == Kind.ShadowCut) MakeDark();
            if (kind == Kind.ChromeTide)
            {
                // The wave: a wall of chrome spray racing across the floor, with foam under it.
                spray = GorillaStage.Flames(null, WaveAt(0f), new Vector3(4.5f * S, 0.1f, 0.5f * S), 0f, 0.7f * S);
                made.Add(spray.gameObject);
                spray.transform.rotation = Quaternion.LookRotation(away);
                Recolor(spray, Color.white, ChromeBlue, 0.6f);
                var v = spray.velocityOverLifetime;
                v.y = new ParticleSystem.MinMaxCurve(2.5f * S, 4.5f * S);
                foam = SoftDisc("Chrome foam", new Color(ChromeBlue.r, ChromeBlue.g, ChromeBlue.b, 0.55f));
            }
        }

        /// A burst of soft particles: dust, sparks, smoke or spray.
        private void Burst(Vector3 at, int count, Color a, Color b, float speed, float size, float gravity, bool bright, float life = 1f)
        {
            var ps = GorillaStage.Particles(null, at, GorillaStage.Soft(), bright);
            made.Add(ps.gameObject);
            var m = ps.main;
            m.loop = false; m.duration = 0.2f;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.5f * life, 1.1f * life);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.4f * speed * S, speed * S);
            m.startSize = new ParticleSystem.MinMaxCurve(0.5f * size * S, size * S);
            m.gravityModifier = gravity;
            m.maxParticles = count;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(a, 0f), new GradientColorKey(b, 1f) },
                      new[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(0f, 1f) });
            var col = ps.colorOverLifetime; col.enabled = true; col.color = g;
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.4f));
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Hemisphere; sh.radius = 0.3f * S;
            sh.rotation = new Vector3(-90f, 0f, 0f); // the dome points up
            var em = ps.emission; em.rateOverTime = 0f; em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
            ps.Play();
        }

        /// Turns a fire emitter into wind or water.
        private static void Recolor(ParticleSystem ps, Color a, Color b, float alpha)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(a, 0f), new GradientColorKey(b, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(alpha, 0.15f), new GradientAlphaKey(0f, 1f) });
            var c = ps.colorOverLifetime; c.color = g;
        }

        /// A soft dark dent in the floor with dust settling: no drawn-on lines. Goes when the finisher does.
        private void Dent(Vector3 at, float size)
        {
            var d = SoftDisc("Dent", new Color(0.1f, 0.08f, 0.06f, 0.8f));
            d.position = new Vector3(at.x, 0.016f, at.z);
            d.localScale = new Vector3(size * 2.6f, size * 2.6f, 1f);
            for (int i = 0; i < 10; i++)
            {
                var rock = Shape(PrimitiveType.Cube, "Rubble", new Color(0.4f, 0.35f, 0.3f, 1f));
                rock.position = at + Random.insideUnitSphere * 0.5f * size + Vector3.up * 0.2f;
                rock.rotation = Random.rotation;
                rock.localScale = Vector3.one * Random.Range(0.06f, 0.14f) * size;
                var fly = rock.gameObject.AddComponent<GorillaSuperRubble>();
                fly.vel = new Vector3(Random.Range(-1f, 1f), Random.Range(2.5f, 5f), Random.Range(-1f, 1f)) * size;
                Destroy(rock.gameObject, 1.1f);
            }
        }

        private Vector3 Chest => victim.transform.position + Vector3.up * victim.height * 0.45f;

        private void Shockwave(Vector3 at, float size)
        {
            var d = SoftDisc("Shockwave", new Color(1f, 0.95f, 0.85f, 0.6f));
            d.position = new Vector3(at.x, 0.02f, at.z);
            d.localScale = new Vector3(size, size, 1f);
            Destroy(d.gameObject, 0.35f);
            GorillaSuperFx.Ring(new Vector3(at.x, 0.03f, at.z), Color.white, 0.6f * size / 3f, 0.4f);
        }

        // ----- each frame -----

        private void RunMore(float t)
        {
            // Until the big moment, everything happens where they actually are (the knockout blow slides them).
            if (step == 0 && kind != Kind.ChromeTide && kind != Kind.TailLaunch)
            {
                var hips = victim.Bone("Hips");
                if (hips != null) spot = new Vector3(hips.position.x, 0f, hips.position.z);
                if (wind != null) wind.transform.position = spot;
            }
            switch (kind)
            {
                case Kind.HammerHome:
                    if (step == 0 && t > 0.45f)
                    {
                        step = 1;
                        Dent(spot, 1.1f * S);
                        Shockwave(spot, 3.2f * S);
                        Burst(spot + Vector3.up * 0.1f, 60, Dust, new Color(0.4f, 0.36f, 0.3f), 3.5f, 0.6f, 0.2f, false, 1.3f);
                    }
                    if (step == 1 && t > 1.1f) { step = 2; winner?.Announce("NAILED IT!"); }
                    break;

                case Kind.SteelCrush:
                    if (step == 0 && t > 0.95f)
                    {
                        step = 1;
                        Dent(spot, 1.3f * S);
                        Shockwave(spot, 4f * S);
                        Burst(spot + Vector3.up * 0.1f, 70, Dust, new Color(0.4f, 0.36f, 0.3f), 4f, 0.65f, 0.2f, false, 1.3f);
                        Burst(spot + Vector3.up * 0.2f, 40, new Color(1f, 0.85f, 0.4f), new Color(1f, 0.4f, 0.1f), 6f, 0.12f, 1.2f, true, 0.6f);
                        winner?.Announce("CRUSHED!");
                    }
                    break;

                case Kind.Cyclone:
                    // Blue streaks racing round them, faster and faster, until the fling.
                    if (t < 1.75f && t > nextFx)
                    {
                        nextFx = t + 0.05f;
                        float a = t * (500f + t * 400f);
                        float r = 1.1f * S, y = Random.Range(0.2f, 1.6f) * S + Lift(t);
                        Vector3 p0 = spot + Quaternion.Euler(0f, a, 0f) * Vector3.forward * r + Vector3.up * y;
                        Vector3 p1 = spot + Quaternion.Euler(0f, a + 50f, 0f) * Vector3.forward * r + Vector3.up * y;
                        GorillaSuperFx.Streak(p0, p1, Zinc, 0.07f * S, 0.18f);
                    }
                    if (step == 0 && t > 1.7f)
                    {
                        step = 1;
                        if (wind != null) wind.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                        Burst(Chest + Vector3.up * Lift(t), 40, Color.white, Zinc, 5f, 0.25f, 0f, true, 0.6f);
                        winner?.Announce("GONE!");
                    }
                    if (step == 1 && t > 2.1f) { step = 2; Hide(); Burst(Chest + Fling(t), 20, Color.white, Zinc, 3f, 0.2f, 0f, true, 0.5f); }
                    break;

                case Kind.TailLaunch:
                    if (step == 0 && t > 0.35f)
                    {
                        step = 1;
                        Burst(Chest, 30, Color.white, Dust, 4f, 0.3f, 0f, true, 0.5f);
                    }
                    if (step == 1 && t > 1.45f)
                    {
                        step = 2;
                        Vector3 far = Chest + Fly(1.45f);
                        Hide();
                        Twinkle(far);
                        winner?.Announce("SEE YA!");
                    }
                    break;

                case Kind.ShadowCut:
                    // Dark from 0.1 to 0.95 s, then the lights come back.
                    float dk = Mathf.Clamp01((t - 0.05f) / 0.2f) * (1f - Mathf.Clamp01((t - 0.95f) / 0.3f));
                    if (darkMat != null) darkMat.color = new Color(0f, 0f, 0.02f, 0.82f * dk);
                    if (step < 4 && t > 0.35f + step * 0.11f)
                    {
                        // Slash after slash flashing in the dark.
                        step++;
                        GorillaSlash.At(Chest + Random.insideUnitSphere * 0.25f * S, 1.5f * S, 1, step % 2 == 0 ? new Color(0.75f, 0.85f, 1f) : Color.white);
                    }
                    if (step == 4 && t > 0.8f)
                    {
                        step = 5;
                        GorillaSlash.At(Chest, 2.4f * S, 3, Color.white);
                    }
                    if (step == 5 && t > 1.15f)
                    {
                        step = 6;
                        // Gone in a cloud of smoke.
                        Hide();
                        Burst(Chest, 60, new Color(0.55f, 0.55f, 0.6f), new Color(0.25f, 0.25f, 0.3f), 2f, 0.9f, -0.15f, false, 1.4f);
                        Burst(spot + Vector3.up * 0.2f, 30, new Color(0.5f, 0.5f, 0.55f), new Color(0.3f, 0.3f, 0.35f), 1.5f, 0.7f, -0.1f, false, 1.2f);
                        winner?.Announce("VANISHED.");
                    }
                    break;

                default: // Chrome Tide
                    if (spray != null)
                    {
                        // It swells up, then dies away at the end.
                        float h = Mathf.Clamp01(t / 0.25f) * (1f - Mathf.Clamp01((t - 1.9f) / 0.4f));
                        Vector3 w = WaveAt(t);
                        spray.transform.position = w;
                        var em = spray.emission; em.rateOverTime = 520f * h;
                        foam.position = new Vector3(w.x, 0.014f, w.z) - away * 0.4f * S;
                        foam.rotation = Quaternion.LookRotation(Vector3.down, away);
                        foam.localScale = new Vector3(5f * S * Mathf.Max(0.02f, h), 2.2f * S * Mathf.Max(0.02f, h), 1f);
                    }
                    if (step == 0 && Caught(t) > 0f)
                    {
                        step = 1;
                        Burst(Chest, 50, Color.white, ChromeBlue, 4.5f, 0.3f, 1f, true, 0.8f);
                        winner?.Announce("WASHED OUT!");
                    }
                    if (step == 1 && t > 1.85f) { step = 2; Hide(); }
                    break;
            }
        }

        /// Where the fighter is moved this frame (on top of where their own code put them).
        private void MoveMore(float t, out Vector3 move, out float turn)
        {
            move = Vector3.zero; turn = 0f;
            switch (kind)
            {
                case Kind.HammerHome:
                    // Driven down into the crater in an instant, and stuck there.
                    move = Vector3.down * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.42f) / 0.12f)) * 0.4f * S;
                    break;
                case Kind.SteelCrush:
                {
                    // Up (0 to 0.55 s, slowing), a moment at the top, then slammed down (0.75 to 0.95 s).
                    float up = 1.9f; // high, but still on screen
                    float y = t < 0.55f ? up * (1f - (1f - t / 0.55f) * (1f - t / 0.55f))
                            : t < 0.75f ? up
                            : up * (1f - Mathf.Pow(Mathf.Clamp01((t - 0.75f) / 0.2f), 2f));
                    move = Vector3.up * y - (t > 0.95f ? Vector3.up * 0.15f * S : Vector3.zero);
                    turn = t < 0.95f ? t * 200f : 190f;
                    break;
                }
                case Kind.Cyclone:
                {
                    move = Vector3.up * Lift(t);
                    turn = 360f * t * t * 1.4f;
                    if (t > 1.7f) move += Fling(t);
                    break;
                }
                case Kind.TailLaunch:
                    move = Fly(Mathf.Min(t, 1.45f));
                    turn = t * 540f;
                    break;
                case Kind.ChromeTide:
                {
                    float c = Caught(t);
                    move = away * c + Vector3.up * Mathf.Min(c * 0.3f, 0.4f * S);
                    turn = c * 25f;
                    break;
                }
            }
        }

        /// The tornado lifts them up off the floor (game seconds).
        private float Lift(float t) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.2f) / 1.3f)) * 1.1f;

        /// Flung out of the tornado, sideways across the ring and out.
        private Vector3 Fling(float t)
        {
            float k = Mathf.Clamp01((t - 1.7f) / 0.4f);
            return away * 7f * k * k + Vector3.up * 0.6f * k;
        }

        /// The flight up into the sky.
        private Vector3 Fly(float t)
        {
            float k = Mathf.Clamp01((t - 0.35f) / 1.1f);
            return away * 7f * k + Vector3.up * (4.5f * k - 1.5f * k * k);
        }

        private Vector3 WaveAt(float t)
        {
            float k = Mathf.Clamp01((t - 0.15f) / 1.6f);
            return spot - away * 1.2f * S + away * 9f * k + Vector3.up * 0.05f;
        }

        /// How far the wave has carried them (0 until it reaches them).
        private float Caught(float t)
        {
            float along = Vector3.Dot(WaveAt(t) - spot, away) + 0.6f * S;
            return Mathf.Max(0f, along);
        }

        /// A star-shaped glint where they disappear in the sky.
        private void Twinkle(Vector3 at)
        {
            for (int i = 0; i < 2; i++)
            {
                var ray = Shape(PrimitiveType.Cube, "Twinkle", new Color(1f, 1f, 0.9f, 1f));
                ray.position = at;
                ray.rotation = Quaternion.LookRotation(Camera.main != null ? Camera.main.transform.forward : Vector3.forward) * Quaternion.Euler(0f, 0f, 45f + i * 90f);
                ray.localScale = new Vector3(0.9f, 0.06f, 0.01f) * S;
                Destroy(ray.gameObject, 0.4f);
            }
            GorillaSuperFx.Flash(at, Color.white, 0.35f * S, 0.35f);
        }

        /// A sheet of darkness right in front of the camera (the slashes still draw on top of it).
        private void MakeDark()
        {
            var cam = Camera.main;
            if (cam == null) return;
            dark = Shape(PrimitiveType.Quad, "Shadow Cut dark", new Color(0f, 0f, 0.02f, 0f));
            darkMat = dark.GetComponent<Renderer>().sharedMaterial;
            darkMat.renderQueue = 2900; // before the other see-through effects, after the fighters
            dark.SetParent(cam.transform, false);
            float d = cam.nearClipPlane + 0.05f;
            dark.localPosition = new Vector3(0f, 0f, d);
            dark.localRotation = Quaternion.identity;
            float h = 2f * d * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.2f;
            dark.localScale = new Vector3(h * cam.aspect * 1.2f, h, 1f);
        }
    }
}
