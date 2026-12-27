using System.Collections.Generic;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// Phantom Warrior's SUPER! "Hundred Shadows" redone as a movie (Preston's shadow-crew idea, 12-22 and 12-27;
    /// first version, not yet confirmed): he throws a smoke bomb at their feet, and when the smoke clears they're on a
    /// moonlit rooftop high over a sleeping city. Shadow assassins rise out of the dark on every side and dart in one
    /// after another, each landing a strike; then all of them leap together for one strike at once, which smashes
    /// them down through the roof tiles... and they crash back into the arena, where the fight goes on.
    /// (The old Hundred Shadows is still here, unused.)
    public partial class GorillaFighter
    {
        private const float RtBomb = 0.3f, RtClear = 0.6f, RtCrew = 1.2f, RtStrikes = 1.7f, RtStrikeGap = 0.45f, RtLeap = 4.5f,
            RtAll = 5.0f, RtThrough = 5.6f, RtBack = 6.0f, RtLanded = 6.5f, RtEnd = 8.0f;
        private const int RtCrewCount = 6;

        private GorillaCutSet rtSet;
        private readonly List<Transform> rtCrew = new List<Transform>();
        private readonly List<Transform[]> rtCrewTo = new List<Transform[]>();
        private Transform[] rtFrom;
        private int rtShot = -1, rtHits;
        private Vector3 rtFwd, rtFrom0;
        private bool rtAllHit, rtBackDone, rtLanded, rtBombed;

        private Vector3 Rt(float x, float y, float z) => rtSet != null ? rtSet.At(x, y, z) : superBase + new Vector3(x, y, z);
        private const float RtRoofY = 0f; // the roof ridge walk is the floor (the set is built round it)

        /// Where crew member i waits (round them on the rooftops), and where it strikes from.
        private Vector3 RtCrewHome(int i) { float a = (i / (float)RtCrewCount) * Mathf.PI * 2f + 0.3f; return new Vector3(Mathf.Cos(a) * 4.2f, 0f, Mathf.Sin(a) * 3.2f + 1f); }

        private void RunRooftopSuper()
        {
            if (ShowingOff()) { KeepDown(); return; }
            float t = moveElapsed - wildAt;
            var o = opponent;
            if (Fresh2())
            {
                var cam = Camera.main;
                Vector3 cf = cam != null ? cam.transform.forward : Forward; cf.y = 0f;
                rtFwd = cf.sqrMagnitude > 1e-4f ? cf.normalized : Forward;
                rtFrom0 = o.transform.position;
                rtShot = -1; rtHits = 0; rtAllHit = rtBackDone = rtLanded = rtBombed = false; rtSet = null;
                anim.Play(Clip("Shuriken", "Throw", "Cross"), false, 1.2f);
                Said?.Invoke(this, "NOW YOU SEE ME...");
            }
            Vector3 toThem = rtFrom0 - transform.position; toThem.y = 0f; toThem = toThem.sqrMagnitude > 1e-4f ? toThem.normalized : rtFwd;
            if (t < RtClear)
            {
                if (body != null) body.rotation = Quaternion.LookRotation(toThem);
                if (t > RtBomb && !rtBombed)
                {
                    rtBombed = true;
                    GorillaSuperFx.Puff(rtFrom0, new Color(0.15f, 0.12f, 0.2f, 0.9f), 5f, 1.2f);
                    GorillaSuperFx.Puff(Vector3.Lerp(transform.position, rtFrom0, 0.5f), new Color(0.2f, 0.16f, 0.26f, 0.85f), 4f, 1.2f);
                }
                StPlace(rtFrom0, Quaternion.LookRotation(-toThem));
                RtShot(1, transform.position - toThem * 3.2f * scale + Vector3.Cross(Vector3.up, toThem) * 1.6f * scale + Vector3.up * 1.7f * scale, Vector3.Lerp(transform.position, rtFrom0, 0.6f) + Vector3.up * 1f, 50f);
                return;
            }
            if (rtSet == null && t < RtBack) BuildRooftop();
            if (t < RtBack) { RtPlay(t, o); return; }
            // ----- back in the arena -----
            if (!rtBackDone)
            {
                rtBackDone = true;
                RooftopCleanup();
                Lift(0f);
                anim.Play(Clip("SwordGuard", "Taunt", "Idle"), false, 1f);
            }
            Vector3 land = ClampToArena(superBase + rtFwd * 1.2f);
            Vector3 me = ClampToArena(superBase - rtFwd * 1.4f);
            transform.position = new Vector3(me.x, superBase.y, me.z);
            if (body != null) body.rotation = Quaternion.LookRotation((land - me).sqrMagnitude > 1e-4f ? (land - me).normalized : rtFwd);
            if (t < RtLanded)
            {
                float k = Mathf.Clamp01((t - RtBack) / (RtLanded - RtBack));
                StPlace(land + Vector3.up * 12f * (1f - k * k), Quaternion.LookRotation(rtFwd) * Quaternion.Euler(-80f - 300f * k, 0f, 0f));
            }
            else
            {
                if (!rtLanded) { rtLanded = true; Impact(land, 2.2f); LieFlat(o); Said?.Invoke(this, "...NOW YOU DON'T."); }
                StPlace(land, Quaternion.LookRotation(rtFwd));
            }
            RtShot(9, land - Vector3.Cross(Vector3.up, rtFwd) * 6.5f - rtFwd * 1.5f + Vector3.up * 1.5f, Vector3.Lerp(land, me, 0.4f) + Vector3.up * 1.2f, 50f);
            if (t < RtEnd) return;
            HasSuperShot = false;
            Finish(10f);
            KeepDown();
        }

        private void BuildRooftop()
        {
            rtSet = GorillaCutSet.Open("Moonlit rooftops", superBase, rtFwd);
            var s = rtSet;
            s.Sky = new Color(0.03f, 0.04f, 0.1f); s.FogColor = new Color(0.05f, 0.07f, 0.14f); s.FogStart = 18f; s.FogEnd = 110f;
            s.Ambient = new Color(0.5f, 0.54f, 0.78f);
            var tile = new Color(0.14f, 0.16f, 0.22f); var wood = new Color(0.3f, 0.16f, 0.1f); var red = new Color(0.55f, 0.08f, 0.06f);
            // The roof they fight on: a broad flat-topped tiled roof with ridges, the slopes falling away all round.
            s.Part(PrimitiveType.Cube, "Roof top", tile, new Vector3(0f, -0.1f, 1f), new Vector3(12f, 0.2f, 9f));
            s.Part(PrimitiveType.Cube, "Ridge", red, new Vector3(0f, 0.12f, 5.6f), new Vector3(12.5f, 0.25f, 0.3f));
            s.Part(PrimitiveType.Cube, "Ridge", red, new Vector3(0f, 0.12f, -3.6f), new Vector3(12.5f, 0.25f, 0.3f));
            for (int i = 0; i < 24; i++) s.Part(PrimitiveType.Cube, "Tile row", new Color(0.1f, 0.12f, 0.17f), new Vector3(-5.75f + i * 0.5f, 0.01f, 1f), new Vector3(0.08f, 0.04f, 9f));
            for (int side = -1; side <= 1; side += 2)
            {
                s.Part(PrimitiveType.Cube, "Slope", tile, new Vector3(side * 8.2f, -2f, 1f), new Vector3(5f, 0.25f, 10f), new Vector3(0f, 0f, side * -38f));
                s.Part(PrimitiveType.Cube, "Slope", tile, new Vector3(0f, -2f, side > 0 ? 7.9f : -5.9f), new Vector3(14f, 0.25f, 5f), new Vector3(side * 38f, 0f, 0f));
            }
            s.Part(PrimitiveType.Cube, "Wall", wood, new Vector3(0f, -6f, 1f), new Vector3(15f, 10f, 13f));
            // Other roofs of the sleeping city below, lanterns glowing, a pagoda far off, the giant moon.
            var rnd = new System.Random(6);
            for (int i = 0; i < 40; i++)
            {
                float a = (float)rnd.NextDouble() * Mathf.PI * 2f, d = 16f + (float)rnd.NextDouble() * 50f;
                float h = -4f - (float)rnd.NextDouble() * 8f;
                var at = new Vector3(Mathf.Cos(a) * d, h, Mathf.Sin(a) * d + 10f);
                s.Part(PrimitiveType.Cube, "City roof", tile, at, new Vector3(6f + (float)rnd.NextDouble() * 4f, 0.5f, 5f + (float)rnd.NextDouble() * 4f), new Vector3(0f, (float)rnd.NextDouble() * 90f, 0f));
                s.Part(PrimitiveType.Cube, "City house", new Color(0.18f, 0.12f, 0.1f), at + Vector3.down * 4f, new Vector3(5.5f, 7.5f, 4.5f), new Vector3(0f, (float)rnd.NextDouble() * 90f, 0f));
                if (i % 3 == 0) s.Part(PrimitiveType.Sphere, "Lantern", new Color(1f, 0.55f, 0.2f), at + new Vector3(0f, -1.2f, -2.6f), new Vector3(0.6f, 0.8f, 0.6f), glow: true);
            }
            for (int k = 0; k < 5; k++)
                s.Part(PrimitiveType.Cube, "Far pagoda", new Color(0.08f, 0.08f, 0.12f), new Vector3(22f, 2f + k * 4f, 55f), new Vector3(9f - k * 1.4f, 0.6f, 9f - k * 1.4f));
            s.Part(PrimitiveType.Sphere, "Moon", new Color(1f, 0.96f, 0.84f), new Vector3(-14f, 22f, 70f), Vector3.one * 26f, glow: true);
            for (int i = 0; i < 60; i++)
            {
                float a = (float)rnd.NextDouble() * Mathf.PI * 2f, el = 0.2f + (float)rnd.NextDouble() * 1.1f;
                s.Part(PrimitiveType.Sphere, "Star", Color.white, new Vector3(Mathf.Cos(a) * 100f * Mathf.Cos(el), 100f * Mathf.Sin(el), Mathf.Sin(a) * 100f * Mathf.Cos(el)), Vector3.one * 0.4f, glow: true);
            }
            s.Lamp(new Vector3(-8f, 14f, 20f), new Color(0.65f, 0.75f, 1f), 50f, 3.2f);
            s.Lamp(new Vector3(6f, 5f, -8f), new Color(0.6f, 0.65f, 1f), 22f, 1.8f); // moonlight fill from the camera side
            s.Lamp(new Vector3(4f, 3f, -6f), new Color(0.9f, 0.6f, 0.4f), 14f, 0.8f);
            // The shadow crew: copies of him, dark as the night, posed like him every frame.
            rtCrew.Clear(); rtCrewTo.Clear();
            var src = GetComponentInChildren<Animator>();
            if (src != null)
            {
                rtFrom = src.GetComponentsInChildren<Transform>(true);
                var dark = s.Lit(new Color(0.2f, 0.14f, 0.32f)); // deep shadow-purple, still readable against the night
                if (dark.HasProperty("_EmissionColor")) { dark.EnableKeyword("_EMISSION"); dark.SetColor("_EmissionColor", new Color(0.12f, 0.06f, 0.22f)); }
                for (int i = 0; i < RtCrewCount; i++)
                {
                    var go = Instantiate(src.gameObject, s.transform);
                    go.name = "Shadow assassin";
                    foreach (var r in go.GetComponentsInChildren<Renderer>())
                    {
                        if (r is ParticleSystemRenderer || r is TrailRenderer) { r.enabled = false; continue; }
                        var ms = r.sharedMaterials; for (int m = 0; m < ms.Length; m++) ms[m] = dark; r.sharedMaterials = ms;
                        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;
                    }
                    foreach (var ps in go.GetComponentsInChildren<ParticleSystem>()) Destroy(ps.gameObject);
                    foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>()) Destroy(mb);
                    var a = go.GetComponent<Animator>(); if (a != null) a.enabled = false;
                    go.transform.localScale = src.transform.lossyScale;
                    go.SetActive(false);
                    rtCrew.Add(go.transform);
                    rtCrewTo.Add(go.GetComponentsInChildren<Transform>(true));
                }
            }
        }

        private void RtPlay(float t, GorillaFighter o)
        {
            Vector3 centre = Rt(0f, 0f, 1f);
            // Them: in the middle of the roof, knocked a little each way by each strike, then up and down through it.
            Vector3 v = centre;
            int strike = Mathf.FloorToInt((t - RtStrikes) / RtStrikeGap);
            if (t >= RtStrikes && t < RtLeap && strike < RtCrewCount)
            {
                float k = (t - RtStrikes - strike * RtStrikeGap) / RtStrikeGap;
                Vector3 from = Rt(RtCrewHome(strike).x, 0f, RtCrewHome(strike).z);
                Vector3 push = centre - from; push.y = 0f; push.Normalize();
                v = centre + push * 0.6f * Mathf.Sin(Mathf.Clamp01(k * 2f) * Mathf.PI);
            }
            if (t >= RtAll)
            {
                float k = Mathf.Clamp01((t - RtAll) / (RtThrough - RtAll));
                v = centre + Vector3.up * (5f * k * (2f - k) * (k < 0.7f ? 1f : 1f - (k - 0.7f) / 0.3f));
                if (t >= RtThrough) v = centre + Vector3.down * 8f * Mathf.Clamp01((t - RtThrough) / (RtBack - RtThrough));
            }
            Vector3 face = transform.position - v; face.y = 0f;
            StPlace(v, Quaternion.LookRotation(face.sqrMagnitude > 1e-4f ? face.normalized : -rtFwd) * Quaternion.Euler(t >= RtAll ? -60f - 400f * (t - RtAll) : 0f, 0f, 0f));
            if (t >= RtCrew && t < RtCrew + 0.1f && o.anim.Has("Dizzy") && o.anim.CurrentClip != "Dizzy") o.anim.Play("Dizzy", true, 1f);
            // Him: on the far ridge, watching; he joins the last strike.
            Vector3 me = t < RtLeap ? Rt(0f, 0.25f, 5.6f) : Vector3.Lerp(Rt(0f, 0.25f, 5.6f), centre + rtSet.Dir(0f, 1f) * 0.9f + Vector3.up * 1.2f, Mathf.Clamp01((t - RtLeap) / (RtAll - RtLeap)));
            transform.position = new Vector3(me.x, transform.position.y, me.z);
            Lift(Mathf.Max(0f, me.y - transform.position.y) * (t < RtAll ? 1f : Mathf.Clamp01(1f - (t - RtAll) * 3f)));
            Vector3 look = v - me; look.y = 0f;
            if (body != null && look.sqrMagnitude > 1e-4f) body.rotation = Quaternion.LookRotation(look.normalized);
            if (t >= RtLeap && t < RtLeap + 0.05f && anim.CurrentClip != Clip("SwordHeavy", "SwordChop")) anim.Play(Clip("SwordHeavy", "SwordChop"), false, 1.1f);
            if (t < RtLeap && anim.CurrentClip != Clip("SwordGuard", "Idle")) anim.Play(Clip("SwordGuard", "Idle"), true, 1f);
            // The crew: appear in puffs of smoke, dart in one at a time, back to their spots, then all leap at once.
            for (int i = 0; i < rtCrew.Count; i++)
            {
                var c = rtCrew[i];
                if (t >= RtCrew + i * 0.06f && !c.gameObject.activeSelf)
                {
                    c.gameObject.SetActive(true);
                    Vector3 h0 = Rt(RtCrewHome(i).x, 0f, RtCrewHome(i).z);
                    GorillaSuperFx.Puff(h0 + Vector3.up * 0.8f, new Color(0.12f, 0.1f, 0.18f, 0.85f), 1.8f, 0.8f);
                }
                if (!c.gameObject.activeSelf) continue;
                // Their pose is his (a sword stance or strike).
                var to = rtCrewTo[i];
                if (rtFrom != null && to.Length == rtFrom.Length)
                    for (int b = 1; b < to.Length; b++) if (rtFrom[b] != null && to[b] != null) { to[b].localRotation = rtFrom[b].localRotation; to[b].localPosition = rtFrom[b].localPosition; }
                Vector3 home = Rt(RtCrewHome(i).x, 0f, RtCrewHome(i).z);
                Vector3 toV = centre - home; toV.y = 0f; toV.Normalize();
                Vector3 strikeAt = centre - toV * 0.9f;
                Vector3 p = home;
                float st = RtStrikes + i * RtStrikeGap;
                if (t >= st && t < st + RtStrikeGap)
                {
                    float k = (t - st) / RtStrikeGap;
                    p = k < 0.35f ? Vector3.Lerp(home, strikeAt, k / 0.35f) : k < 0.6f ? strikeAt : Vector3.Lerp(strikeAt, home, (k - 0.6f) / 0.4f);
                    if (rtHits <= i && k >= 0.35f)
                    {
                        rtHits = i + 1;
                        Vector3 at = v + Vector3.up * o.height * 0.55f;
                        WildDamage(1.6f, at);
                        GorillaSlash.At(at, 1.6f * scale, 3, new Color(0.8f, 0.2f, 1f));
                        SuperImpact?.Invoke(this, at, 0.8f, new Color(0.6f, 0.2f, 1f));
                        Hitstop(0.05f);
                        o.anim.Play("HitHead", false, 1.3f);
                    }
                }
                if (t >= RtLeap)
                {
                    float k = Mathf.Clamp01((t - RtLeap) / (RtAll - RtLeap));
                    p = Vector3.Lerp(home, strikeAt, k) + Vector3.up * 2.2f * Mathf.Sin(k * Mathf.PI);
                    if (t > RtThrough) { c.gameObject.SetActive(false); GorillaSuperFx.Puff(p + Vector3.up * 0.8f, new Color(0.12f, 0.1f, 0.18f, 0.85f), 1.6f, 0.6f); }
                }
                c.position = p;
                c.rotation = Quaternion.LookRotation(toV);
            }
            if (t >= RtAll && !rtAllHit)
            {
                rtAllHit = true;
                Vector3 at = v + Vector3.up * o.height * 0.5f;
                WildDamage(5f, at);
                GorillaSuperFx.Flash(at, Color.white, 4f, 0.3f);
                GorillaSlash.At(at, 3f * scale, 8, new Color(1f, 0.3f, 0.6f));
                SuperImpact?.Invoke(this, at, 2.2f, new Color(1f, 0.3f, 0.6f));
                SuperSlowMo?.Invoke(0.3f, 0.4f);
                Hitstop(0.12f);
                Said?.Invoke(this, "ALL AS ONE!");
                o.anim.Play(o.anim.Has("Thrown") ? "Thrown" : "HitHead", false, 1.2f);
            }
            if (t >= RtThrough && t < RtThrough + 0.05f) GorillaSuperFx.Puff(centre, new Color(0.2f, 0.2f, 0.28f, 0.8f), 1.6f, 0.6f);
            // Shots.
            if (t < RtCrew) RtShot(2, Rt(-3.5f, 2f, -4f), Rt(0f, 1f, 1f), 50f); // the smoke clears: the moon, the rooftop
            else if (t < RtStrikes) RtShot(3, Rt(0f, 3.2f, -7.5f), Rt(0f, 1.2f, 2f), 56f); // high and back: over the heads of the crew // the crew rises all round
            else if (t < RtStrikes + RtStrikeGap * 3) RtShot(4, Rt(6.5f, 3f, -4.5f), Rt(-0.5f, 1f, 1.5f), 50f);
            else if (t < RtLeap) RtShot(5, Rt(-6.5f, 2.6f, -3.5f), Rt(0.5f, 1.2f, 2f), 50f);
            else if (t < RtThrough) RtShot(6, Rt(0f, 0.4f, -4.5f), Rt(0f, 3f, 1.5f), 58f); // low: all of them leap
            else RtShot(7, Rt(2f, 6f, -3f), Rt(0f, -1f, 1f), 55f); // from above: down through the roof
        }

        private void RtShot(int id, Vector3 pos, Vector3 look, float fov)
        {
            if (id != rtShot) { rtShot = id; MovieShotId++; }
            HasSuperShot = true;
            SuperShotPos = pos; SuperShotLook = look; SuperShotFov = fov;
            SuperFocus = look;
        }

        private void RooftopCleanup()
        {
            rtCrew.Clear(); rtCrewTo.Clear();
            if (rtSet != null) { rtSet.Close(); rtSet = null; }
        }
    }
}
