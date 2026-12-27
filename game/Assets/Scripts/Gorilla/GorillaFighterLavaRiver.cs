using UnityEngine;

namespace Bubba.Gorilla
{
    /// Fire King's SUPER! "Lava River" (Preston 12-27, first version), filmed like a movie: he drives his flaming
    /// sword into the ground, the arena floor cracks and melts away, and the two of them are left standing on one slab
    /// of rock, swept off down a river of lava through a burning canyon. He hits them again and again as it races
    /// along, past lava falls and bursting geysers, until a geyser right under them blasts them high into the air and
    /// back down into the arena, where the fight goes on. (It replaced Volcano Crown, which is still here, unused.)
    public partial class GorillaFighter
    {
        private const float LvStab = 0.35f, LvMelt = 0.6f, LvRide = 1.1f, LvGeyser = 5.4f, LvBack = 6.1f, LvLanded = 6.6f, LvEnd = 8.2f;
        private static readonly float[] LvHits = { 1.6f, 2.3f, 3.0f, 3.7f, 4.4f };
        private const float LvSpeed = 9f; // how fast the river carries them (metres a second)

        private GorillaCutSet lvSet;
        private Transform lvSlab, lvGeyserCol;
        private readonly System.Collections.Generic.List<Transform> lvCover = new System.Collections.Generic.List<Transform>();
        private int lvShot = -1, lvHit;
        private Vector3 lvFwd, lvSide, lvSetHome;
        private bool lvStabbed, lvBlast, lvBackDone, lvLanded;

        private void RunLavaRiverSuper()
        {
            if (ShowingOff()) { KeepDown(); return; }
            float t = moveElapsed - wildAt;
            var o = opponent;
            if (Fresh2())
            {
                var cam = Camera.main;
                Vector3 cf = cam != null ? cam.transform.forward : Forward; cf.y = 0f;
                lvFwd = cf.sqrMagnitude > 1e-4f ? cf.normalized : Forward;
                lvSide = Vector3.Cross(Vector3.up, lvFwd);
                lvShot = -1; lvHit = 0; lvStabbed = lvBlast = lvBackDone = lvLanded = false; lvSet = null;
                anim.Play(Clip("SwordHeavy", "HammerSmash", "PowerPunch"), false, 1f);
                Said?.Invoke(this, "FEEL THE HEAT!");
            }
            // Where they stand on the slab (side by side across the river, facing each other).
            Vector3 meAt = superBase - lvSide * 1.1f, themAt = superBase + lvSide * 1.1f;
            if (t < LvBack)
            {
                transform.position = new Vector3(meAt.x, transform.position.y, meAt.z);
                Lift(0f);
                if (body != null) body.rotation = Quaternion.LookRotation(lvSide);
            }
            if (t < LvMelt)
            {
                if (t > LvStab && !lvStabbed)
                {
                    lvStabbed = true;
                    Vector3 at = Vector3.Lerp(meAt, themAt, 0.35f);
                    GorillaSuperFx.Flash(at + Vector3.up * 0.3f, new Color(1f, 0.5f, 0.1f), 3f, 0.3f);
                    GorillaSuperFx.Crater(at, 2.5f);
                    SuperImpact?.Invoke(this, at, 1.4f, new Color(1f, 0.5f, 0.1f));
                }
                StPlace(themAt, Quaternion.LookRotation(-lvSide));
                LvShot(1, superBase - lvFwd * 6f + Vector3.up * 2.4f, superBase + Vector3.up * 0.6f, 50f);
                return;
            }
            if (lvSet == null && t < LvBack) BuildLavaRiver();
            if (t < LvBack) { LvPlay(t, o, themAt); return; }
            // ----- back in the arena -----
            if (!lvBackDone)
            {
                lvBackDone = true;
                LavaRiverCleanup();
                anim.Play(Clip("Taunt", "Flex", "Idle"), false, 1f);
            }
            Vector3 land = ClampToArena(superBase + lvFwd * 1.2f);
            Vector3 me = ClampToArena(superBase - lvFwd * 1.4f);
            transform.position = new Vector3(me.x, transform.position.y, me.z);
            Lift(0f);
            if (body != null) body.rotation = Quaternion.LookRotation((land - me).sqrMagnitude > 1e-4f ? (land - me).normalized : lvFwd);
            if (t < LvLanded)
            {
                float k = Mathf.Clamp01((t - LvBack) / (LvLanded - LvBack));
                StPlace(land + Vector3.up * 14f * (1f - k * k), Quaternion.LookRotation(lvFwd) * Quaternion.Euler(-80f - 300f * k, 0f, 0f));
            }
            else
            {
                if (!lvLanded) { lvLanded = true; Impact(land, 2.4f); LieFlat(o); Said?.Invoke(this, "TOO HOT TO HANDLE!"); }
                StPlace(land, Quaternion.LookRotation(lvFwd));
            }
            LvShot(9, land - lvSide * 6.5f - lvFwd * 1.5f + Vector3.up * 1.5f, Vector3.Lerp(land, me, 0.4f) + Vector3.up * 1.2f, 50f);
            if (t < LvEnd) return;
            HasSuperShot = false;
            Finish(10f);
            KeepDown();
        }

