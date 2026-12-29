using UnityEngine;

namespace Bubba.Gorilla
{
    /// Speed Zinc's SUPER! "Pinball Wizard" (Preston 12-27 "let's try it", first version), filmed like a movie: he
    /// spins so fast on the spot that the arena floor flips over like a trapdoor, and they drop into a giant glowing
    /// pinball machine. He's the ball: he smashes them off the bumpers and the flippers while the score races up,
    /// then hits the JACKPOT, and they crash back down into the arena, where the fight goes on.
    /// (It replaced Twister Ride, which is still here, unused.)
    public partial class GorillaFighter
    {
        private const float PbSpin = 0.0f, PbFlip = 0.7f, PbDrop = 1.0f, PbEnd = 9.0f, PbJackpot = 6.6f, PbBack = 7.3f, PbLanded = 7.8f;

        // Their path round the table (its frame: X across, +Z up the table away from the flippers), and when.
        private static readonly float[] PbTimes = { 1.0f, 1.55f, 2.05f, 2.5f, 2.95f, 3.4f, 4.1f, 4.6f, 5.1f, 5.6f, 6.6f };
        private static readonly Vector3[] PbPath =
        {
            new Vector3(0f, 4f, 3f),      // falling in
            // (v2: each bumper hit sits at the bumper's edge, on the side they come from; v1 had them inside it)
            new Vector3(-1.9f, 0f, 6.3f), // bumper 1
            new Vector3(1.6f, 0f, 8.7f),  // bumper 2
            new Vector3(0.65f, 0f, 10.75f),// bumper 3
            new Vector3(-1.5f, 0f, 8.65f),// bumper 1 again
            new Vector3(2f, 0f, 4f),      // the slingshot
            new Vector3(-1.2f, 0f, -7.2f),// down to the left flipper
            new Vector3(-4.5f, 0f, 2f),   // the ramp
            new Vector3(1.75f, 0f, 8.5f), // bumper 2
            new Vector3(1.1f, 0f, -7.2f), // the right flipper
            new Vector3(0f, 0f, 15.2f),   // the JACKPOT target
        };
        private static readonly Vector3[] PbBumpers = { new Vector3(-2.6f, 0f, 7.6f), new Vector3(2.8f, 0f, 9.6f), new Vector3(0f, 0f, 12.1f) };

        private GorillaCutSet pbSet;
        private Transform pbCover, pbFlipL, pbFlipR;
        private TextMesh pbScore;
        private int pbHit, pbScoreNow, pbShot = -1;
        private Vector3 pbFwd, pbFrom;
        private bool pbBack, pbLanded, pbIn;
        private Light[] pbBumpLights;
        private Transform[] pbBumpers;
        private float[] pbBumpHit;
        private Transform pbBall;
        private Light pbBallLight;
        private Vector3 pbBodyScale = Vector3.one;
        private bool pbBodyHidden;
        private static readonly int[] PbBumperOf = { -1, 0, 1, 2, 0, -1, -1, -1, 1, -1, -1 }; // which bumper each hit is

        public bool InPinball => pbIn;

        private Vector3 Pb(Vector3 local) => pbSet != null ? pbSet.At(local.x, local.y, local.z) : superBase + local;

