using UnityEngine;

namespace Bubba.Gorilla
{
    /// Metal Zinc's SUPER! "Night Train" (Preston 12-27 "yeah, that works", first version), filmed like a movie: he
    /// whirls round them on his saws, cutting a glowing circle in the arena floor, and it drops out from under them...
    /// onto the roof of a speeding freight train at night. He grinds along the roof in a shower of sparks, knocking
    /// them from car to car, while poles and trees whip past; then the train smashes through a wall, and out of the
    /// dust they tumble back into the arena, where the fight goes on. (It replaced Saw Storm, still here, unused.)
    public partial class GorillaFighter
    {
        private const float NtCut = 0.25f, NtDrop = 0.95f, NtLand = 1.5f, NtWall = 5.3f, NtBack = 5.5f, NtLanded = 6.0f, NtEnd = 7.6f;
        private static readonly float[] NtHits = { 2.0f, 2.8f, 3.6f, 4.4f };
        // Where they are on the train roof (its frame: cars along Z, the engine at +Z): pushed toward the engine.
        private static readonly float[] NtVictimZ = { -5.5f, -1.5f, 2.4f, 6.2f, 8.6f };
        private const float NtRoof = 3.4f, NtSpeed = 26f;

        private GorillaCutSet ntSet;
        private Transform ntTrain, ntRing, ntWallT;
        private int ntShot = -1, ntHit;
        private Vector3 ntFwd, ntFrom, ntSetHome;
        private bool ntBackDone, ntLanded, ntCrashed;

        private Vector3 NtTrain(float x, float y, float z) => ntTrain != null ? ntTrain.TransformPoint(new Vector3(x, y, z)) : superBase + new Vector3(x, y, z);

        private void RunNightTrainSuper()
        {
            if (ShowingOff()) { KeepDown(); return; }
            float t = moveElapsed - wildAt;
            var o = opponent;
            if (Fresh2())
            {
                var cam = Camera.main;
                Vector3 cf = cam != null ? cam.transform.forward : Forward; cf.y = 0f;
                ntFwd = cf.sqrMagnitude > 1e-4f ? cf.normalized : Forward;
                ntFrom = o.transform.position; ntFrom.y = 0f;
                ntShot = -1; ntHit = 0; ntBackDone = ntLanded = ntCrashed = false; ntSet = null;
                anim.Play(Clip("Spin", "SpinKick", "Roll"), true, 2f);
                Said?.Invoke(this, "NEXT STOP: PAIN!");
                ntRing = GameObject.CreatePrimitive(PrimitiveType.Cylinder).transform;
                Destroy(ntRing.GetComponent<Collider>());
                ntRing.GetComponent<Renderer>().material = new Material(Shader.Find("Sprites/Default")) { color = new Color(1f, 0.7f, 0.2f, 0.9f) };
                ntRing.position = ntFrom + Vector3.up * 0.02f; ntRing.localScale = Vector3.zero;
            }
            if (t < NtDrop + 0.1f)
            {
                // Round them on his saws, the circle glowing where he's cut; then it drops.
                float k = Mathf.Clamp01((t - NtCut) / (NtDrop - NtCut));
                float a = k * Mathf.PI * 2f;
                Vector3 round = ntFrom + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 1.7f;
                transform.position = new Vector3(round.x, transform.position.y, round.z);
                Lift(0f);
                if (body != null) body.rotation = Quaternion.AngleAxis(t * 1800f, Vector3.up);
                if (t > NtCut) GorillaSuperFx.Puff(transform.position + Vector3.up * 0.2f, new Color(1f, 0.75f, 0.3f, 0.7f), 0.6f, 0.25f);
                if (ntRing != null) { ntRing.localScale = new Vector3(3.6f, 0.01f, 3.6f) * Mathf.Clamp01(k * 1.5f); ntRing.position = ntFrom + Vector3.down * Mathf.Max(0f, t - NtDrop) * 8f + Vector3.up * 0.02f; }
                float fall = Mathf.Max(0f, t - NtDrop);
                StPlace(ntFrom + Vector3.down * 8f * fall, Quaternion.LookRotation(-ntFwd));
                NtShot(1, ntFrom - ntFwd * 5.5f + Vector3.up * 4.5f, ntFrom, 52f);
                return;
            }
            if (ntSet == null && t < NtBack) { NtRingGone(); BuildNightTrain(); }
            if (t < NtBack) { NtPlay(t, o); return; }
            if (!ntBackDone)
            {
                ntBackDone = true;
                NightTrainCleanup();
                anim.Play(Clip("Taunt", "Idle"), false, 1f);
            }
            Vector3 land = ClampToArena(superBase + ntFwd * 1.2f);
            Vector3 me = ClampToArena(superBase - ntFwd * 1.4f);
            transform.position = new Vector3(me.x, transform.position.y, me.z);
            Lift(0f);
            if (body != null) body.rotation = Quaternion.LookRotation((land - me).sqrMagnitude > 1e-4f ? (land - me).normalized : ntFwd);
            if (t < NtLanded)
            {
                float k = Mathf.Clamp01((t - NtBack) / (NtLanded - NtBack));
                StPlace(Vector3.Lerp(land - ntFwd * 9f, land, k) + Vector3.up * 3f * (1f - k) * (1f + k), Quaternion.LookRotation(ntFwd) * Quaternion.Euler(-60f - 400f * k, 0f, 0f));
            }
            else
            {
                if (!ntLanded) { ntLanded = true; Impact(land, 2.2f); LieFlat(o); Said?.Invoke(this, "END OF THE LINE!"); }
                StPlace(land, Quaternion.LookRotation(ntFwd));
            }
            NtShot(9, land - Vector3.Cross(Vector3.up, ntFwd) * 6.5f - ntFwd * 1.5f + Vector3.up * 1.5f, Vector3.Lerp(land, me, 0.4f) + Vector3.up * 1.2f, 50f);
            if (t < NtEnd) return;
            HasSuperShot = false;
            Finish(10f);
            KeepDown();
        }