        private void BuildLavaRiver()
        {
            lvSet = GorillaCutSet.Open("Lava river", superBase, lvFwd);
            var s = lvSet;
            lvSetHome = s.transform.position;
            s.Sky = new Color(0.12f, 0.03f, 0.02f); s.FogColor = new Color(0.25f, 0.07f, 0.03f); s.FogStart = 20f; s.FogEnd = 90f;
            s.Ambient = new Color(0.5f, 0.3f, 0.25f);
            var rock = new Color(0.13f, 0.09f, 0.08f); var lava = new Color(1f, 0.42f, 0.05f);
            // The river: a long glowing channel, crust drifting on it, canyon walls both sides with lava falls.
            const float L = 140f;
            s.Part(PrimitiveType.Cube, "Lava river", lava, new Vector3(0f, -0.35f, L * 0.5f - 20f), new Vector3(14f, 0.1f, L), glow: true);
            var rnd = new System.Random(13);
            for (int i = 0; i < 70; i++)
                s.Part(PrimitiveType.Cube, "Crust", new Color(0.25f, 0.07f, 0.03f), new Vector3((float)rnd.NextDouble() * 12f - 6f, -0.28f, -18f + (float)rnd.NextDouble() * L), new Vector3(0.8f + (float)rnd.NextDouble() * 2f, 0.05f, 0.6f + (float)rnd.NextDouble() * 2f), new Vector3(0f, (float)rnd.NextDouble() * 180f, 0f));
            for (int i = 0; i < 36; i++)
            {
                float z = -20f + i * 4f;
                for (int side = -1; side <= 1; side += 2)
                {
                    float h = 9f + (float)rnd.NextDouble() * 9f;
                    s.Part(PrimitiveType.Cube, "Canyon wall", rock, new Vector3(side * (8f + (float)rnd.NextDouble() * 1.5f), h * 0.5f - 0.5f, z), new Vector3(3f + (float)rnd.NextDouble() * 2f, h, 4.2f), new Vector3(0f, (float)rnd.NextDouble() * 20f - 10f, side * -6f));
                    if (i % 5 == 2) s.Part(PrimitiveType.Cube, "Lava fall", new Color(1f, 0.55f, 0.1f), new Vector3(side * 6.6f, h * 0.45f, z), new Vector3(0.8f, h * 0.9f, 1.4f), glow: true);
                }
                if (i % 7 == 4) s.Part(PrimitiveType.Cylinder, "Geyser", new Color(1f, 0.7f, 0.25f), new Vector3((float)rnd.NextDouble() * 8f - 4f, 3f, z), new Vector3(1.1f, 3.5f, 1.1f), glow: true);
            }
            // Glowing embers in the air, a red sky band over the canyon.
            for (int i = 0; i < 60; i++)
                s.Part(PrimitiveType.Sphere, "Ember", new Color(1f, 0.6f, 0.2f), new Vector3((float)rnd.NextDouble() * 14f - 7f, 1f + (float)rnd.NextDouble() * 10f, -10f + (float)rnd.NextDouble() * 120f), Vector3.one * 0.12f, glow: true);
            // The slab they ride (it stays under them: the river and the canyon slide past instead).
            lvSlab = s.Part(PrimitiveType.Cylinder, "Rock slab", new Color(0.2f, 0.15f, 0.13f), Vector3.zero, new Vector3(4.6f, 0.25f, 3.2f));
            lvSlab.SetParent(null, true);
            s.Part(PrimitiveType.Cylinder, "Slab glow edge", lava, new Vector3(0f, -0.12f, 0f), new Vector3(1.05f, 0.4f, 1.05f), default, lvSlab, glow: true);
            // The arena floor around them, cracking up and sinking into the lava as the set appears.
            lvCover.Clear();
            for (int x = -2; x <= 2; x++)
                for (int z = -2; z <= 2; z++)
                {
                    if (x == 0 && z == 0) continue;
                    var c = s.Part(PrimitiveType.Cube, "Melting floor", new Color(0.55f, 0.45f, 0.32f), new Vector3(x * 4f, 0f, z * 4f), new Vector3(3.95f, 0.2f, 3.95f));
                    c.SetParent(null, true);
                    lvCover.Add(c);
                }
            lvGeyserCol = s.Part(PrimitiveType.Cylinder, "Big geyser", new Color(1f, 0.75f, 0.3f), Vector3.zero, Vector3.zero, glow: true);
            lvGeyserCol.SetParent(null, true);
            // The lamps ride along with the slab (the set slides away behind them: lamps left in it took the light away).
            s.Lamp(new Vector3(0f, 3f, 4f), new Color(1f, 0.5f, 0.15f), 30f, 3.4f).transform.SetParent(lvSlab, true);
            s.Lamp(new Vector3(0f, 12f, -8f), new Color(1f, 0.6f, 0.4f), 40f, 1.8f).transform.SetParent(lvSlab, true);
            s.Lamp(new Vector3(4f, 4f, -5f), new Color(1f, 0.7f, 0.5f), 18f, 1.6f).transform.SetParent(lvSlab, true); // a warm fill on their faces
        }