        private void RunPinballSuper()
        {
            if (ShowingOff()) { KeepDown(); return; }
            float t = moveElapsed - wildAt;
            var o = opponent;
            if (Fresh2())
            {
                var cam = Camera.main;
                Vector3 cf = cam != null ? cam.transform.forward : Forward; cf.y = 0f;
                pbFwd = cf.sqrMagnitude > 1e-4f ? cf.normalized : Forward;
                pbFrom = o.transform.position;
                pbHit = 0; pbScoreNow = 0; pbShot = -1; pbBack = pbLanded = pbIn = false; pbSet = null;
                Said?.Invoke(this, "LET'S PLAY A GAME!");
                anim.Play(Clip("Spin", "SpinDash", "Roll", "SpinKick"), true, 2.4f);
            }
            // ----- in the arena: he spins, the floor flips -----
            if (t < PbFlip)
            {
                if (body != null) body.rotation = Quaternion.AngleAxis(t * 2400f, Vector3.up);
                if (t > 0.3f) PbWhirl(transform.position + Vector3.up * 0.3f, 0.3f);
                StPlace(pbFrom, Quaternion.LookRotation(-pbFwd));
                PbShot(1, transform.position - pbFwd * 6f * scale + Vector3.up * 2.2f * scale, Vector3.Lerp(transform.position, pbFrom, 0.5f) + Vector3.up * 0.5f, 52f);
                return;
            }
            if (pbSet == null && t < PbBack) BuildPinball();
            if (t < PbBack)
            {
                pbIn = true;
                // The trapdoor floor flips over on its hinge.
                if (pbCover != null)
                {
                    float k = Mathf.Clamp01((t - PbFlip) / 0.5f);
                    pbCover.localRotation = Quaternion.Euler(-180f * k * k, 0f, 0f);
                    pbCover.gameObject.SetActive(k < 1f);
                }
                PbPlay(t, o);
                return;
            }
            // ----- back in the arena: out of the sky they come, crashing down -----
            if (!pbBack)
            {
                pbBack = true; pbIn = false;
                PbBallForm(false);
                if (pbSet != null) { pbSet.Close(); pbSet = null; }
                Lift(0f);
                if (pose != null) pose.ResetLift(); // feet on the floor (v19 still hung a body height up: see ResetLift)
                anim.Play(Clip("FightIdle", "Idle"), true, 1f); // standing ready (his taunt clip ends in the air and held that pose)
            }
            Vector3 land = ClampToArena(superBase + pbFwd * 1.5f);
            Vector3 me = ClampToArena(superBase - pbFwd * 1.5f);
            transform.position = new Vector3(me.x, 0f, me.z); // on his feet on the arena floor (he was left at table height)
            Lift(0f);
            if (body != null) body.rotation = Quaternion.LookRotation((land - me).sqrMagnitude > 1e-4f ? (land - me).normalized : pbFwd);
            if (t < PbLanded)
            {
                float k = Mathf.Clamp01((t - PbBack) / (PbLanded - PbBack));
                StPlace(land + Vector3.up * 16f * (1f - k * k), Quaternion.LookRotation(pbFwd) * Quaternion.Euler(-90f - 500f * k, 0f, 0f));
            }
            else
            {
                if (!pbLanded) { pbLanded = true; Impact(land, 2.2f); LieFlat(o); Said?.Invoke(this, "GAME OVER!"); }
                StPlace(land, Quaternion.LookRotation(pbFwd));
            }
            PbShot(9, land - Vector3.Cross(Vector3.up, pbFwd) * 8.5f - pbFwd * 1.5f + Vector3.up * 1.8f, Vector3.Lerp(land, me, 0.5f) + Vector3.up * 1.2f, 52f); // both of them, heads in
            if (t < PbEnd) return;
            HasSuperShot = false;
            Finish(10f);
            KeepDown();
        }

        /// v2: on the table he IS the ball: his body is hidden and a glowing blue ball with a light trail plays instead
        /// (v1's spinning fighter read as a blur, not a ball).
        private void PbBallForm(bool on)
        {
            if (body == null || on == pbBodyHidden) return;
            if (on) { pbBodyScale = body.localScale; body.localScale = pbBodyScale * 0.001f; }
            else body.localScale = pbBodyScale;
            pbBodyHidden = on;
        }

        private void PbWhirl(Vector3 at, float size) => GorillaSuperFx.Puff(at, new Color(0.4f, 0.6f, 1f, 0.5f), size * 3f, 0.4f);

