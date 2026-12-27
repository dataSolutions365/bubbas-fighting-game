using UnityEngine;

namespace Bubba.Gorilla
{
    /// Heart of the Volcano (Fire King's LIGHTS OUT; Preston 12-27 "transform him into a dragon", first version): one
    /// punch down smashes them through the arena floor... and they fall into the heart of a volcano, landing on a rock
    /// in a lake of lava. Fire King drops in after them, raises his flaming sword and sinks into the lava. It glows and
    /// swells, and he bursts out of it as the giant fire dragon (Preston's dragon model). It snatches them in its
    /// claws, flies up and out of the top of the volcano into the night, lets go, and one huge breath of fire leaves
    /// nothing of them but a spark in the clouds. He lands on the crater's rim as himself again, smoking.
    /// Kid-safe: fire, light and a twinkle, nothing gory. Filmed like a movie: its own shots, hard cuts.
    public partial class GorillaFinisher
    {
        private const float VoPunch = 0.45f, VoIn = 1.0f, VoLand = 1.5f, VoKingIn = 1.6f, VoKingDown = 2.0f, VoRaise = 2.1f,
            VoSink = 2.4f, VoGlow = 2.9f, VoBurst = 3.4f, VoUp = 4.1f, VoSnatch = 4.6f, VoOut = 5.8f, VoDrop = 6.0f,
            VoFire = 6.25f, VoSpark = 7.0f, VoRim = 7.4f, VoEnd = 9.2f;

        private static readonly Vector3 VolcanoAt = new Vector3(-400f, -600f, 0f);
        private const float VoRimY = 34f, VoRadius = 16f;

        private Transform voSet, voSwell, voDragon;
        private Light voLava;
        private ParticleSystem voBreath;
        private int voStep;
        private bool voMoved, voWinnerMoved, voFogSaved, voFogWas, voWinnerHidden;
        private Vector3 voMovedPos, voWinnerPos, voFrom, voFwd, voSide, voDragonHead, voDropFrom;
        private Quaternion voMovedRot, voWinnerRot;
        private Vector3 voDragonScale = Vector3.one;
        private readonly System.Collections.Generic.List<Renderer> voWinnerOff = new System.Collections.Generic.List<Renderer>();

        private Vector3 VoAt(float x, float y, float z) => VolcanoAt + new Vector3(x, y, z);
        private static readonly Vector3 VoVictimRock = new Vector3(2f, 1.2f, 3f), VoKingRock = new Vector3(-3.5f, 1.2f, -1f);

        private void BeginVolcano()
        {
            voStep = 0; voMoved = voWinnerMoved = voFogSaved = voWinnerHidden = false; voWinnerOff.Clear();
            var cam = Camera.main;
            Vector3 f = cam != null ? cam.transform.forward : Vector3.forward; f.y = 0f;
            voFwd = f.sqrMagnitude > 1e-4f ? f.normalized : Vector3.forward;
            voSide = Vector3.Cross(Vector3.up, voFwd);
            voFrom = spot;
            BuildVolcano();
            var prefab = Resources.Load<GameObject>("Finishers/FireDragon");
            if (prefab != null)
            {
                var go = Instantiate(prefab);
                go.name = "Fire King dragon";
                made.Add(go);
                voDragon = go.transform;
                var mat = FinisherMat("FireDragon");
                var rs = go.GetComponentsInChildren<Renderer>();
                foreach (var r in rs)
                {
                    if (mat != null) r.sharedMaterial = mat;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    if (r is SkinnedMeshRenderer sk) sk.updateWhenOffscreen = true;
                }
                foreach (var a in go.GetComponentsInChildren<Animator>()) a.enabled = false;
                RigDragon(go.transform);
                if (rs.Length > 0)
                {
                    var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                    voDragonScale = go.transform.localScale * (11f / Mathf.Max(0.1f, Mathf.Max(b.size.x, b.size.z))); // a giant: eleven metres nose to tail
                }
                go.transform.localScale = Vector3.zero;
            }
            victim.HoldPose(false);
            winner?.FinisherMove(1.2f, "HammerSmash", "PowerPunch", "SwordHeavy");
            winner?.Announce("DOWN YOU GO!");
        }

