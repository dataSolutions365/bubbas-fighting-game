using System.Collections.Generic;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// Lap of the World (Speed Zinc's LIGHTS OUT, first version, from the idea list): he goes so fast he's only a
    /// blue streak. The streak whips round them, wraps them up in a spiral and lifts them off their feet, then BOOM:
    /// streak and opponent blast off over the horizon. Cut to the Earth from space: the streak races once round the
    /// globe. Back in the arena the streak comes screaming in from the other side and skids to a stop: it's Zinc,
    /// alone. Somewhere far off, a twinkle. Kid-safe: nobody gets hurt, they're just dropped off somewhere else.
    /// Filmed like a movie: its own shots, hard cuts.
    public partial class GorillaFinisher
    {
        // Beats (game seconds into the finisher).
        private const float LapBlur = 0.35f, LapWrap = 1.35f, LapBoom = 2.25f, LapGlobe = 2.95f, LapBack = 5.15f;
        private const float LapSkid = 5.65f, LapTwinkle = 6.2f, LapProud = 6.7f, LapEnd = 8.4f;

        private Transform lapStreak, lapGlobe, lapSpace;
        private TrailRenderer lapTrail;
        private readonly List<Renderer> lapHiddenWinner = new List<Renderer>();
        private Vector3 lapFwd, lapSide, lapHome, lapFar, lapBackFrom;
        private int lapStep;
        private bool lapFogWas, lapFogSaved, lapMoved;
        private Vector3 lapMovedPos;
        private Quaternion lapMovedRot;
        private float lapSpin;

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
            lapBackFrom = lapHome - lapFwd * 90f + Vector3.up * 1.2f;  // and back in from behind us

            // The streak: a glowing head with a long blue trail.
            lapStreak = Shape(PrimitiveType.Sphere, "Zinc streak", new Color(0.85f, 0.95f, 1f, 1f));
            lapStreak.localScale = Vector3.one * 0.45f * S;
            lapStreak.position = lapHome + Vector3.up * 0.9f * S;
            lapTrail = lapStreak.gameObject.AddComponent<TrailRenderer>();
            lapTrail.time = 0.35f;
            lapTrail.minVertexDistance = 0.05f;
            lapTrail.widthMultiplier = 0.55f * S;
            lapTrail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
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
            lapSpace.gameObject.SetActive(false);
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
                return Vector3.Lerp(lapBackFrom, lapHome + Vector3.up * 0.9f * S, e);
            }
            return lapHome + Vector3.up * 0.9f * S;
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
                lapStreak.localScale = Vector3.one * 0.45f * S;
                lapTrail.widthMultiplier = 0.55f * S;
                lapTrail.time = 0.35f;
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
                // BOOM: a ring of light, a white flash, and they're gone with him.
                Vector3 at = spot + Vector3.up * 1.4f * S;
                GorillaSuperFx.Flash(at, Color.white, 3f * S, 0.4f);
                GorillaSuperFx.Ring(spot + Vector3.up * 0.1f, LapBlue, 2.2f * S, 0.6f);
                GorillaSuperFx.Ring(at, Color.white, 1.6f * S, 0.4f, lapFwd);
                Burst(spot + Vector3.up * 0.2f, 60, Dust, new Color(0.45f, 0.4f, 0.33f), 5f, 0.6f, 0.4f, false, 1.1f);
                Hide();
                winner?.Announce("LAP OF THE WORLD!");
            }
            if (lapStep == 3 && t > LapBack)
            {
                lapStep = 4;
                lapTrail.Clear();
            }
            if (lapStep == 4 && t > LapSkid)
            {
                lapStep = 5;
                // He skids to a stop, alone, in a cloud of dust.
                SetWinnerSeen(true);
                lapStreak.gameObject.SetActive(false);
                Burst(lapHome + Vector3.up * 0.2f, 50, Dust, new Color(0.45f, 0.4f, 0.33f), 4f, 0.5f, 0.4f, false, 1f);
                GorillaSuperFx.Flash(lapHome + Vector3.up * 0.9f * S, LapBlue, 1f * S, 0.2f);
                winner?.FinisherMove(1f, "Taunt", "Victory", "Idle");
            }
            if (lapStep == 5 && t > LapTwinkle)
            {
                lapStep = 6;
                TrebSparkle(lapHome + lapFwd * 70f + lapSide * 18f + Vector3.up * 32f); // far off, wherever he left them
            }
            if (lapStep == 6 && t > LapProud)
            {
                lapStep = 7;
                winner?.Announce("SPECIAL DELIVERY... THE LONG WAY ROUND!");
            }
        }

        /// After the pose: lifts and spins them inside the spiral, keeps the winner facing us at the end, films it.
        private void WorldLapLate(float t)
        {
            if (t > LapWrap && t < LapBoom && !hidden)
            {
                float k = (t - LapWrap) / (LapBoom - LapWrap);
                lapSpin += Mathf.Lerp(200f, 1100f, k) * Time.deltaTime;
                lapMovedPos = victim.transform.position; lapMovedRot = victim.transform.rotation; lapMoved = true;
                victim.transform.rotation = Quaternion.AngleAxis(lapSpin, Vector3.up) * victim.transform.rotation;
                victim.transform.position = new Vector3(spot.x, victim.transform.position.y + k * k * 1.1f * S, spot.z);
            }
            if (t > LapSkid && winner != null && winner.body != null)
            {
                Vector3 to = LapProudCam() - winner.body.position; to.y = 0f;
                if (to.sqrMagnitude > 1e-4f) winner.body.rotation = Quaternion.LookRotation(to.normalized);
            }
            WorldLapShot(t);
        }

        private void UnmoveLapVictim()
        {
            if (!lapMoved || victim == null) return;
            lapMoved = false;
            victim.transform.SetPositionAndRotation(lapMovedPos, lapMovedRot);
        }

        private Vector3 LapProudCam()
        {
            float h = winner != null ? winner.height : 1.85f;
            return lapHome - lapFwd * h * 1.7f + lapSide * h * 0.5f + Vector3.up * h * 0.62f;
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
            else if (t < LapProud)
            {
                // Back home, low and wide: in it screams from behind us and skids to a stop. Just him.
                ShotFov = 44f;
                ShotPos = lapHome + lapFwd * 7.5f * S - lapSide * 2.5f * S + Vector3.up * 1.2f * S;
                ShotLook = lapHome + Vector3.up * 1.1f * S - lapFwd * 1.5f * S;
            }
            else
            {
                // Close on him, pleased with himself, the empty arena behind.
                ShotFov = 34f;
                ShotPos = LapProudCam();
                ShotLook = lapHome + Vector3.up * (winner != null ? winner.height * 0.6f : 1.1f);
            }
            HasShot = true;
        }
    }
}