        private void BuildPinball()
        {
            pbSet = GorillaCutSet.Open("Giant pinball machine", superBase, pbFwd);
            var s = pbSet;
            s.Sky = new Color(0.02f, 0.01f, 0.05f); s.FogColor = new Color(0.04f, 0.02f, 0.08f); s.FogStart = 20f; s.FogEnd = 80f;
            s.Ambient = new Color(0.4f, 0.35f, 0.5f);
            // The playfield: a long dark table, glowing lanes, rails, posts, the flippers, the bumpers, the backglass.
            s.Part(PrimitiveType.Cube, "Playfield", new Color(0.08f, 0.06f, 0.16f), new Vector3(0f, -0.1f, 4f), new Vector3(12f, 0.2f, 26f));
            for (int i = 0; i < 9; i++)
                s.Part(PrimitiveType.Cube, "Lane light", i % 2 == 0 ? new Color(1f, 0.2f, 0.6f) : new Color(0.2f, 0.9f, 1f), new Vector3(-4f + i, 0.01f, -2f + (i % 3) * 3f), new Vector3(0.35f, 0.02f, 0.9f), new Vector3(0f, 20f * (i - 4), 0f), glow: true);
            for (int i = 0; i < 18; i++)
            {
                float a = i / 17f;
                s.Part(PrimitiveType.Sphere, "Star light", Color.Lerp(new Color(1f, 0.8f, 0.2f), new Color(1f, 0.3f, 0.8f), a), new Vector3(Mathf.Sin(a * 9f) * 4.5f, 0.02f, -6f + a * 20f), new Vector3(0.45f, 0.02f, 0.45f), glow: true);
            }
            // Walls (chrome rails, neon tops).
            s.Part(PrimitiveType.Cube, "Rail", new Color(0.75f, 0.78f, 0.85f), new Vector3(-6.1f, 0.5f, 4f), new Vector3(0.25f, 1f, 26f), metal: 0.9f);
            s.Part(PrimitiveType.Cube, "Rail", new Color(0.75f, 0.78f, 0.85f), new Vector3(6.1f, 0.5f, 4f), new Vector3(0.25f, 1f, 26f), metal: 0.9f);
            s.Part(PrimitiveType.Cube, "Neon", new Color(0.2f, 0.9f, 1f), new Vector3(-6.1f, 1.02f, 4f), new Vector3(0.28f, 0.06f, 26f), glow: true);
            s.Part(PrimitiveType.Cube, "Neon", new Color(1f, 0.2f, 0.6f), new Vector3(6.1f, 1.02f, 4f), new Vector3(0.28f, 0.06f, 26f), glow: true);
            s.Part(PrimitiveType.Cube, "Rail top", new Color(0.75f, 0.78f, 0.85f), new Vector3(0f, 0.5f, 17f), new Vector3(12.4f, 1f, 0.25f), metal: 0.9f);
            // Slingshots and the funnel to the flippers.
            s.Part(PrimitiveType.Cube, "Slingshot", new Color(1f, 0.85f, 0.1f), new Vector3(-3.8f, 0.4f, -4.5f), new Vector3(0.4f, 0.8f, 3f), new Vector3(0f, -35f, 0f), glow: true);
            s.Part(PrimitiveType.Cube, "Slingshot", new Color(1f, 0.85f, 0.1f), new Vector3(3.8f, 0.4f, -4.5f), new Vector3(0.4f, 0.8f, 3f), new Vector3(0f, 35f, 0f), glow: true);
            s.Part(PrimitiveType.Cube, "Funnel", new Color(0.6f, 0.62f, 0.7f), new Vector3(-4.8f, 0.4f, -7.5f), new Vector3(0.3f, 0.8f, 3.4f), new Vector3(0f, -55f, 0f), metal: 0.8f);
            s.Part(PrimitiveType.Cube, "Funnel", new Color(0.6f, 0.62f, 0.7f), new Vector3(4.8f, 0.4f, -7.5f), new Vector3(0.3f, 0.8f, 3.4f), new Vector3(0f, 55f, 0f), metal: 0.8f);
            pbFlipL = new GameObject("Flipper L pivot").transform; pbFlipL.SetParent(s.transform, false); pbFlipL.localPosition = new Vector3(-3.4f, 0.3f, -8.4f);
            pbFlipR = new GameObject("Flipper R pivot").transform; pbFlipR.SetParent(s.transform, false); pbFlipR.localPosition = new Vector3(3.4f, 0.3f, -8.4f);
            s.Part(PrimitiveType.Capsule, "Flipper", Color.white, new Vector3(1.4f, 0f, 0f), new Vector3(0.6f, 1.5f, 0.6f), new Vector3(0f, 0f, 90f), pbFlipL, metal: 0.3f);
            s.Part(PrimitiveType.Capsule, "Flipper", Color.white, new Vector3(-1.4f, 0f, 0f), new Vector3(0.6f, 1.5f, 0.6f), new Vector3(0f, 0f, 90f), pbFlipR, metal: 0.3f);
            pbBumpLights = new Light[PbBumpers.Length];
            pbBumpers = new Transform[PbBumpers.Length];
            pbBumpHit = new float[PbBumpers.Length];
            for (int i = 0; i < pbBumpHit.Length; i++) pbBumpHit[i] = -9f;
            Color[] bc = { new Color(1f, 0.2f, 0.3f), new Color(0.2f, 0.6f, 1f), new Color(0.3f, 1f, 0.4f) };
            for (int i = 0; i < PbBumpers.Length; i++)
            {
                var b = PbBumpers[i];
                // Each bumper on its own root, so a hit can make it jump (scale pop).
                var root = new GameObject("Bumper root").transform; root.SetParent(s.transform, false); root.localPosition = b;
                pbBumpers[i] = root;
                s.Part(PrimitiveType.Cylinder, "Bumper", bc[i], new Vector3(0f, 0.55f, 0f), new Vector3(1.8f, 0.55f, 1.8f), default, root, glow: true);
                s.Part(PrimitiveType.Cylinder, "Bumper cap", Color.white, new Vector3(0f, 1.12f, 0f), new Vector3(1.9f, 0.05f, 1.9f), default, root, glow: true);
                s.Part(PrimitiveType.Cylinder, "Bumper skirt", new Color(0.9f, 0.9f, 0.95f), new Vector3(0f, 0.05f, 0f), new Vector3(2.3f, 0.05f, 2.3f), default, root, metal: 0.8f);
                pbBumpLights[i] = s.Lamp(b + new Vector3(0f, 2f, 0f), bc[i], 8f, 1.5f);
            }
            s.Part(PrimitiveType.Cube, "Jackpot target", new Color(1f, 0.85f, 0.2f), new Vector3(0f, 0.8f, 16.6f), new Vector3(3f, 1.6f, 0.3f), glow: true);
            s.Words("JACKPOT", new Vector3(0f, 0.85f, 16.4f), Vector3.zero, 0.09f, new Color(0.6f, 0.05f, 0.2f));
            // The backglass: a tall lit board at the top of the table with the score.
            s.Part(PrimitiveType.Cube, "Backglass", new Color(0.12f, 0.05f, 0.2f), new Vector3(0f, 5f, 18f), new Vector3(12.5f, 9f, 0.6f));
            s.Part(PrimitiveType.Cube, "Backglass art", new Color(0.25f, 0.5f, 1f), new Vector3(0f, 6.5f, 17.65f), new Vector3(10f, 3.5f, 0.05f), glow: true);
            s.Words("SPEED ZINC", new Vector3(0f, 6.5f, 17.6f), Vector3.zero, 0.22f, new Color(1f, 0.9f, 0.2f));
            pbScore = s.Words("000000", new Vector3(0f, 3.2f, 17.6f), Vector3.zero, 0.18f, new Color(1f, 0.4f, 0.1f));
            s.Part(PrimitiveType.Cube, "Score panel", new Color(0.02f, 0.02f, 0.02f), new Vector3(0f, 3.2f, 17.68f), new Vector3(7f, 1.3f, 0.05f));
            // The trapdoor floor that flips over (looks like the arena floor), hinged at its far edge.
            var hinge = new GameObject("Trapdoor hinge").transform; hinge.SetParent(s.transform, false); hinge.localPosition = new Vector3(0f, 0.02f, 10f);
            s.Part(PrimitiveType.Cube, "Trapdoor floor", new Color(0.55f, 0.45f, 0.32f), new Vector3(0f, 0f, -10f), new Vector3(20f, 0.15f, 20f), default, hinge);
            pbCover = hinge;
            // Light: purple over the table, warm on the backglass.
            s.Lamp(new Vector3(0f, 10f, 2f), new Color(0.75f, 0.6f, 1f), 40f, 2.2f);
            s.Lamp(new Vector3(0f, 5f, 12f), new Color(1f, 0.8f, 0.6f), 20f, 1.4f);
            s.Lamp(new Vector3(0f, 4f, -6f), new Color(0.6f, 0.8f, 1f), 18f, 1.4f); // the flipper end was too dark to read
            // Him as the ball.
            pbBall = s.Part(PrimitiveType.Sphere, "Zinc ball", new Color(0.55f, 0.85f, 1f), new Vector3(0f, 6f, -2f), Vector3.one * 1.1f, glow: true);
            var core = s.Part(PrimitiveType.Sphere, "Zinc ball core", Color.white, Vector3.zero, Vector3.one * 0.7f, default, pbBall, glow: true);
            // (no stripe: a flat cube band stuck out of the sphere and read as a blue slab in v23)
            var trail = pbBall.gameObject.AddComponent<TrailRenderer>();
            trail.time = 0.22f; trail.minVertexDistance = 0.05f;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(1f, 0f)); // (1 m wide was a big ribbon across the table)
            trail.material = new Material(Shader.Find("Sprites/Default"));
            trail.startColor = new Color(0.5f, 0.85f, 1f, 0.8f); trail.endColor = new Color(0.2f, 0.4f, 1f, 0f);
            pbBallLight = s.Lamp(Vector3.zero, new Color(0.5f, 0.8f, 1f), 6f, 2.5f, pbBall);
        }