        private void BuildVolcano()
        {
            voSet = new GameObject("Volcano").transform;
            voSet.position = VolcanoAt;
            made.Add(voSet.gameObject);
            Transform P(PrimitiveType t, string n, Color c, Vector3 at, Vector3 size, Vector3 euler = default)
            {
                var s = Shape(t, n, c);
                LitSolid(s, c);
                s.SetParent(voSet, false);
                s.localPosition = at; s.localScale = size; s.localRotation = Quaternion.Euler(euler);
                return s;
            }
            var rock = new Color(0.24f, 0.16f, 0.13f, 1f);
            var hot = new Color(1f, 0.42f, 0.05f, 1f);
            // Night sky and stars over the crater; a sea of cloud round the mountain far below the rim.
            P(PrimitiveType.Sphere, "Night sky", new Color(0.05f, 0.03f, 0.06f, 1f), new Vector3(0f, 30f, 0f), Vector3.one * 260f);
            var rnd = new System.Random(11);
            for (int i = 0; i < 50; i++)
            {
                float a = (float)rnd.NextDouble() * Mathf.PI * 2f, el = 0.3f + (float)rnd.NextDouble();
                P(PrimitiveType.Sphere, "Star", Color.white, new Vector3(Mathf.Cos(a) * 120f * Mathf.Cos(el), 30f + 120f * Mathf.Sin(el), Mathf.Sin(a) * 120f * Mathf.Cos(el)), Vector3.one * 0.5f);
            }
            for (int i = 0; i < 50; i++)
            {
                float a = (float)rnd.NextDouble() * Mathf.PI * 2f, d = 40f + (float)rnd.NextDouble() * 70f, s = 10f + (float)rnd.NextDouble() * 14f;
                P(PrimitiveType.Sphere, "Cloud", new Color(0.35f, 0.25f, 0.3f, 0.9f), new Vector3(Mathf.Cos(a) * d, 14f + (float)rnd.NextDouble() * 5f, Mathf.Sin(a) * d), new Vector3(s, s * 0.3f, s * 0.8f));
            }
            // The crater wall: a ring of tall leaning slabs, glowing cracks, widening to the rim; the outside slopes.
            for (int i = 0; i < 28; i++)
            {
                float a = i * (360f / 28f);
                Quaternion q = Quaternion.Euler(0f, a, 0f);
                float jag = 1f + 0.15f * (float)rnd.NextDouble();
                P(PrimitiveType.Cube, "Crater wall", rock, q * new Vector3(0f, VoRimY * 0.5f, VoRadius + 2f), new Vector3(5f, VoRimY * jag, 2.5f), new Vector3(-12f, a, 0f));
                if (i % 3 == 0) P(PrimitiveType.Cube, "Glowing crack", hot, q * new Vector3(0f, 4f + (float)rnd.NextDouble() * 10f, VoRadius + 0.6f), new Vector3(0.2f, 4f + (float)rnd.NextDouble() * 5f, 0.1f), new Vector3(-12f, a, (float)rnd.NextDouble() * 30f - 15f));
                P(PrimitiveType.Cube, "Mountain side", new Color(0.09f, 0.07f, 0.07f, 1f), q * new Vector3(0f, VoRimY * 0.45f, VoRadius + 16f), new Vector3(8f, 2f, 34f), new Vector3(42f, a, 0f));
            }
            // The lava lake, its brighter heart, rocks standing out of it.
            P(PrimitiveType.Cylinder, "Lava", hot, new Vector3(0f, 0f, 0f), new Vector3(VoRadius * 2.2f, 0.05f, VoRadius * 2.2f));
            P(PrimitiveType.Cylinder, "Lava heart", new Color(1f, 0.8f, 0.3f, 1f), new Vector3(0f, 0.04f, 0f), new Vector3(9f, 0.03f, 9f));
            for (int i = 0; i < 14; i++)
            {
                float a = (float)rnd.NextDouble() * Mathf.PI * 2f, d = 5f + (float)rnd.NextDouble() * 10f;
                P(PrimitiveType.Cube, "Crust", new Color(0.2f, 0.06f, 0.03f, 1f), new Vector3(Mathf.Cos(a) * d, 0.06f, Mathf.Sin(a) * d), new Vector3(1.5f + (float)rnd.NextDouble() * 2f, 0.06f, 1f + (float)rnd.NextDouble() * 2f), new Vector3(0f, (float)rnd.NextDouble() * 180f, 0f));
            }
            P(PrimitiveType.Cylinder, "Rock", rock, new Vector3(VoVictimRock.x, VoVictimRock.y * 0.5f, VoVictimRock.z), new Vector3(3.4f, VoVictimRock.y * 0.5f, 3f));
            P(PrimitiveType.Cylinder, "Rock", rock, new Vector3(VoKingRock.x, VoKingRock.y * 0.5f, VoKingRock.z), new Vector3(3f, VoKingRock.y * 0.5f, 3f));
            // The swelling glow he bursts out of.
            voSwell = P(PrimitiveType.Sphere, "Lava swell", new Color(1f, 0.6f, 0.1f, 1f), new Vector3(-3.5f, -1f, -1f), Vector3.zero);
            // Light: the lava from below, a dim red moon from above.
            var lg = new GameObject("Lava light"); lg.transform.SetParent(voSet, false); lg.transform.localPosition = new Vector3(0f, 3f, 0f);
            voLava = lg.AddComponent<Light>(); voLava.type = LightType.Point; voLava.color = new Color(1f, 0.45f, 0.12f); voLava.range = 45f; voLava.intensity = 3f; voLava.shadows = LightShadows.None;
            var mg = new GameObject("Sky light"); mg.transform.SetParent(voSet, false); mg.transform.localPosition = new Vector3(10f, VoRimY + 20f, 10f);
            var ml = mg.AddComponent<Light>(); ml.type = LightType.Point; ml.color = new Color(0.7f, 0.5f, 0.6f); ml.range = 80f; ml.intensity = 1.5f; ml.shadows = LightShadows.None;
            // A big red moon, and its light over the whole mountain (the dragon and the rim were black on black up there).
            P(PrimitiveType.Sphere, "Moon", new Color(1f, 0.72f, 0.55f, 1f), new Vector3(-45f, VoRimY + 45f, 95f), Vector3.one * 22f);
            var dg = new GameObject("Moonlight wide"); dg.transform.SetParent(voSet, false);
            dg.transform.localRotation = Quaternion.LookRotation(new Vector3(45f, -40f, -95f).normalized);
            var dml = dg.AddComponent<Light>(); dml.type = LightType.Directional; dml.color = new Color(1f, 0.75f, 0.7f); dml.intensity = 1.0f; dml.shadows = LightShadows.None;
            // The crater's glow lighting the rim where he lands at the end.
            var rg = new GameObject("Rim light"); rg.transform.SetParent(voSet, false); rg.transform.localPosition = new Vector3(0f, VoRimY + 2.5f, -VoRadius + 2f);
            var rl = rg.AddComponent<Light>(); rl.type = LightType.Point; rl.color = new Color(1f, 0.5f, 0.15f); rl.range = 16f; rl.intensity = 3.5f; rl.shadows = LightShadows.None;
            // Smoke rising out of the crater the whole time.
            var smoke = GorillaStage.Flames(null, VoAt(0f, 1f, 0f), new Vector3(10f, 0.5f, 10f), 30f, 1.2f);
            made.Add(smoke.gameObject);
        }