        private void LvPlay(float t, GorillaFighter o, Vector3 themAt)
        {
            // The river carries them: the whole canyon slides past (backwards along the river).
            float ride = Mathf.Max(0f, t - LvRide);
            float dist = LvSpeed * ride * Mathf.Clamp01(ride * 1.2f);
            if (lvSet != null) lvSet.transform.position = lvSetHome - lvFwd * dist;
            float bob = 0.12f * Mathf.Sin(t * 3f), tilt = 3f * Mathf.Sin(t * 2.2f);
            if (lvSlab != null) { lvSlab.position = superBase + Vector3.up * (-0.15f + bob); lvSlab.rotation = Quaternion.LookRotation(lvFwd) * Quaternion.Euler(tilt, 0f, tilt * 0.6f); }
            // The arena floor tiles crack, tip and sink into the lava.
            for (int i = 0; i < lvCover.Count; i++)
            {
                var c = lvCover[i];
                if (c == null) continue;
                float k = Mathf.Clamp01((t - LvMelt - (i % 5) * 0.06f) / 0.6f);
                if (k <= 0f) continue;
                c.position += Vector3.down * Time.deltaTime * 3f * k - lvFwd * Time.deltaTime * LvSpeed * Mathf.Clamp01(ride);
                c.rotation = Quaternion.Euler(k * 12f * ((i % 2) * 2 - 1), 0f, k * 9f * ((i % 3) - 1));
                if (k >= 1f) c.gameObject.SetActive(false);
            }
            transform.position = new Vector3(transform.position.x, 0f, transform.position.z);
            Lift(bob + 0.1f);
            // The blows, one after another; they stagger on the slab's edge.
            while (lvHit < LvHits.Length && t >= LvHits[lvHit])
            {
                Vector3 at = themAt + Vector3.up * o.height * 0.55f;
                WildDamage(1.8f, at);
                GorillaSuperFx.Flash(at, new Color(1f, 0.6f, 0.2f), 2f, 0.2f);
                GorillaSlash.At(at, 1.8f * scale, 4, new Color(1f, 0.5f, 0.1f));
                SuperImpact?.Invoke(this, at, 1f, new Color(1f, 0.5f, 0.1f));
                Hitstop(0.06f);
                o.anim.Play("HitHead", false, 1.3f);
                string[] swings = { "SwordOutward", "SwordChop", "Hook", "SwordHeavy", "Uppercut" };
                anim.Play(Clip(swings[lvHit], "Cross", "Hook"), false, 1.3f);
                if (lvHit == 0) Said?.Invoke(this, "ALL ABOARD!");
                if (lvHit == 3) Said?.Invoke(this, "HOT HOT HOT!");
                lvHit++;
            }
            // The geyser right under them: up they go.
            Vector3 v = themAt + Vector3.up * (bob + 0.1f);
            if (t >= LvGeyser)
            {
                if (!lvBlast)
                {
                    lvBlast = true;
                    WildDamage(4f, themAt + Vector3.up);
                    GorillaSuperFx.Flash(themAt + Vector3.up, new Color(1f, 0.75f, 0.3f), 4f, 0.3f);
                    SuperImpact?.Invoke(this, themAt, 2f, new Color(1f, 0.6f, 0.2f));
                    SuperSlowMo?.Invoke(0.25f, 0.4f);
                    Said?.Invoke(this, "ERUPTION!");
                    o.anim.Play(o.anim.Has("Thrown") ? "Thrown" : "HitHead", false, 1.2f);
                }
                float k = (t - LvGeyser) / (LvBack - LvGeyser);
                v = themAt + Vector3.up * 22f * k * (2f - k);
                if (lvGeyserCol != null) { lvGeyserCol.position = themAt + Vector3.up * 6f; lvGeyserCol.localScale = new Vector3(1.6f, 6f * Mathf.Clamp01(k * 3f), 1.6f); }
            }
            StPlace(v, Quaternion.LookRotation(-lvSide) * Quaternion.Euler(t >= LvGeyser ? -400f * (t - LvGeyser) : 0f, 0f, 0f));
            // Shots: the floor melts; side on along the river; low behind the slab; the geyser.
            if (t < LvRide + 0.3f) LvShot(2, superBase - lvFwd * 7f + lvSide * 3f + Vector3.up * 3f, superBase + Vector3.up * 0.5f, 55f);
            else if (t < LvHits[2]) LvShot(3, superBase - lvSide * 5.5f + lvFwd * 2f + Vector3.up * 1.6f, superBase + Vector3.up * 1.2f, 55f);
            else if (t < LvGeyser) LvShot(4, superBase - lvFwd * 6f + Vector3.up * 0.8f, superBase + lvFwd * 3f + Vector3.up * 1.6f, 60f);
            else LvShot(5, superBase - lvFwd * 8f + lvSide * 3f + Vector3.up * 1f, v, 60f);
        }

        private void LvShot(int id, Vector3 pos, Vector3 look, float fov)
        {
            if (id != lvShot) { lvShot = id; MovieShotId++; }
            HasSuperShot = true;
            SuperShotPos = pos; SuperShotLook = look; SuperShotFov = fov;
            SuperFocus = look;
        }

        private void LavaRiverCleanup()
        {
            foreach (var c in lvCover) if (c != null) Destroy(c.gameObject);
            lvCover.Clear();
            if (lvSlab != null) Destroy(lvSlab.gameObject);
            if (lvGeyserCol != null) Destroy(lvGeyserCol.gameObject);
            lvSlab = null; lvGeyserCol = null;
            if (lvSet != null) { lvSet.Close(); lvSet = null; }
        }
    }
}