        private void BuildNightTrain()
        {
            ntSet = GorillaCutSet.Open("Night freight line", superBase, ntFwd);
            var s = ntSet;
            ntSetHome = s.transform.position;
            s.Sky = new Color(0.02f, 0.03f, 0.07f); s.FogColor = new Color(0.04f, 0.05f, 0.1f); s.FogStart = 25f; s.FogEnd = 120f;
            s.Ambient = new Color(0.42f, 0.44f, 0.6f);
            // The world that streams past (moved backwards each frame): ground, the track, poles, trees, hills, a moon.
            const float L = 220f;
            s.Part(PrimitiveType.Cube, "Ground", new Color(0.1f, 0.12f, 0.08f), new Vector3(0f, -0.1f, L * 0.5f - 30f), new Vector3(120f, 0.2f, L));
            s.Part(PrimitiveType.Cube, "Ballast", new Color(0.28f, 0.26f, 0.24f), new Vector3(0f, 0.05f, L * 0.5f - 30f), new Vector3(4.5f, 0.15f, L));
            for (int side = -1; side <= 1; side += 2)
                s.Part(PrimitiveType.Cube, "Rail", new Color(0.55f, 0.55f, 0.58f), new Vector3(side * 0.75f, 0.2f, L * 0.5f - 30f), new Vector3(0.1f, 0.12f, L), metal: 0.9f);
            for (int i = 0; i < 110; i++) s.Part(PrimitiveType.Cube, "Sleeper", new Color(0.25f, 0.16f, 0.1f), new Vector3(0f, 0.12f, -30f + i * 2f), new Vector3(2.6f, 0.08f, 0.3f));
            var rnd = new System.Random(17);
            for (int i = 0; i < 22; i++)
            {
                float z = -30f + i * 10f;
                s.Part(PrimitiveType.Cylinder, "Telegraph pole", new Color(0.22f, 0.15f, 0.1f), new Vector3(-4.5f, 3.5f, z), new Vector3(0.22f, 3.5f, 0.22f));
                s.Part(PrimitiveType.Cube, "Crossbar", new Color(0.22f, 0.15f, 0.1f), new Vector3(-4.5f, 6.6f, z), new Vector3(1.6f, 0.12f, 0.12f));
            }
            for (int i = 0; i < 70; i++)
            {
                float side = rnd.Next(0, 2) * 2 - 1, x = side * (7f + (float)rnd.NextDouble() * 30f), z = -30f + (float)rnd.NextDouble() * L, h = 3f + (float)rnd.NextDouble() * 5f;
                s.Part(PrimitiveType.Cylinder, "Trunk", new Color(0.18f, 0.12f, 0.08f), new Vector3(x, h * 0.3f, z), new Vector3(0.3f, h * 0.3f, 0.3f));
                s.Part(PrimitiveType.Sphere, "Pine", new Color(0.06f, 0.14f, 0.08f), new Vector3(x, h * 0.8f, z), new Vector3(2.2f, h * 0.9f, 2.2f));
            }
            for (int i = 0; i < 12; i++) s.Part(PrimitiveType.Sphere, "Hill", new Color(0.05f, 0.07f, 0.08f), new Vector3((i % 2 == 0 ? -1 : 1) * (45f + (float)rnd.NextDouble() * 20f), -4f, -20f + i * 20f), new Vector3(40f, 18f, 30f));
            // The wall at the end of the line (the train smashes through it): just past the engine when it hits.
            ntWallT = s.Part(PrimitiveType.Cube, "Wall", new Color(0.45f, 0.4f, 0.34f), new Vector3(0f, 4f, 12.8f + NtSpeed * (NtWall - NtDrop)), new Vector3(14f, 8f, 1.2f));
            // The train itself (stays put under them; the world moves): a black engine and three boxcars.
            ntTrain = new GameObject("Freight train").transform;
            ntTrain.SetPositionAndRotation(s.transform.position, s.transform.rotation);
            Color[] cars = { new Color(0.45f, 0.15f, 0.1f), new Color(0.2f, 0.28f, 0.35f), new Color(0.4f, 0.32f, 0.15f) };
            for (int c = 0; c < 3; c++)
            {
                float z = -6.5f + c * 4.8f;
                s.Part(PrimitiveType.Cube, "Boxcar", cars[c], new Vector3(0f, 2f, z), new Vector3(2.8f, 2.6f, 4.4f), default, ntTrain);
                // Plank ribs, a sliding door each side, and the frame and couplings underneath.
                for (int side = -1; side <= 1; side += 2)
                {
                    for (int r = 0; r < 6; r++) s.Part(PrimitiveType.Cube, "Rib", Color.Lerp(Color.black, cars[c], 0.6f), new Vector3(side * 1.42f, 2f, z - 2f + r * 0.8f), new Vector3(0.05f, 2.6f, 0.1f), default, ntTrain);
                    s.Part(PrimitiveType.Cube, "Door", Color.Lerp(Color.black, cars[c], 0.75f), new Vector3(side * 1.43f, 1.9f, z), new Vector3(0.05f, 2.1f, 1.6f), default, ntTrain);
                    s.Part(PrimitiveType.Cube, "Door rail", new Color(0.2f, 0.2f, 0.2f), new Vector3(side * 1.45f, 3.0f, z), new Vector3(0.06f, 0.08f, 3.2f), default, ntTrain, metal: 0.8f);
                }
                s.Part(PrimitiveType.Cube, "Underframe", new Color(0.08f, 0.08f, 0.08f), new Vector3(0f, 0.65f, z), new Vector3(2.6f, 0.2f, 4.6f), default, ntTrain);
                s.Part(PrimitiveType.Cube, "Roof walk", new Color(0.3f, 0.25f, 0.2f), new Vector3(0f, NtRoof - 0.08f, z), new Vector3(0.7f, 0.08f, 4.4f), default, ntTrain);
                for (int w = 0; w < 4; w++) s.Part(PrimitiveType.Cylinder, "Wheel", new Color(0.08f, 0.08f, 0.08f), new Vector3(w < 2 ? -1.45f : 1.45f, 0.45f, z + (w % 2 == 0 ? -1.4f : 1.4f)), new Vector3(0.9f, 0.1f, 0.9f), new Vector3(0f, 0f, 90f), ntTrain);
            }
            s.Part(PrimitiveType.Cube, "Engine", new Color(0.08f, 0.08f, 0.09f), new Vector3(0f, 1.9f, 8.6f), new Vector3(2.6f, 2.4f, 5.2f), default, ntTrain, metal: 0.6f);
            s.Part(PrimitiveType.Cylinder, "Boiler", new Color(0.1f, 0.1f, 0.11f), new Vector3(0f, 2.2f, 10.5f), new Vector3(2f, 1.6f, 2f), new Vector3(90f, 0f, 0f), ntTrain, metal: 0.6f);
            s.Part(PrimitiveType.Cylinder, "Chimney", new Color(0.08f, 0.08f, 0.08f), new Vector3(0f, 3.6f, 11.2f), new Vector3(0.6f, 0.6f, 0.6f), default, ntTrain);
            s.Part(PrimitiveType.Sphere, "Headlamp", new Color(1f, 0.95f, 0.7f), new Vector3(0f, 2.4f, 12.1f), Vector3.one * 0.6f, default, ntTrain, glow: true);
            s.Lamp(new Vector3(0f, 3f, 14f), new Color(1f, 0.9f, 0.6f), 30f, 3f, ntTrain);
            s.Lamp(new Vector3(-10f, 14f, 4f), new Color(0.6f, 0.7f, 1f), 50f, 2.8f, ntTrain);
            s.Lamp(new Vector3(8f, 6f, -2f), new Color(0.7f, 0.75f, 1f), 26f, 1.6f, ntTrain); // moonlight fill on the far side
            s.Part(PrimitiveType.Sphere, "Moon", new Color(1f, 0.96f, 0.85f), new Vector3(-30f, 30f, 90f), Vector3.one * 12f, default, ntTrain, glow: true);
        }