        /// The dragon: its head at voDragonHead, flying toward `face`, nose up by `pitch`, wings folded (0..1) or
        /// beating, jaw open (0..1), its size 0..1.
        private void PoseVoDragon(float t, Vector3 face, float pitch, float fold, float open, float size)
        {
            if (voDragon == null || dragonHeadBone == null) return;
            voDragon.localScale = voDragonScale * size;
            face.y = 0f; face = face.sqrMagnitude > 1e-4f ? face.normalized : voFwd;
            Vector3 side = Vector3.Cross(face, Vector3.up).normalized;
            Quaternion attitude = Quaternion.AngleAxis(pitch, side);
            voDragon.rotation = attitude * Quaternion.LookRotation(face) * dragonFix;
            Vector3 F = attitude * face, U = attitude * Vector3.up;
            foreach (var kv in dragonRest) kv.Key.localRotation = kv.Value;
            float w = 2f * Mathf.PI * 1.4f * t;
            float down = (0.5f - 0.5f * Mathf.Cos(w)) * 50f * (1f - fold);
            float lag = Mathf.Sin(w - 0.9f) * 22f * (1f - fold);
            foreach (string s in new[] { "L", "R" })
            {
                var sh = DB("Wing" + s + "Shoulder"); var arm = DB("Wing" + s + "Arm"); var fore = DB("Wing" + s + "Forearm");
                var f1 = DB("Wing" + s + "Finger1a");
                if (sh == null || arm == null || f1 == null) continue;
                Vector3 outDir = Vector3.ProjectOnPlane(f1.position - sh.position, F).normalized;
                Swing(arm, outDir, -U, down);
                Swing(arm, outDir, -F, 75f * fold);
                Swing(arm, outDir, -U, 20f * fold);
                Vector3 out2 = fore != null ? (f1.position - fore.position).normalized : outDir;
                Swing(fore, out2, -U, lag);
                Swing(fore, out2, -F, 55f * fold);
            }
            for (int i = 0; i < 6; i++)
            {
                var tb = DB("Tail" + (i + 1));
                if (tb == null) continue;
                Turn(tb, Quaternion.AngleAxis((8f + 2.5f * i) * Mathf.Sin(t * 3f - i * 0.8f), U));
            }
            foreach (var n in new[] { "LegL", "LegR" }) Swing(DB(n), -U, F, 25f); // claws reaching forward, to grab
            if (dragonJawBone != null)
            {
                Vector3 headDir = dragonHeadBone.rotation * dragonHeadDir;
                Vector3 jd = dragonJawBone.rotation * dragonJawDir;
                Swing(dragonJawBone, jd, headDir, (1f - open) * 26f);
                float sNow = voDragon.localScale.x / dragonRestScale * dragonUnit;
                jd = dragonJawBone.rotation * dragonJawDir;
                dragonMouth = Vector3.Lerp(dragonHeadBone.position + headDir * DragonHeadLen * sNow, dragonJawBone.position + jd * DragonJawLen * sNow, 0.5f);
            }
            voDragon.position += voDragonHead - dragonHeadBone.position;
            if (dragonRim != null) { dragonRim.transform.position = voDragonHead - face * 6f + Vector3.up * 4f; dragonRim.intensity = 5f * size; dragonRim.range = 20f; }
        }

