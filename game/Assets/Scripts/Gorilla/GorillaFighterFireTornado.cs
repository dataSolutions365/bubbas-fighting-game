using UnityEngine;

namespace Bubba.Gorilla
{
    /// Fire King's Fire Tornado: he spins with his burning sword and a column of fire twists up in front of him,
    /// then it travels across the floor, drags the opponent into it, burns them round and round, and throws them out on fire.
    public partial class GorillaFighter
    {
        private const float TornadoForm = 0.55f, TornadoLife = 2.6f, TornadoHold = 1.3f;
        private GameObject tornado;
        private Vector3 tornadoAt;
        private float tornadoCaught = -1f;
        private float tornadoSpin, tornadoDropAt = -1f, tornadoTop;
        private const float DropTime = 0.35f;
        private const int RibbonCount = 4;
        private float[] ribbonUp;

        /// Moves the flame ribbons up and round the column: each climbs in a widening spiral and starts again at the floor.
        private void SpinRibbons(float tall)
        {
            if (tornado == null) return;
            var ribbons = tornado.GetComponentsInChildren<TrailRenderer>();
            if (ribbonUp == null || ribbonUp.Length != ribbons.Length)
            {
                ribbonUp = new float[ribbons.Length];
                for (int i = 0; i < ribbonUp.Length; i++) ribbonUp[i] = i / (float)Mathf.Max(1, ribbonUp.Length);
            }
            for (int i = 0; i < ribbons.Length; i++)
            {
                ribbonUp[i] += Dt / 0.75f; // bottom to top in three quarters of a second
                bool wrapped = ribbonUp[i] >= 1f;
                if (wrapped) ribbonUp[i] -= 1f;
                float u = ribbonUp[i];
                float a = (u * 2.5f + i / (float)ribbons.Length) * Mathf.PI * 2f; // two and a half turns on the way up
                float r = Mathf.Lerp(0.35f, 1.1f, u * u) * tall / 3f; // just outside the fire, so they read against the background
                ribbons[i].transform.localPosition = new Vector3(Mathf.Cos(a) * r, u * tall, Mathf.Sin(a) * r);
                if (wrapped) ribbons[i].Clear(); // no streak drawn from the top back down to the floor
            }
        }

        private void StartFireTornado()
        {
            // He stands his ground and calls it up with the burning sword (his Whirlwind clip lunged about and popped).
            Begin(new GorillaMove(Clip("SwordPowerUp", "SpellCast2", "SwordHeavy", "Taunt"), 1f) { passThrough = true, airFrom = -1f, airTo = 2f });
            anim.Play(Current.clip, false, 1.1f);
            tornadoAt = transform.position + wildDir * (0.9f * Mathf.Max(1f, scale));
            tornadoAt.y = 0f;
            tornadoCaught = -1f;
            tornado = MakeTornado(tornadoAt, height * 1.6f);
            Said?.Invoke(this, "FIRE TORNADO!");
        }