        private Vector3 PbVictimAt(float t, out int seg)
        {
            seg = 0;
            if (t <= PbTimes[0]) return PbPath[0];
            for (int i = 0; i < PbTimes.Length - 1; i++)
            {
                if (t < PbTimes[i + 1])
                {
                    seg = i;
                    float k = (t - PbTimes[i]) / (PbTimes[i + 1] - PbTimes[i]);
                    Vector3 p = Vector3.Lerp(PbPath[i], PbPath[i + 1], i == 0 ? k * k : k);
                    p.y = i == 0 ? Mathf.Lerp(4f, 0f, k * k) : 0.8f * Mathf.Sin(k * Mathf.PI);
                    return p;
                }
            }
            seg = PbTimes.Length - 1;
            return PbPath[PbPath.Length - 1] + Vector3.up * Mathf.Min(14f, (t - PbJackpot) * 25f);
        }

        private void PbPlay(float t, GorillaFighter o)
        {
            Vector3 v = PbVictimAt(t, out int seg);
            // Each time they reach a point: a hit (bumper flash, score, a blow).
            while (pbHit < PbTimes.Length - 1 && t >= PbTimes[pbHit + 1])
            {
                pbHit++;
                Vector3 at = Pb(PbPath[pbHit]) + Vector3.up * 0.8f;
                bool jackpot = pbHit == PbTimes.Length - 1;
                int bi = PbBumperOf[Mathf.Min(pbHit, PbBumperOf.Length - 1)];
                if (bi >= 0 && pbBumpHit != null) pbBumpHit[bi] = t;
                WildDamage(jackpot ? 4f : 1.5f, at);
                GorillaSuperFx.Flash(at, jackpot ? new Color(1f, 0.85f, 0.2f) : new Color(0.4f, 0.8f, 1f), jackpot ? 4f : 1.8f, 0.2f);
                SuperImpact?.Invoke(this, at, jackpot ? 2f : 0.9f, new Color(0.4f, 0.8f, 1f));
                Hitstop(jackpot ? 0.14f : 0.05f);
                pbScoreNow += jackpot ? 1000000 : 25000 * pbHit;
                if (pbScore != null) pbScore.text = pbScoreNow.ToString("000000");
                o.anim.Play(o.anim.Has("Thrown") ? "Thrown" : "HitHead", false, 1.3f);
                if (jackpot) { Said?.Invoke(this, "JACKPOT!"); SuperSlowMo?.Invoke(0.3f, 0.4f); }
                else if (pbHit == 1) Said?.Invoke(this, "BING!");
                else if (pbHit == 3) Said?.Invoke(this, "BING BONG!");
                else if (pbHit == 6 || pbHit == 9) Said?.Invoke(this, "FLIPPER!");
            }
            // Bumpers pulse; flippers kick when they reach them.
            if (pbBumpLights != null)
                for (int i = 0; i < pbBumpLights.Length; i++)
                {
                    float hit = pbBumpHit != null ? Mathf.Clamp01(1f - (t - pbBumpHit[i]) / 0.3f) : 0f;
                    if (pbBumpLights[i] != null) pbBumpLights[i].intensity = 1.5f + 1.5f * Mathf.Abs(Mathf.Sin(t * 6f + i)) + 6f * hit;
                    if (pbBumpers != null && pbBumpers[i] != null) pbBumpers[i].localScale = new Vector3(1f + 0.25f * hit, 1f - 0.2f * hit, 1f + 0.25f * hit);
                }
            float flipL = Mathf.Clamp01(1f - Mathf.Abs(t - PbTimes[6]) * 6f), flipR = Mathf.Clamp01(1f - Mathf.Abs(t - PbTimes[9]) * 6f);
            if (pbFlipL != null) pbFlipL.localRotation = Quaternion.Euler(0f, -25f + 55f * flipL, 0f);
            if (pbFlipR != null) pbFlipR.localRotation = Quaternion.Euler(0f, 25f - 55f * flipR, 0f);
            // Them: tumbling round the table.
            Vector3 dir = (PbPath[Mathf.Min(seg + 1, PbPath.Length - 1)] - PbPath[seg]); dir.y = 0f;
            Vector3 wdir = pbSet != null ? pbSet.transform.TransformDirection(dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector3.forward) : pbFwd;
            StPlace(Pb(v), Quaternion.LookRotation(-wdir) * Quaternion.Euler(-60f - 720f * t, 0f, 0f));
            // Him: the ball, a spinning blue blur, arriving just behind them at every hit.
            Vector3 me = Pb(PbVictimAt(Mathf.Max(PbTimes[0], t - 0.18f), out _)) - wdir * 1.1f;
            transform.position = new Vector3(me.x, transform.position.y, me.z);
            Lift(Mathf.Max(0f, me.y - transform.position.y) + 0.3f);
            PbBallForm(true);
            if (pbBall != null)
            {
                pbBall.position = new Vector3(me.x, Mathf.Max(me.y, Pb(Vector3.zero).y) + 0.55f, me.z);
                pbBall.rotation = Quaternion.LookRotation(wdir) * Quaternion.Euler(t * 1400f, 0f, 0f);
            }
            // Shots: the trapdoor from above; down the table; the bumpers close; the flipper low; the jackpot.
            // v2: close, moving shots that follow them round the table (v1's fixed wides made them tiny on a dark table).
            Vector3 vw = Pb(v) + Vector3.up * 0.8f;
            if (t < PbDrop + 0.5f) PbShot(2, Pb(new Vector3(0f, 9f, -9f)), Pb(new Vector3(0f, 0f, 4f)), 58f);
            else if (t < PbTimes[5]) PbFollow(3, vw, Pb(new Vector3(v.x * 0.5f - 2.5f, 3.2f, v.z - 5.5f)), 52f);
            else if (t < PbTimes[7]) PbShot(4, Pb(new Vector3(2.5f, 1.3f, -12f)), Vector3.Lerp(Pb(new Vector3(-1f, 0.5f, -5f)), vw, 0.5f), 55f); // low behind the flippers
            else if (t < PbTimes[9] + 0.15f) PbFollow(5, vw, Pb(new Vector3(v.x * 0.5f + 2.5f, 3.2f, v.z - 5.5f)), 52f);
            else
            {
                // Low, looking up the table as they fly at the jackpot; the look stops at the top of the backglass
                // (v23 followed them up into the black above it).
                Vector3 top = Pb(new Vector3(0f, 7f, 16f));
                PbShot(6, Pb(new Vector3(0f, 1.5f, 6f)), vw.y > top.y ? new Vector3(vw.x, top.y, vw.z) : vw, 58f);
            }
        }

        /// A moving shot: the camera glides after `want` and keeps them in the middle.
        private void PbFollow(int id, Vector3 look, Vector3 want, float fov)
        {
            bool cut = id != pbShot;
            Vector3 pos = cut ? want : Vector3.Lerp(SuperShotPos, want, 1f - Mathf.Exp(-6f * Time.deltaTime));
            Vector3 lk = cut ? look : Vector3.Lerp(SuperShotLook, look, 1f - Mathf.Exp(-10f * Time.deltaTime));
            PbShot(id, pos, lk, fov);
        }

        private void PbShot(int id, Vector3 pos, Vector3 look, float fov)
        {
            if (id != pbShot) { pbShot = id; MovieShotId++; }
            HasSuperShot = true;
            SuperShotPos = pos; SuperShotLook = look; SuperShotFov = fov;
            SuperFocus = look;
        }

        private void PinballCleanup()
        {
            pbIn = false;
            PbBallForm(false);
            if (pbSet != null) { pbSet.Close(); pbSet = null; }
        }
    }
}