        /// Its feet (where it holds them): between its two feet bones, or under its body.
        private Vector3 VoClaws()
        {
            var l = DB("FootL"); var r = DB("FootR");
            if (l != null && r != null) return (l.position + r.position) * 0.5f;
            return voDragon != null ? voDragon.position - Vector3.up * 2f : voDragonHead - Vector3.up * 3f;
        }

        private Vector3 VoDragonHeadAt(float t, out Vector3 face, out float pitch, out float fold)
        {
            Vector3 lake = VoAt(VoKingRock.x, 0f, VoKingRock.z);
            Vector3 hover = VoAt(-2f, 12f, -5f);
            Vector3 grab = VoAt(VoVictimRock.x - 0.5f, VoVictimRock.y + 6.5f, VoVictimRock.z - 3.5f);
            Vector3 top = VoAt(0f, VoRimY + 12f, 6f);
            face = voFwd; pitch = 10f; fold = 0f;
            if (t < VoUp) { float k = Ease(VoBurst, VoUp, t); face = Vector3.forward; pitch = Mathf.Lerp(70f, 20f, k); fold = 1f - k; return Vector3.Lerp(lake + Vector3.up * 2f, hover, k); }
            if (t < VoSnatch) { float k = Ease(VoUp, VoSnatch, t); face = (grab - hover).normalized; pitch = -20f * k; return Vector3.Lerp(hover, grab, k); }
            if (t < VoOut) { float k = Ease(VoSnatch, VoOut, t); face = Vector3.forward; pitch = 55f; return Vector3.Lerp(grab, top, k); }
            // Out over the clouds: turns back toward the crater as it lets go, then breathes fire down at them.
            float k2 = Ease(VoOut, VoFire, t);
            face = Vector3.Slerp(Vector3.forward, Vector3.back, k2); pitch = Mathf.Lerp(30f, -25f, k2);
            return top + Vector3.forward * 4f * k2 + Vector3.up * Mathf.Sin(t * 2.5f) * 0.4f;
        }