        private void NtPlay(float t, GorillaFighter o)
        {
            float ride = t - NtDrop;
            if (ntSet != null) ntSet.transform.position = ntSetHome - ntFwd * NtSpeed * ride;
            float rock = 0.04f * Mathf.Sin(t * 22f);
            if (ntTrain != null) ntTrain.position = ntSetHome + Vector3.up * rock;
            // Them: dropping onto the last car's roof, then knocked from car to car toward the engine.
            float vz; Vector3 v;
            if (t < NtLand) { float k = (t - NtDrop) / (NtLand - NtDrop); v = NtTrain(0f, Mathf.Lerp(NtRoof + 8f, NtRoof, k * k), NtVictimZ[0]); }
            else
            {
                int i = 0; while (i < NtHits.Length && t >= NtHits[i]) i++;
                float z0 = NtVictimZ[i];
                if (i > 0 && t < NtHits[i - 1] + 0.45f)
                {
                    float k = (t - NtHits[i - 1]) / 0.45f;
                    vz = Mathf.Lerp(NtVictimZ[i - 1], z0, k);
                    v = NtTrain(0f, NtRoof + 1.6f * Mathf.Sin(k * Mathf.PI), vz);
                }
                else v = NtTrain(0f, NtRoof, z0);
            }
            while (ntHit < NtHits.Length && t >= NtHits[ntHit])
            {
                Vector3 at = v + Vector3.up * o.height * 0.55f;
                WildDamage(2f, at);
                GorillaSuperFx.Flash(at, new Color(1f, 0.8f, 0.3f), 2f, 0.2f);
                GorillaSlash.At(at, 1.8f * scale, 4, new Color(1f, 0.75f, 0.25f));
                SuperImpact?.Invoke(this, at, 1f, new Color(1f, 0.75f, 0.25f));
                Hitstop(0.05f);
                o.anim.Play(o.anim.Has("Thrown") ? "Thrown" : "HitHead", false, 1.3f);
                if (ntHit == 0) Said?.Invoke(this, "TICKETS, PLEASE!");
                if (ntHit == 2) Said?.Invoke(this, "MIND THE GAP!");
                ntHit++;
            }
            if (t >= NtLand && t < NtLand + 0.05f && o.anim.Has("Dizzy")) o.anim.Play("Dizzy", true, 1f);
            StPlace(v, Quaternion.LookRotation(ntTrain != null ? -ntTrain.forward : -ntFwd));
            // Him: grinding along the roof right behind them, sparks flying off his saws.
            Vector3 me = v - (ntTrain != null ? ntTrain.forward : ntFwd) * 1.3f;
            me.y = NtTrain(0f, NtRoof, 0f).y;
            transform.position = new Vector3(me.x, transform.position.y, me.z);
            Lift(me.y);
            if (body != null) body.rotation = Quaternion.LookRotation(ntTrain != null ? ntTrain.forward : ntFwd);
            if (t > NtLand) GorillaSuperFx.Puff(me + Vector3.up * 0.2f, new Color(1f, 0.75f, 0.3f, 0.6f), 0.5f, 0.2f);
            int hitAnim = Mathf.Clamp(ntHit - 1, 0, 3);
            string[] swings = { "Cross", "Hook", "Uppercut", "SpinKick" };
            if (t >= NtLand && ntHit > 0 && t < NtHits[hitAnim] + 0.05f && anim.CurrentClip != Clip(swings[hitAnim], "Cross")) anim.Play(Clip(swings[hitAnim], "Cross"), false, 1.4f);
            // The crash through the wall.
            if (t >= NtWall && !ntCrashed)
            {
                ntCrashed = true;
                Vector3 w = NtTrain(0f, 3f, 12.5f);
                GorillaSuperFx.Flash(w, Color.white, 6f, 0.35f);
                GorillaSuperFx.Puff(w, new Color(0.55f, 0.5f, 0.45f, 0.8f), 6f, 1.2f);
                for (int i = 0; i < 16; i++) GorillaSuperRubble.Throw(w, 2f, ntFwd * Random.Range(2f, 7f) + Vector3.up * Random.Range(2f, 6f) + Vector3.Cross(Vector3.up, ntFwd) * Random.Range(-4f, 4f));
                SuperImpact?.Invoke(this, w, 2.5f, Color.white);
                WildDamage(3f, v + Vector3.up);
                if (ntWallT != null) ntWallT.gameObject.SetActive(false);
                Said?.Invoke(this, "ALL CHANGE!");
            }
            // Shots: dropping onto the roof; alongside the train; on the roof behind him; the wall coming at us.
            Vector3 side = Vector3.Cross(Vector3.up, ntFwd);
            if (t < NtLand + 0.3f) NtShot(2, NtTrain(4f, NtRoof + 4f, -10f), NtTrain(0f, NtRoof, NtVictimZ[0]), 58f);
            else if (t < NtHits[2]) NtShot(3, v - side * 7f + Vector3.up * 0.5f - ntFwd * 1f, v + Vector3.up * 0.8f, 55f);
            else if (t < NtWall - 0.6f) NtShot(4, NtTrain(0.8f, NtRoof + 1.4f, NtVictimZ[2] - 5f), v + Vector3.up, 60f);
            else NtShot(5, NtTrain(-3f, NtRoof + 1f, 16f), NtTrain(0f, NtRoof, 7f), 62f);
        }

        private void NtShot(int id, Vector3 pos, Vector3 look, float fov)
        {
            if (id != ntShot) { ntShot = id; MovieShotId++; }
            HasSuperShot = true;
            SuperShotPos = pos; SuperShotLook = look; SuperShotFov = fov;
            SuperFocus = look;
        }

        private void NtRingGone()
        {
            if (ntRing == null) return;
            Destroy(ntRing.GetComponent<Renderer>().sharedMaterial);
            Destroy(ntRing.gameObject);
            ntRing = null;
        }

        private void NightTrainCleanup()
        {
            NtRingGone();
            if (ntTrain != null) { Destroy(ntTrain.gameObject); ntTrain = null; }
            if (ntSet != null) { ntSet.Close(); ntSet = null; }
        }
    }
}
