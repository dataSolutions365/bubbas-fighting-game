using System.Collections.Generic;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// Dragon Form (Fire King): he bursts into flame and a fire dragon rises out of it, spiralling up to hang
    /// over the ring. It breathes a stream of fire down on the one on the mat until they go up in a pillar of
    /// flame, then dives back into him and he's standing there again. Nothing gory: fire, smoke and light.
    /// The dragon is a model if one is in Resources/Finishers/FireDragon; until then, a serpent of living flame.
    public partial class GorillaFinisher
    {
        private const float DragonRise = 0.3f, DragonUp = 1.2f, DragonBreath = 1.35f, DragonBlast = 2.3f,
                            DragonDive = 2.45f, DragonHome = 2.95f, DragonLength = 3.2f;
        private const int DragonBones = 26;
        private static readonly Color DragonFire = new Color(1f, 0.45f, 0.06f);
        private Vector3 dragonFrom, dragonHead, dragonFace;
        private readonly List<Transform> dragonBody = new List<Transform>(), dragonCore = new List<Transform>(), dragonHeadParts = new List<Transform>(), dragonWings = new List<Transform>();
        private Transform dragonModel, dragonEyes;
        private Vector3 dragonModelBase = Vector3.one;
        private ParticleSystem dragonFlames, victimFlames;
        private Light dragonLamp;
        private float dragonPuff;
        private bool dragonHidKing;

        private void BeginDragon()
        {
            if (winner == null) return;
            winner.FinisherMove(1f, "SwordPowerUp", "Flex", "Taunt");
            winner.Announce("RISE, DRAGON!");
            dragonFrom = new Vector3(winner.transform.position.x, 0f, winner.transform.position.z);
            dragonFace = away;
            GorillaSuperFx.Plume(dragonFrom, 3f * winner.scale, 1.2f * winner.scale, 0.8f);
            var prefab = Resources.Load<GameObject>("Finishers/FireDragon");
            if (prefab != null)
            {
                var go = Instantiate(prefab);
                go.name = "Fire dragon";
                made.Add(go);
                dragonModel = go.transform;
                var mat = Resources.Load<Material>("Finishers/FireDragon");
                var rs = go.GetComponentsInChildren<Renderer>();
                foreach (var r in rs)
                {
                    if (mat != null) r.sharedMaterial = mat;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    if (r is SkinnedMeshRenderer sk) sk.updateWhenOffscreen = true; // its bones swing far out of the rest bounds
                }
                RigDragon(go.transform);
                // About six and a half metres nose to tail (about three and a half tall hovering, wings up), whatever
                // size it was made at.
                if (rs.Length > 0)
                {
                    var b = rs[0].bounds;
                    foreach (var r in rs) b.Encapsulate(r.bounds);
                    float k = 6.5f / Mathf.Max(0.1f, Mathf.Max(b.size.x, b.size.z));
                    dragonModelBase = go.transform.localScale * k;
                }
                go.transform.localScale = Vector3.zero;
            }
            else
            {
                // The stand-in, built from soft flame so it reads as a dragon from the side: a long body (a dark
                // red outer flame round a hot orange core, thinning to the tail), a head with a snout, a jaw that
                // opens to breathe, two swept-back horns, glowing eyes, and two great wings of flame that beat.
                for (int i = 0; i < DragonBones; i++)
                {
                    float k = i / (float)(DragonBones - 1);
                    var outer = Shape(PrimitiveType.Quad, "Dragon flame", Color.Lerp(new Color(0.95f, 0.3f, 0.04f, 0.75f), new Color(0.55f, 0.06f, 0.02f, 0.55f), k));
                    Flame(outer, 0);
                    dragonBody.Add(outer);
                    var core = Shape(PrimitiveType.Quad, "Dragon flame", Color.Lerp(new Color(1f, 0.92f, 0.55f, 0.95f), new Color(1f, 0.45f, 0.08f, 0.8f), k));
                    Flame(core, 1);
                    dragonCore.Add(core);
                }
                string[] parts = { "Dragon snout", "Dragon jaw", "Dragon horn", "Dragon horn", "Dragon crest" };
                foreach (var n in parts)
                {
                    var p = Shape(PrimitiveType.Quad, n, n == "Dragon horn" ? new Color(1f, 0.75f, 0.3f, 0.95f) : new Color(1f, 0.6f, 0.15f, 0.95f));
                    Flame(p, 2);
                    dragonHeadParts.Add(p);
                }
                for (int w = 0; w < 2; w++)
                    for (int i = 0; i < 5; i++)
                    {
                        // Three long finger bones and the web between them; the far wing a little darker.
                        bool web = i >= 3;
                        Color c = web ? new Color(0.9f, 0.25f, 0.04f, w == 0 ? 0.7f : 0.5f) : new Color(1f, 0.6f, 0.15f, w == 0 ? 0.95f : 0.7f);
                        var p = Shape(PrimitiveType.Quad, "Dragon wing", c);
                        Flame(p, w == 0 ? -1 : -2);
                        dragonWings.Add(p);
                    }
                dragonEyes = Shape(PrimitiveType.Quad, "Dragon eyes", new Color(1f, 1f, 0.75f, 1f)).transform;
                Flame(dragonEyes, 3);
            }
            // Flames pouring off it the whole time.
            dragonFlames = GorillaStage.Flames(null, dragonFrom, new Vector3(0.6f, 0.4f, 0.6f), 0f, 0.7f);
            made.Add(dragonFlames.gameObject);
            var lightGo = new GameObject("Dragon light");
            made.Add(lightGo);
            dragonLamp = lightGo.AddComponent<Light>();
            dragonLamp.type = LightType.Point;
            dragonLamp.color = DragonFire;
            dragonLamp.range = 10f;
            dragonLamp.intensity = 0f;
        }

        /// The flat direction from the dragon toward the one on the mat.
        private Vector3 ToVictim()
        {
            Vector3 d = new Vector3(spot.x, 0f, spot.z) - new Vector3(dragonHead.x, 0f, dragonHead.z);
            return d.sqrMagnitude > 1e-4f ? d.normalized : dragonFace;
        }

        /// Where the dragon's head is: rising out of him in a spiral, hanging high over him, diving back in.
        private Vector3 DragonHeadAt(float t)
        {
            float big = winner != null ? winner.scale : 1f;
            Vector3 side = Vector3.Cross(Vector3.up, dragonFace);
            Vector3 hover = dragonFrom - dragonFace * 0.6f * big + Vector3.up * 3.6f * big;
            Vector3 low = dragonFrom + Vector3.up * 0.8f * big;
            if (t < DragonUp)
            {
                float k = Mathf.Clamp01((t - DragonRise) / (DragonUp - DragonRise));
                float a = k * 540f * Mathf.Deg2Rad;
                Vector3 circle = (side * Mathf.Cos(a) + dragonFace * Mathf.Sin(a)) * 1.3f * big * Mathf.Sin(k * Mathf.PI);
                return Vector3.Lerp(low, hover, Mathf.SmoothStep(0f, 1f, k)) + circle;
            }
            Vector3 sway = side * Mathf.Sin(t * 2.6f) * 0.5f * big + Vector3.up * Mathf.Sin(t * 5f) * 0.2f * big;
            if (t < DragonDive) return hover + sway;
            float d = Mathf.Clamp01((t - DragonDive) / (DragonHome - DragonDive));
            return Vector3.Lerp(hover + sway, low, d * d);
        }

        /// How big the dragon is: grows out of the flames, shrinks back into him.
        private float DragonSize(float t) =>
            Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - DragonRise) / 0.5f)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - DragonDive - 0.25f) / 0.25f)));

        private void PlaceDragon(float t)
        {
            if (winner == null) return;
            float big = winner.scale;
            float size = DragonSize(t);
            dragonHead = DragonHeadAt(t);
            // He's gone into the flames while the dragon is out; back when it dives into him.
            if (!dragonHidKing && t > DragonRise - 0.05f && t < DragonHome)
            {
                dragonHidKing = true;
                foreach (var r in winner.GetComponentsInChildren<Renderer>())
                    if (r.enabled && !made.Contains(r.gameObject)) { r.enabled = false; winnerHidden.Add(r); }
            }
            if (dragonHidKing && t >= DragonHome)
            {
                dragonHidKing = false;
                foreach (var r in winnerHidden) if (r != null) r.enabled = true;
                winnerHidden.Clear();
                GorillaSuperFx.Flash(dragonFrom + Vector3.up * winner.height * 0.5f, DragonFire, 1.8f * big, 0.35f);
            }
            Vector3 face = ToVictim();
            var cam = Camera.main;
            Quaternion billboard = cam != null ? cam.transform.rotation : Quaternion.identity;
            if (dragonModel != null)
            {
                dragonModel.localScale = dragonModelBase * size;
                PoseDragon(t, face);
            }
            else if (dragonBody.Count > 0)
            {
                // The body trails back from the head in a long S: hanging down while it rises, then streaming out
                // behind and below, with a slow wave running down it.
                float up = Mathf.Clamp01((t - DragonRise) / (DragonUp - DragonRise));
                Vector3 back = Vector3.Slerp(Vector3.down, (-face * 1.2f + Vector3.down * 0.6f).normalized, up);
                Vector3 side = Vector3.Cross(Vector3.up, face);
                float sz = Mathf.Max(0.05f, size);
                float spacing = 0.24f * big * Mathf.Max(0.2f, size);
                Vector3 Bone(int i)
                {
                    float k = i / (float)(DragonBones - 1);
                    return dragonHead + back * i * spacing
                         + Vector3.up * Mathf.Sin(t * 3.2f - i * 0.38f) * 0.45f * big * k * sz
                         + side * Mathf.Sin(t * 2.4f - i * 0.3f) * 0.25f * big * k * sz;
                }
                for (int i = 0; i < dragonBody.Count; i++)
                {
                    float k = i / (float)(DragonBones - 1);
                    Vector3 a = Bone(Mathf.Max(0, i - 1)), b = Bone(Mathf.Min(DragonBones - 1, i + 1));
                    float w = Mathf.Lerp(1.05f, 0.12f, k * k) * big * sz * (1f + 0.06f * Mathf.Sin(t * 20f + i));
                    Lay(dragonBody[i], a, b, w * 1.55f, spacing * 1.6f);
                    Lay(dragonCore[i], a, b, w * 0.75f, spacing * 1.4f);
                }
                // The head: a snout pointing at them, a jaw that drops open while it breathes, horns swept back.
                float open = step == 1 ? 0.35f + 0.08f * Mathf.Sin(t * 30f) : 0.08f;
                Vector3 h = dragonHead, fwd = (face + Vector3.down * 0.25f).normalized;
                Lay(dragonHeadParts[0], h - fwd * 0.25f * big, h + fwd * 1.05f * big, 0.62f * big * sz);
                Lay(dragonHeadParts[1], h - Vector3.up * 0.12f * big, h + (fwd + Vector3.down * open * 2f).normalized * 0.7f * big - Vector3.up * 0.1f * big, 0.28f * big * sz);
                Lay(dragonHeadParts[2], h + Vector3.up * 0.15f * big, h - face * 0.75f * big + Vector3.up * 0.6f * big, 0.12f * big * sz);
                Lay(dragonHeadParts[3], h + Vector3.up * 0.1f * big - face * 0.1f * big, h - face * 0.85f * big + Vector3.up * 0.35f * big, 0.1f * big * sz);
                Lay(dragonHeadParts[4], h - face * 0.2f * big, h - face * 0.9f * big + Vector3.down * 0.2f * big, 0.4f * big * sz);
                // The wings, from the shoulders a little way down the body, beating slowly.
                Vector3 shoulder = Bone(5);
                for (int wi = 0; wi < 2; wi++)
                {
                    float beat = Mathf.Sin(t * 4.2f + wi * 0.6f) * 22f;
                    Vector3[] tips = new Vector3[3];
                    for (int f2 = 0; f2 < 3; f2++)
                    {
                        float ang = 15f + f2 * 28f + beat + wi * 12f; // from straight up, swept back
                        Vector3 dir = Quaternion.AngleAxis(-ang, side) * Vector3.up;
                        if (Vector3.Dot(dir, -face) < 0f) dir = Quaternion.AngleAxis(ang, side) * Vector3.up;
                        float len = (2.4f - f2 * 0.35f) * big * sz;
                        tips[f2] = shoulder + dir * len;
                        Lay(dragonWings[wi * 5 + f2], shoulder, tips[f2], 0.1f * big * sz);
                    }
                    // The web: a broad soft sheet across the fingers.
                    for (int m = 0; m < 2; m++)
                    {
                        Vector3 pair = (tips[m] + tips[m + 1]) * 0.5f;
                        float span = (tips[m] - tips[m + 1]).magnitude;
                        Lay(dragonWings[wi * 5 + 3 + m], shoulder + (pair - shoulder) * 0.08f, pair, span * 0.95f);
                    }
                }
                if (dragonEyes != null)
                {
                    dragonEyes.position = h + fwd * 0.3f * big + Vector3.up * 0.12f * big;
                    dragonEyes.rotation = billboard;
                    dragonEyes.localScale = new Vector3(0.35f, 0.12f, 1f) * big * sz;
                }
            }
            if (dragonFlames != null)
            {
                dragonFlames.transform.position = dragonHead - dragonFace * 1.2f * (winner != null ? winner.scale : 1f) + Vector3.down * 0.6f; // off the body behind the head, so the head shape shows
                var em = dragonFlames.emission; em.rateOverTime = (dragonModel != null ? 45f : dragonBody.Count > 0 ? 70f : 180f) * size; // only a few licks off the model
            }
            if (dragonLamp != null && dragonModel == null) // (the model lights itself: PoseDragon)
            {
                dragonLamp.transform.position = dragonHead;
                dragonLamp.intensity = 5f * size;
            }
        }

        /// A soft flame quad of the stand-in dragon, drawn in a set order (wings behind, then body, head, eyes).
        private static void Flame(Transform q, int order)
        {
            var r = q.GetComponent<Renderer>();
            r.sharedMaterial.mainTexture = GorillaStage.Soft();
            r.sortingOrder = order;
            q.localScale = Vector3.zero;
        }

        /// Lays a soft quad from a to b, facing the camera: a long oval of flame (at least minLength long).
        private static void Lay(Transform q, Vector3 a, Vector3 b, float width, float minLength = 0f)
        {
            var cam = Camera.main;
            if (cam == null) return;
            var ct = cam.transform;
            Vector3 d = b - a;
            float x = Vector3.Dot(d, ct.right), y = Vector3.Dot(d, ct.up);
            float len = Mathf.Max(minLength, new Vector2(x, y).magnitude + width * 0.6f);
            q.position = (a + b) * 0.5f;
            q.rotation = ct.rotation * Quaternion.Euler(0f, 0f, Mathf.Atan2(y, x) * Mathf.Rad2Deg);
            q.localScale = new Vector3(len, Mathf.Max(0.001f, width), 1f);
        }

        private Vector3 DragonMouth() => dragonModel != null && dragonHeadBone != null ? dragonMouth : dragonHead + ToVictim() * 0.45f * (winner != null ? winner.scale : 1f);

        private void RunDragon(float t)
        {
            if (step == 0 && t > DragonBreath)
            {
                step = 1;
                winner?.Announce("DRAGON'S BREATH!");
                // They catch fire from head to toe.
                victimFlames = GorillaStage.Flames(victim.transform, Vector3.up * 0.3f * victim.height, new Vector3(0.7f, victim.height * 0.4f, 0.7f), 160f, 0.7f * S);
                made.Add(victimFlames.gameObject);
            }
            // A roaring stream of fire from its mouth down onto them.
            if (step == 1 && t < DragonBlast && Time.time > dragonPuff)
            {
                dragonPuff = Time.time + 0.02f;
                Vector3 a = DragonMouth(), b = new Vector3(spot.x, 0.3f * S, spot.z);
                for (int i = 0; i < 3; i++)
                {
                    float k = Random.value;
                    Vector3 p = Vector3.Lerp(a, b, k) + Random.insideUnitSphere * 0.15f * (0.3f + k);
                    Color c = Color.Lerp(new Color(1f, 0.92f, 0.6f, 0.85f), new Color(1f, 0.35f, 0.05f, 0.75f), k);
                    GorillaSuperFx.Puff(p, c, Mathf.Lerp(0.25f, 0.8f, k) * S, 0.25f);
                }
                GorillaSuperFx.Flash(a, new Color(1f, 0.8f, 0.4f), 0.5f * S, 0.12f);
                if (Random.value < 0.25f) GorillaSuperFx.Patch(b, new Color(1f, 0.45f, 0.08f, 0.6f), 1.2f * S, 0.6f);
            }
            if (step == 1 && t > DragonBlast)
            {
                step = 2;
                Vector3 at = new Vector3(spot.x, 0f, spot.z);
                Hide();
                if (victimFlames != null) victimFlames.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                GorillaSuperFx.Plume(at, 4.5f * S, 1.6f * S, 1f);
                GorillaSuperFx.Flash(at + Vector3.up * 0.8f, new Color(1f, 0.6f, 0.2f), 3f * S, 0.4f);
                GorillaSuperFx.Ring(at + Vector3.up * 0.05f, DragonFire, 2f * S, 0.6f);
                Dent(at, 1.4f * S);
                Burst(at + Vector3.up * 0.5f, 50, new Color(0.3f, 0.27f, 0.25f), new Color(0.1f, 0.09f, 0.08f), 2f, 0.8f, -0.2f, false, 1.4f); // smoke
                Burst(at + Vector3.up * 0.3f, 50, new Color(1f, 0.9f, 0.5f), new Color(1f, 0.4f, 0.1f), 7f, 0.07f, 0.8f, true, 0.8f); // embers
                winner?.Announce("BURNED OUT!");
            }
        }

        /// A wide shot from the side: the dragon high over him, and them on the mat.
        private void DragonShot(float t)
        {
            if (winner == null || t > DragonHome + 0.1f) { HasShot = false; return; }
            Vector3 side = Vector3.Cross(Vector3.up, away);
            if (Vector3.Dot(side, -behind) < 0f) side = -side;
            var cam = Camera.main;
            float narrow = cam != null ? Mathf.Clamp(1.6f / Mathf.Max(0.1f, cam.aspect), 1f, 1.8f) : 1f;
            float big = winner.scale;
            Vector3 floor = new Vector3(spot.x, 0f, spot.z);
            Vector3 mid = Vector3.Lerp(dragonFrom, floor, 0.5f);
            float tall = Mathf.Lerp(1.2f, 2f, DragonSize(t));
            ShotPos = mid + side * 8.5f * narrow * big + Vector3.up * 1.6f;
            ShotLook = mid + Vector3.up * tall * big;
            if (dragonModel != null && t > DragonBreath - 0.25f && t < DragonBlast + 0.15f)
            {
                // While it breathes: low on the mat behind and beside them, looking up past them at the dragon
                // over the ring and the fire pouring down.
                Vector3 toDragon = new Vector3(dragonHead.x, 0f, dragonHead.z) - floor;
                toDragon = toDragon.sqrMagnitude > 1e-4f ? toDragon.normalized : -away;
                Vector3 across = Vector3.Cross(Vector3.up, toDragon);
                if (Vector3.Dot(across, side) < 0f) across = -across;
                ShotPos = floor - toDragon * 3.2f * big + across * 2.6f * narrow * big + Vector3.up * 0.45f;
                ShotLook = Vector3.Lerp(floor + Vector3.up * 0.6f * S, dragonHead, 0.62f);
            }
            HasShot = true;
        }
    }
}