        private Vector3 VoVictimFall(float t)
        {
            float u = t - VoDrop;
            return voDropFrom + Vector3.forward * 5f * u + Vector3.down * (4f * u * u + 2f * u);
        }

        private void Volcano(float t)
        {
            if (voStep == 0 && t > VoPunch)
            {
                voStep = 1;
                Burst(spot + Vector3.up * 0.3f, 30, new Color(1f, 0.6f, 0.1f), new Color(0.3f, 0.2f, 0.15f), 6f, 0.3f * S, 2f, true, 0.8f);
                GorillaSuperFx.Crater(spot, 2.4f);
                GorillaSuperFx.Flash(spot + Vector3.up * 0.5f, new Color(1f, 0.6f, 0.2f), 2.5f, 0.3f);
                victim.VictimMove(1.2f, "Thrown", "HitHead");
            }
            if (voStep == 1 && t > VoLand) { voStep = 2; Burst(VoAt(VoVictimRock.x, VoVictimRock.y, VoVictimRock.z), 20, new Color(1f, 0.5f, 0.1f), new Color(0.3f, 0.2f, 0.15f), 3f, 0.3f, 2f, false, 0.8f); victim.VictimMove(1f, "Dizzy", "HitHead"); }
            if (voStep == 2 && t > VoKingDown) { voStep = 3; Burst(VoAt(VoKingRock.x, VoKingRock.y, VoKingRock.z), 20, new Color(1f, 0.5f, 0.1f), new Color(0.3f, 0.2f, 0.15f), 3f, 0.3f, 2f, false, 0.8f); }
            if (voStep == 3 && t > VoRaise) { voStep = 4; winner?.FinisherMove(1f, "SwordPowerUp", "Flex", "Taunt"); winner?.Announce("RISE, DRAGON!"); }
            if (voStep == 4 && t > VoBurst)
            {
                voStep = 5;
                Vector3 at = VoAt(VoKingRock.x, 0.5f, VoKingRock.z);
                Burst(at, 60, new Color(1f, 0.7f, 0.2f), new Color(1f, 0.3f, 0.05f), 10f, 0.4f, 6f, true, 1.4f);
                GorillaSuperFx.Flash(at + Vector3.up * 2f, new Color(1f, 0.6f, 0.2f), 6f, 0.4f);
                winner?.Announce("ROOOAAARRR!");
            }
            if (voStep == 5 && t > VoSnatch) { voStep = 6; victim.VictimMove(1f, "Thrown", "HitHead"); }
            if (voStep == 6 && t > VoDrop) { voStep = 7; voDropFrom = victim.transform.position; }
            if (voStep == 7 && t > VoFire)
            {
                voStep = 8;
                voBreath = GorillaStage.Flames(null, dragonMouth, new Vector3(0.6f, 0.6f, 0.6f), 260f, 1.4f);
                made.Add(voBreath.gameObject);
            }
            if (voStep == 8 && t > VoSpark)
            {
                voStep = 9;
                Vector3 last = VoVictimFall(VoSpark);
                Hide();
                Burst(last, 50, new Color(1f, 0.8f, 0.3f), new Color(1f, 0.3f, 0.05f), 8f, 0.5f, 0f, true, 0.8f);
                TrebSparkle(last);
                if (voBreath != null) { var em = voBreath.emission; em.rateOverTime = 0f; }
            }
            if (voStep == 9 && t > VoRim)
            {
                voStep = 10;
                Burst(VoAt(0f, VoRimY + 1f, -VoRadius - 1.5f), 40, new Color(0.3f, 0.28f, 0.28f), new Color(0.6f, 0.55f, 0.5f), 2f, 0.6f, -0.4f, false, 1.6f); // smoking
                winner?.FinisherMove(1f, "Taunt", "Flex", "Idle");
                winner?.Announce("BURNED OUT.");
            }
        }

