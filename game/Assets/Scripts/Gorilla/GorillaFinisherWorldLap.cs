using System.Collections.Generic;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// Lap of the World (Speed Zinc's LIGHTS OUT; Preston 12-27: "around the world and punches them into space"):
    /// he goes so fast he's only a blue streak. The streak whips round them in a spiral until they're spinning and
    /// dizzy, then BOOM: it shoots off over the horizon. Cut to the Earth from space: the streak races once round the
    /// globe. Back in the arena it comes screaming in from behind them with a whole world's run-up: one punch, and
    /// they rocket straight up into space until they twinkle out. Kid-safe: nobody gets hurt, they just fly away.
    /// Filmed like a movie: its own shots, hard cuts.
    public partial class GorillaFinisher
    {
        // Beats (game seconds into the finisher).
        private const float LapBlur = 0.35f, LapWrap = 1.35f, LapBoom = 2.25f, LapGlobe = 2.95f, LapBack = 5.15f;
        private const float LapSkid = 5.65f, LapTwinkle = 7.05f, LapProud = 7.35f, LapEnd = 8.9f;

        private Transform lapStreak, lapGlobe, lapSpace;
        private TrailRenderer lapTrail;
        private readonly List<Renderer> lapHiddenWinner = new List<Renderer>();
        private Vector3 lapFwd, lapSide, lapHome, lapFar, lapBackFrom;
        private int lapStep;
        private bool lapFogWas, lapFogSaved, lapMoved;
        private Vector3 lapMovedPos;
        private Quaternion lapMovedRot;
        private float lapSpin;
        private bool lapWinnerMoved;
        private Vector3 lapWinnerPos, lapPunchAt, lapUpFrom;
        private Quaternion lapWinnerRot;

        private static readonly Color LapBlue = new Color(0.25f, 0.65f, 1f);
        private static readonly Vector3 LapSpaceAt = new Vector3(0f, -900f, 0f); // far from everything: nothing else in view

        private void BeginWorldLap()
        {
            lapStep = 0; lapSpin = 0f; lapMoved = false; lapFogSaved = false;
            var cam = Camera.main;
            Vector3 f = cam != null ? cam.transform.forward : Vector3.forward;
            f.y = 0f;
            lapFwd = f.sqrMagnitude > 1e-4f ? f.normalized : Vector3.forward;
            lapSide = Vector3.Cross(Vector3.up, lapFwd);
            lapHome = winner != null ? winner.transform.position : spot - lapSide * 2.5f * S;
            lapHome.y = 0f;
            lapFar = spot + lapFwd * 140f + Vector3.up * 8f;          // over the horizon, away from us
            Vector3 toThem = spot - lapHome; toThem.y = 0f;
            toThem = toThem.sqrMagnitude > 1e-4f ? toThem.normalized : lapSide;
            lapPunchAt = spot - toThem * 1.05f * Mathf.Max(1f, winner != null ? winner.scale : 1f); // where he lands the punch
            lapBackFrom = lapPunchAt - toThem * 90f + Vector3.up * 1.2f;  // with a whole world's run-up

            // The streak: a glowing head with a long blue trail.
            lapStreak = Shape(PrimitiveType.Sphere, "Zinc streak", new Color(0.85f, 0.95f, 1f, 1f));
            lapStreak.localScale = Vector3.one * 0.2f * S;
            lapStreak.position = lapHome + Vector3.up * 0.9f * S;
            lapTrail = lapStreak.gameObject.AddComponent<TrailRenderer>();
            lapTrail.time = 0.35f;
            lapTrail.minVertexDistance = 0.05f;
            lapTrail.widthMultiplier = 0.2f * S;
            lapTrail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.15f, 0.7f), new Keyframe(1f, 0f));
            lapTrail.material = Mat(Color.white);
            lapTrail.startColor = new Color(0.85f, 0.95f, 1f, 0.95f);
            lapTrail.endColor = new Color(LapBlue.r, LapBlue.g, LapBlue.b, 0f);
            lapTrail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lapTrail.emitting = false;

            BuildLapGlobe();
            victim.HoldPose(false);
            winner?.FinisherMove(1.4f, "Taunt", "FightIdle", "Idle");
            winner?.Announce("CATCH ME IF YOU CAN!");
        }

        /// The Earth from space, far below the arena: a blue globe with green land, white poles, stars behind.
        private void BuildLapGlobe()
        {
            lapSpace = new GameObject("Lap space").transform;
            lapSpace.position = LapSpaceAt;
            made.Add(lapSpace.gameObject);
            var sky = Shape(PrimitiveType.Sphere, "Space", new Color(0.01f, 0.01f, 0.03f, 1f));
            sky.SetParent(lapSpace, false); sky.localScale = Vector3.one * 160f;
            var rnd = new System.Random(5);
            for (int i = 0; i < 90; i++)
            {
                var st = Shape(PrimitiveType.Quad, "Star", new Color(1f, 1f, 1f, 0.6f + 0.4f * (float)rnd.NextDouble()));
                st.SetParent(lapSpace, false);
                Vector3 d = new Vector3((float)rnd.NextDouble() * 2f - 1f, (float)rnd.NextDouble() * 2f - 1f, (float)rnd.NextDouble() * 0.8f + 0.2f).normalized;
                st.localPosition = d * 75f;
                st.localRotation = Quaternion.LookRotation(d);
                st.localScale = Vector3.one * (0.15f + 0.25f * (float)rnd.NextDouble());
            }
            lapGlobe = new GameObject("Globe").transform;
            lapGlobe.SetParent(lapSpace, false);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.transform.SetParent(lapSpace, false);
            sun.transform.localRotation = Quaternion.Euler(18f, -55f, 0f);
            sun.type = LightType.Directional; sun.intensity = 1.6f; sun.color = new Color(1f, 0.97f, 0.9f);
            var sea = Shape(PrimitiveType.Sphere, "Sea", new Color(0.12f, 0.35f, 0.75f, 1f));
            sea.SetParent(lapGlobe, false); sea.localScale = Vector3.one * 20f;
            var glow = Shape(PrimitiveType.Sphere, "Air", new Color(0.45f, 0.75f, 1f, 0.18f));
            glow.SetParent(lapGlobe, false); glow.localScale = Vector3.one * 21.2f;
            // Rough continents: flattened green blobs on the surface (a toy globe, not a map).
            Vector2[] land = { new Vector2(-100f, 45f), new Vector2(-60f, -15f), new Vector2(20f, 50f), new Vector2(20f, 5f), new Vector2(90f, 50f), new Vector2(130f, -25f), new Vector2(-40f, 72f), new Vector2(100f, 25f), new Vector2(-75f, 20f) };
            float[] size = { 6.5f, 5f, 4.5f, 6f, 7.5f, 4f, 3.5f, 4.5f, 2.5f };
            for (int i = 0; i < land.Length; i++)
            {
                var g = Shape(PrimitiveType.Sphere, "Land", i == 6 ? new Color(0.92f, 0.95f, 1f, 1f) : new Color(0.25f + 0.05f * (i % 3), 0.62f, 0.25f, 1f));
                g.SetParent(lapGlobe, false);
                Vector3 n = Quaternion.Euler(-land[i].y, land[i].x, 0f) * Vector3.forward;
                g.localPosition = n * 9.75f;
                g.localRotation = Quaternion.LookRotation(n);
                g.localScale = new Vector3(size[i], size[i] * 0.8f, 0.9f);
            }
            foreach (float pole in new[] { 1f, -1f })
            {
                var p = Shape(PrimitiveType.Sphere, "Ice cap", new Color(0.95f, 0.97f, 1f, 1f));
                p.SetParent(lapGlobe, false); p.localPosition = Vector3.up * 9.6f * pole; p.localScale = new Vector3(7f, 1.4f, 7f);
            }
            // Swirls of cloud over it all.
            var crnd = new System.Random(9);
            for (int i = 0; i < 22; i++)
            {
                var c = Shape(PrimitiveType.Sphere, "Cloud", Color.white);
                c.SetParent(lapGlobe, false);
                Vector3 n = Quaternion.Euler((float)crnd.NextDouble() * 140f - 70f, (float)crnd.NextDouble() * 360f, 0f) * Vector3.forward;
                c.localPosition = n * 10.05f;
                c.localRotation = Quaternion.LookRotation(n) * Quaternion.Euler(0f, 0f, (float)crnd.NextDouble() * 180f);
                float w = 1.5f + (float)crnd.NextDouble() * 3.5f;
                c.localScale = new Vector3(w, w * 0.3f, 0.25f);
            }
            // Real light and shade on the planet: sea, land, ice and clouds lit by the sun (the stars and the air stay glowing).
            foreach (Transform part in lapGlobe)
            {
                if (part.name == "Air") continue;
                var r = part.GetComponent<Renderer>();
                if (r == null) continue;
                Color c = r.sharedMaterial.color;
                r.sharedMaterial = LapLit(c, part.name == "Sea" ? 0.75f : 0.15f);
            }
            lapSpace.gameObject.SetActive(false);
        }

        private static Material LapLit(Color c, float smooth)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null || UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline == null) shader = Shader.Find("Standard");
            var m = new Material(shader) { color = c };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smooth);
            return m;
        }

        /// Where the streak is at t (it is Zinc, too fast to see).
        private Vector3 LapStreakAt(float t)
        {
            Vector3 mid = spot + Vector3.up * 0.6f * S;
            if (t < LapBlur) return lapHome + Vector3.up * 0.9f * S;
            if (t < LapWrap)
            {
                // Round and round them, low and fast.
                float a = (t - LapBlur) * 2.2f * 360f;
                Vector3 r = Quaternion.AngleAxis(a, Vector3.up) * (-lapFwd) * 3.2f * S;
                float come = Mathf.Clamp01((t - LapBlur) / 0.15f);
                return Vector3.Lerp(lapHome + Vector3.up * 0.9f * S, mid + r, come);
            }
            if (t < LapBoom)
            {
                // Spiralling in and up round them: the trail wraps them up.
                float k = (t - LapWrap) / (LapBoom - LapWrap);
                float a = (LapWrap - LapBlur) * 2.2f * 360f + k * 3.2f * 360f;
                Vector3 r = Quaternion.AngleAxis(a, Vector3.up) * (-lapFwd) * Mathf.Lerp(3.2f, 0.9f, k) * S;
                return spot + r + Vector3.up * Mathf.Lerp(0.6f, 2.2f, k) * S;
            }
            if (t < LapGlobe)
            {
                // Off over the horizon, faster and faster.
                float k = (t - LapBoom) / (LapGlobe - LapBoom);
                return Vector3.Lerp(spot + Vector3.up * 1.4f * S, lapFar, k * k);
            }
            if (t < LapBack) return lapFar;
            if (t < LapSkid)
            {
                // Screaming back in from behind us and down to where he started.
                float k = (t - LapBack) / (LapSkid - LapBack);
                float e = 1f - (1f - k) * (1f - k);
                return Vector3.Lerp(lapBackFrom, lapPunchAt + Vector3.up * 0.9f * S, e);
            }
            return lapPunchAt + Vector3.up * 0.9f * S;
        }

        /// The globe shot: the streak once round the world (tilted orbit), from u = 0 to 1.
        private Vector3 LapOrbit(float u)
        {
            float a = Mathf.Lerp(-110f, 250f, u);
            Vector3 p = new Vector3(Mathf.Sin(a * Mathf.Deg2Rad), 0f, -Mathf.Cos(a * Mathf.Deg2Rad)) * 11.2f;
            return LapSpaceAt + Quaternion.Euler(0f, 0f, 22f) * p;
        }

        private void SetWinnerSeen(bool seen)
        {
            if (winner == null) return;
            if (!seen)
            {
                if (lapHiddenWinner.Count > 0) return;
                foreach (var r in winner.GetComponentsInChildren<Renderer>())
                    if (r.enabled && !(r is ParticleSystemRenderer) && !(r is TrailRenderer)) { r.enabled = false; lapHiddenWinner.Add(r); }
            }
            else
            {
                foreach (var r in lapHiddenWinner) if (r != null) r.enabled = true;
                lapHiddenWinner.Clear();
            }
        }

        /// Everything back (Restore calls this too).
        private void ReleaseWorldLap()
        {
            SetWinnerSeen(true);
            if (lapFogSaved) { RenderSettings.fog = lapFogWas; lapFogSaved = false; }
        }

        private void WorldLap(float t)
        {
            if (lapStreak == null) return;
            bool inSpace = t >= LapGlobe && t < LapBack;
            if (lapSpace != null && lapSpace.gameObject.activeSelf != inSpace)
            {
                lapSpace.gameObject.SetActive(inSpace);
                // No arena fog out in space.
                if (inSpace && !lapFogSaved) { lapFogWas = RenderSettings.fog; lapFogSaved = true; RenderSettings.fog = false; }
                if (!inSpace && lapFogSaved) { RenderSettings.fog = lapFogWas; lapFogSaved = false; }
                lapTrail.Clear();
            }
            if (inSpace)
            {
                lapGlobe.localRotation = Quaternion.Euler(0f, (t - LapGlobe) * 18f, 0f);
                lapStreak.position = LapOrbit(Mathf.Clamp01((t - LapGlobe - 0.15f) / (LapBack - LapGlobe - 0.35f)));
                lapStreak.localScale = Vector3.one * 0.55f;
                lapTrail.widthMultiplier = 0.6f;
                lapTrail.time = 0.6f;
            }
            else
            {
                Vector3 was = lapStreak.position;
                lapStreak.position = LapStreakAt(t);
                lapStreak.localScale = Vector3.one * 0.2f * S;
                lapTrail.widthMultiplier = 0.2f * S;
                lapTrail.time = 0.45f;
                if (lapStep >= 1 && t < LapSkid && GorillaClock.frame % 2 == 0 && (lapStreak.position - was).sqrMagnitude > 0.0004f)
                    GorillaSuperFx.Puff(was, new Color(LapBlue.r, LapBlue.g, LapBlue.b, 0.35f), 0.5f * S, 0.4f);
            }
            bool streak = lapStep >= 1 && lapStep < 6;
            lapStreak.gameObject.SetActive(streak || inSpace);
            lapTrail.emitting = streak || inSpace;

            if (lapStep == 0 && t > LapBlur)
            {
                lapStep = 1;
                // Gone in a blink: a puff and a blue flash where he stood.
                SetWinnerSeen(false);
                GorillaSuperFx.Flash(lapHome + Vector3.up * 0.9f * S, LapBlue, 1.2f * S, 0.25f);
                Burst(lapHome + Vector3.up * 0.2f, 30, Dust, new Color(0.45f, 0.4f, 0.33f), 3f, 0.4f, 0.4f, false, 0.8f);
                lapTrail.Clear();
            }
            if (lapStep == 1 && t > LapWrap)
            {
                lapStep = 2;
                if (victim.anim.Has("Dizzy")) victim.anim.Play("Dizzy", true, 1.6f);
            }
            if (lapStep == 2 && t > LapBoom)
            {
                lapStep = 3;
                // BOOM: a ring of light and he's off over the horizon, leaving them spinning on the spot.
                Vector3 at = spot + Vector3.up * 1.4f * S;
                GorillaSuperFx.Flash(at, Color.white, 2f * S, 0.35f);
                GorillaSuperFx.Ring(spot + Vector3.up * 0.1f, LapBlue, 2.2f * S, 0.6f);
                Burst(spot + Vector3.up * 0.2f, 60, Dust, new Color(0.45f, 0.4f, 0.33f), 5f, 0.6f, 0.4f, false, 1.1f);
                winner?.Announce("BE RIGHT BACK!");
            }
            if (lapStep == 3 && t > LapBack)
            {
                lapStep = 4;
                lapTrail.Clear();
            }
            if (lapStep == 4 && t > LapSkid)
            {
                lapStep = 5;
                // Out of the streak, a whole world's run-up into one punch: they rocket straight up.
                SetWinnerSeen(true);
                lapStreak.gameObject.SetActive(false);
                winner?.FinisherMove(1.6f, "Uppercut", "PowerPunch", "Hook", "Cross");
                Vector3 hit = spot + Vector3.up * 1.1f * S;
                GorillaSuperFx.Flash(hit, Color.white, 3f * S, 0.35f);
                GorillaSuperFx.Ring(hit, LapBlue, 2f * S, 0.5f);
                GorillaSuperFx.Ring(spot + Vector3.up * 0.1f, Color.white, 2.6f * S, 0.6f);
                Burst(spot + Vector3.up * 0.2f, 70, Dust, new Color(0.45f, 0.4f, 0.33f), 6f, 0.6f, 0.4f, false, 1.2f);
                lapUpFrom = victim.transform.position;
                if (victim.anim.Has("Thrown")) victim.anim.Play("Thrown", false, 1f);
                winner?.Announce("LAP OF THE WORLD!");
            }
            if (lapStep == 5 && GorillaClock.frame % 2 == 0)
                GorillaSuperFx.Puff(LapUp(t - LapSkid), new Color(0.85f, 0.95f, 1f, 0.7f), (0.6f + 0.6f * (t - LapSkid)) * S, 0.9f);
            if (lapStep == 5 && t > LapTwinkle)
            {
                lapStep = 6;
                Hide();
                TrebSparkle(LapUp(LapTwinkle - LapSkid)); // gone into space
            }
            if (lapStep == 6 && t > LapProud)
            {
                lapStep = 7;
                winner?.FinisherMove(1f, "Taunt", "Idle");
                winner?.Announce("TOO SLOW!");
            }
        }

        /// After the pose: lifts and spins them inside the spiral, keeps the winner facing us at the end, films it.
        private void WorldLapLate(float t)
        {
            if (t > LapWrap && t < LapSkid && !hidden)
            {
                // Spun round and round by the spiral (still turning, slower, while he's away).
                float k = Mathf.Clamp01((t - LapWrap) / (LapBoom - LapWrap));
                lapSpin += (t < LapBoom ? Mathf.Lerp(200f, 1100f, k) : Mathf.Lerp(900f, 120f, Mathf.Clamp01((t - LapBoom) / 1.5f))) * Time.deltaTime;
                lapMovedPos = victim.transform.position; lapMovedRot = victim.transform.rotation; lapMoved = true;
                victim.transform.rotation = Quaternion.AngleAxis(lapSpin, Vector3.up) * victim.transform.rotation;
            }
            if (t >= LapSkid && !hidden)
            {
                // Straight up into space, tumbling.
                float u = t - LapSkid;
                lapMovedPos = victim.transform.position; lapMovedRot = victim.transform.rotation; lapMoved = true;
                Vector3 pivot = victim.transform.position + Vector3.up * victim.height * 0.5f;
                Quaternion q = Quaternion.AngleAxis(-400f * u, lapSide);
                victim.transform.rotation = q * victim.transform.rotation;
                victim.transform.position = pivot + q * (victim.transform.position - pivot);
                victim.transform.position += LapUp(u) - lapUpFrom;
            }
            if (t >= LapSkid && winner != null)
            {
                lapWinnerPos = winner.transform.position; lapWinnerRot = winner.transform.rotation; lapWinnerMoved = true;
                winner.transform.position = new Vector3(lapPunchAt.x, winner.transform.position.y, lapPunchAt.z);
                if (winner.body != null)
                {
                    Vector3 to = t < LapProud ? spot - lapPunchAt : LapProudCam() - lapPunchAt; to.y = 0f;
                    if (to.sqrMagnitude > 1e-4f) winner.body.rotation = Quaternion.LookRotation(to.normalized);
                }
            }
            WorldLapShot(t);
        }

        private void UnmoveLapVictim()
        {
            if (lapWinnerMoved && winner != null) winner.transform.SetPositionAndRotation(lapWinnerPos, lapWinnerRot);
            lapWinnerMoved = false;
            if (!lapMoved || victim == null) return;
            lapMoved = false;
            victim.transform.SetPositionAndRotation(lapMovedPos, lapMovedRot);
        }

        /// Their flight after the punch: up and a little away, fast, into the night.
        private Vector3 LapUp(float u) => lapUpFrom + Vector3.up * (7f * u + 40f * u * u) + lapFwd * 6f * u; // eases off the floor, then rockets

        private Vector3 LapProudCam()
        {
            float h = winner != null ? winner.height : 1.85f;
            return lapPunchAt - lapFwd * h * 1.7f + lapSide * h * 0.5f + Vector3.up * h * 0.62f;
        }

        private void WorldLapShot(float t)
        {
            ShotFov = 0f;
            if (t > LapEnd) { HasShot = false; return; }
            Vector3 mid = Vector3.Lerp(lapHome, spot, 0.5f);
            if (t < LapWrap)
            {
                // Wide and low from the front: him, then only a streak racing round them.
                ShotFov = 46f;
                ShotPos = mid - lapFwd * 8.5f * S + lapSide * 1.5f * S + Vector3.up * 1.6f * S;
                ShotLook = mid + Vector3.up * 1f * S;
            }
            else if (t < LapBoom)
            {
                // Close and low on them, looking up: the spiral wraps them and lifts them.
                ShotFov = 40f;
                ShotPos = spot - lapFwd * 4.6f * S + lapSide * 2.2f * S + Vector3.up * 0.5f * S;
                ShotLook = spot + Vector3.up * 1.5f * S;
            }
            else if (t < LapGlobe)
            {
                // From behind and low: the streak shoots off over the horizon.
                ShotFov = 44f;
                ShotPos = spot - lapFwd * 6f * S + Vector3.up * 1.1f * S;
                ShotLook = spot + lapFwd * 40f + Vector3.up * 4f;
            }
            else if (t < LapBack)
            {
                // Space: the Earth, and the streak racing round it.
                ShotFov = 40f;
                ShotPos = LapSpaceAt + new Vector3(0f, 6f, -34f);
                ShotLook = LapSpaceAt;
            }
            else if (t < LapSkid + 0.15f)
            {
                // Back home, side on and low: still spinning, and in screams the streak... the punch.
                ShotFov = 44f;
                Vector3 m = Vector3.Lerp(lapPunchAt, spot, 0.5f);
                ShotPos = m - lapFwd * 6.5f * S + Vector3.up * 0.9f * S;
                ShotLook = m + Vector3.up * 1.2f * S;
            }
            else if (t < LapProud)
            {
                // From the floor beside him, looking straight up: away they go into space.
                ShotFov = 50f;
                ShotPos = spot - lapFwd * 3.5f * S + lapSide * 1.5f * S + Vector3.up * 0.4f * S;
                ShotLook = Vector3.Lerp(spot + Vector3.up * 3f * S, LapUp(Mathf.Min(t, LapTwinkle) - LapSkid), 0.85f);
            }
            else
            {
                // Close on him, pleased with himself, the empty arena behind.
                ShotFov = 34f;
                ShotPos = LapProudCam();
                ShotLook = lapPunchAt + Vector3.up * (winner != null ? winner.height * 0.6f : 1.1f);
            }
            HasShot = true;
        }
    }
}
