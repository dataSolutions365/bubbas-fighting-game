using System.Collections.Generic;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// Chrome Sea's SUPER! "Sunken Throne" (Preston 12-27 "no, that sounds good": the sea witch feel; first version),
    /// filmed like a movie: she swirls her hands and a whirlpool opens in the arena floor under them, sucking them
    /// down... into her sunken throne room at the bottom of the sea, all ruins, shipwrecks and bubbles. Silver
    /// tentacles rise out of the sand, toss them from wreck to wreck and slam them down; then she raises her hands and
    /// a bolt of lightning blasts them all the way back up, and they crash down into the arena, where the fight goes
    /// on. (It replaced Chrome Tsunami, which is still here, unused.)
    public partial class GorillaFighter
    {
        private const float SnSwirl = 0.25f, SnSuck = 0.5f, SnDown = 1.1f, SnFloor = 1.9f, SnBolt = 4.9f, SnBack = 5.7f, SnLanded = 6.2f, SnEnd = 7.8f;
        // Tossed about by the tentacles: where they are at each beat (the room's frame), and which beats are blows.
        private static readonly float[] SnTimes = { 1.9f, 2.25f, 2.75f, 3.1f, 3.6f, 3.95f, 4.35f, 4.9f };
        private static readonly Vector3[] SnPath =
        {
            new Vector3(0f, 0f, 1.5f),    // on the sand
            new Vector3(0f, 3.5f, 1.5f),  // snatched up
            new Vector3(-5.2f, 1.6f, 4f), // into the left wreck
            new Vector3(-2f, 4f, 2.5f),   // up again
            new Vector3(5.2f, 1.6f, 4.5f),// into the right wreck
            new Vector3(1f, 4.5f, 2f),    // up, over her
            new Vector3(0f, 0f, 1.8f),    // slammed down on the sand
            new Vector3(0f, 1.2f, 1.8f),  // held up, for the lightning
        };
        private static readonly bool[] SnBlow = { false, false, true, false, true, false, true, false };
        private const int SnTentacles = 4, SnSegs = 22;

        private GorillaCutSet snSet;
        private Transform snPool, snBolt;
        private readonly List<Transform[]> snTent = new List<Transform[]>();
        private int snShot = -1, snStep;
        private Vector3 snFwd, snFrom;
        private bool snBoltHit, snBackDone, snLanded;

        private Vector3 Sn(Vector3 l) => snSet != null ? snSet.At(l.x, l.y, l.z) : superBase + l;

        private void RunSunkenThroneSuper()
        {
            if (ShowingOff()) { KeepDown(); return; }
            float t = moveElapsed - wildAt;
            var o = opponent;
            if (Fresh2())
            {
                var cam = Camera.main;
                Vector3 cf = cam != null ? cam.transform.forward : Forward; cf.y = 0f;
                snFwd = cf.sqrMagnitude > 1e-4f ? cf.normalized : Forward;
                snFrom = o.transform.position; snFrom.y = 0f;
                snShot = -1; snStep = 0; snBoltHit = snBackDone = snLanded = false; snSet = null;
                anim.Play(Clip("SpellCast2", "SpellCast", "Taunt"), false, 1f);
                Said?.Invoke(this, "DOWN TO MY KINGDOM!");
                // The whirlpool (in the arena, before the cut): a spinning glowing disc under them.
                snPool = GameObject.CreatePrimitive(PrimitiveType.Cylinder).transform;
                Destroy(snPool.GetComponent<Collider>());
                snPool.GetComponent<Renderer>().material = new Material(Shader.Find("Sprites/Default")) { color = new Color(0.2f, 0.55f, 0.75f, 0.85f) };
                snPool.position = snFrom + Vector3.up * 0.03f; snPool.localScale = Vector3.zero;
            }
            Vector3 toThem = snFrom - transform.position; toThem.y = 0f; toThem = toThem.sqrMagnitude > 1e-4f ? toThem.normalized : snFwd;
            if (t < SnDown)
            {
                if (body != null) body.rotation = Quaternion.LookRotation(toThem);
                float k = Mathf.Clamp01((t - SnSwirl) / 0.3f);
                if (snPool != null) { snPool.localScale = new Vector3(4.5f * k, 0.01f, 4.5f * k); snPool.rotation = Quaternion.Euler(0f, t * 600f, 0f); }
                float sink = Mathf.Clamp01((t - SnSuck) / (SnDown - SnSuck));
                StPlace(snFrom + Vector3.down * o.height * 1.1f * sink * sink, Quaternion.AngleAxis(t * 700f * sink, Vector3.up) * Quaternion.LookRotation(-toThem));
                SnShot(1, transform.position - toThem * 3.5f * scale + Vector3.Cross(Vector3.up, toThem) * 2f * scale + Vector3.up * 2.4f * scale, snFrom + Vector3.up * 0.3f, 52f);
                return;
            }
            if (snSet == null && t < SnBack) { SunkenPoolGone(); BuildSunkenThrone(); }
            if (t < SnBack) { SnPlay(t, o); return; }
            if (!snBackDone)
            {
                snBackDone = true;
                SunkenThroneCleanup();
                anim.Play(Clip("Taunt", "Idle"), false, 1f);
            }
            Vector3 land = ClampToArena(superBase + snFwd * 1.2f);
            Vector3 me = ClampToArena(superBase - snFwd * 1.4f);
            transform.position = new Vector3(me.x, transform.position.y, me.z);
            Lift(0f);
            if (body != null) body.rotation = Quaternion.LookRotation((land - me).sqrMagnitude > 1e-4f ? (land - me).normalized : snFwd);
            if (t < SnLanded)
            {
                float k = Mathf.Clamp01((t - SnBack) / (SnLanded - SnBack));
                StPlace(land + Vector3.up * 14f * (1f - k * k), Quaternion.LookRotation(snFwd) * Quaternion.Euler(-80f - 300f * k, 0f, 0f));
            }
            else
            {
                if (!snLanded) { snLanded = true; Impact(land, 2.2f); LieFlat(o); Said?.Invoke(this, "THE SEA ALWAYS WINS."); }
                StPlace(land, Quaternion.LookRotation(snFwd));
            }
            SnShot(9, land - Vector3.Cross(Vector3.up, snFwd) * 6.5f - snFwd * 1.5f + Vector3.up * 1.5f, Vector3.Lerp(land, me, 0.4f) + Vector3.up * 1.2f, 50f);
            if (t < SnEnd) return;
            HasSuperShot = false;
            Finish(10f);
            KeepDown();
        }

        private void BuildSunkenThrone()
        {
            snSet = GorillaCutSet.Open("Sunken throne room", superBase, snFwd);
            var s = snSet;
            s.Sky = new Color(0.01f, 0.07f, 0.1f); s.FogColor = new Color(0.02f, 0.14f, 0.18f); s.FogStart = 4f; s.FogEnd = 38f;
            s.Ambient = new Color(0.25f, 0.45f, 0.55f);
            var stone = new Color(0.32f, 0.38f, 0.4f); var sand = new Color(0.55f, 0.5f, 0.38f); var wreck = new Color(0.25f, 0.17f, 0.1f);
            s.Part(PrimitiveType.Cube, "Sand", sand, new Vector3(0f, -0.1f, 4f), new Vector3(40f, 0.2f, 40f));
            var rnd = new System.Random(9);
            for (int i = 0; i < 30; i++)
                s.Part(PrimitiveType.Sphere, "Sand mound", new Color(0.5f, 0.46f, 0.35f), new Vector3((float)rnd.NextDouble() * 30f - 15f, -0.2f, (float)rnd.NextDouble() * 30f - 8f), new Vector3(2f + (float)rnd.NextDouble() * 3f, 0.6f, 2f + (float)rnd.NextDouble() * 3f));
            // Her throne at the back, on steps, with a great shell behind it; broken columns round the room.
            for (int i = 0; i < 3; i++) s.Part(PrimitiveType.Cube, "Step", stone, new Vector3(0f, 0.2f + i * 0.4f, 8.5f + i * 0.5f), new Vector3(5f - i * 0.8f, 0.4f, 2f));
            s.Part(PrimitiveType.Cube, "Throne", new Color(0.75f, 0.8f, 0.85f), new Vector3(0f, 2.2f, 10f), new Vector3(1.8f, 1.6f, 1.2f), metal: 0.9f);
            s.Part(PrimitiveType.Cube, "Throne back", new Color(0.75f, 0.8f, 0.85f), new Vector3(0f, 3.8f, 10.5f), new Vector3(1.8f, 3.2f, 0.3f), metal: 0.9f);
            s.Part(PrimitiveType.Sphere, "Shell", new Color(0.85f, 0.7f, 0.75f), new Vector3(0f, 5f, 11f), new Vector3(5f, 4.5f, 0.6f));
            for (int i = 0; i < 8; i++)
            {
                float a = i * 45f * Mathf.Deg2Rad;
                float h = 2f + (float)rnd.NextDouble() * 5f;
                s.Part(PrimitiveType.Cylinder, "Broken column", stone, new Vector3(Mathf.Cos(a) * 10f, h * 0.5f, Mathf.Sin(a) * 8f + 4f), new Vector3(1f, h * 0.5f, 1f), new Vector3((float)rnd.NextDouble() * 10f, 0f, (float)rnd.NextDouble() * 10f));
            }
            // Two shipwrecks, left and right, split hulls with a broken mast each.
            for (int side = -1; side <= 1; side += 2)
            {
                s.Part(PrimitiveType.Cube, "Wreck hull", wreck, new Vector3(side * 7f, 1.2f, 4.2f), new Vector3(2.6f, 2.4f, 7f), new Vector3(0f, side * 20f, side * 18f));
                s.Part(PrimitiveType.Cylinder, "Wreck mast", wreck, new Vector3(side * 6.2f, 3.6f, 5f), new Vector3(0.25f, 3.5f, 0.25f), new Vector3(side * 25f, 0f, side * -30f));
                s.Part(PrimitiveType.Cube, "Torn sail", new Color(0.6f, 0.58f, 0.5f), new Vector3(side * 5.8f, 4.5f, 5.2f), new Vector3(0.05f, 2f, 1.8f), new Vector3(0f, side * 30f, side * -25f));
            }
            // Treasure, seaweed, light shafts from far above, bubbles.
            for (int i = 0; i < 10; i++)
                s.Part(PrimitiveType.Sphere, "Gold", new Color(1f, 0.8f, 0.25f), new Vector3(-2f + (float)rnd.NextDouble() * 4f, 0.1f, 8f + (float)rnd.NextDouble()), Vector3.one * 0.25f, glow: true);
            for (int i = 0; i < 26; i++)
            {
                float x = (float)rnd.NextDouble() * 26f - 13f, z = (float)rnd.NextDouble() * 20f - 6f, h = 1f + (float)rnd.NextDouble() * 2.5f;
                if (Mathf.Abs(x) < 3f && z < 6f) continue;
                s.Part(PrimitiveType.Capsule, "Seaweed", new Color(0.1f, 0.4f, 0.25f), new Vector3(x, h * 0.5f, z), new Vector3(0.15f, h * 0.5f, 0.15f), new Vector3((float)rnd.NextDouble() * 20f - 10f, 0f, (float)rnd.NextDouble() * 20f - 10f));
            }
            for (int i = 0; i < 5; i++)
                s.Part(PrimitiveType.Cube, "Light shaft", new Color(0.6f, 0.9f, 1f, 0.06f), new Vector3(-6f + i * 3f, 8f, 2f + (i % 2) * 4f), new Vector3(1.2f, 18f, 1.2f), new Vector3(10f, 0f, 12f - i * 5f), glow: true);
            for (int i = 0; i < 40; i++)
                s.Part(PrimitiveType.Sphere, "Bubble", new Color(0.75f, 0.95f, 1f, 0.5f), new Vector3((float)rnd.NextDouble() * 16f - 8f, (float)rnd.NextDouble() * 8f, (float)rnd.NextDouble() * 14f - 4f), Vector3.one * (0.08f + (float)rnd.NextDouble() * 0.12f), glow: true);
            s.Lamp(new Vector3(0f, 10f, 2f), new Color(0.55f, 0.85f, 1f), 30f, 2f);
            s.Lamp(new Vector3(0f, 3f, 9f), new Color(0.4f, 1f, 0.9f), 12f, 1.5f);
            // Silver tentacles rising out of the sand round where they land.
            snTent.Clear();
            for (int k = 0; k < SnTentacles; k++)
            {
                var segs = new Transform[SnSegs];
                for (int i = 0; i < SnSegs; i++)
                {
                    float th = Mathf.Lerp(0.9f, 0.22f, i / (float)(SnSegs - 1));
                    segs[i] = s.Part(PrimitiveType.Sphere, "Tentacle", i % 4 == 3 ? new Color(0.86f, 0.7f, 0.78f) : new Color(0.36f, 0.22f, 0.46f), new Vector3(0f, -5f, 0f), i % 4 == 3 ? Vector3.one * th * 0.8f : Vector3.one * th, metal: 0.2f); // her sea-witch purple, pale suckers
                }
                snTent.Add(segs);
            }
            snBolt = s.Part(PrimitiveType.Cube, "Lightning", new Color(0.85f, 0.95f, 1f), Vector3.zero, Vector3.zero, glow: true);
        }

        private Vector3 SnVictimAt(float t, out int seg)
        {
            seg = 0;
            if (t < SnFloor) { float k = Mathf.Clamp01((t - SnDown) / (SnFloor - SnDown)); return SnPath[0] + Vector3.up * 9f * (1f - k) * (1f - k * 0.3f); }
            for (int i = 0; i < SnTimes.Length - 1; i++)
                if (t < SnTimes[i + 1]) { seg = i; float k = (t - SnTimes[i]) / (SnTimes[i + 1] - SnTimes[i]); return Vector3.Lerp(SnPath[i], SnPath[i + 1], k * k * (3f - 2f * k)); }
            seg = SnTimes.Length - 1;
            float u = t - SnBolt;
            return SnPath[SnPath.Length - 1] + Vector3.up * 30f * u;
        }

        private void SnPlay(float t, GorillaFighter o)
        {
            Vector3 vl = SnVictimAt(t, out int seg);
            Vector3 v = Sn(vl);
            // The blows: into the wrecks, onto the sand.
            while (snStep < SnTimes.Length && t >= SnTimes[snStep])
            {
                if (SnBlow[snStep])
                {
                    Vector3 at = Sn(SnPath[snStep]) + Vector3.up * 0.6f;
                    WildDamage(2.2f, at);
                    GorillaSuperFx.Flash(at, new Color(0.7f, 0.9f, 1f), 2f, 0.2f);
                    SuperImpact?.Invoke(this, at, 1.1f, new Color(0.6f, 0.9f, 1f));
                    GorillaSuperFx.Puff(at, new Color(0.7f, 0.65f, 0.55f, 0.6f), 2f, 0.8f);
                    Hitstop(0.06f);
                    o.anim.Play("HitHead", false, 1.3f);
                }
                if (snStep == 1) Said?.Invoke(this, "MY PETS ARE HUNGRY!");
                snStep++;
            }
            if (t >= SnBolt && !snBoltHit)
            {
                snBoltHit = true;
                WildDamage(4f, v + Vector3.up);
                GorillaSuperFx.Flash(v + Vector3.up, Color.white, 5f, 0.35f);
                SuperImpact?.Invoke(this, v, 2.2f, new Color(0.8f, 0.9f, 1f));
                SuperSlowMo?.Invoke(0.25f, 0.4f);
                Said?.Invoke(this, "BACK UP YOU GO!");
                o.anim.Play(o.anim.Has("Thrown") ? "Thrown" : "HitHead", false, 1.2f);
            }
            // The lightning: a jagged bolt from her raised hands to them.
            if (snBolt != null)
            {
                bool on = t >= SnBolt - 0.15f && t < SnBolt + 0.35f && Mathf.Sin(t * 90f) > -0.3f;
                Vector3 from = Sn(new Vector3(0f, 4.6f, 9.3f)), to = v + Vector3.up * 0.8f;
                snBolt.position = (from + to) * 0.5f; snBolt.rotation = Quaternion.LookRotation(to - from) * Quaternion.Euler(0f, 0f, t * 400f);
                snBolt.localScale = on ? new Vector3(0.18f, 0.18f, (to - from).magnitude) : Vector3.zero;
            }
            StPlace(v, Quaternion.LookRotation(snSet != null ? -snSet.transform.forward : -snFwd) * Quaternion.Euler(t > SnFloor ? -90f - 360f * (t - SnFloor) * (seg == 6 ? 0f : 1f) : 0f, 0f, 0f));
            if (t > SnFloor && t < SnFloor + 0.05f && seg == 0) LieFlat(o);
            // Her: standing on the steps in front of her throne, conducting; arms up for the bolt.
            Vector3 me = Sn(new Vector3(0f, 1.2f, 8.8f));
            transform.position = new Vector3(me.x, transform.position.y, me.z);
            Lift(1.2f);
            Vector3 look = v - me; look.y = 0f;
            if (body != null && look.sqrMagnitude > 1e-4f) body.rotation = Quaternion.LookRotation(look.normalized);
            if (t >= SnBolt - 0.4f && t < SnBolt - 0.35f) anim.Play(Clip("SpellCast2", "SpellCast", "Taunt"), false, 1.4f);
            // The tentacles: up out of the sand, two of them holding them wherever they are, the others waving.
            for (int k = 0; k < snTent.Count; k++)
            {
                var segs = snTent[k];
                float ang = (k / (float)SnTentacles) * Mathf.PI * 2f;
                Vector3 b = Sn(new Vector3(Mathf.Cos(ang) * 3.2f, -0.5f, 2.5f + Mathf.Abs(Mathf.Sin(ang)) * 2.2f)); // all to the sides and behind: none between them and the camera
                float rise = Mathf.Clamp01((t - SnFloor + 0.2f) / 0.5f) * (1f - Mathf.Clamp01((t - SnBolt) / 0.4f));
                bool holds = k < 2 && t < SnBolt;
                Vector3 tip = holds ? v + Vector3.up * o.height * (k == 0 ? 0.3f : 0.7f) : b + Vector3.up * 5f + new Vector3(Mathf.Sin(t * 2f + k), 0f, Mathf.Cos(t * 1.7f + k)) * 1.5f;
                for (int i = 0; i < segs.Length; i++)
                {
                    float u = i / (float)(segs.Length - 1);
                    Vector3 p = Vector3.Lerp(b, tip, u) + Vector3.up * Mathf.Sin(u * Mathf.PI) * 1.4f + Vector3.Cross(Vector3.up, (tip - b).normalized) * Mathf.Sin(t * 4f + k + u * 6f) * 0.4f * u;
                    segs[i].position = Vector3.Lerp(b + Vector3.down * 1f, p, rise);
                }
            }
            // Shots: sinking down into the room; wide on the room as the tentacles rise; the wrecks; the bolt.
            if (t < SnFloor) SnShot(2, Sn(new Vector3(3f, 2f, -6f)), Vector3.Lerp(v, Sn(new Vector3(0f, 3f, 8f)), 0.4f), 55f);
            else if (t < SnTimes[2]) SnShot(3, Sn(new Vector3(0f, 2.6f, -7.5f)), Sn(new Vector3(0f, 2f, 3f)), 62f);
            else if (t < SnTimes[5]) SnShot(4, Sn(new Vector3(0f, 3.5f, -4.5f)), v, 60f);
            else if (t < SnBolt) SnShot(5, Sn(new Vector3(-4f, 0.6f, -2f)), Sn(new Vector3(0f, 1.5f, 3f)), 55f);
            else SnShot(6, Sn(new Vector3(4.5f, 1f, -4f)), Vector3.Lerp(v, Sn(new Vector3(0f, 4f, 9f)), 0.3f), 60f);
        }

        private void SnShot(int id, Vector3 pos, Vector3 look, float fov)
        {
            if (id != snShot) { snShot = id; MovieShotId++; }
            HasSuperShot = true;
            SuperShotPos = pos; SuperShotLook = look; SuperShotFov = fov;
            SuperFocus = look;
        }

        private void SunkenPoolGone()
        {
            if (snPool == null) return;
            Destroy(snPool.GetComponent<Renderer>().sharedMaterial);
            Destroy(snPool.gameObject);
            snPool = null;
        }

        private void SunkenThroneCleanup()
        {
            SunkenPoolGone();
            snTent.Clear();
            if (snSet != null) { snSet.Close(); snSet = null; }
        }
    }
}