        /// A twisting column of fire with smoke round the top. It moves as one piece (local space) so it can travel.
        private static GameObject MakeTornado(Vector3 at, float tall)
        {
            var root = new GameObject("Fire tornado");
            root.transform.position = at;
            ParticleSystem Funnel(Color hot, Color cool, float alpha, float rate, float size, float upMin, float upMax, float lifeMin, float lifeMax)
            {
                var ps = GorillaStage.Flames(root.transform, Vector3.zero, new Vector3(0.35f, 0.1f, 0.35f), rate * 1.6f, size);
                var m = ps.main;
                m.simulationSpace = ParticleSystemSimulationSpace.Local;
                m.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
                m.maxParticles = 1500;
                var v = ps.velocityOverLifetime;
                v.x = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f);
                v.z = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f);
                v.y = new ParticleSystem.MinMaxCurve(upMin, upMax);
                v.orbitalX = new ParticleSystem.MinMaxCurve(0f, 0f);
                v.orbitalY = new ParticleSystem.MinMaxCurve(7f, 10f);
                v.orbitalZ = new ParticleSystem.MinMaxCurve(0f, 0f);
                v.radial = new ParticleSystem.MinMaxCurve(0.35f, 0.85f); // wider at the top, like a funnel
                var sz = ps.sizeOverLifetime; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.8f, 1f, 1.3f)); // puffs grow as they rise, so the top reads
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(hot, 0f), new GradientColorKey(cool, 1f) },
                          new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(alpha, 0.1f), new GradientAlphaKey(alpha * 0.85f, 0.7f), new GradientAlphaKey(0f, 1f) }); // stays bright all the way up
                var c = ps.colorOverLifetime; c.color = g;
                return ps;
            }
            float k = tall / 3f;
            Funnel(new Color(1f, 0.85f, 0.45f), new Color(1f, 0.3f, 0.04f), 0.38f, 260f, 0.6f, 2.6f * k, 4.2f * k, 0.8f, 1.15f);   // the fire
            Funnel(new Color(1f, 0.95f, 0.75f), new Color(1f, 0.55f, 0.1f), 0.3f, 80f, 0.25f, 3f * k, 4.5f * k, 0.4f, 0.7f);    // the white-hot core
            var smoke = Funnel(new Color(0.3f, 0.22f, 0.18f), new Color(0.08f, 0.07f, 0.07f), 0.35f, 60f, 0.9f, 3.2f * k, 4.6f * k, 0.9f, 1.3f);
            // Thin streaks of flame whipping round the outside: what makes it read as a twister, not a pillar.
            var streaks = Funnel(new Color(1f, 0.85f, 0.4f), new Color(0.9f, 0.25f, 0.02f), 1f, 220f, 0.2f, 2.4f * k, 4.4f * k, 0.6f, 0.9f);
            var ring = streaks.shape; ring.shapeType = ParticleSystemShapeType.Circle; ring.radius = 0.3f; ring.radiusThickness = 0f;
            ring.rotation = new Vector3(90f, 0f, 0f); // flat on the floor
            var sv = streaks.velocityOverLifetime; sv.orbitalY = new ParticleSystem.MinMaxCurve(11f, 14f); sv.radial = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);
            var sr = streaks.GetComponent<ParticleSystemRenderer>(); sr.velocityScale = 0.35f; sr.lengthScale = 1.2f;
            // Ribbons of flame climbing round the outside in a spiral, wider as they rise: the twister shape.
            var add = Shader.Find("Sprites/Default"); // drawn over the fire, not added to it: additive yellow on a yellow column vanished
            if (add == null) add = Shader.Find("Sprites/Default");
            for (int i = 0; i < RibbonCount; i++)
            {
                var r = new GameObject("Flame ribbon").AddComponent<TrailRenderer>();
                r.transform.SetParent(root.transform, false);
                r.material = new Material(add) { mainTexture = RibbonTex() }; // soft across its width, solid along it (the round dot texture left only a faint wisp)
                r.textureMode = LineTextureMode.Stretch;
                r.time = 0.6f;
                r.minVertexDistance = 0.03f;
                r.widthCurve = new AnimationCurve(new Keyframe(0f, 0.34f * k), new Keyframe(0.5f, 0.26f * k), new Keyframe(1f, 0f));
                var rg = new Gradient();
                rg.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.92f, 0.6f), 0f), new GradientColorKey(new Color(1f, 0.5f, 0.08f), 0.35f), new GradientColorKey(new Color(0.85f, 0.15f, 0.02f), 1f) },
                           new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.85f, 0.5f), new GradientAlphaKey(0f, 1f) });
                r.colorGradient = rg;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            smoke.GetComponent<ParticleSystemRenderer>().material = new Material(Shader.Find("Sprites/Default")) { mainTexture = GorillaStage.Soft() }; // smoke darkens, it doesn't glow
            return root;
        }

        private void RunFireTornado()
        {
            float t = moveElapsed;
            TurnToward(ToOpponent);
            if (tornado != null) tornado.transform.Rotate(0f, 420f * Dt, 0f, Space.World); // the whole column turns, so the flames visibly twist
            SpinRibbons(height * 1.6f);
            if (t < TornadoForm)
            {
                if (tornado != null) tornado.transform.localScale = Vector3.one * Mathf.SmoothStep(0.2f, 1f, t / TornadoForm);
                if (GorillaClock.frame % 6 == 0) GorillaSuperFx.Patch(tornadoAt, new Color(1f, 0.45f, 0.08f, 0.4f), 0.7f, 0.5f);
                return;
            }
            // Once it has them it towers up, so they are carried up inside the fire, not above it.
            if (tornado != null) tornado.transform.localScale = Vector3.one * (tornadoCaught >= 0f ? Mathf.SmoothStep(1f, 1.7f, Mathf.Clamp01((t - tornadoCaught) / 0.5f)) : 1f);
            bool caught = tornadoCaught >= 0f;
            // It wanders toward them across the floor, faster until it has them.
            Vector3 to = opponent.transform.position - tornadoAt; to.y = 0f;
            if (flat) to.z = 0f;
            float speed = caught ? 0.6f : 3.6f;
            if (to.magnitude > 0.05f) tornadoAt += to.normalized * Mathf.Min(to.magnitude, speed * Dt);
            if (tornado != null) tornado.transform.position = tornadoAt + Random.insideUnitSphere * 0.03f;
            if (GorillaClock.frame % 5 == 0) GorillaSuperFx.Puff(tornadoAt + Vector3.up * 0.15f, new Color(0.55f, 0.48f, 0.4f, 0.35f), 0.7f, 0.6f); // dust kicked up at its foot

            Vector3 pull = tornadoAt - opponent.transform.position; pull.y = 0f;
            if (!caught && OpponentHittable && pull.magnitude < 0.9f * Mathf.Max(1f, opponent.scale))
            {
                if (opponent.IsBlocking)
                {
                    // Blocked: it scorches them and blows out, no lift.
                    SpecialHit(4f, false, 0.08f);
                    sigHit = true;
                    DropTornado();
                    EndWild();
                    return;
                }
                // Caught: swept up off their feet.
                tornadoCaught = t;
                caught = true;
                wildAt = t;
                tornadoSpin = 0f;
                tornadoDropAt = -1f;
                opponent.DropWeapon();
                opponent.GetHeld(this, lifted: true);
                opponent.anim.Play(opponent.anim.Has("HitHead") ? "HitHead" : "Idle", false, 0.8f);
                if (opponent.Burn(2f * power)) Said?.Invoke(this, (opponent.displayName ?? "THEY").ToUpper() + " IS ON FIRE!");
            }
            if (!caught)
            {
                if (t < TornadoLife) return;
                DropTornado();
                Missed();
                return;
            }
            float up = 1.4f * Mathf.Max(1f, opponent.scale * 0.8f); // how high it carries them: well off the floor, still inside the flames
            float held = t - tornadoCaught;
            if (tornadoDropAt < 0f)
            {
                // Lifted up through the fire, spinning round with it and tipping over, hit again and again.
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(held / 0.6f));
                tornadoSpin += 600f * Dt;
                float y = up * k + Mathf.Sin(held * 9f) * 0.06f * k;
                HoldAt(tornadoAt, y, Quaternion.Euler(0f, tornadoSpin, 0f) * Quaternion.Euler(-35f * k, 0f, 0f));
                opponent.burnUntil = GorillaClock.time + 0.5f;
                if (held - (wildAt - tornadoCaught) >= 0.22f && held > 0.15f)
                {
                    wildAt = t;
                    sigHit = true;
                    WildDamage(2.2f, ChestOf(opponent));
                    GorillaSuperFx.Flash(ChestOf(opponent), new Color(1f, 0.55f, 0.1f), 0.5f, 0.18f);
                }
                if (held < TornadoHold) return;
                // The fire lets go: it blows out and they drop.
                tornadoDropAt = t;
                tornadoTop = y;
                DropTornado();
                GorillaSuperFx.Flash(tornadoAt + Vector3.up * up, new Color(1f, 0.6f, 0.15f), 1.2f, 0.3f);
                return;
            }
            // Falling: gravity, landing flat on the back.
            float f = Mathf.Clamp01((t - tornadoDropAt) / DropTime);
            HoldAt(tornadoAt, Mathf.Lerp(tornadoTop, 0f, f * f), Quaternion.Slerp(Quaternion.Euler(0f, tornadoSpin, 0f) * Quaternion.Euler(-35f, 0f, 0f), OnBack, f));
            if (f < 1f) return;
            var victim = opponent;
            Vector3 spot = ClampToArena(victim.transform.position);
            victim.LetGo();
            victim.transform.position = spot;
            if (victim.body != null) victim.body.localPosition = Vector3.zero;
            victim.TakeHit(7f * Strength * power, true, 0.5f, transform.position, special: true, force: 7f);
            // Already lying down when the knockdown starts, so they don't stand up first just to fall.
            if (!victim.IsKO && victim.Current == victim.moves.knockdown)
            {
                victim.anim.Skip(0.6f);
                victim.moveElapsed = victim.moveDuration * 0.6f;
            }
            victim.burnUntil = GorillaClock.time + 2f;
            GorillaSuperFx.Crater(spot, 0.7f);
            GorillaSuperFx.Puff(spot + Vector3.up * 0.3f, new Color(0.2f, 0.17f, 0.15f, 0.5f), 1.2f, 0.9f); // smoke off them as they hit
            Hitstop(0.1f);
            victim.Hitstop(0.1f);
            WildHit?.Invoke(spot + Vector3.up * 0.3f, ++wildCount);
            EndWild();
        }

        private static Texture2D ribbonTex;
        /// White, bright down the middle of the ribbon and fading to clear at both edges.
        private static Texture2D RibbonTex()
        {
            if (ribbonTex != null) return ribbonTex;
            ribbonTex = new Texture2D(4, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 32; y++)
            {
                float d = Mathf.Abs(y / 31f - 0.5f) * 2f, a = Mathf.Clamp01(1f - d); a *= a;
                for (int x = 0; x < 4; x++) ribbonTex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            ribbonTex.Apply();
            return ribbonTex;
        }

        /// The fire stops feeding and what's left burns out over a second instead of vanishing.
        private void DropTornado()
        {
            if (tornado == null) return;
            foreach (var ps in tornado.GetComponentsInChildren<ParticleSystem>()) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            Destroy(tornado, 1.4f);
            tornado = null;
        }
    }
}