        private void VolcanoLate(float t)
        {
            bool there = t >= VoIn;
            if (there && !voFogSaved) { voFogWas = RenderSettings.fog; voFogSaved = true; RenderSettings.fog = false; }
            if (voLava != null) voLava.intensity = 3f + 0.6f * Mathf.Sin(t * 7f) + (t > VoGlow && t < VoBurst + 0.3f ? 4f * Ease(VoGlow, VoBurst, t) : 0f);
            // The lava swells where he went under.
            if (voSwell != null)
            {
                float g = Ease(VoGlow, VoBurst, t) * (1f - Ease(VoBurst, VoBurst + 0.15f, t));
                voSwell.localScale = new Vector3(6f, 3f, 6f) * g * (1f + 0.08f * Mathf.Sin(t * 30f));
            }
            // The dragon.
            float size = t < VoBurst ? 0f : t < VoRim ? Ease(VoBurst, VoBurst + 0.25f, t) : 0f;
            if (voDragon != null)
            {
                voDragonHead = VoDragonHeadAt(t, out var face, out var pitch, out var fold);
                float open = t < VoUp ? 0.7f : t < VoSnatch ? 0.5f : t < VoFire - 0.2f ? 0.3f : t < VoSpark + 0.2f ? 1f : 0.3f;
                PoseVoDragon(t, face, pitch, fold, open, size);
                if (voBreath != null) { voBreath.transform.position = dragonMouth; voBreath.transform.rotation = Quaternion.LookRotation((VoVictimFall(Mathf.Min(t, VoSpark)) - dragonMouth).normalized); }
            }
            // Them.
            if (t > VoPunch && !hidden)
            {
                voMovedPos = victim.transform.position; voMovedRot = victim.transform.rotation; voMoved = true;
                Vector3 p; Quaternion r;
                Vector3 rockTop = VoAt(VoVictimRock.x, VoVictimRock.y, VoVictimRock.z);
                if (t < VoIn) { float u = t - VoPunch; p = voFrom + Vector3.down * (3f * u + 8f * u * u); r = Quaternion.Euler(-30f - 200f * u, 0f, 0f); }
                else if (t < VoLand) { float k = (t - VoIn) / (VoLand - VoIn); p = Vector3.Lerp(rockTop + Vector3.up * 20f, rockTop, k * k); r = Quaternion.Euler(-200f - 300f * k, 0f, 0f); }
                else if (t < VoSnatch) { p = rockTop; Vector3 k2 = VoAt(VoKingRock.x, 0f, VoKingRock.z) - rockTop; k2.y = 0f; r = Quaternion.LookRotation(k2.sqrMagnitude > 1e-4f ? k2.normalized : Vector3.back); }
                else if (t < VoDrop) { p = voDragon != null ? VoClaws() - Vector3.up * victim.height * 0.9f : rockTop + Vector3.up * 10f * (t - VoSnatch); r = Quaternion.Euler(10f * Mathf.Sin(t * 6f), 0f, 0f); }
                else { p = VoVictimFall(t); r = Quaternion.Euler(-400f * (t - VoDrop), 30f, 0f); }
                victim.transform.SetPositionAndRotation(p, Quaternion.identity);
                if (victim.body != null) victim.body.rotation = r;
            }
            // Him: in the arena, then dropping into the crater after them, on his rock, under the lava, on the rim.
            if (there && winner != null)
            {
                SaveVoWinner();
                Vector3 kingRock = VoAt(VoKingRock.x, VoKingRock.y, VoKingRock.z);
                Vector3 p;
                if (t < VoKingIn) p = VoAt(0f, -40f, 0f);
                else if (t < VoKingDown) { float k = (t - VoKingIn) / (VoKingDown - VoKingIn); p = Vector3.Lerp(kingRock + Vector3.up * 18f, kingRock, k * k); }
                else if (t < VoSink) p = kingRock;
                else if (t < VoRim) p = kingRock + Vector3.down * 4f * Ease(VoSink, VoGlow, t);
                else p = VoAt(0f, VoRimY + 1f, -VoRadius - 1.5f);
                winner.transform.position = p;
                bool show = t < VoBurst || t >= VoRim;
                SetWinnerShown(show);
                Vector3 look = t < VoRim ? (VoAt(VoVictimRock.x, 0f, VoVictimRock.z) - kingRock) : Vector3.forward;
                look.y = 0f;
                if (winner.body != null && look.sqrMagnitude > 1e-4f) winner.body.rotation = Quaternion.LookRotation(look.normalized);
            }
            VolcanoShot(t);
        }

        private void SaveVoWinner()
        {
            voWinnerPos = winner.transform.position; voWinnerRot = winner.transform.rotation; voWinnerMoved = true;
        }

        /// Hides Fire King's own body while he's the dragon.
        private void SetWinnerShown(bool on)
        {
            if (winner == null || on == !voWinnerHidden) return;
            if (!on)
            {
                foreach (var r in winner.GetComponentsInChildren<Renderer>()) if (r.enabled && !(r is ParticleSystemRenderer)) { r.enabled = false; voWinnerOff.Add(r); }
                voWinnerHidden = true;
            }
            else
            {
                foreach (var r in voWinnerOff) if (r != null) r.enabled = true;
                voWinnerOff.Clear();
                voWinnerHidden = false;
            }
        }

        private void VolcanoShot(float t)
        {
            ShotFov = 0f;
            if (t > VoEnd) { HasShot = false; return; }
            float h = winner != null ? winner.height : 1.95f;
            if (t < VoIn)
            {
                Vector3 me = winner != null ? winner.transform.position : spot - voSide * 2f;
                Vector3 mid = Vector3.Lerp(me, spot, 0.6f);
                ShotPos = mid - voSide * 4.5f * S + Vector3.up * 2.4f * S; ShotLook = mid + Vector3.down * 0.5f;
            }
            else if (t < VoKingDown)
            {
                // Down in the crater, looking up the walls: they fall in, then he drops in after.
                ShotPos = VoAt(6f, 2f, -8f); ShotLook = VoAt(VoVictimRock.x - 1f, 5f, VoVictimRock.z);
                ShotFov = 58f;
            }
            else if (t < VoBurst)
            {
                // Close on him: sword up, then down into the lava, which glows and swells.
                ShotPos = VoAt(VoKingRock.x + 3.5f, 2.6f, VoKingRock.z - 5.5f); ShotLook = VoAt(VoKingRock.x, 2f, VoKingRock.z);
                ShotFov = 50f;
            }
            else if (t < VoSnatch + 0.3f)
            {
                // Low and wide: the dragon bursts out of the lava and comes for them.
                ShotPos = VoAt(8f, 1.8f, -11f); ShotLook = Vector3.Lerp(voDragonHead, VoAt(VoVictimRock.x, 3f, VoVictimRock.z), 0.4f);
                ShotFov = 62f;
            }
            else if (t < VoOut)
            {
                // Up the crater after it, them in its claws.
                ShotPos = VoAt(-6f, 4f + (t - VoSnatch) * 18f, -10f); ShotLook = voDragonHead + Vector3.down * 3f;
                ShotFov = 60f;
            }
            else if (t < VoRim)
            {
                // Above the clouds: it lets go, turns, breathes fire, a spark.
                ShotPos = VoAt(30f, VoRimY + 20f, -24f); // well back: from close up its wings swept across the lens ShotLook = Vector3.Lerp(voDragonHead, hidden ? VoVictimFall(VoSpark) : victim.transform.position, 0.6f);
                ShotFov = 46f;
            }
            else
            {
                // He lands on the rim as himself, smoking, the glow behind him.
                Vector3 me = VoAt(0f, VoRimY + 1f, -VoRadius - 1.5f);
                ShotPos = me + new Vector3(1.4f, h * 0.55f, -h * 2.1f); ShotLook = me + Vector3.up * h * 0.6f;
                ShotFov = 50f;
            }
            HasShot = true;
        }

        private void UnmoveVolcanoVictim()
        {
            if (voWinnerMoved && winner != null) winner.transform.SetPositionAndRotation(voWinnerPos, voWinnerRot);
            voWinnerMoved = false;
            if (!voMoved || victim == null) return;
            voMoved = false;
            victim.transform.SetPositionAndRotation(voMovedPos, voMovedRot);
        }

        private void ReleaseVolcano()
        {
            if (voFogSaved) { RenderSettings.fog = voFogWas; voFogSaved = false; }
            SetWinnerShown(true);
        }
    }
}
